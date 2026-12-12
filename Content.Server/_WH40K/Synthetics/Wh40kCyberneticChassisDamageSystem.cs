using System.Linq;
using System.Numerics;
using Content.Server.Body.Systems;
using Content.Server.Temperature.Components;
using Content.Server.Temperature.Systems;
using Content.Shared._Shitmed.Body.Events;
using Content.Shared._Shitmed.Body.Organ;
using Content.Shared._Shitmed.Cybernetics;
using Content.Shared._Shitmed.Targeting;
using Content.Shared._WH40K.Augments;
using Content.Shared._WH40K.Synthetics;
using Content.Shared.Body.Components;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Part;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Temperature;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using static Content.Shared.Movement.Systems.MovementSpeedModifierSystem;

namespace Content.Server._WH40K.Synthetics;

public sealed partial class Wh40kCyberneticChassisDamageSystem : EntitySystem
{
    public const float OverheatTemperature = 360f;
    public const float SevereOverheatTemperature = 380f;
    private const float CoreMeltingTemperature = 400f;
    private const int BrokenLimbsForCoreMelting = 4;
    private static readonly TimeSpan OverheatDamageInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PowerShutdownDelay = TimeSpan.FromMinutes(5);
    private static readonly ProtoId<DamageTypePrototype> HeatDamage = "Heat";

    [Dependency] private BodySystem _body = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private MobStateSystem _mob = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private Wh40kChassisPanelSystem _panel = default!;
    [Dependency] private TemperatureSystem _temperature = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private BlindableSystem _vision = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MetaDataSystem _metadata = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private TimeSpan _nextCoolingTick;

    public override void Initialize()
    {
        SubscribeLocalEvent<Wh40kCyberneticChassisDamageComponent, Wh40kCyberneticChassisIncomingDamageEvent>(OnIncomingDamage);
        Type[] afterBodyDamage = [typeof(BodySystem), typeof(Wh40kChassisIsolationSystem)];
        SubscribeLocalEvent<Wh40kCyberneticChassisDamageComponent, DamageChangedEvent>(OnChassisDamage, after: afterBodyDamage);
        SubscribeLocalEvent<Wh40kCyberneticChassisDamageComponent, MobStateChangedEvent>(OnStateChanged);
        SubscribeLocalEvent<Wh40kCyberneticChassisDamageComponent, MobStateChangingEvent>(OnStateChanging);
        SubscribeLocalEvent<Wh40kCyberneticChassisDamageComponent, OnTemperatureChangeEvent>(OnTemperatureChanged);
        SubscribeLocalEvent<Wh40kCyberneticChassisDamageComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<Wh40kCyberneticChassisDamageComponent, CanSeeAttemptEvent>(OnCanSee);
        SubscribeLocalEvent<Wh40kCyberneticChassisDamageComponent, BodyPartAddedEvent>(OnBodyPartAdded);
        SubscribeLocalEvent<Wh40kCyberneticChassisDamageComponent, BodyPartDroppedEvent>(OnBodyPartDropped);
        SubscribeLocalEvent<Wh40kCyberneticChassisHeadComponent, BodyPartEnableChangedEvent>(OnHeadEnabled, after: [typeof(BodySystem)]);
        SubscribeLocalEvent<Wh40kCyberneticChassisInternalComponent, DamageChangedEvent>(OnInternalDamage, after: afterBodyDamage);
    }

    private void OnIncomingDamage(Entity<Wh40kCyberneticChassisDamageComponent> ent, ref Wh40kCyberneticChassisIncomingDamageEvent args)
    {
        var comp = ent.Comp;
        var protection = comp.ArmorFraction;
        var absorption = protection <= 0.5f ? protection : 0.5f + (protection - 0.5f) * 0.5f;
        absorption *= 1f - Math.Clamp(args.ArmorPenetration, 0f, 1f);
        var damage = new DamageSpecifier(args.Damage);
        foreach (var (type, amount) in args.Damage.DamageDict)
        {
            if (type.Id is not ("Blunt" or "Slash" or "Piercing"))
                continue;

            if (amount < 0)
            {
                comp.ArmorDamage = FixedPoint2.Max(0, comp.ArmorDamage + amount);
                continue;
            }

            if (args.IgnoreResistances && args.OriginFlag != DamageableSystem.DamageOriginFlag.Explosion)
                continue;

            var absorbed = FixedPoint2.Min(amount * absorption, FixedPoint2.Max(0, comp.ArmorCapacity - comp.ArmorDamage));
            comp.ArmorDamage += absorbed;
            damage.DamageDict[type] -= absorbed;
        }

        args.Damage = damage;
    }

