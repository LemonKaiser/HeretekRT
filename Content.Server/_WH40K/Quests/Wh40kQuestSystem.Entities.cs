using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Content.Server.Disposal.Unit;
using Content.Server.Fluids.EntitySystems;
using Content.Server.Forensics;
using Content.Server.Storage.Components;
using Content.Shared._WH40K.PersistentInventory;
using Content.Shared._WH40K.Quests;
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

    public bool CanTalkToQuestTarget(EntityUid actor, EntityUid target)
    {
        if (!CanAccessQuestEntity(target, actor))
            return false;
        if (TryComp<Wh40kQuestPrivateCombatComponent>(target, out var combat) && combat.ShouldBeAwake)
            return false;
        return true;
    }

    public bool CanContinueQuestDialogue(EntityUid actor, EntityUid target)
        => CanTalkToQuestTarget(actor, target);

    private void OnQuestPickup(EntityUid uid, Wh40kQuestSpawnedComponent component, GettingPickedUpAttemptEvent args)
    {
        if (component.Private && !IsQuestOwner(args.User, component))
            args.Cancel();
    }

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
                if (loan.Definition.Use == Wh40kQuestLoanUse.Utility)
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
        if (!_players.TryGetSessionByEntity(actor, out var session) ||
            !_accounts.TryGetValue(loan.User, out var account) || account.State == null ||
            account.State.Attempts.Find(v => v.Id == loan.Attempt && v.Status == Wh40kQuestStatus.Active) is not { } attempt ||
            IsExpired(attempt) || !TryStage(attempt, out _, out var stage) ||
            !_scenes.TryGetValue((loan.User, loan.Attempt), out var scene) ||
            scene.Loans.GetValueOrDefault(loan.Definition.Id) != item)
            return;

        var goal = stage.Objectives.FirstOrDefault(g =>
            g.Type == Wh40kQuestObjectiveType.Interact &&
            g.Target == loan.Definition.Target &&
            g.RequiredLoan == loan.Definition.Id &&
            attempt.Progress.GetValueOrDefault(g.Id) < g.Count);
        if (goal == null)
            return;

        scene.Loans.Remove(loan.Definition.Id);
        SetPrivateForceSend(item, session, false);
        QueueDel(item);

        if (loan.Definition.DeliveryThanks is { } thanks)
        {
            EntityManager.System<Content.Server._WH40K.Story.Wh40kStoryPrivateSceneSystem>()
                .SendPrivateSpeech(session, target, Loc.GetString(thanks));
        }

        var key = $"{stage.Id}:{goal.Id}:parcel";
        var user = loan.User;
        var attemptId = attempt.Id;
        var stageId = stage.Id;
        var goalId = goal.Id;
        var deliveryDialogue = loan.Definition.DeliveryDialogue;
        _ = RunAsync(user, async current =>
        {
            var curAttempt = current.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active && v.StageId == stageId);
            if (curAttempt == null || !TryStage(curAttempt, out _, out var curStage) ||
                curStage.Objectives.Find(g => g.Id == goalId) is not { } curGoal)
                return false;

            if (!await CreditAsync(user, current, curAttempt, curGoal, key))
                return false;

            if (TryActor(user, out var curSession, out var curActor))
            {
                UpdateWorld(user, curSession, curActor, current);
                UpdateNpcMarkers(user, curSession, curActor, current);
            }
            return true;
        });

        if (deliveryDialogue is { } dlg)
        {
            EntityManager.System<Content.Server._WH40K.Dialogue.DialogueSystem>()
                .TryStartScriptedDialogue(session, target, dlg);
        }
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
        if (args.Used.IsValid() &&
            TryComp<Wh40kQuestLoanComponent>(args.Used, out var mopLoan) &&
            mopLoan.Definition.Use == Wh40kQuestLoanUse.Mop &&
            _solutions.TryGetSolution(args.Used, "absorbed", out var soln, out var sol))
        {
            sol.RemoveAllSolution();
            sol.AddReagent("Water", sol.MaxVolume);
            _solutions.UpdateChemicals(soln.Value);
        }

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
