using System.Linq;
using Content.Server.Carrying;
using Content.Server.Cuffs;
using Content.Server.NPC;
using Content.Server.NPC.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Conditions;
using Content.Shared._WH40K.Quests;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage;
using Content.Shared.Explosion.Components;
using Content.Shared.Gibbing.Events;
using Content.Shared.Interaction.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Pulling.Events;
using Content.Shared.Strip.Components;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    [Dependency] private CuffableSystem _cuffs = default!;
    [Dependency] private NPCSystem _questNpc = default!;
    [Dependency] private NpcFactionSystem _questFactions = default!;
    [Dependency] private PullingSystem _questPulling = default!;
    [Dependency] private SharedPhysicsSystem _questPhysics = default!;

    private void InitializePrivateCombat()
    {
        SubscribeLocalEvent<Wh40kQuestPrivateCombatComponent, BeforeDamageChangedEvent>(OnPrivateCombatDamage);
        SubscribeLocalEvent<Wh40kQuestPrivateCombatComponent, AttackAttemptEvent>(OnPrivateCombatAttack);
        SubscribeLocalEvent<Wh40kQuestPrivateCombatComponent, PreventCollideEvent>(OnPrivateCombatCollide);
        SubscribeLocalEvent<Wh40kQuestPrivateCombatComponent, CuffAttemptEvent>(OnPrivateCombatCuff);
        SubscribeLocalEvent<Wh40kQuestPrivateCombatComponent, BeingPulledAttemptEvent>(OnPrivateCombatPull);
        SubscribeLocalEvent<Wh40kQuestPrivateCombatComponent, GibbingAttemptEvent>(OnPrivateBodyGibAttempt);
        SubscribeLocalEvent<Wh40kQuestPrivateCombatComponent, SurgeryValidEvent>(OnPrivateBodySurgeryValid);
        SubscribeLocalEvent<ActorComponent, UncuffAttemptEvent>(OnPrivateCombatUncuff);
    }

    private bool CanFightPrivateTarget(EntityUid npc, Wh40kQuestSpawnedComponent owner, EntityUid actor)
        => TryComp<Wh40kQuestPrivateCombatComponent>(npc, out var combat) && !combat.Surrendered &&
           owner.Private && IsQuestOwner(actor, owner) &&
           (TryGetItemObjective(npc, owner, Wh40kQuestObjectiveType.Defeat, out _, out _) ||
            TryGetItemObjective(npc, owner, Wh40kQuestObjectiveType.Capture, out _, out _));

    private bool CanInteractWithPrivateCombat(EntityUid npc, EntityUid actor)
        => TryComp<Wh40kQuestSpawnedComponent>(npc, out var owner) && HasComp<Wh40kQuestPrivateCombatComponent>(npc) &&
           owner.Private && IsQuestOwner(actor, owner) &&
           (TryGetItemObjective(npc, owner, Wh40kQuestObjectiveType.Defeat, out _, out _) ||
            TryGetItemObjective(npc, owner, Wh40kQuestObjectiveType.Capture, out _, out _));

    internal bool AllowsSafeZoneCombat(EntityUid npc, EntityUid? actor = null)
        => TryComp<Wh40kQuestPrivateCombatComponent>(npc, out var combat) && combat.AllowSafeZone &&
           TryComp<Wh40kQuestSpawnedComponent>(npc, out var owner) && owner.Private &&
           TrySlot(owner.User, owner.Attempt, owner.Slot, out var slot) && slot.Entity == npc &&
           (actor == null || IsQuestOwner(actor.Value, owner));

    private void PreparePrivateCombatTarget(EntityUid npc, EntityUid actor, bool pacified = false)
    {
        PreparePrivateBody(npc);
        if (TryComp<Wh40kQuestPrivateCombatComponent>(npc, out var combat))
        {
            if (pacified)
            {
                combat.Surrendered = true;
                combat.Engaged = false;
                _questNpc.SleepNPC(npc);
                return;
            }

            if (combat.StartNeutral)
            {
                _questNpc.SleepNPC(npc);
                return;
            }
        }

        _questFactions.AggroEntity(npc, actor);
        _questNpc.SetBlackboard(npc, NPCBlackboard.CurrentOrderedTarget, actor);
    }

    private bool EngagePrivateCombat(EntityUid npc, EntityUid actor)
    {
        if (!TryComp<Wh40kQuestPrivateCombatComponent>(npc, out var combat) || combat.Surrendered ||
            !TryComp<Wh40kQuestSpawnedComponent>(npc, out var owner) || !owner.Private || !IsQuestOwner(actor, owner))
            return false;

        combat.Engaged = true;
        _questFactions.AggroEntity(npc, actor);
        _questNpc.SetBlackboard(npc, NPCBlackboard.CurrentOrderedTarget, actor);
        _questNpc.WakeNPC(npc);
        return true;
    }

    public bool EngageQuestCombat(NetUserId user, EntityUid actor, EntityUid target, ProtoId<Wh40kQuestPrototype>? questId = null)
    {
        var engaged = false;
        if (HasComp<Wh40kQuestPrivateCombatComponent>(target))
            engaged |= EngagePrivateCombat(target, actor);

        if (questId is not { } id || !_accounts.TryGetValue(user, out var account) || account.State == null)
            return engaged;

        var attempt = account.State.Attempts.LastOrDefault(value => value.QuestId == id.Id && value.IsOpen && !IsExpired(value));
        if (attempt == null || !_scenes.TryGetValue((user, attempt.Id), out var scene))
            return engaged;

        foreach (var slot in scene.Slots.Values)
        {
            if (slot.Entity is { } entity && !TerminatingOrDeleted(entity) && EngagePrivateCombat(entity, actor))
                engaged = true;
        }

        return engaged;
    }

    private void PacifyPrivateCombat(NetUserId user, Guid attemptId)
    {
        if (!_scenes.TryGetValue((user, attemptId), out var scene))
            return;

        foreach (var slot in scene.Slots.Values)
        {
            if (slot.Entity is not { } entity || TerminatingOrDeleted(entity) ||
                !TryComp<Wh40kQuestPrivateCombatComponent>(entity, out var combat))
                continue;

            combat.Surrendered = true;
            combat.Engaged = false;
            _questNpc.SleepNPC(entity);
        }
    }

    private void PreparePrivateBody(EntityUid npc)
    {
        RemComp<CarriableComponent>(npc);
        RemComp<StrippableComponent>(npc);
        RemComp<ButcherableComponent>(npc);
        // Keep the movement mask for map geometry without exposing the private body to weapon raycasts.
        if (TryComp<FixturesComponent>(npc, out var fixtures))
        {
            foreach (var (id, fixture) in fixtures.Fixtures)
                _questPhysics.SetCollisionLayer(npc, id, fixture, 0, fixtures);
        }
    }

    private static void OnPrivateBodyGibAttempt(EntityUid uid, Component component, GibbingAttemptEvent args)
        => args.Cancel();

    private static void OnPrivateBodySurgeryValid(EntityUid uid, Component component, ref SurgeryValidEvent args)
        => args.Cancelled = true;

    private void OnPrivateCombatDamage(EntityUid uid, Wh40kQuestPrivateCombatComponent component, ref BeforeDamageChangedEvent args)
    {
        if (!args.Damage.AnyPositive())
            return;

        if (component.Surrendered || args.Origin is not { } attacker ||
            !TryComp<Wh40kQuestSpawnedComponent>(uid, out var owner) || !CanFightPrivateTarget(uid, owner, attacker))
        {
            args.Cancelled = true;
            return;
        }

        if (component.MeleeOnly)
        {
            var isRangedOrExplosive = args.Tool is { } tool &&
                (HasComp<ProjectileComponent>(tool) || HasComp<GunComponent>(tool) || HasComp<ExplosiveComponent>(tool));
            var outOfMeleeRange = !Transform(uid).Coordinates.TryDistance(EntityManager, Transform(attacker).Coordinates, out var dist) || dist > 2.6f;
            if (isRangedOrExplosive || outOfMeleeRange)
            {
                args.Cancelled = true;
                _questPopup.PopupEntity(_questCulture.GetPlayerString(attacker, "wh40k-act1-bandit-melee-only"), uid, attacker, PopupType.MediumCaution);
                return;
            }
        }

        if (component.ConvoyGroup &&
            TryComp<DamageableComponent>(uid, out var currentDamage) &&
            currentDamage.TotalDamage + args.Damage.GetTotal() >= 40)
        {
            args.Cancelled = true;
            YieldConvoyBandit(uid, component, owner);
            return;
        }

        if (component.StartNeutral && !component.Engaged)
        {
            if (component.ConvoyGroup &&
                _accounts.TryGetValue(owner.User, out var account) && account.State != null &&
                account.State.Attempts.Find(a => a.Id == owner.Attempt && a.IsOpen) is { } attempt)
            {
                EngageQuestCombat(owner.User, attacker, uid, new ProtoId<Wh40kQuestPrototype>(attempt.QuestId));
            }
            else
            {
                EngagePrivateCombat(uid, attacker);
            }
        }
    }

    private void OnPrivateCombatAttack(EntityUid uid, Wh40kQuestPrivateCombatComponent component, AttackAttemptEvent args)
    {
        if (!component.ShouldBeAwake || args.Target is not { } target ||
            !TryComp<Wh40kQuestSpawnedComponent>(uid, out var owner) || !CanFightPrivateTarget(uid, owner, target))
            args.Cancel();
    }

    private void OnPrivateCombatCollide(EntityUid uid, Wh40kQuestPrivateCombatComponent component, ref PreventCollideEvent args)
        => PreventPrivateCollide(uid, ref args);

    private void PreventPrivateCollide(EntityUid uid, ref PreventCollideEvent args)
    {
        // Keep walls and the grid solid, but don't push unrelated bodies or stop their projectiles.
        if (args.OtherBody.BodyType != BodyType.Static && !HasComp<MapGridComponent>(args.OtherEntity) &&
            !CanAccessQuestEntity(uid, args.OtherEntity))
            args.Cancelled = true;
    }

    private void OnPrivateCombatCuff(EntityUid uid, Wh40kQuestPrivateCombatComponent component, ref CuffAttemptEvent args)
    {
        if (!CanInteractWithPrivateCombat(uid, args.User) || _mobs.IsDead(uid) ||
            (component.ConvoyGroup && !component.Surrendered))
            args.Cancelled = true;
    }

    private void OnPrivateCombatUncuff(EntityUid uid, ActorComponent component, ref UncuffAttemptEvent args)
    {
        if (HasComp<Wh40kQuestPrivateCombatComponent>(args.Target) && !CanInteractWithPrivateCombat(args.Target, args.User))
            args.Cancelled = true;
    }

    private void OnPrivateCombatPull(EntityUid uid, Wh40kQuestPrivateCombatComponent component, BeingPulledAttemptEvent args)
    {
        if (!CanInteractWithPrivateCombat(uid, args.Puller) || !TryComp<CuffableComponent>(uid, out var cuffable) ||
            !_cuffs.IsCuffed((uid, cuffable)))
            args.Cancel();
    }

    private QuestSlot? FindCapture(EntityUid actor, QuestScene scene, Wh40kQuestStage stage)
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

            foreach (var slot in scene.Slots.Values)
            {
                if (slot.Target != goal.Target || slot.Entity is not { } npc || _mobs.IsDead(npc) ||
                    !CanInteractWithPrivateCombat(npc, actor) || !TryComp<PullableComponent>(npc, out var pullable) ||
                    pullable.Puller != actor || !TryComp<CuffableComponent>(npc, out var cuffable) ||
                    !_cuffs.IsCuffed((npc, cuffable)) || !Within(npc, coordinates, radius))
                    continue;

                slot.PendingObjective = goal.Id;
                return slot;
            }
        }

        return null;
    }

    private void ReleasePrivateCombatTarget(EntityUid npc)
    {
        _questSteering.Unregister(npc);

        if (TryComp<PullableComponent>(npc, out var pullable) && pullable.BeingPulled)
            _questPulling.TryStopPull(npc, pullable);

        if (!TryComp<CuffableComponent>(npc, out var cuffable))
            return;

        // Release player-supplied equipment before deleting the disposable quest mob.
        foreach (var cuffs in _cuffs.GetAllCuffs(cuffable).ToArray())
            _cuffs.Uncuff(npc, null, cuffs, cuffable);
    }
}
