using Content.Shared._Shitmed.Body.Events;
using Content.Shared._Shitmed.Cybernetics;
using Content.Shared._Shitmed.Targeting;
using Content.Shared._WH40K.Synthetics;
using Content.Shared.Body.Part;
using Content.Shared.Damage;
using Content.Shared.Movement.Systems;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Synthetics;

/// <summary>
/// Isolates or restores cybernetic chassis limbs from the chassis panel (and tracks low-power arm cuts
/// separately so user-isolated arms stay isolated when power returns).
/// </summary>
public sealed partial class Wh40kChassisIsolationSystem : EntitySystem
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(1);

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;

    private TimeSpan _nextSweep;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<Wh40kIsolatedPartComponent, DamageChangedEvent>(OnIsolatedPartDamage);
    }

    public static bool CanIsolate(BodyPartComponent part) =>
        part.PartType is BodyPartType.Arm or BodyPartType.Hand or BodyPartType.Leg or BodyPartType.Foot;

    public bool TryIsolate(EntityUid part)
    {
        if (!TryComp<BodyPartComponent>(part, out var bodyPart) ||
            bodyPart.Body is not { } body ||
            !CanIsolate(bodyPart) ||
            HasComp<Wh40kIsolatedPartComponent>(part))
        {
            return false;
        }

        var isolated = EnsureComp<Wh40kIsolatedPartComponent>(part);
        isolated.CouldEnable = bodyPart.CanEnable;
        isolated.WorkingWithoutIsolation = bodyPart.Enabled;
        Dirty(part, isolated);

        bodyPart.CanEnable = false;
        var ev = new BodyPartEnableChangedEvent(false);
        RaiseLocalEvent(part, ref ev);
        Dirty(part, bodyPart);

        _speed.RefreshMovementSpeedModifiers(body);
        return true;
    }

    public bool TryRestore(EntityUid part)
    {
        if (!TryComp<Wh40kIsolatedPartComponent>(part, out var isolated))
            return false;

        var couldEnable = isolated.CouldEnable;
        var working = isolated.WorkingWithoutIsolation;
        RemComp<Wh40kIsolatedPartComponent>(part);
        RemComp<Wh40kLowPowerPartComponent>(part);

        if (!TryComp<BodyPartComponent>(part, out var bodyPart))
            return true;

        bodyPart.CanEnable = couldEnable;
        if (couldEnable && CompOrNull<CyberneticsComponent>(part)?.Disabled != true &&
            (!TryComp<DamageableComponent>(part, out var damage) || CanWork(bodyPart, damage, working)))
        {
            var ev = new BodyPartEnableChangedEvent(true);
            RaiseLocalEvent(part, ref ev);
        }

        Dirty(part, bodyPart);

        if (bodyPart.Body is { } body)
            _speed.RefreshMovementSpeedModifiers(body);

        return true;
    }

    private void OnIsolatedPartDamage(Entity<Wh40kIsolatedPartComponent> part, ref DamageChangedEvent args)
    {
        if (TryComp<BodyPartComponent>(part, out var bodyPart))
            part.Comp.WorkingWithoutIsolation = CanWork(bodyPart, args.Damageable, part.Comp.WorkingWithoutIsolation);
    }

    private bool CanWork(BodyPartComponent part, DamageableComponent damage, bool wasWorking)
    {
        // Preserve the normal failure and recovery thresholds while isolation keeps Enabled false.
        if (wasWorking)
            return damage.TotalDamage < part.IntegrityThresholds[TargetIntegrity.CriticallyWounded];

        var restoreAt = HasComp<Wh40kCyberneticChassisDamageComponent>(part.Body)
            ? Wh40kCyberneticChassisDamageComponent.GetPartCapacity(part) * 0.3f
            : part.IntegrityThresholds[part.EnableIntegrity];
        return damage.TotalDamage <= restoreAt;
    }

    public bool IsUserIsolated(EntityUid part) =>
        HasComp<Wh40kIsolatedPartComponent>(part) &&
        (!TryComp<Wh40kLowPowerPartComponent>(part, out var lowPower) || lowPower.UserIsolated);

    public bool TrySetUserIsolated(EntityUid part, bool isolate, out bool deferred)
    {
        deferred = false;
        if (!TryComp<Wh40kLowPowerPartComponent>(part, out var lowPower))
            return isolate ? TryIsolate(part) : TryRestore(part);

        if (lowPower.UserIsolated == isolate)
            return false;

        lowPower.UserIsolated = isolate;
        deferred = true;
        return true;
    }

    public bool TryCutPower(EntityUid part)
    {
        if (HasComp<Wh40kLowPowerPartComponent>(part))
            return false;

        var user = HasComp<Wh40kIsolatedPartComponent>(part);
        if (!user && !TryIsolate(part))
            return false;

        EnsureComp<Wh40kLowPowerPartComponent>(part).UserIsolated = user;
        return true;
    }

    public bool TryRestorePower(EntityUid part)
    {
        if (!TryComp<Wh40kLowPowerPartComponent>(part, out var lowPower))
            return false;

        var user = lowPower.UserIsolated;
        RemComp<Wh40kLowPowerPartComponent>(part);
        if (!user)
            TryRestore(part);

        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (_timing.CurTime < _nextSweep)
            return;

        _nextSweep = _timing.CurTime + SweepInterval;
        var stale = new List<EntityUid>();
        var query = EntityQueryEnumerator<Wh40kIsolatedPartComponent, BodyPartComponent>();
        while (query.MoveNext(out var uid, out _, out var part))
        {
            if (part.Body == null)
                stale.Add(uid);
        }

        foreach (var uid in stale)
            TryRestore(uid);
    }
}

[RegisterComponent]
public sealed partial class Wh40kLowPowerPartComponent : Component
{
    [DataField]
    public bool UserIsolated;
}