    private void OnChassisDamage(Entity<Wh40kCyberneticChassisDamageComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageDelta is not { } delta || !delta.AnyPositive())
            return;

        var remaining = new DamageSpecifier();
        foreach (var (type, amount) in delta.DamageDict)
        {
            if (amount > 0 && type.Id != "Bloodloss")
                remaining.DamageDict.Add(type, amount);
        }

        if (remaining.Empty)
            return;

        var target = args.TargetPart ?? TargetBodyPart.Torso;
        if (target == TargetBodyPart.Groin)
            target = TargetBodyPart.Torso;

        var parts = _body.GetBodyChildren(ent)
            .Where(part => Wh40kChassisPanelSystem.GetTargetBodyPart(part.Component) is { } slot && target.HasFlag(slot))
            .ToList();
        if (parts.Count == 0)
            parts.AddRange(_body.GetBodyChildrenOfType(ent, BodyPartType.Torso));

        for (var i = 0; i < parts.Count; i++)
        {
            var (uid, part) = parts[i];
            if (part.Body != ent.Owner)
                continue;

            var share = remaining / (parts.Count - i);
            remaining -= share;
            if (TryComp<Wh40kProstheticComponent>(uid, out var prosthetic))
                share *= 1f - prosthetic.BonusPercent / 100f;

            var applied = _damage.TryChangeDamage(uid, share, ignoreResistances: true, ignoreGlobalModifiers: true,
                origin: args.Origin, canSever: false, tool: args.Tool);
            if (applied == null || !applied.AnyPositive() || !TryComp<DamageableComponent>(uid, out var local))
                continue;

            var capacity = Wh40kCyberneticChassisDamageComponent.GetPartCapacity(part);
            var localDamage = local.TotalDamage.Float();
            if (part.PartType is BodyPartType.Torso or BodyPartType.Head && localDamage > capacity * 0.3f)
            {
                DamageInternalParts(uid, part, applied);
            }

            CheckPartFailure(uid, part, localDamage, capacity, applied);
        }
    }

    private void DamageInternalParts(EntityUid holder, BodyPartComponent part, DamageSpecifier share)
    {
        foreach (var (uid, organ) in _body.GetPartOrgans(holder, part).ToArray())
        {
            if (!organ.Enabled || organ.SlotId is not ("pump" or "brain" or "posbrain"))
                continue;

            EnsureComp<Wh40kCyberneticChassisInternalComponent>(uid).MaxDamage = organ.SlotId == "pump" ? 40 : 90;
            EnsureComp<DamageableComponent>(uid);
            _damage.TryChangeDamage(uid, share * 0.25f, ignoreResistances: true, ignoreGlobalModifiers: true);
        }
    }

    private void OnInternalDamage(Entity<Wh40kCyberneticChassisInternalComponent> ent, ref DamageChangedEvent args)
    {
        if (args.Damageable.TotalDamage < ent.Comp.MaxDamage || !TryComp<OrganComponent>(ent, out var organ) || !organ.Enabled)
            return;

        var failed = new OrganEnableChangedEvent(false);
        RaiseLocalEvent(ent.Owner, ref failed);
        if (organ.SlotId is "brain" or "posbrain")
        {
            if (organ.Body is { } body)
                _mob.ChangeMobState(body, MobState.Dead);
            QueueDel(ent);
        }
    }

    private void CheckPartFailure(EntityUid uid, BodyPartComponent part, float damage, float capacity, DamageSpecifier delta)
    {
        if (damage >= capacity && part.PartType != BodyPartType.Torso)
        {
            _body.GibPart(uid, part);
            return;
        }

        var severity = Math.Clamp(damage / capacity, 0f, 1f);
        var isolated = CompOrNull<Wh40kIsolatedPartComponent>(uid);
        if (severity <= 0.3f || delta.GetTotal() < 5 || (!part.Enabled && isolated?.WorkingWithoutIsolation != true) ||
            !_random.Prob(severity * 0.6f))
            return;

        if (isolated != null)
            isolated.WorkingWithoutIsolation = false;

        var failed = new BodyPartEnableChangedEvent(false);
        RaiseLocalEvent(uid, ref failed);
    }

    private void OnStateChanged(Entity<Wh40kCyberneticChassisDamageComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState is MobState.Critical or MobState.Dead)
            _panel.SetOverclock(ent, false, ent, quiet: true);

        if (args.NewMobState == MobState.Dead &&
            TryComp<Wh40kLowPowerComponent>(ent, out var lowPower) &&
            lowPower.PowerShutdownAt.HasValue)
        {
            lowPower.PowerShutdownAt = null;
            Dirty(ent, lowPower);
        }

        _speed.RefreshMovementSpeedModifiers(ent);
    }

    private void OnStateChanging(EntityUid uid, Wh40kCyberneticChassisDamageComponent component, MobStateChangingEvent args)
    {
        if (args.NewState == MobState.Dead || !_mob.IsDead(uid) ||
            !TryComp<DamageableComponent>(uid, out var damageable))
            return;

        var limit = args.NewState == MobState.Alive ? MobState.Critical : MobState.Dead;
        if (component.CoreMelted || component.PowerShutdown ||
            damageable.TotalDamage >= _thresholds.GetThresholdForState(uid, limit) ||
            !_body.GetBodyOrgans(uid).Any(organ => organ.Component.Enabled && organ.Component.SlotId is ("brain" or "posbrain")))
        {
            args.Cancel();
        }
    }

    private void OnTemperatureChanged(Entity<Wh40kCyberneticChassisDamageComponent> ent, ref OnTemperatureChangeEvent args)
    {
        CheckOverheat(ent, args.CurrentTemperature, _timing.CurTime);
    }

    private void CheckOverheat(Entity<Wh40kCyberneticChassisDamageComponent> ent, float temperature, TimeSpan now)
    {
        if (temperature < OverheatTemperature || ent.Comp.CoreMelted || HasComp<GodmodeComponent>(ent))
        {
            ent.Comp.NextOverheatDamage = null;
            return;
        }

        var severe = temperature >= SevereOverheatTemperature;
        if (temperature >= CoreMeltingTemperature || severe && HasCriticalLimbLoss(ent))
        {
            MeltCore(ent);
            return;
        }

        ent.Comp.NextOverheatDamage ??= now + OverheatDamageInterval;
        if (now < ent.Comp.NextOverheatDamage)
            return;

        ent.Comp.NextOverheatDamage = now + OverheatDamageInterval;
        var limbs = _body.GetBodyChildren(ent)
            .Where(part => Wh40kChassisIsolationSystem.CanIsolate(part.Component) && HasComp<DamageableComponent>(part.Id))
            .ToList();
        if (limbs.Count == 0)
            return;

        var (limb, part) = _random.Pick(limbs);
        var capacity = Wh40kCyberneticChassisDamageComponent.GetPartCapacity(part);
        var proportion = severe ? 0.10f : 0.05f;
        var heat = new DamageSpecifier(_prototypes.Index(HeatDamage), capacity * proportion);
        var applied = _damage.TryChangeDamage(limb, heat, ignoreResistances: true, ignoreGlobalModifiers: true,
            interruptsDoAfters: false, canSever: false);
        if (applied == null || !applied.AnyPositive() || !TryComp<DamageableComponent>(limb, out var damageable))
            return;

        CheckPartFailure(limb, part, damageable.TotalDamage.Float(), capacity, applied);
        if (severe && HasCriticalLimbLoss(ent))
            MeltCore(ent);
    }

    private bool HasCriticalLimbLoss(EntityUid body)
    {
        const TargetBodyPart limbSlots = TargetBodyPart.Arms | TargetBodyPart.Hands | TargetBodyPart.Legs | TargetBodyPart.Feet;
        var intactSlots = (TargetBodyPart) 0;
        foreach (var (uid, part) in _body.GetBodyChildren(body))
        {
            if (_body.GetTargetBodyPart(part) is not { } slot || (limbSlots & slot) == 0 || EntityManager.IsQueuedForDeletion(uid))
                continue;

            var functional = CompOrNull<Wh40kIsolatedPartComponent>(uid)?.WorkingWithoutIsolation ?? part.Enabled;
            if (functional || CompOrNull<CyberneticsComponent>(uid)?.Disabled == true)
                intactSlots |= slot;
        }

        return BitOperations.PopCount((uint) (limbSlots & ~intactSlots)) >= BrokenLimbsForCoreMelting;
    }

    private void MeltCore(Entity<Wh40kCyberneticChassisDamageComponent> ent)
    {
        if (ent.Comp.CoreMelted)
            return;

        ent.Comp.CoreMelted = true;
        ent.Comp.NextOverheatDamage = null;
        _mob.ChangeMobState(ent, MobState.Dead);
        foreach (var (uid, organ) in _body.GetBodyOrgans(ent).ToArray())
        {
            if (organ.SlotId is not ("brain" or "posbrain"))
                continue;

            var disabled = new OrganEnableChangedEvent(false);
            RaiseLocalEvent(uid, ref disabled);
            QueueDel(uid);
        }

        _popup.PopupEntity(Loc.GetString("wh40k-chassis-core-melted-popup"), ent, ent.Owner);
        _panel.PushState(ent);
    }

    public void UpdatePower(Entity<Wh40kCyberneticChassisDamageComponent> ent, bool hasCharge)
    {
        if (!hasCharge)
        {
            if (_mob.IsDead(ent) || !TryComp<Wh40kLowPowerComponent>(ent, out var lowPower))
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
            _mob.ChangeMobState(ent, MobState.Dead);
            return;
        }

        if (!ent.Comp.PowerShutdown)
            return;

        ent.Comp.PowerShutdown = false;
        if (TryComp<DamageableComponent>(ent, out var damageable))
        {
            var state = damageable.TotalDamage < _thresholds.GetThresholdForState(ent, MobState.Critical)
                ? MobState.Alive : MobState.Critical;
            _mob.ChangeMobState(ent, state);
        }
    }

    private void OnRefreshSpeed(Entity<Wh40kCyberneticChassisDamageComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (_mob.IsCritical(ent))
            args.ModifySpeed(0.35f, 0.35f);
    }

    private void OnCanSee(EntityUid uid, Wh40kCyberneticChassisDamageComponent component, CanSeeAttemptEvent args)
    {
        if (!_body.GetBodyChildrenOfType(uid, BodyPartType.Head).Any(part => part.Component.Enabled))
            args.Cancel();
    }

    private void OnHeadEnabled(Entity<Wh40kCyberneticChassisHeadComponent> ent, ref BodyPartEnableChangedEvent args)
    {
        if (CompOrNull<BodyPartComponent>(ent)?.Body is { } body &&
            HasComp<Wh40kCyberneticChassisDamageComponent>(body))
        {
            _vision.UpdateIsBlind(body);
        }
    }

    private void OnBodyPartAdded(Entity<Wh40kCyberneticChassisDamageComponent> ent, ref BodyPartAddedEvent args)
    {
        if (args.Part.Comp.PartType == BodyPartType.Head)
            _vision.UpdateIsBlind(ent.Owner);
    }

    private void OnBodyPartDropped(Entity<Wh40kCyberneticChassisDamageComponent> ent, ref BodyPartDroppedEvent args)
    {
        if (args.Part.Comp.PartType == BodyPartType.Head)
        {
            _vision.UpdateIsBlind(ent.Owner);
            _mob.ChangeMobState(ent, MobState.Dead);
        }
    }

    public override void Update(float frameTime)
    {
        var now = _timing.CurTime;
        var coolingTick = now >= _nextCoolingTick;
        if (coolingTick)
            _nextCoolingTick = now + TimeSpan.FromSeconds(1);

        var query = EntityQueryEnumerator<Wh40kCyberneticChassisDamageComponent, TemperatureComponent>();
        while (query.MoveNext(out var uid, out var chassis, out var temperature))
        {
            if (coolingTick && !_mob.IsDead(uid) && (!TryGetInternal(uid, "pump", out var pump) || !pump.Enabled))
                _temperature.ForceChangeTemperature(uid, temperature.CurrentTemperature + 5f, temperature);

            CheckOverheat((uid, chassis), temperature.CurrentTemperature, now);
        }
    }

    private bool TryGetInternal(EntityUid body, string slot, out OrganComponent organ)
    {
        foreach (var (torso, part) in _body.GetBodyChildrenOfType(body, BodyPartType.Torso))
        {
            foreach (var (_, installed) in _body.GetPartOrgans(torso, part))
            {
                if (installed.SlotId != slot)
                    continue;

                organ = installed;
                return true;
            }
        }

        organ = default!;
        return false;
    }
}
