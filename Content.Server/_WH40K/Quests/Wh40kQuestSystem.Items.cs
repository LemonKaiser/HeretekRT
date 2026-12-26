using System.Linq;
using System.Threading.Tasks;
using Content.Server.Fluids.Components;
using Content.Server.Light.Components;
using Content.Server.Stack;
using Content.Shared._WH40K.Npcs;
using Content.Shared._WH40K.PersistentInventory;
using Content.Shared._WH40K.Quests;
using Content.Shared._WH40K.SectorMap.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Cuffs.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Hands;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;
using Content.Shared.Stacks;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Throwing;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private StackSystem _stacks = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private Wh40kQuestItemSystem _questItems = default!;

    private void InitializeLoans()
    {
        SubscribeLocalEvent<Wh40kQuestLoanComponent, DropAttemptEvent>(CancelLockedLoan);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, ThrowAttemptEvent>(CancelLoan);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, UseAttemptEvent>(CancelNonUtilityLoan);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, AttackAttemptEvent>(CancelLoan);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, BeingEquippedAttemptEvent>(CancelLockedLoan);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, ContainerGettingInsertedAttemptEvent>(OnLoanInsert);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, ContainerGettingRemovedAttemptEvent>(CancelLockedLoan);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, GettingPickedUpAttemptEvent>(OnLoanPickup);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, Wh40kQuestLoanUseAttemptEvent>(OnBoundLoanUse);
    }

    private static void CancelLoan<T>(EntityUid uid, Wh40kQuestLoanComponent component, T args) where T : CancellableEntityEventArgs
        => args.Cancel();

    private static void CancelNonUtilityLoan(EntityUid uid, Wh40kQuestLoanComponent component, UseAttemptEvent args)
    {
        if (component.Definition.Use is not (Wh40kQuestLoanUse.Utility or Wh40kQuestLoanUse.CollectTrash))
            args.Cancel();
    }

    private static void CancelLockedLoan<T>(EntityUid uid, Wh40kQuestLoanComponent component, T args) where T : CancellableEntityEventArgs
    {
        if (!component.Definition.AllowStorage)
            args.Cancel();
    }

    private static void CancelLockedLoan(EntityUid uid, Wh40kQuestLoanComponent component, ContainerAttemptEventBase args)
    {
        if (!component.Definition.AllowStorage)
            args.Cancel();
    }

    private void OnLoanInsert(EntityUid uid, Wh40kQuestLoanComponent component, ContainerGettingInsertedAttemptEvent args)
    {
        if (args.Container.Owner == component.Borrower)
            return;

        if (component.Definition.AllowStorage && IsOwnedByBorrower(args.Container.Owner, component.Borrower))
            return;

        if (component.Definition.Use == Wh40kQuestLoanUse.Utility &&
            TryComp<Wh40kQuestSpawnedComponent>(args.Container.Owner, out var spawned) &&
            spawned.User == component.User && spawned.Attempt == component.Attempt)
            return;

        args.Cancel();
    }

    private bool IsOwnedByBorrower(EntityUid containerOwner, EntityUid borrower)
    {
        var current = containerOwner;
        var guard = 0;
        while (current.IsValid() && guard++ < 8)
        {
            if (current == borrower)
                return true;
            if (!TryComp<TransformComponent>(current, out var xform))
                break;
            current = xform.ParentUid;
        }
        return false;
    }

    private void OnLoanPickup(EntityUid uid, Wh40kQuestLoanComponent component, GettingPickedUpAttemptEvent args)
    {
        if (args.User != component.Borrower || EntityManager.IsQueuedForDeletion(uid))
            args.Cancel();
    }

    private void OnBoundLoanUse(EntityUid uid, Wh40kQuestLoanComponent component, ref Wh40kQuestLoanUseAttemptEvent args)
        => args.Allowed = CanUseBoundLoan(uid, component, args.User, args.Target, args.Use);

    private bool CanUseBoundLoan(EntityUid item, Wh40kQuestLoanComponent loan, EntityUid actor, EntityUid target, Wh40kQuestLoanUse use)
    {
        var range = use == Wh40kQuestLoanUse.Melee ? 2.5f : 1.5f;
        if (loan.Definition.Use != use || loan.Borrower != actor || TerminatingOrDeleted(item) ||
            EntityManager.IsQueuedForDeletion(item) || !_hands.IsHolding(actor, item, out _) ||
            !_scenes.TryGetValue((loan.User, loan.Attempt), out var scene) ||
            scene.Loans.GetValueOrDefault(loan.Definition.Id) != item ||
            !TryComp<Wh40kQuestSpawnedComponent>(target, out var owner) || !owner.Private ||
            loan.User != owner.User || loan.Attempt != owner.Attempt || !IsQuestOwner(actor, owner) ||
            !_interaction.InRangeUnobstructed(actor, target, range: range))
            return false;

        if (use == Wh40kQuestLoanUse.Melee)
        {
            return CanFightPrivateTarget(target, owner, actor) &&
                (TryGetItemObjective(target, owner, Wh40kQuestObjectiveType.Capture, out var combatSlot, out _) ||
                 TryGetItemObjective(target, owner, Wh40kQuestObjectiveType.Defeat, out combatSlot, out _)) &&
                combatSlot.Target == loan.Definition.Target;
        }

        var type = use switch
        {
            Wh40kQuestLoanUse.Cuff => Wh40kQuestObjectiveType.Capture,
            Wh40kQuestLoanUse.Heal => Wh40kQuestObjectiveType.Heal,
            Wh40kQuestLoanUse.Mop => Wh40kQuestObjectiveType.Mop,
            _ => (Wh40kQuestObjectiveType?) null,
        };
        return type is { } objectiveType &&
            TryGetItemObjective(target, owner, objectiveType, out var slot, out _) && slot.Target == loan.Definition.Target;
    }

    private void UpdateLoans(NetUserId user, EntityUid actor, Guid attempt,
        QuestScene scene, Wh40kQuestPrototype quest, Wh40kQuestStage stage)
    {
        if (!_phantoms.Enabled)
            return;

        var activeAttempt = _accounts.TryGetValue(user, out var account) && account.State != null
            ? account.State.Attempts.Find(value => value.Id == attempt && value.Status == Wh40kQuestStatus.Active)
            : null;
        foreach (var loan in quest.Loans)
            UpdateLoan(user, actor, attempt, activeAttempt, scene, quest, stage, loan, attemptWide: true);
        foreach (var loan in stage.Loans)
            UpdateLoan(user, actor, attempt, activeAttempt, scene, quest, stage, loan, attemptWide: false);
    }

    private void UpdateLoan(NetUserId user, EntityUid actor, Guid attempt,
        Wh40kQuestAttempt? activeAttempt, QuestScene scene,
        Wh40kQuestPrototype quest, Wh40kQuestStage stage, Wh40kQuestLoan loan, bool attemptWide)
    {
        if (loan.Use == Wh40kQuestLoanUse.DeliverParcel && activeAttempt != null &&
            stage.Objectives.Find(g => g.Target == loan.Target && g.RequiredLoan == loan.Id) is { } parcelGoal &&
            activeAttempt.Progress.GetValueOrDefault(parcelGoal.Id) >= parcelGoal.Count)
        {
            if (scene.Loans.Remove(loan.Id, out var doneLoan) && !TerminatingOrDeleted(doneLoan))
                Del(doneLoan);
            return;
        }

        if (loan.OneShot && scene.IssuedOneShotLoans.Contains(loan.Id))
            return;

        var inArea = loan.UseArea != null
            ? FindAnchor(loan.UseArea, actor) is { } anchor &&
              Within(actor, Transform(anchor).Coordinates, Comp<Wh40kQuestAnchorComponent>(anchor).Radius)
            : IsOnQuestRelevantMap(actor, scene, quest, stage, attemptWide);
        if (scene.Loans.TryGetValue(loan.Id, out var existing))
        {
            if (inArea && !TerminatingOrDeleted(existing) && !EntityManager.IsQueuedForDeletion(existing) &&
                (loan.AllowStorage || _hands.IsHolding(actor, existing, out _) || IsBoundCuff(existing, scene, loan)))
                return;

            scene.Loans.Remove(loan.Id);
            if (!TerminatingOrDeleted(existing))
            {
                EjectStoredItems(existing);
                Del(existing);
            }
        }

        if (!inArea || !loan.AllowStorage && !_hands.TryGetEmptyHand(actor, out _))
            return;

        var item = Spawn(loan.Prototype, MapCoordinates.Nullspace);
        if (!HasComp<ItemComponent>(item) ||
            loan.Use is not (Wh40kQuestLoanUse.Utility or Wh40kQuestLoanUse.Mop or Wh40kQuestLoanUse.CollectTrash) &&
            !HasComp<LightReplacerComponent>(item) && !HasComp<SprayComponent>(item) &&
            (HasComp<StackComponent>(item) || HasComp<ContainerManagerComponent>(item)))
        {
            Del(item);
            Log.Error($"Quest loan '{loan.Prototype.Id}' needs to be a simple item.");
            return;
        }

        if (loan.Use == Wh40kQuestLoanUse.DeliverParcel &&
            loan.StickerNameFormat is { } stickerFmt &&
            !string.IsNullOrWhiteSpace(loan.Target))
        {
            var recipientName = ResolveParcelRecipientName(loan.Target, actor);
            if (!string.IsNullOrWhiteSpace(recipientName))
                _metaData.SetEntityName(item, _questCulture.GetPlayerString(actor, stickerFmt, ("base", MetaData(item).EntityName), ("recipient", recipientName)));
        }

        var component = EnsureComp<Wh40kQuestLoanComponent>(item);
        component.Borrower = actor;
        component.User = user;
        component.Attempt = attempt;
        component.QuestId = quest.ID;
        component.Definition = loan;
        component.AttemptWide = attemptWide;
        component.VisibleToBystanders = loan.VisibleToBystanders;
        EnsureComp<Wh40kQuestLoanMarkerComponent>(item);
        EnsureComp<Wh40kQuestItemComponent>(item);
        EnsureComp<NoPersistentInventoryComponent>(item);
        _phantoms.Register(item, user, allowBystanders: loan.VisibleToBystanders);
        var placed = _hands.TryPickupAnyHand(actor, item, checkActionBlocker: false, animate: false);
        if (!placed && loan.AllowStorage)
        {
            if (!_inventory.TryGetSlotEntity(actor, "pocket1", out _))
                placed = _inventory.TryEquip(actor, item, "pocket1", silent: true, force: true);

            if (!placed && !_inventory.TryGetSlotEntity(actor, "pocket2", out _))
                placed = _inventory.TryEquip(actor, item, "pocket2", silent: true, force: true);

            if (!placed && _inventory.TryGetSlotEntity(actor, "back", out var back) &&
                TryComp<StorageComponent>(back, out var backStorage))
            {
                placed = _storage.Insert(back.Value, item, out _, playSound: false, storageComp: backStorage);
            }

            if (!placed && Transform(actor).MapID != MapId.Nullspace)
            {
                _transform.SetCoordinates(item, Transform(actor).Coordinates);
                placed = true;
            }
        }

        if (!placed)
        {
            Del(item);
            return;
        }

        scene.Loans.Add(loan.Id, item);
        if (loan.OneShot)
            scene.IssuedOneShotLoans.Add(loan.Id);
        if (loan.Use == Wh40kQuestLoanUse.Utility || HasComp<LightReplacerComponent>(item))
            MarkUtilityChildren(item, user, attempt, quest.ID, loan.VisibleToBystanders, scene);
    }

    private void MarkUtilityChildren(EntityUid parent, NetUserId user, Guid attempt,
        string questId, bool visibleToBystanders, QuestScene scene)
    {
        if (!TryComp<ContainerManagerComponent>(parent, out var manager))
            return;

        foreach (var container in manager.Containers.Values)
        {
            foreach (var child in container.ContainedEntities)
            {
                if (TerminatingOrDeleted(child) || HasComp<ActorComponent>(child))
                    continue;

                RegisterUtility(child, user, attempt, questId, visibleToBystanders, scene);
                MarkUtilityChildren(child, user, attempt, questId, visibleToBystanders, scene);
            }
        }
    }

    private void RegisterUtility(EntityUid uid, NetUserId user, Guid attempt, string questId,
        bool visibleToBystanders, QuestScene scene)
    {
        var utility = EnsureComp<Wh40kQuestUtilityItemComponent>(uid);
        utility.User = user;
        utility.Attempt = attempt;
        utility.QuestId = questId;
        utility.VisibleToBystanders = visibleToBystanders;
        EnsureComp<Wh40kQuestItemComponent>(uid);
        EnsureComp<NoPersistentInventoryComponent>(uid);
        scene.UtilityItems.Add(uid);
        _phantoms.Register(uid, user, allowBystanders: visibleToBystanders);
    }

    private string? ResolveParcelRecipientName(string targetRole, EntityUid actor)
    {
        var key = new ProtoId<Wh40kNpcAnchorPrototype>(targetRole);
        if (_npcAnchors.TryGetBody(key, out var body) && !TerminatingOrDeleted(body))
            return MetaData(body).EntityName;

        if (FindAnchor(targetRole, actor) is { } anchor && !TerminatingOrDeleted(anchor))
            return MetaData(anchor).EntityName;

        return null;
    }

    private bool IsOnQuestRelevantMap(EntityUid actor, QuestScene scene, Wh40kQuestPrototype quest,
        Wh40kQuestStage stage, bool attemptWide)
    {
        var map = Transform(actor).MapID;
        if (map == MapId.Nullspace)
            return false;

        foreach (var slot in scene.Slots.Values)
        {
            if (slot.Entity is { } entity && !TerminatingOrDeleted(entity) && Transform(entity).MapID == map)
                return true;
            if (!TerminatingOrDeleted(slot.Anchor) && Transform(slot.Anchor).MapID == map)
                return true;
        }

        var roleIds = new HashSet<string>(StringComparer.Ordinal) { quest.Issuer };
        foreach (var receiver in quest.TurnIn.Receivers)
            roleIds.Add(receiver);

        var groups = new HashSet<string>(StringComparer.Ordinal);
        IEnumerable<Wh40kQuestStage> stages = attemptWide ? quest.Stages : [stage];
        foreach (var relevantStage in stages)
        {
            foreach (var spawn in relevantStage.Spawns)
                groups.Add(spawn.AnchorGroup);
            foreach (var goal in relevantStage.Objectives)
            {
                if (!string.IsNullOrWhiteSpace(goal.Target))
                    roleIds.Add(goal.Target);
                if (!string.IsNullOrWhiteSpace(goal.CaptureDestination))
                    roleIds.Add(goal.CaptureDestination);
            }
        }

        foreach (var role in roleIds)
        {
            var key = new ProtoId<Wh40kNpcAnchorPrototype>(role);
            if (_npcAnchors.TryGetAnchor(key, out var npcAnchor) && Transform(npcAnchor).MapID == map ||
                _npcAnchors.TryGetBody(key, out var npcBody) && Transform(npcBody).MapID == map)
                return true;
        }

        var query = EntityQueryEnumerator<Wh40kQuestAnchorComponent, TransformComponent>();
        while (query.MoveNext(out _, out var anchor, out var xform))
        {
            if (xform.MapID != map)
                continue;
            if (roleIds.Contains(anchor.Id) || anchor.Group is { } group && groups.Contains(group))
                return true;
        }

        return false;
    }

    private bool IsBoundCuff(EntityUid item, QuestScene scene, Wh40kQuestLoan loan)
        => loan.Use == Wh40kQuestLoanUse.Cuff && _containers.TryGetContainingContainer((item, null, null), out var container) &&
           TryComp<CuffableComponent>(container.Owner, out var cuffable) && _cuffs.GetAllCuffs(cuffable).Contains(item) &&
           scene.Slots.Values.Any(slot => slot.Target == loan.Target && slot.Entity == container.Owner);

    private bool CanUseLoan(EntityUid actor, QuestScene scene, string? id, EntityUid? tool = null)
        => id == null ? tool == null : scene.Loans.TryGetValue(id, out var item) && !TerminatingOrDeleted(item) &&
            (tool == null || tool == item) && _hands.IsHolding(actor, item, out _);

    private async Task<bool> TurnInWithItemsAsync(NetUserId user, EntityUid actor, QuestAccount account,
        Wh40kQuestAttempt attempt, Wh40kQuestStage stage, Wh40kQuestPrototype quest, Wh40kQuestPrototype? followUp)
    {
        var payments = GetDeliveryPayments(actor, attempt, stage);
        if (payments == null)
            return false;
        if (payments.Count == 0)
            return await CompleteAsync(user, account, attempt, quest, followUp);

        var position = Transform(actor).Coordinates;
        var fallbackMapPosition = _transform.ToMapCoordinates(position);
        var escrow = Spawn(null, MapCoordinates.Nullspace);
        var container = _containers.MakeContainer<Container>(escrow, "quest-payment");
        var secured = new List<(EntityUid Payment, EntityUid? SourceStack)>();
        var complete = false;
        try
        {
            foreach (var (item, amount) in payments)
            {
                var payment = item;
                EntityUid? sourceStack = null;
                if (TryComp<StackComponent>(item, out var stack) && amount < stack.Count)
                {
                    if (_stacks.Split(item, amount, new EntityCoordinates(escrow, 0, 0), stack) is not { } split)
                        return false;
                    payment = split;
                    sourceStack = item;
                }

                secured.Add((payment, sourceStack));
                if (!_containers.Insert(payment, container, force: true))
                    return false;
            }

            complete = await CompleteAsync(user, account, attempt, quest, followUp);
            return complete;
        }
        finally
        {
            foreach (var (payment, sourceStack) in secured)
            {
                if (TerminatingOrDeleted(payment))
                    continue;
                if (complete)
                {
                    QueueDel(payment);
                    continue;
                }
                _containers.Remove(payment, container, reparent: false, force: true);
                if (sourceStack is { } original && !TerminatingOrDeleted(original) &&
                    TryComp<StackComponent>(original, out var originalStack) &&
                    TryComp<StackComponent>(payment, out var paymentStack) &&
                    originalStack.StackTypeId == paymentStack.StackTypeId)
                {
                    var transfer = Math.Min(paymentStack.Count, _stacks.GetAvailableSpace(originalStack));
                    if (transfer > 0)
                    {
                        _stacks.SetCount(original, originalStack.Count + transfer, originalStack);
                        var remaining = paymentStack.Count - transfer;
                        if (remaining <= 0)
                        {
                            QueueDel(payment);
                            continue;
                        }
                        _stacks.SetCount(payment, remaining, paymentStack);
                    }
                }
                if (!TerminatingOrDeleted(actor) && _hands.TryPickupAnyHand(actor, payment, checkActionBlocker: false, animate: false))
                    continue;
                if (!TerminatingOrDeleted(actor) && Transform(actor).MapID != MapId.Nullspace)
                {
                    _transform.SetMapCoordinates(payment, _transform.GetMapCoordinates(actor));
                    continue;
                }
                if (Exists(position.EntityId))
                {
                    _transform.SetCoordinates(payment, position);
                    continue;
                }
                if (fallbackMapPosition.MapId != MapId.Nullspace && _maps.MapExists(fallbackMapPosition.MapId))
                    _transform.SetMapCoordinates(payment, fallbackMapPosition);
            }
            QueueDel(escrow);
        }
    }

    private Dictionary<EntityUid, int>? GetDeliveryPayments(EntityUid actor, Wh40kQuestAttempt attempt, Wh40kQuestStage stage)
    {
        var goals = stage.Objectives.Where(goal => goal.Type is Wh40kQuestObjectiveType.Deliver or Wh40kQuestObjectiveType.DeliverDynamicItems).ToArray();
        var payments = new Dictionary<EntityUid, int>();
        if (goals.Length == 0)
            return payments;

        var held = _hands.EnumerateHeld(actor).Where(IsEligibleDeliveryItem).ToArray();
        foreach (var goal in goals)
        {
            if (goal.Type == Wh40kQuestObjectiveType.Deliver)
            {
                var remaining = goal.Count;
                foreach (var item in held)
                {
                    if (MetaData(item).EntityPrototype?.ID != goal.Prototype?.Id || !_hands.CanDrop(actor, item, checkActionBlocker: false))
                        continue;
                    var reserved = payments.GetValueOrDefault(item);
                    var units = Math.Min(remaining, (CompOrNull<StackComponent>(item)?.Count ?? 1) - reserved);
                    if (units <= 0)
                        continue;
                    payments[item] = reserved + units;
                    if ((remaining -= units) == 0)
                        break;
                }
                if (remaining > 0)
                    return null;
                continue;
            }

            // DeliverDynamicItems: scan hands, pockets, backpack, and belt storage.
            var candidates = new List<EntityUid>();
            var visited = new HashSet<EntityUid>();
            void Collect(EntityUid entity)
            {
                if (TerminatingOrDeleted(entity) || !visited.Add(entity))
                    return;
                if (IsEligibleDeliveryItem(entity))
                    candidates.Add(entity);
                if (TryComp<ContainerManagerComponent>(entity, out var cm))
                {
                    foreach (var container in cm.Containers.Values)
                    {
                        foreach (var child in container.ContainedEntities)
                            Collect(child);
                    }
                }
            }

            foreach (var h in _hands.EnumerateHeld(actor))
                Collect(h);
            foreach (var slotName in new[] { "pocket1", "pocket2", "back", "belt" })
            {
                if (_inventory.TryGetSlotEntity(actor, slotName, out var slotEnt))
                    Collect(slotEnt.Value);
            }

            foreach (var dyn in attempt.RolledDeliveries.Where(d => d.GoalId == goal.Id))
            {
                var remaining = dyn.Count;
                foreach (var item in candidates)
                {
                    if (MetaData(item).EntityPrototype?.ID != dyn.PrototypeId)
                        continue;
                    var reserved = payments.GetValueOrDefault(item);
                    var units = Math.Min(remaining, (CompOrNull<StackComponent>(item)?.Count ?? 1) - reserved);
                    if (units <= 0)
                        continue;
                    payments[item] = reserved + units;
                    if ((remaining -= units) == 0)
                        break;
                }
                if (remaining > 0)
                    return null;
            }
        }

        return payments;
    }

    private bool IsEligibleDeliveryItem(EntityUid item)
    {
        if (TerminatingOrDeleted(item) ||
            _questItems.ContainsQuestItem(item) ||
            HasComp<NoPersistentInventoryComponent>(item) ||
            HasComp<KoronusStationPropertyComponent>(item) ||
            HasComp<Wh40kNpcGearComponent>(item) ||
            HasNonSolutionContainedEntities(item))
            return false;

        if (MetaData(item).EntityPrototype is not { } prototype)
            return false;

        return MatchesPrototypeSolutions(item, prototype);
    }

    private bool HasNonSolutionContainedEntities(EntityUid item)
    {
        if (!TryComp<ContainerManagerComponent>(item, out var manager))
            return false;

        foreach (var container in manager.Containers.Values)
        {
            foreach (var child in container.ContainedEntities)
            {
                if (!HasComp<SolutionComponent>(child))
                    return true;
            }
        }

        return false;
    }

    private bool MatchesPrototypeSolutions(EntityUid item, EntityPrototype prototype)
    {
        if (!prototype.TryGetComponent<SolutionContainerManagerComponent>(out var expectedManager, EntityManager.ComponentFactory) ||
            expectedManager.Solutions == null || expectedManager.Solutions.Count == 0)
            return true;

        if (!TryComp<SolutionContainerManagerComponent>(item, out var actualManager))
            return false;

        foreach (var (name, expected) in expectedManager.Solutions)
        {
            if (!_solutions.TryGetSolution((item, actualManager), name, out _, out var actual))
                return false;

            if (actual.Volume < expected.Volume)
                return false;

            var expectedReagents = new Dictionary<string, FixedPoint2>(StringComparer.Ordinal);
            foreach (var entry in expected.Contents)
                expectedReagents[entry.Reagent.Prototype] = expectedReagents.GetValueOrDefault(entry.Reagent.Prototype) + entry.Quantity;

            var actualReagents = new Dictionary<string, FixedPoint2>(StringComparer.Ordinal);
            foreach (var entry in actual.Contents)
                actualReagents[entry.Reagent.Prototype] = actualReagents.GetValueOrDefault(entry.Reagent.Prototype) + entry.Quantity;

            if (actualReagents.Count != expectedReagents.Count)
                return false;

            foreach (var (reagent, quantity) in expectedReagents)
            {
                if (!actualReagents.TryGetValue(reagent, out var current) || current < quantity)
                    return false;
            }
        }

        return true;
    }
}
