using System.Linq;
using Content.Server._WH40K.Story;
using Content.Server.Forensics;
using Content.Server.NPC.Systems;
using Content.Shared._WH40K.Quests;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Popups;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    [Dependency] private NPCSteeringSystem _questSteering = default!;

    private void InitializeSecurity()
    {
        SubscribeLocalEvent<ForensicScanCompletedEvent>(OnQuestForensicScanned);
    }

    private void OnQuestForensicScanned(ForensicScanCompletedEvent args)
    {
        if (!TryComp<Wh40kQuestSpawnedComponent>(args.Target, out var owner) ||
            !IsQuestOwner(args.User, owner) ||
            !TryGetItemObjective(args.Target, owner, Wh40kQuestObjectiveType.ForensicScan, out var slot, out var goal) ||
            !_accounts.TryGetValue(owner.User, out var account) || account.State == null ||
            account.State.Attempts.Find(a => a.Id == owner.Attempt && a.Status == Wh40kQuestStatus.Active) is not { } attempt)
            return;

        var newCount = attempt.Progress.GetValueOrDefault(goal.Id) + 1;
        if (_players.TryGetSessionById(owner.User, out var session))
        {
            _audio.PlayGlobal("/Audio/Effects/Cargo/ping.ogg", session);
            if (newCount >= EffectiveCount(attempt, goal))
                _questPopup.PopupEntity(_questCulture.GetPlayerString(args.User, "wh40k-act1-sec-q2-all-clues-found"), args.User, args.User, PopupType.Large);
            else
                _questPopup.PopupEntity(_questCulture.GetPlayerString(args.User, "wh40k-act1-sec-q2-clue-scanned", ("count", newCount), ("total", EffectiveCount(attempt, goal))), args.User, args.User, PopupType.Medium);
        }

        slot.PendingObjective = goal.Id;
        _ = CreditWorldObjectiveAsync(owner.User, owner.Attempt, slot);
    }

    private void YieldConvoyBandit(EntityUid uid, Wh40kQuestPrivateCombatComponent combat, Wh40kQuestSpawnedComponent owner)
    {
        if (combat.Surrendered)
            return;

        combat.Surrendered = true;
        combat.Engaged = false;
        _questNpc.SleepNPC(uid);
        _questSteering.Unregister(uid);

        if (TryComp<DamageableComponent>(uid, out var dmg))
            _questDamage.SetDamage(uid, dmg, new DamageSpecifier());
        _questBloodstream.TryModifyBleedAmount(uid, -100f);

        if (_players.TryGetSessionById(owner.User, out var session))
        {
            var receiver = session.AttachedEntity ?? uid;
            EntityManager.System<Wh40kStoryPrivateSceneSystem>()
                .SendPrivateSpeech(session, uid, _questCulture.GetPlayerString(receiver, "wh40k-act1-bandit-yield"));
        }
    }

    private void HandlePrivateCombatCritical(EntityUid target)
    {
        // Bandit fell to crit -> surrender cleanly instead of dying so player can cuff them.
        if (TryComp<Wh40kQuestPrivateCombatComponent>(target, out var combat) &&
            combat.ConvoyGroup && !combat.Surrendered &&
            TryComp<Wh40kQuestSpawnedComponent>(target, out var owner))
        {
            YieldConvoyBandit(target, combat, owner);
            return;
        }

        // Player fell to crit during a FailAndHealOnPlayerCrit bandit fight -> fail and heal out of crit.
        if (!_players.TryGetSessionByEntity(target, out var session) ||
            !_accounts.TryGetValue(session.UserId, out var account) || account.State == null)
            return;

        var failedAttempt = account.State.Attempts.FirstOrDefault(attempt =>
            attempt.Status == Wh40kQuestStatus.Active &&
            _scenes.TryGetValue((session.UserId, attempt.Id), out var scene) &&
            scene.Slots.Values.Any(slot => slot.Entity is { } ent && !TerminatingOrDeleted(ent) &&
                TryComp<Wh40kQuestPrivateCombatComponent>(ent, out var c) && c.FailAndHealOnPlayerCrit &&
                c.Engaged && Within(target, Transform(ent).Coordinates, 18f)));
        if (failedAttempt == null)
            return;

        if (_scenes.TryGetValue((session.UserId, failedAttempt.Id), out var failedScene))
        {
            foreach (var slot in failedScene.Slots.Values)
            {
                if (slot.Entity is { } ent && !TerminatingOrDeleted(ent) &&
                    TryComp<Wh40kQuestPrivateCombatComponent>(ent, out var c))
                {
                    c.Engaged = false;
                    _questNpc.SleepNPC(ent);
                    _questSteering.Unregister(ent);
                }
            }
        }

        if (TryComp<DamageableComponent>(target, out var playerDamage))
            _questDamage.SetDamage(target, playerDamage, new DamageSpecifier());
        _questBloodstream.TryModifyBleedAmount(target, -100f);
        _questBloodstream.TryModifyBloodLevel(target, 300f);

        _questPopup.PopupEntity(_questCulture.GetPlayerString(target, "wh40k-act1-bandit-crit-failed"), target, target, PopupType.LargeCaution);

        var user = session.UserId;
        var attemptId = failedAttempt.Id;
        _ = RunAsync(user, async current =>
        {
            var active = current.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active);
            if (active == null)
                return false;
            return await FailAsync(user, current, active,
                new Wh40kQuestFailure { Outcome = "player-crit", RetryAfterSeconds = 0 }, "player-crit");
        });
    }

    private bool IsCaptureReadyForDropoff(EntityUid actor, NetUserId user, Wh40kQuestAttempt attempt, Wh40kQuestObjective goal)
    {
        if (!_scenes.TryGetValue((user, attempt.Id), out var scene))
            return false;

        var slots = scene.Slots.Values
            .Where(s => s.Target == goal.Target && s.Entity is { } e && !TerminatingOrDeleted(e) && !_mobs.IsDead(e))
            .ToList();
        if (slots.Count == 0)
            return false;

        // If player is pulling any cuffed target, or every remaining target is cuffed, point arrow at dropoff.
        var pullingCuffed = slots.Any(s =>
            s.Entity is { } e &&
            TryComp<PullableComponent>(e, out var pullable) && pullable.Puller == actor &&
            TryComp<CuffableComponent>(e, out var cuffable) && _cuffs.IsCuffed((e, cuffable)));
        if (pullingCuffed)
            return true;

        return slots.All(s =>
            s.Entity is { } e &&
            TryComp<CuffableComponent>(e, out var cuffable) && _cuffs.IsCuffed((e, cuffable)));
    }

    private void UpdateBanditConvoy(EntityUid actor, QuestScene scene, Wh40kQuestStage stage)
    {
        var actorCoords = Transform(actor).Coordinates;
        var actorMap = Transform(actor).MapID;

        foreach (var goal in stage.Objectives)
        {
            if (goal.Type != Wh40kQuestObjectiveType.Capture)
                continue;

            var groupSlots = scene.Slots.Values
                .Where(s => s.Target == goal.Target && s.Entity is { } e && !TerminatingOrDeleted(e) &&
                    !_mobs.IsDead(e) &&
                    TryComp<Wh40kQuestPrivateCombatComponent>(e, out var c) && c.ConvoyGroup && c.Surrendered)
                .ToList();
            if (groupSlots.Count == 0)
                continue;

            var pullingAny = groupSlots.Any(s =>
                s.Entity is { } e &&
                TryComp<PullableComponent>(e, out var pullable) && pullable.Puller == actor &&
                TryComp<CuffableComponent>(e, out var cuffable) && _cuffs.IsCuffed((e, cuffable)));

            foreach (var slot in groupSlots)
            {
                var other = slot.Entity!.Value;
                if (!pullingAny)
                {
                    _questSteering.Unregister(other);
                    RemComp<Content.Server._WH40K.Dialogue.Components.DialogueMovementActiveComponent>(other);
                    continue;
                }

                if (TryComp<PullableComponent>(other, out var pullable) && pullable.Puller == actor)
                    continue;
                if (!TryComp<CuffableComponent>(other, out var cuffable) || !_cuffs.IsCuffed((other, cuffable)))
                    continue;

                var otherXform = Transform(other);
                if (otherXform.MapID != actorMap)
                    continue;

                if (!otherXform.Coordinates.TryDistance(EntityManager, actorCoords, out var dist))
                    continue;

                if (dist > 4.5f)
                {
                    _transform.SetCoordinates(other, actorCoords);
                    _questSteering.Unregister(other);
                    RemComp<Content.Server._WH40K.Dialogue.Components.DialogueMovementActiveComponent>(other);
                }
                else if (dist > 1.6f)
                {
                    EnsureComp<Content.Server._WH40K.Dialogue.Components.DialogueMovementActiveComponent>(other);
                    var steering = _questSteering.Register(other, actorCoords);
                    steering.DirectMove = true;
                }
                else
                {
                    _questSteering.Unregister(other);
                    RemComp<Content.Server._WH40K.Dialogue.Components.DialogueMovementActiveComponent>(other);
                }
            }
        }
    }

    private bool TryCreditConvoyCapture(NetUserId user, ICommonSession session, EntityUid actor, Guid attemptId,
        QuestScene scene, Wh40kQuestStage stage)
    {
        foreach (var goal in stage.Objectives)
        {
            if (goal.Type != Wh40kQuestObjectiveType.Capture || goal.CaptureDestination is not { } destination ||
                FindAnchor(destination, actor) is not { } dropOff)
                continue;

            var coordinates = Transform(dropOff).Coordinates;
            var radius = Comp<Wh40kQuestAnchorComponent>(dropOff).Radius;
            if (!Within(actor, coordinates, radius))
                continue;

            var pulled = scene.Slots.Values.FirstOrDefault(slot =>
                slot.Target == goal.Target && slot.PendingObjective == null &&
                slot.Entity is { } npc && !TerminatingOrDeleted(npc) && !_mobs.IsDead(npc) &&
                TryComp<Wh40kQuestPrivateCombatComponent>(npc, out var combat) && combat.ConvoyGroup &&
                CanInteractWithPrivateCombat(npc, actor) &&
                TryComp<PullableComponent>(npc, out var pullable) && pullable.Puller == actor &&
                TryComp<CuffableComponent>(npc, out var cuffable) && _cuffs.IsCuffed((npc, cuffable)) &&
                Within(npc, coordinates, radius));
            if (pulled == null)
                continue;

            var toCredit = scene.Slots.Values
                .Where(slot =>
                    slot.Target == goal.Target && slot.PendingObjective == null &&
                    slot.Entity is { } npc && !TerminatingOrDeleted(npc) && !_mobs.IsDead(npc) &&
                    TryComp<Wh40kQuestPrivateCombatComponent>(npc, out var combat) && combat.ConvoyGroup &&
                    TryComp<CuffableComponent>(npc, out var cuffable) && _cuffs.IsCuffed((npc, cuffable)) &&
                    (slot == pulled || Within(npc, Transform(actor).Coordinates, 12f)))
                .ToList();

            foreach (var slot in toCredit)
                slot.PendingObjective = goal.Id;

            _audio.PlayGlobal("/Audio/Effects/Cargo/ping.ogg", session);
            var stageId = stage.Id;
            var goalId = goal.Id;
            var requiredCount = goal.Count;

            _ = RunAsync(user, async account =>
            {
                if (!_scenes.TryGetValue((user, attemptId), out var curScene))
                    return false;

                var any = false;
                foreach (var slot in toCredit)
                {
                    var curAttempt = account.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active && v.StageId == stageId);
                    if (curAttempt == null || !TryStage(curAttempt, out _, out var curStage) ||
                        curStage.Objectives.Find(g => g.Id == goalId) is not { } curGoal)
                        break;

                    if (!await CreditAsync(user, account, curAttempt, curGoal, $"{stageId}:{goalId}:{slot.Key}"))
                        continue;

                    RemoveSlot(curScene, slot);
                    any = true;
                }

                if (any && TryActor(user, out var curSession, out var curActor))
                {
                    var updated = account.State!.Attempts.Find(v => v.Id == attemptId);
                    if (updated != null && (updated.Status == Wh40kQuestStatus.ReadyToTurnIn ||
                        updated.Progress.GetValueOrDefault(goalId) >= requiredCount))
                    {
                        _questPopup.PopupEntity(_questCulture.GetPlayerString(curActor, "wh40k-act1-bandit-captured-all"), curActor, curActor, PopupType.Large);
                    }
                    UpdateWorld(user, curSession, curActor, account);
                    UpdateNpcMarkers(user, curSession, curActor, account);
                }

                return any;
            });

            return true;
        }

        return false;
    }
}
