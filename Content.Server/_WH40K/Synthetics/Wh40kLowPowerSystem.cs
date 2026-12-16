using System.Linq;
using Content.Server._EinsteinEngines.Silicon.Charge;
using Content.Server._EinsteinEngines.Silicon.Death;
using Content.Server._WH40K.Localizations;
using Content.Shared._EinsteinEngines.Silicon.Components;
using Content.Shared._EinsteinEngines.Silicon.Systems;
using Content.Shared._WH40K.Synthetics;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Hands.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Synthetics;

/// <summary>
/// Handles empty/missing battery on Cybernetic (Mechanicus) and IPC chassis:
/// keeps the player alive and conscious on emergency power for 5 minutes (crawling at 25% speed
/// with one switchable arm), then shuts down the chassis cleanly until power is restored.
/// </summary>
public sealed partial class Wh40kLowPowerSystem : SharedWh40kSyntheticsSystem
{
    public static readonly TimeSpan SwitchCooldown = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan PowerShutdownDelay = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(0.5);

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MetaDataSystem _metadata = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private WH40KPlayerCultureManager _playerCulture = default!;
    [Dependency] private SiliconChargeSystem _siliconCharge = default!;
    [Dependency] private Wh40kChassisIsolationSystem _isolation = default!;

    private TimeSpan _nextSweep;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<Wh40kLowPowerComponent, GetVerbsEvent<Verb>>(OnGetVerbs);
        SubscribeLocalEvent<Wh40kChassisComponent, SiliconChargeStateUpdateEvent>(OnChargeStateUpdate);
        SubscribeLocalEvent<Wh40kChassisComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<Wh40kChassisComponent, MobStateChangingEvent>(OnMobStateChanging);
        SubscribeLocalEvent<SiliconDownOnDeadComponent, SiliconChargeDyingEvent>(OnChargeDying);
    }

    private void OnChargeDying(EntityUid uid, SiliconDownOnDeadComponent comp, SiliconChargeDyingEvent args)
    {
        if (HasComp<Wh40kChassisComponent>(uid) || comp.Dead)
            args.Cancel();
    }

    private void OnMobStateChanged(Entity<Wh40kChassisComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead &&
            TryComp<Wh40kLowPowerComponent>(ent, out var lowPower) &&
            lowPower.PowerShutdownAt.HasValue)
        {
            lowPower.PowerShutdownAt = null;
            Dirty(ent, lowPower);
        }
    }

    private void OnMobStateChanging(Entity<Wh40kChassisComponent> ent, ref MobStateChangingEvent args)
    {
        if (args.NewState != MobState.Dead && _mobState.IsDead(ent) && ent.Comp.PowerShutdown)
            args.Cancel();
    }

    private void OnChargeStateUpdate(Entity<Wh40kChassisComponent> ent, ref SiliconChargeStateUpdateEvent args)
    {
        RefreshPowerState(ent);
    }

    public void RefreshPowerState(EntityUid body)
    {
        if (TerminatingOrDeleted(body) || !IsSyntheticChassis(body))
        {
            Exit(body);
            return;
        }

        if (!TryComp<SiliconComponent>(body, out var silicon) || !silicon.BatteryPowered)
        {
            Exit(body);
            return;
        }

        var hasCharge = _siliconCharge.TryGetSiliconBattery(body, out var battery) && battery.CurrentCharge > 0.01f;
        if (!hasCharge && _mobState.IsDead(body))
            return;

        SetLowPower(body, !hasCharge);
        if (TryComp<Wh40kChassisComponent>(body, out var chassis))
            UpdatePowerShutdown((body, chassis), hasCharge);
    }

    private void UpdatePowerShutdown(Entity<Wh40kChassisComponent> ent, bool hasCharge)
    {
        TryComp<Wh40kCyberneticChassisDamageComponent>(ent, out var chassisDamage);

        if (!hasCharge)
        {
            if (_mobState.IsDead(ent) || !TryComp<Wh40kLowPowerComponent>(ent, out var lowPower))
                return;

            var now = _timing.CurTime - _metadata.GetPauseTime(ent);
            if (lowPower.PowerShutdownAt is not { } shutdownAt)
            {
                lowPower.PowerShutdownAt = now + PowerShutdownDelay;
                Dirty(ent, lowPower);
                return;
            }

            if (now < shutdownAt)
                return;

            ent.Comp.PowerShutdown = true;
            if (chassisDamage != null)
                chassisDamage.PowerShutdown = true;
            _mobState.ChangeMobState(ent, MobState.Dead);
            return;
        }

        var wasShutdown = ent.Comp.PowerShutdown || chassisDamage?.PowerShutdown == true;
        if (!wasShutdown)
            return;

        ent.Comp.PowerShutdown = false;
        if (chassisDamage != null)
            chassisDamage.PowerShutdown = false;

        if (_mobState.IsDead(ent) && TryComp<DamageableComponent>(ent, out var damageable))
        {
            var deadThreshold = _thresholds.TryGetDeadThreshold(ent, out var deadAt) ? deadAt : null;
            if (deadThreshold != null && damageable.TotalDamage >= deadThreshold.Value)
                return;

            var state = _thresholds.TryGetThresholdForState(ent, MobState.Critical, out var critAt) &&
                        damageable.TotalDamage >= critAt
                ? MobState.Critical
                : MobState.Alive;
            _mobState.ChangeMobState(ent, state);
        }
    }

    public bool SetLowPower(EntityUid body, bool low)
    {
        if (!low)
        {
            Exit(body);
            return true;
        }

        if (TerminatingOrDeleted(body) || !IsSyntheticChassis(body))
            return false;

        if (HasComp<Wh40kLowPowerComponent>(body))
            return true;

        var comp = AddComp<Wh40kLowPowerComponent>(body);
        comp.PoweredArm = PickArm(body);
        Dirty(body, comp);
        Reconcile((body, comp));
        _speed.RefreshMovementSpeedModifiers(body);
        _popup.PopupEntity(Loc.GetString("wh40k-low-power-enter"), body, body, PopupType.LargeCaution);
        return true;
    }

    private void Exit(EntityUid body)
    {
        if (!HasComp<Wh40kLowPowerComponent>(body))
            return;

        if (TerminatingOrDeleted(body))
        {
            RemComp<Wh40kLowPowerComponent>(body);
            return;
        }

        foreach (var (arm, _) in _body.GetBodyChildrenOfType(body, BodyPartType.Arm).ToList())
            _isolation.TryRestorePower(arm);

        RemComp<Wh40kLowPowerComponent>(body);
        _speed.RefreshMovementSpeedModifiers(body);
        _popup.PopupEntity(Loc.GetString("wh40k-low-power-exit"), body, body);
    }

    public bool TrySwitchArm(Entity<Wh40kLowPowerComponent?> body, EntityUid arm)
    {
        if (!Resolve(body, ref body.Comp, false) || body.Comp.PoweredArm == arm ||
            CompOrNull<BodyPartComponent>(arm) is not { PartType: BodyPartType.Arm } part || part.Body != body.Owner)
        {
            return false;
        }

        if (_timing.CurTime < body.Comp.NextSwitch)
        {
            _popup.PopupEntity(Loc.GetString("wh40k-low-power-switch-cooldown"), body, body);
            return false;
        }

        body.Comp.PoweredArm = arm;
        body.Comp.NextSwitch = _timing.CurTime + SwitchCooldown;
        Dirty(body);
        Reconcile((body, body.Comp));
        _popup.PopupEntity(Loc.GetString("wh40k-low-power-switched", ("part", arm)), body, body);
        return true;
    }

    private EntityUid? PickArm(EntityUid body)
    {
        var arms = _body.GetBodyChildrenOfType(body, BodyPartType.Arm).ToList();
        if (arms.Count == 0)
            return null;

        var free = arms.Where(arm => !_isolation.IsUserIsolated(arm.Id)).ToList();
        if (free.Count > 0)
            arms = free;

        if (CompOrNull<HandsComponent>(body)?.ActiveHand is { } active)
        {
            var side = active.Location switch
            {
                HandLocation.Left => BodyPartSymmetry.Left,
                HandLocation.Right => BodyPartSymmetry.Right,
                _ => BodyPartSymmetry.None,
            };

            foreach (var (arm, part) in arms)
            {
                if (part.Symmetry == side)
                    return arm;
            }
        }

        foreach (var (arm, part) in arms)
        {
            if (_body.GetBodyPartChildren(arm, part).Any(child => child.Component.PartType == BodyPartType.Hand))
                return arm;
        }

        return arms[0].Id;
    }

    private void Reconcile(Entity<Wh40kLowPowerComponent> ent)
    {
        var arms = _body.GetBodyChildrenOfType(ent, BodyPartType.Arm).ToList();
        if (ent.Comp.PoweredArm is not { } powered || arms.All(arm => arm.Id != powered))
        {
            ent.Comp.PoweredArm = PickArm(ent);
            Dirty(ent);
        }

        var changed = false;
        foreach (var (arm, _) in arms)
        {
            changed |= arm == ent.Comp.PoweredArm
                ? _isolation.TryRestorePower(arm)
                : _isolation.TryCutPower(arm);
        }

        if (changed)
            _speed.RefreshMovementSpeedModifiers(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (_timing.CurTime < _nextSweep)
            return;

        _nextSweep = _timing.CurTime + SweepInterval;

        var chassisQuery = EntityQueryEnumerator<Wh40kChassisComponent>();
        var toCheck = new List<EntityUid>();
        while (chassisQuery.MoveNext(out var uid, out _))
            toCheck.Add(uid);

        foreach (var uid in toCheck)
            RefreshPowerState(uid);

        var lowQuery = EntityQueryEnumerator<Wh40kLowPowerComponent>();
        var live = new List<Entity<Wh40kLowPowerComponent>>();
        while (lowQuery.MoveNext(out var uid, out var comp))
        {
            if (!TerminatingOrDeleted(uid) && IsSyntheticChassis(uid))
                live.Add((uid, comp));
        }

        foreach (var ent in live)
            Reconcile(ent);
    }

    private void OnGetVerbs(Entity<Wh40kLowPowerComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (args.User != ent.Owner || !args.CanInteract)
            return;

        foreach (var (arm, _) in _body.GetBodyChildrenOfType(ent, BodyPartType.Arm))
        {
            if (arm == ent.Comp.PoweredArm)
                continue;

            var target = arm;
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("wh40k-low-power-verb-switch",
                    ("part", _playerCulture.GetEntityName(target, ent.Owner))),
                Act = () => TrySwitchArm(ent.Owner, target),
            });
        }
    }
}
