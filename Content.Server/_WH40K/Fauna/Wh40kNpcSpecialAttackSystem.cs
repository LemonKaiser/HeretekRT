using System.Numerics;
using Content.Server._WH40K.SectorMap.Systems;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.NPC;
using Content.Shared.NPC.Systems;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Fauna;

public sealed partial class Wh40kNpcSpecialAttackSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private ActionBlockerSystem _blocks = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private StaminaSystem _stamina = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private SharedGunSystem _guns = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private NPCSteeringSystem _steering = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private NpcFactionSystem _factions = default!;
    [Dependency] private KoronusSafetyPolicySystem _safety = default!;

    private static readonly TimeSpan LungeCheckInterval = TimeSpan.FromSeconds(0.25);

    public override void Initialize()
    {
        SubscribeLocalEvent<Wh40kNpcLungeComponent, ThrowDoHitEvent>(OnLeapHit);
        SubscribeLocalEvent<Wh40kNpcLungeComponent, LandEvent>(OnLeapLand);
        SubscribeLocalEvent<Wh40kNpcLungeComponent, StopThrowEvent>(OnThrowStopped);
        SubscribeLocalEvent<Wh40kNpcLungeComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    public override void Update(float frameTime)
    {
        var now = _timing.CurTime;
        var lunges = EntityQueryEnumerator<Wh40kNpcLungeComponent, HTNComponent>();
        while (lunges.MoveNext(out var uid, out var lunge, out var htn))
            UpdateLunge((uid, lunge), htn, now);

        if (!_npc.Enabled)
            return;

        var ranged = EntityQueryEnumerator<Wh40kNpcOpportunisticFireComponent, HTNComponent, GunComponent, ActiveNPCComponent>();
        while (ranged.MoveNext(out var uid, out var fire, out var htn, out var gun, out _))
        {
            if (!_guns.CanShoot(gun) || !CanAct(uid, htn) || HasComp<ThrownItemComponent>(uid) ||
                (TryComp<Wh40kNpcLungeComponent>(uid, out var lunge) && lunge.Target != null) ||
                !htn.Blackboard.TryGetValue<EntityUid>("Target", out var target, EntityManager) ||
                !InAttackRange(uid, target, fire.MinimumRange, fire.Range, out _))
                continue;

            _guns.AttemptShoot(uid, uid, gun, Transform(target).Coordinates, target);
        }
    }

    private void UpdateLunge(Entity<Wh40kNpcLungeComponent> ent, HTNComponent htn, TimeSpan now)
    {
        var (uid, lunge) = ent;
        if (lunge.ChargeEndsAt is { } endsAt)
        {
            if (!CanAct(uid, htn) || !_blocks.CanMove(uid))
                FinishCharge(ent);
            else if (lunge.Target is { } target && TryApplyImpact(ent, target))
                FinishCharge(ent);
            else if (now >= endsAt ||
                     Vector2.Dot(_transform.GetWorldPosition(uid) - lunge.ChargeStart, lunge.ChargeDirection) >= lunge.ChargeDistance)
                FinishCharge(ent);
            else
                SetChargeVelocity(ent);
            return;
        }

        if (lunge.LaunchAt is { } launchAt)
        {
            if (now < launchAt)
                return;

            lunge.LaunchAt = null;
            if (lunge.Target is not { } target ||
                !CanAct(uid, htn) || !_blocks.CanMove(uid) || HasComp<ThrownItemComponent>(uid) ||
                !InAttackRange(uid, target, 0.1f, lunge.Range, out var distance))
            {
                lunge.Target = null;
                _speed.RefreshMovementSpeedModifiers(uid);
                return;
            }

            Launch(ent, target, distance, now);
            return;
        }

        if (now < lunge.NextAttempt || lunge.Target != null)
            return;

        lunge.NextAttempt = now + LungeCheckInterval;
        if (!CanAct(uid, htn) || !_blocks.CanMove(uid) || HasComp<ThrownItemComponent>(uid) ||
            !TryPickTarget(ent, htn, out var chosen, out var chosenDistance))
            return;

        lunge.Target = chosen;
        lunge.NextAttempt = now + lunge.Windup + lunge.Cooldown;
        _steering.Unregister(uid);
        if (lunge.Windup > TimeSpan.Zero)
        {
            lunge.LaunchAt = now + lunge.Windup;
            FaceTarget(uid, chosen);
            _physics.SetLinearVelocity(uid, Vector2.Zero);
            _speed.RefreshMovementSpeedModifiers(uid);
            _audio.PlayPvs(lunge.WindupSound, uid);
            return;
        }

        Launch(ent, chosen, chosenDistance, now);
    }

    private bool TryPickTarget(Entity<Wh40kNpcLungeComponent> ent, HTNComponent htn, out EntityUid target, out float distance)
    {
        var (uid, lunge) = ent;
        if (!lunge.PlayersOnly)
        {
            distance = 0f;
            return htn.Blackboard.TryGetValue("Target", out target, EntityManager) &&
                   InAttackRange(uid, target, lunge.MinimumRange, lunge.Range, out distance);
        }

        target = EntityUid.Invalid;
        distance = float.PositiveInfinity;
        foreach (var candidate in _factions.GetNearbyHostiles((uid, null, null), lunge.Range))
        {
            if (!HasComp<ActorComponent>(candidate) ||
                !InAttackRange(uid, candidate, 0.1f, lunge.Range, out var candidateDistance) ||
                candidateDistance >= distance)
                continue;

            target = candidate;
            distance = candidateDistance;
        }

        return target.IsValid() && distance >= lunge.MinimumRange;
    }

    private void Launch(Entity<Wh40kNpcLungeComponent> ent, EntityUid target, float distance, TimeSpan now)
    {
        var (uid, lunge) = ent;
        _audio.PlayPvs(lunge.LaunchSound, uid);
        if (lunge.Movement == NpcLungeMovement.GroundCharge)
        {
            lunge.ChargeStart = _transform.GetWorldPosition(uid);
            lunge.ChargeDirection = Vector2.Normalize(FaceTarget(uid, target));
            lunge.ChargeDistance = distance;
            // Ground friction makes distance / speed an ideal travel time, not a deadline.
            lunge.ChargeEndsAt = now + TimeSpan.FromSeconds(2f * distance / lunge.Speed);
            _speed.RefreshMovementSpeedModifiers(uid);
            SetChargeVelocity(ent);
            return;
        }

        _speed.RefreshMovementSpeedModifiers(uid);
        _throwing.TryThrow(uid, Transform(target).Coordinates, lunge.Speed,
            compensateFriction: true, recoil: false, playSound: false, doSpin: false);
        if (!HasComp<ThrownItemComponent>(uid))
            lunge.Target = null;
    }

    private Vector2 FaceTarget(EntityUid uid, EntityUid target)
    {
        var transform = Transform(uid);
        var direction = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(transform);
        var parentRotation = _transform.GetWorldRotation(transform.ParentUid);
        _transform.SetLocalRotation(uid, direction.ToWorldAngle() - parentRotation, transform);
        return direction;
    }

    private void SetChargeVelocity(Entity<Wh40kNpcLungeComponent> ent)
    {
        var parentRotation = _transform.GetWorldRotation(Transform(ent).ParentUid);
        _physics.SetLinearVelocity(ent, (-parentRotation).RotateVec(ent.Comp.ChargeDirection) * ent.Comp.Speed);
    }

    private void FinishCharge(Entity<Wh40kNpcLungeComponent> ent)
    {
        ent.Comp.ChargeEndsAt = null;
        ent.Comp.Target = null;
        _physics.SetLinearVelocity(ent, Vector2.Zero);
        _speed.RefreshMovementSpeedModifiers(ent);
    }

    private void OnRefreshSpeed(EntityUid uid, Wh40kNpcLungeComponent component, RefreshMovementSpeedModifiersEvent args)
    {
        if (component.LaunchAt != null || component.ChargeEndsAt != null)
            args.ModifySpeed(0f);
    }

    private void OnLeapHit(EntityUid uid, Wh40kNpcLungeComponent component, ThrowDoHitEvent args)
    {
        if (component.Movement == NpcLungeMovement.Leap && component.LaunchAt == null && component.Target == args.Target)
            TryApplyImpact((uid, component), args.Target);
    }

    private void OnLeapLand(Entity<Wh40kNpcLungeComponent> ent, ref LandEvent args)
    {
        if (ent.Comp.Movement == NpcLungeMovement.Leap && ent.Comp.LaunchAt == null && ent.Comp.Target is { } target)
            TryApplyImpact(ent, target);
    }

    private void OnThrowStopped(EntityUid uid, Wh40kNpcLungeComponent component, StopThrowEvent args)
    {
        if (component.Movement == NpcLungeMovement.Leap && component.LaunchAt == null)
            component.Target = null;
    }

    private bool TryApplyImpact(Entity<Wh40kNpcLungeComponent> ent, EntityUid target)
    {
        if (!_mobs.IsAlive(ent) || !InAttackRange(ent, target, 0f, ent.Comp.ImpactRange, out _))
            return false;

        ent.Comp.Target = null;
        _audio.PlayPvs(ent.Comp.ImpactSound, ent);
        if (!ent.Comp.Damage.Empty)
            _damage.TryChangeDamage(target, new DamageSpecifier(ent.Comp.Damage), origin: ent, tool: ent);
        if (ent.Comp.Disarm)
            _hands.TryDrop(target, checkActionBlocker: false);
        if (ent.Comp.StaminaDamage > 0f)
            _stamina.TakeStaminaDamage(target, ent.Comp.StaminaDamage, source: ent, with: ent);
        return true;
    }

    private bool CanAct(EntityUid uid, HTNComponent htn)
    {
        return _npc.Enabled && htn.Enabled && HasComp<ActiveNPCComponent>(uid) && _mobs.IsAlive(uid) && _blocks.CanAttack(uid);
    }

    private bool InAttackRange(EntityUid attacker, EntityUid target, float minimum, float maximum, out float distance)
    {
        distance = 0f;
        return _mobs.IsAlive(target) &&
               !_safety.ShouldBlockNpcTargeting(attacker, target) &&
               Transform(attacker).Coordinates.TryDistance(EntityManager, Transform(target).Coordinates, out distance) &&
               distance >= minimum && distance <= maximum &&
               _interaction.InRangeUnobstructed(attacker, target, maximum);
    }
}
