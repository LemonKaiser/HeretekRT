using System.Linq;
using Content.Shared._Shitmed.Body.Events;
using Content.Shared._Shitmed.Body.Organ;
using Content.Shared._WH40K.Synthetics;
using Content.Shared.Body.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Emp;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Components;
using Content.Shared.PowerCell.Components;
using Content.Shared.Rejuvenate;

namespace Content.Server._WH40K.Synthetics;

public sealed partial class Wh40kChassisPanelSystem
{
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private Wh40kChassisBaySystem _bay = default!;

    private void OnRejuvenate(Entity<Wh40kChassisComponent> ent, ref RejuvenateEvent args)
    {
        if (!TryComp<BodyComponent>(ent, out var body) || TerminatingOrDeleted(ent))
            return;

        foreach (var (uid, _) in _body.GetBodyChildren(ent, body).Reverse().ToArray())
        {
            if (EntityManager.IsQueuedForDeletion(uid))
                Del(uid);
        }

        foreach (var (uid, _) in _body.GetBodyOrgans(ent, body).ToArray())
        {
            if (EntityManager.IsQueuedForDeletion(uid))
                Del(uid);
        }

        _body.RestoreMissingBodyParts((ent, body));

        foreach (var (uid, part) in _body.GetBodyChildren(ent, body).ToArray())
        {
            _isolation.TryRestore(uid);
            if (HasComp<Wh40kLooseCouplingComponent>(uid))
                _limbs.SeatLooseCoupling(ent, uid);

            RemComp<EmpDisabledComponent>(uid);
            RaiseLocalEvent(uid, args);
            if (!part.Enabled)
            {
                part.CanEnable = true;
                var enable = new BodyPartEnableChangedEvent(true);
                RaiseLocalEvent(uid, ref enable);
            }
        }

        var hasCore = false;
        foreach (var (uid, organ) in _body.GetBodyOrgans(ent, body).ToArray())
        {
            RemComp<EmpDisabledComponent>(uid);
            RaiseLocalEvent(uid, args);
            RestoreMissingCell(uid);
            if (!organ.Enabled)
            {
                organ.CanEnable = true;
                var enable = new OrganEnableChangedEvent(true);
                RaiseLocalEvent(uid, ref enable);
            }

            hasCore |= organ.Enabled && organ.SlotId is ("brain" or "posbrain");
        }

        if (TryComp<Wh40kCyberneticChassisDamageComponent>(ent, out var chassisDamage))
        {
            chassisDamage.ArmorDamage = FixedPoint2.Zero;
            chassisDamage.NextOverheatDamage = null;
            chassisDamage.PowerShutdown = false;
            if (hasCore)
                chassisDamage.CoreMelted = false;
        }

        if (hasCore)
            RemComp<DebrainedComponent>(ent);

        // Removing a destroyed vital part can add damage during the repair.
        if (TryComp<DamageableComponent>(ent, out var damageable) && damageable.TotalDamage > FixedPoint2.Zero)
            _damageable.SetAllDamage(ent, damageable, FixedPoint2.Zero);

        RemComp<EmpDisabledComponent>(ent);
        _bay.SetBay(ent, false);
        SetOverclock(ent, false, ent, quiet: true);
        RemComp<Wh40kChassisRebootComponent>(ent);
        ent.Comp.PowerShutdown = false;
        ent.Comp.ChassisHeat = 0f;
        ent.Comp.ColdSlowdown = 0f;
        ent.Comp.NextReboot = TimeSpan.Zero;
        Dirty(ent);

        RestoreMissingCell(ent);
        _bay.RefreshPower(ent);

        if (!_mobState.IsAlive(ent) && TryComp<MobThresholdsComponent>(ent, out var thresholds))
        {
            var allowedRevives = thresholds.AllowRevives;
            _thresholds.SetAllowRevives(ent, true, thresholds);
            _thresholds.SetAllowRevives(ent, allowedRevives, thresholds);
        }

        _body.RefreshBaseLayersFromParts(ent, body);
        _speed.RefreshMovementSpeedModifiers(ent);
        PushState(ent);
    }

    private void RestoreMissingCell(EntityUid body)
    {
        if (!TryComp<PowerCellSlotComponent>(body, out var powerCell) ||
            !_itemSlots.TryGetSlot(body, powerCell.CellSlotId, out var slot) ||
            slot.StartingItem is not { } prototype || string.IsNullOrEmpty(prototype.Id) ||
            slot.ContainerSlot is not { } container)
        {
            return;
        }

        if (slot.Item is { } current)
        {
            if (!EntityManager.IsQueuedForDeletion(current))
                return;

            Del(current);
        }

        var cell = SpawnAttachedTo(prototype, Transform(body).Coordinates);
        if (!_containers.Insert(cell, container))
        {
            Del(cell);
            return;
        }

        RaiseLocalEvent(cell, new RejuvenateEvent());
    }
}
