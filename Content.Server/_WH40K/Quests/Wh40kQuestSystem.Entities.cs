using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Content.Server.Disposal.Unit;
using Content.Server.Fluids.EntitySystems;
using Content.Server.Forensics;
using Content.Server.Light.Components;
using Content.Server.Storage.Components;
using Content.Shared._WH40K.PersistentInventory;
using Content.Shared._WH40K.Quests;
using Content.Shared.Fluids;
using Content.Shared.Disposal.Components;
using Content.Shared.Disposal.Unit.Events;
using Content.Shared.DragDrop;
using Content.Shared.Eye;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;
using Content.Shared.Pulling.Events;
using Content.Shared.Storage;
using Content.Shared.Throwing;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    [Dependency] private IConfigurationManager _configuration = default!;
    [Dependency] private VisibilitySystem _visibility = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;
    [Dependency] private PuddleSystem _puddles = default!;

    private void InitializeQuestItems()
    {
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, GettingPickedUpAttemptEvent>(OnQuestPickup);
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, ContainerGettingInsertedAttemptEvent>(OnQuestTrashGettingInserted);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, ContainerIsInsertingAttemptEvent>(OnQuestBagInsert);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, ContainerIsRemovingAttemptEvent>(OnQuestBagRemove);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, EntInsertedIntoContainerMessage>(OnQuestBagInserted);
        SubscribeLocalEvent<Wh40kQuestLoanComponent, SprayAttemptEvent>(OnQuestSprayAttempt);
        SubscribeLocalEvent<Wh40kQuestUtilityItemComponent, GettingPickedUpAttemptEvent>(OnUtilityItemPickup);
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, GettingInteractedWithAttemptEvent>(OnQuestInteraction);
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, GettingAttackedAttemptEvent>(OnQuestAttacked);
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, BeingPulledAttemptEvent>(OnQuestBeingPulled);
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, DragDropDraggedEvent>(OnQuestDragged);
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, DisposalItemInsertedEvent>(OnQuestItemDisposed);
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, PuddleMopAttemptEvent>(OnQuestMopAttempt);
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, PuddleMoppedEvent>(OnQuestMopped);
        SubscribeLocalEvent<Wh40kQuestItemComponent, BeforeRangedInteractEvent>(OnQuestItemUse);
        SubscribeLocalEvent<Wh40kQuestItemComponent, ThrowItemAttemptEvent>(OnQuestItemThrow);
        SubscribeLocalEvent<HandsComponent, AttackAttemptEvent>(OnQuestItemAttack);
        SubscribeLocalEvent<Wh40kQuestItemComponent, BeingEquippedAttemptEvent>(OnQuestItemEquipAttempt);
        SubscribeLocalEvent<Wh40kQuestItemComponent, StackChangeAttemptEvent>(OnQuestItemStackChange);
        SubscribeLocalEvent<Wh40kQuestItemComponent, ContainerIsInsertingAttemptEvent>(OnQuestItemContainerInsert);
        SubscribeLocalEvent<Wh40kQuestItemComponent, ContainerIsRemovingAttemptEvent>(OnQuestItemContainerRemove);
        SubscribeLocalEvent<Wh40kQuestItemComponent, DisposalInsertAttemptEvent>(OnQuestDisposalAttempt);
        Subs.CVar(_configuration, CVars.NetPVS, OnQuestPvsChanged);
    }

    private bool CanMaterialize(Wh40kQuestStage stage) => _configuration.GetCVar(CVars.NetPVS) ||
        !stage.Spawns.Any(spawn => spawn.ServerEntity && spawn.Visibility == Wh40kQuestVisibility.OwnerOnly);

    private void SetPrivateVisibility(EntityUid uid)
    {
        _visibility.AddLayer(uid, (ushort) VisibilityFlags.QuestPrivate);
        if (!TryComp<TransformComponent>(uid, out var xform))
            return;

        var children = xform.ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (TerminatingOrDeleted(child) || HasComp<ActorComponent>(child))
                continue;
            SetPrivateVisibility(child);
        }
    }

    private void SetPrivateForceSend(EntityUid uid, ICommonSession session, bool send)
    {
        if (send)
            _pvs.AddForceSend(uid, session);
        else
            _pvs.RemoveForceSend(uid, session);

        if (!TryComp<TransformComponent>(uid, out var xform))
            return;

        var children = xform.ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (TerminatingOrDeleted(child) || HasComp<ActorComponent>(child))
                continue;
            SetPrivateForceSend(child, session, send);
        }
    }

    private void UpdatePrivateVisibility(EntityUid actor, ICommonSession session, EntityUid item)
    {
        // The visibility layer excludes normal PVS. Force-send adds this private subtree to only one session.
        var range = HasComp<Wh40kQuestPrivateCombatComponent>(item)
            ? 18f
            : HasComp<ForensicsComponent>(item)
                ? 12f
                : 8f;
        SetPrivateForceSend(item, session, Within(actor, Transform(item).Coordinates, range));
    }

    private void OnQuestPvsChanged(bool enabled)
    {
        if (enabled)
            return;

        // The full-state path used with PVS disabled ignores visibility layers.
        foreach (var ((user, attempt), scene) in _scenes.ToArray())
        {
            var privateEntities = scene.Slots.Values.Where(slot => slot.Visibility == Wh40kQuestVisibility.OwnerOnly &&
                slot.Entity.HasValue).Select(slot => slot.Entity!.Value).ToArray();
            if (privateEntities.Length == 0)
                continue;

            ClearWorld(user, attempt);
            foreach (var entity in privateEntities)
                Del(entity);
        }
    }

    private bool IsQuestOwner(EntityUid user, Wh40kQuestSpawnedComponent item) =>
        TryActor(item.User, out _, out var actor) && actor == user;

    public bool CanSeeQuestEntity(EntityUid entity, NetUserId user) =>
        (!TryComp<Wh40kQuestSpawnedComponent>(entity, out var item) || !item.Private || item.User == user) &&
        (!TryComp<Wh40kQuestLoanComponent>(entity, out var loan) || loan.User == user) &&
        (!TryComp<Wh40kQuestUtilityItemComponent>(entity, out var util) || util.User == user);

    public bool CanAccessQuestEntity(EntityUid entity, EntityUid actor) =>
        (!TryComp<Wh40kQuestSpawnedComponent>(entity, out var item) || !item.Private || IsQuestOwner(actor, item)) &&
        (!TryComp<Wh40kQuestLoanComponent>(entity, out var loan) || loan.Borrower == actor) &&
        (!TryComp<Wh40kQuestUtilityItemComponent>(entity, out var util) || TryActor(util.User, out _, out var utilOwner) && utilOwner == actor);

    public bool CanTalkToQuestTarget(EntityUid actor, EntityUid target, bool autoTrigger = false)
    {
        if (!CanAccessQuestEntity(target, actor))
            return false;
        if (TryComp<Wh40kQuestPrivateCombatComponent>(target, out var combat))
            return !combat.ShouldBeAwake && (!autoTrigger || !combat.Surrendered) &&
                   CanInteractWithPrivateCombat(target, actor);
        return true;
    }

    public bool CanContinueQuestDialogue(EntityUid actor, EntityUid target)
        => CanTalkToQuestTarget(actor, target);

    private void OnQuestPickup(EntityUid uid, Wh40kQuestSpawnedComponent component, GettingPickedUpAttemptEvent args)
    {
        if (component.Private && !IsQuestOwner(args.User, component))
            args.Cancel();
    }

    private void OnQuestTrashGettingInserted(EntityUid uid, Wh40kQuestSpawnedComponent spawned,
        ContainerGettingInsertedAttemptEvent args)
    {
        if (TryGetItemObjective(uid, spawned, Wh40kQuestObjectiveType.CollectTrash, out _, out _) &&
            (!TryActor(spawned.User, out _, out var actor) || args.Container.Owner != actor) &&
            (!TryComp<Wh40kQuestLoanComponent>(args.Container.Owner, out var bag) ||
             !CanBagTrash(args.Container.Owner, bag, uid, out _, out _)))
            args.Cancel();
    }

    private bool CanBagTrash(EntityUid bagUid, Wh40kQuestLoanComponent bag, EntityUid trash,
        [NotNullWhen(true)] out QuestSlot? slot, [NotNullWhen(true)] out Wh40kQuestObjective? objective)
    {
        slot = null;
        objective = null;
        return bag.Definition.Use == Wh40kQuestLoanUse.CollectTrash &&
            TryComp<Wh40kQuestSpawnedComponent>(trash, out var spawned) && spawned.Private &&
            spawned.User == bag.User && spawned.Attempt == bag.Attempt && IsQuestOwner(bag.Borrower, spawned) &&
            TryGetItemObjective(trash, spawned, Wh40kQuestObjectiveType.CollectTrash, out slot, out objective) &&
            objective.RequiredLoan == bag.Definition.Id &&
            _scenes.TryGetValue((bag.User, bag.Attempt), out var scene) &&
            scene.Loans.GetValueOrDefault(bag.Definition.Id) == bagUid &&
            IsOwnedByBorrower(bagUid, bag.Borrower) && _interaction.InRangeUnobstructed(bag.Borrower, trash);
    }

    private void OnQuestBagInsert(EntityUid uid, Wh40kQuestLoanComponent bag, ContainerIsInsertingAttemptEvent args)
    {
        if (bag.Definition.Use == Wh40kQuestLoanUse.CollectTrash &&
            !CanBagTrash(uid, bag, args.EntityUid, out _, out _))
            args.Cancel();
    }

    private static void OnQuestBagRemove(EntityUid uid, Wh40kQuestLoanComponent bag, ContainerIsRemovingAttemptEvent args)
    {
        if (bag.Definition.Use == Wh40kQuestLoanUse.CollectTrash)
            args.Cancel();
    }

    private void OnQuestBagInserted(EntityUid uid, Wh40kQuestLoanComponent bag, ref EntInsertedIntoContainerMessage args)
    {
        if (bag.Definition.Use != Wh40kQuestLoanUse.CollectTrash ||
            !TryComp<Wh40kQuestSpawnedComponent>(args.Entity, out var spawned) ||
            !TryGetItemObjective(args.Entity, spawned, Wh40kQuestObjectiveType.CollectTrash, out var slot, out var objective))
            return;

        slot.PendingObjective = objective.Id;
        slot.Collected = true;
    }

    private static void OnQuestSprayAttempt(EntityUid uid, Wh40kQuestLoanComponent loan, ref SprayAttemptEvent args)
        => args.Cancelled = true;

    private void OnUtilityItemPickup(EntityUid uid, Wh40kQuestUtilityItemComponent component, GettingPickedUpAttemptEvent args)
    {
        if (!TryActor(component.User, out _, out var owner) || args.User != owner || EntityManager.IsQueuedForDeletion(uid))
            args.Cancel();
    }

    private void OnQuestInteraction(EntityUid uid, Wh40kQuestSpawnedComponent component, ref GettingInteractedWithAttemptEvent args)
    {
        if (component.Private && !IsQuestOwner(args.Uid, component))
            args.Cancelled = true;
    }

    private void OnQuestAttacked(EntityUid uid, Wh40kQuestSpawnedComponent component, ref GettingAttackedAttemptEvent args)
    {
        if (HasComp<Wh40kQuestItemComponent>(uid) || component.Private && !CanFightPrivateTarget(uid, component, args.Attacker))
            args.Cancelled = true;
    }

    private void OnQuestBeingPulled(EntityUid uid, Wh40kQuestSpawnedComponent component, BeingPulledAttemptEvent args)
    {
        if (component.Private && !IsQuestOwner(args.Puller, component))
            args.Cancel();
    }

    private void OnQuestDragged(EntityUid uid, Wh40kQuestSpawnedComponent component, ref DragDropDraggedEvent args)
    {
        if (!CanAccessQuestEntity(uid, args.User) ||
            HasComp<Wh40kQuestItemComponent>(uid) && !CanMoveQuestItem(uid, component, args.User, args.Target))
            args.Handled = true;
    }

    private static void OnQuestItemThrow(EntityUid uid, Wh40kQuestItemComponent component, ref ThrowItemAttemptEvent args)
        => args.Cancelled = true;

    private void OnQuestItemAttack(EntityUid uid, HandsComponent hands, AttackAttemptEvent args)
    {
        if (HasComp<Wh40kQuestItemComponent>(args.Weapon))
            args.Cancel();
    }

    private void OnQuestItemEquipAttempt(EntityUid uid, Wh40kQuestItemComponent component, BeingEquippedAttemptEvent args)
    {
        if (TryComp<Wh40kQuestLoanComponent>(uid, out var loan) && loan.Definition.AllowStorage ||
            HasComp<Wh40kQuestUtilityItemComponent>(uid))
            return;
        args.Cancel();
    }

    private void OnQuestItemContainerInsert(EntityUid uid, Wh40kQuestItemComponent component, ContainerIsInsertingAttemptEvent args)
    {
        if (TryComp<Wh40kQuestLoanComponent>(uid, out var loan) && loan.Definition.AllowStorage ||
            HasComp<Wh40kQuestUtilityItemComponent>(uid))
            return;
        args.Cancel();
    }

    private void OnQuestItemContainerRemove(EntityUid uid, Wh40kQuestItemComponent component, ContainerIsRemovingAttemptEvent args)
    {
        if (TryComp<Wh40kQuestLoanComponent>(uid, out var loan) && loan.Definition.AllowStorage ||
            HasComp<Wh40kQuestUtilityItemComponent>(uid))
            return;
        args.Cancel();
    }

    private void OnQuestItemStackChange(EntityUid uid, Wh40kQuestItemComponent component, ref StackChangeAttemptEvent args)
    {
        if (TryComp<Wh40kQuestLoanComponent>(uid, out var loan) && loan.Definition.Use == Wh40kQuestLoanUse.Utility ||
            HasComp<Wh40kQuestUtilityItemComponent>(uid))
            return;
        args.Cancelled = true;
    }

    private void OnQuestItemUse(EntityUid uid, Wh40kQuestItemComponent component, BeforeRangedInteractEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<Wh40kQuestUtilityItemComponent>(uid, out var util))
        {
            if (args.CanReach && args.Target is { } handInTarget && TryHandInCraftedItem(args.User, uid, util, handInTarget))
                args.Handled = true;
            return;
        }

        if (args.CanReach && args.Target is { } target)
        {
            if (TryComp<Wh40kQuestLoanComponent>(uid, out var loan))
            {
                if (loan.Definition.Use is Wh40kQuestLoanUse.Utility or Wh40kQuestLoanUse.CollectTrash)
                    return;

                if (loan.Definition.Use == Wh40kQuestLoanUse.DeliverParcel)
                {
                    if (loan.Borrower == args.User && !string.IsNullOrWhiteSpace(loan.Definition.Target) &&
                        MatchesNpc(target, loan.Definition.Target) &&
                        Transform(args.User).Coordinates.TryDistance(EntityManager, Transform(target).Coordinates, out var dist) &&
                        dist <= 2.5f)
                    {
                        TryDeliverParcel(args.User, uid, loan, target);
                        args.Handled = true;
                    }
                    return;
                }

                if (loan.Definition.Use != Wh40kQuestLoanUse.Interact)
                {
                    args.Handled = !CanUseBoundLoan(uid, loan, args.User, target, loan.Definition.Use);
                    return;
                }

                if (HasComp<LightReplacerComponent>(uid))
                    args.Handled = true;

                if (loan.Borrower == args.User)
                {
                    var handled = false;
                    if (TryComp<Wh40kQuestSpawnedComponent>(target, out var device) &&
                        IsQuestOwner(args.User, device) && TrySlot(device.User, device.Attempt, device.Slot, out var targetSlot))
                    {
                        TryBeginInteraction(args.User, targetSlot.Target, target, targetSlot, uid);
                        handled = true;
                    }
                    else if (TryComp<Wh40kQuestAnchorComponent>(target, out var anchor))
                    {
                        TryBeginInteraction(args.User, anchor.Id, target, null, uid);
                        handled = true;
                    }

                    if (handled)
                        args.Handled = true;
                    return;
                }
                return;
            }
            else if (TryComp<Wh40kQuestSpawnedComponent>(uid, out var item) && CanMoveQuestItem(uid, item, args.User, target))
            {
                return;
            }
        }

        args.Handled = true;
    }

    private void TryDeliverParcel(EntityUid actor, EntityUid item, Wh40kQuestLoanComponent loan, EntityUid target)
    {
        var user = loan.User;
        var attemptId = loan.Attempt;
        var operation = RunAsync(user, async account =>
        {
            if (!TryActor(user, out var session, out var body) || body != actor ||
                !_hands.IsHolding(actor, item, out _) || TerminatingOrDeleted(target) ||
                loan.Definition.Target is not { } role || !MatchesNpc(target, role) ||
                !_interaction.InRangeUnobstructed(actor, target, range: 2.5f) ||
                !_scenes.TryGetValue((user, attemptId), out var scene) ||
                scene.Loans.GetValueOrDefault(loan.Definition.Id) != item ||
                account.State!.Attempts.Find(value => value.Id == attemptId && value.Status == Wh40kQuestStatus.Active) is not { } attempt ||
                !TryStage(attempt, out _, out var stage))
                return false;

            var goal = stage.Objectives.Find(objective => objective.Type == Wh40kQuestObjectiveType.Interact &&
                objective.Target == role && objective.RequiredLoan == loan.Definition.Id);
            if (goal == null || !await CreditAsync(user, account, attempt, goal, $"{stage.Id}:{goal.Id}:parcel"))
                return false;

            if (scene.Loans.Remove(loan.Definition.Id) && !TerminatingOrDeleted(item))
            {
                SetPrivateForceSend(item, session, false);
                QueueDel(item);
            }
            if (!TryActor(user, out session, out body) || body != actor || TerminatingOrDeleted(target))
                return true;

            _audio.PlayStatic("/Audio/Effects/thudswoosh.ogg", actor, Transform(target).Coordinates);
            if (loan.Definition.DeliveryThanks is { } thanks)
                EntityManager.System<Content.Server._WH40K.Story.Wh40kStoryPrivateSceneSystem>()
                    .SendPrivateSpeech(session, target, _questCulture.GetPlayerString(actor, thanks));
            if (loan.Definition.DeliveryDialogue is { } dialogue)
                EntityManager.System<Content.Server._WH40K.Dialogue.DialogueSystem>()
                    .TryStartScriptedDialogue(session, target, dialogue);
            RequestWorldRefresh(user);
            return true;
        });
        _operations.TrackWork(operation);
    }

    private bool CanMoveQuestItem(EntityUid uid, Wh40kQuestSpawnedComponent item, EntityUid user, EntityUid target)
    {
        var owner = IsQuestOwner(user, item);
        if (item.Private && !owner)
            return false;

        return HasComp<StorageComponent>(target) || HasComp<EntityStorageComponent>(target) ||
            owner && HasComp<DisposalUnitComponent>(target) &&
            TryGetItemObjective(uid, item, Wh40kQuestObjectiveType.Dispose, out _, out _);
    }

    private bool TryGetItemObjective(EntityUid uid, Wh40kQuestSpawnedComponent item, Wh40kQuestObjectiveType type,
        [NotNullWhen(true)] out QuestSlot? slot, [NotNullWhen(true)] out Wh40kQuestObjective? objective)
    {
        slot = null;
        objective = null;
        if (!_accounts.TryGetValue(item.User, out var account) || account.State == null ||
            account.State.Attempts.Find(value => value.Id == item.Attempt && value.Status == Wh40kQuestStatus.Active) is not { } attempt ||
            IsExpired(attempt) || !TryStage(attempt, out _, out var stage) ||
            !TrySlot(item.User, item.Attempt, item.Slot, out var current) || current.Entity != uid ||
            current.PendingObjective != null || stage.Objectives.Find(goal => goal.Type == type && goal.Target == current.Target) is not { } goal)
            return false;

        slot = current;
        objective = goal;
        return true;
    }

    private void OnQuestItemDisposed(EntityUid uid, Wh40kQuestSpawnedComponent item, ref DisposalItemInsertedEvent args)
    {
        if (args.User is { } user && !IsQuestOwner(user, item) ||
            !TryGetItemObjective(uid, item, Wh40kQuestObjectiveType.Dispose, out var slot, out var objective))
            return;

        slot.PendingObjective = objective.Id;
        _ = CreditWorldObjectiveAsync(item.User, item.Attempt, slot);
    }

    private void OnQuestDisposalAttempt(EntityUid uid, Wh40kQuestItemComponent component, ref DisposalInsertAttemptEvent args)
    {
        if (!TryComp<Wh40kQuestSpawnedComponent>(uid, out var item) ||
            args.User is { } user && !IsQuestOwner(user, item) ||
            !TryGetItemObjective(uid, item, Wh40kQuestObjectiveType.Dispose, out _, out _))
            args.Cancelled = true;
    }

    private void OnQuestMopAttempt(EntityUid uid, Wh40kQuestSpawnedComponent item, ref PuddleMopAttemptEvent args)
    {
        if (item.Private && (!IsQuestOwner(args.User, item) || !TryGetItemObjective(uid, item, Wh40kQuestObjectiveType.Mop, out _, out _)))
            args.Cancelled = true;
    }

    private void OnQuestMopped(EntityUid uid, Wh40kQuestSpawnedComponent item, ref PuddleMoppedEvent args)
    {
        if (!IsQuestOwner(args.User, item) || _puddles.CurrentVolume(uid) > 0 ||
            !TryGetItemObjective(uid, item, Wh40kQuestObjectiveType.Mop, out var slot, out var objective))
            return;

        slot.PendingObjective = objective.Id;
        _ = CreditWorldObjectiveAsync(item.User, item.Attempt, slot);
    }

    private Task<bool> CreditWorldObjectiveAsync(NetUserId user, Guid attemptId, QuestSlot slot)
    {
        return RunAsync(user, async account =>
        {
            var attempt = account.State!.Attempts.Find(value => value.Id == attemptId && value.Status == Wh40kQuestStatus.Active);
            if (attempt == null || !TryStage(attempt, out _, out var stage) ||
                !_scenes.TryGetValue((user, attemptId), out var scene) || scene.Slots.GetValueOrDefault(slot.Key) != slot ||
                stage.Objectives.Find(goal => goal.Id == slot.PendingObjective) is not { } goal ||
                !await CreditAsync(user, account, attempt, goal, $"{stage.Id}:{goal.Id}:{slot.Key}"))
                return false;

            RemoveSlot(scene, slot);
            if (account.State.Attempts.Find(value => value.Id == attemptId && value.Status == Wh40kQuestStatus.Active) is { } updated &&
                updated.Progress.GetValueOrDefault(goal.Id) >= EffectiveCount(updated, goal))
            {
                foreach (var spare in scene.Slots.Values.Where(s => s.Target == slot.Target).ToArray())
                    RemoveSlot(scene, spare);
            }
            return true;
        });
    }
}
