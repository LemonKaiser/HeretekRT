using Content.Server._WH40K.Activities;
using Content.Server.Body.Components;
using Content.Server.Carrying;
using Content.Server.Destructible;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Humanoid;
using Content.Server.LandMines;
using Content.Server.Medical.SuitSensors;
using Content.Server.Shuttles.Components;
using Content.Server.Station.Components;
using Content.Server.StationEvents.Components;
using Content.Server.Storage.Components;
using Content.Server.Traitor.Uplink;
using Content.Shared._Goobstation.Clothing.Components;
using Content.Shared._WH40K.Npcs;
using Content.Shared.Access.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.CartridgeLoader;
using Content.Shared.Clothing;
using Content.Shared.Clothing.Components;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Explosion.Components;
using Content.Shared.Ghost;
using Content.Shared.Gibbing.Events;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Implants.Components;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Light.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nyanotrasen.Item.PseudoItem;
using Content.Shared.PDA;
using Content.Shared.Power.Components;
using Content.Shared.PowerCell.Components;
using Content.Shared.Radio.Components;
using Content.Shared.Shuttles.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Sprite;
using Content.Shared.SSDIndicator;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Content.Shared.Store.Components;
using Content.Shared.Strip.Components;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Server.Player;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Warp;

public sealed partial class Wh40kWarpDoppelgangerSystem : EntitySystem
{
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromSeconds(0.5);

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ClothingSystem _clothing = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private HumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private NpcFactionSystem _faction = default!;

    private TimeSpan _nextUpdateCheck;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<Wh40kWarpDoppelgangerComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<Wh40kWarpDoppelgangerComponent, ContainerGettingInsertedAttemptEvent>(OnContainerInsertAttempt);
        SubscribeLocalEvent<Wh40kWarpDoppelgangerComponent, MobStateChangedEvent>(
            OnMobStateChanged,
            after: [typeof(KoronusActivityHostileExecutorSystem)]);
        SubscribeLocalEvent<Wh40kWarpDoppelgangerComponent, GibbingAttemptEvent>(OnGibbingAttempt);
        SubscribeLocalEvent<Wh40kWarpDoppelgangerComponent, BeforeGibbedEvent>(OnBeforeGibbed);
        SubscribeLocalEvent<Wh40kWarpDoppelgangerComponent, BeingGibbedEvent>(OnBeingGibbed);
        SubscribeLocalEvent<Wh40kWarpDoppelgangerComponent, EntityTerminatingEvent>(OnTerminating);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdateCheck)
            return;

        _nextUpdateCheck = _timing.CurTime + UpdateCheckInterval;

        var query = EntityQueryEnumerator<Wh40kWarpDoppelgangerComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.ClonedFromPlayer || comp.Dissolved || TerminatingOrDeleted(uid))
                continue;

            if (_timing.CurTime < comp.NextRetryAt)
                continue;

            comp.NextRetryAt = _timing.CurTime + comp.RetryInterval;

            if (TryComp<MobStateComponent>(uid, out var mobState) && mobState.CurrentState == MobState.Dead)
                continue;

            if (comp.ClonedSource != null)
            {
                if (TrySelectPlayerTarget(uid, out var playerTarget))
                    ApplyClone(uid, comp, playerTarget, isRealPlayer: true);
            }
            else if (TrySelectTarget(uid, out var target, out var isRealPlayer))
            {
                ApplyClone(uid, comp, target, isRealPlayer);
            }
        }
    }

    private void OnMapInit(EntityUid uid, Wh40kWarpDoppelgangerComponent comp, MapInitEvent args)
    {
        // Strip inherited MobHuman interactions that should never apply to hostile warp echoes.
        RemComp<SSDIndicatorComponent>(uid);
        RemComp<StrippableComponent>(uid);
        RemComp<CarriableComponent>(uid);
        RemComp<PseudoItemComponent>(uid);
        RemComp<CanEnterCryostorageComponent>(uid);
        RemComp<ButcherableComponent>(uid);

        if (TrySelectTarget(uid, out var target, out var isRealPlayer))
            ApplyClone(uid, comp, target, isRealPlayer);

        comp.NextRetryAt = _timing.CurTime + comp.RetryInterval;
    }

    private void OnContainerInsertAttempt(
        EntityUid uid,
        Wh40kWarpDoppelgangerComponent comp,
        ContainerGettingInsertedAttemptEvent args)
    {
        if (comp.IsApplyingClone)
            return;

        if (HasComp<InventoryComponent>(uid) && _inventory.HasSlot(uid, args.Container.ID))
            args.Cancel();
    }

    private void OnMobStateChanged(EntityUid uid, Wh40kWarpDoppelgangerComponent comp, MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            Dissolve(uid, comp);
    }

    private void OnGibbingAttempt(EntityUid uid, Wh40kWarpDoppelgangerComponent comp, GibbingAttemptEvent args)
    {
        args.Cancel();
        Dissolve(uid, comp);
    }

    private void OnBeforeGibbed(EntityUid uid, Wh40kWarpDoppelgangerComponent comp, ref BeforeGibbedEvent args)
    {
        Dissolve(uid, comp);
    }

    private void OnBeingGibbed(EntityUid uid, Wh40kWarpDoppelgangerComponent comp, ref BeingGibbedEvent args)
    {
        PurgeAllEquipment(uid);

        foreach (var part in args.GibbedParts)
        {
            if (Exists(part) && !TerminatingOrDeleted(part))
                Del(part);
        }

        if (!comp.Dissolved)
            Dissolve(uid, comp);
    }

    private void OnTerminating(EntityUid uid, Wh40kWarpDoppelgangerComponent comp, ref EntityTerminatingEvent args)
    {
        PurgeAllEquipment(uid);
    }

    private void Dissolve(EntityUid uid, Wh40kWarpDoppelgangerComponent comp)
    {
        if (comp.Dissolved || TerminatingOrDeleted(uid))
            return;

        comp.Dissolved = true;
        PurgeAllEquipment(uid);

        if (TryGetEffectCoordinates(uid, out var effectCoords))
        {
            if (!string.IsNullOrEmpty(comp.DissolveEffect.Id) &&
                _prototypes.HasIndex<EntityPrototype>(comp.DissolveEffect.Id))
            {
                SpawnAttachedTo(comp.DissolveEffect, effectCoords);
            }

            if (comp.DissolveSound != null)
                _audio.PlayPvs(comp.DissolveSound, effectCoords);
        }

        QueueDel(uid);
    }

    private bool TryGetEffectCoordinates(EntityUid uid, out EntityCoordinates coords)
    {
        coords = default;
        if (!TryComp(uid, out TransformComponent? selfXform))
            return false;

        var anchor = _container.TryGetOuterContainer(uid, selfXform, out var outer)
            ? outer.Owner
            : uid;

        if (!TryComp(anchor, out TransformComponent? anchorXform) ||
            anchorXform.MapID == MapId.Nullspace ||
            !anchorXform.Coordinates.IsValid(EntityManager) ||
            TerminatingOrDeleted(anchorXform.ParentUid))
        {
            return false;
        }

        coords = anchorXform.Coordinates;
        return true;
    }

    private bool TrySelectTarget(EntityUid uid, out EntityUid target, out bool isRealPlayer)
    {
        if (TrySelectPlayerTarget(uid, out target))
        {
            isRealPlayer = true;
            return true;
        }

        isRealPlayer = false;
        if (!TryComp(uid, out TransformComponent? selfXform) || selfXform.MapID == MapId.Nullspace)
            return false;

        var sameGrid = new List<EntityUid>();
        var sameMap = new List<EntityUid>();
        var query = EntityQueryEnumerator<HumanoidAppearanceComponent, MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var candidate, out _, out var mobState, out var candidateXform))
        {
            if (mobState.CurrentState != MobState.Alive || candidateXform.MapID != selfXform.MapID)
                continue;

            if (!IsEligibleHumanoid(uid, candidate))
                continue;

            var hasMind = TryComp<MindContainerComponent>(candidate, out var mind) && mind.HasMind;
            if (!hasMind && _faction.IsEntityFriendly(uid, candidate))
                continue;

            if (selfXform.GridUid != null && candidateXform.GridUid == selfXform.GridUid)
                sameGrid.Add(candidate);
            else
                sameMap.Add(candidate);
        }

        if (sameGrid.Count > 0)
        {
            target = _random.Pick(sameGrid);
            return true;
        }

        if (sameMap.Count > 0)
        {
            target = _random.Pick(sameMap);
            return true;
        }

        return false;
    }

    private bool TrySelectPlayerTarget(EntityUid uid, out EntityUid target)
    {
        target = EntityUid.Invalid;
        if (!TryComp(uid, out TransformComponent? selfXform))
            return false;

        var sameGrid = new List<EntityUid>();
        var sameMap = new List<EntityUid>();
        var otherMaps = new List<EntityUid>();

        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is not { Valid: true } player || !IsEligibleHumanoid(uid, player))
                continue;

            if (!TryComp(player, out TransformComponent? playerXform) || playerXform.MapID == MapId.Nullspace)
                continue;

            if (selfXform.GridUid != null && playerXform.GridUid == selfXform.GridUid)
                sameGrid.Add(player);
            else if (selfXform.MapID != MapId.Nullspace && playerXform.MapID == selfXform.MapID)
                sameMap.Add(player);
            else
                otherMaps.Add(player);
        }

        if (sameGrid.Count > 0)
        {
            target = _random.Pick(sameGrid);
            return true;
        }

        if (sameMap.Count > 0)
        {
            target = _random.Pick(sameMap);
            return true;
        }

        if (otherMaps.Count > 0)
        {
            target = _random.Pick(otherMaps);
            return true;
        }

        return false;
    }

    private bool IsEligibleHumanoid(EntityUid self, EntityUid candidate)
    {
        if (candidate == self ||
            TerminatingOrDeleted(candidate) ||
            HasComp<Wh40kWarpDoppelgangerComponent>(candidate) ||
            HasComp<GhostComponent>(candidate))
        {
            return false;
        }

        if (!TryComp<MobStateComponent>(candidate, out var mobState) || mobState.CurrentState != MobState.Alive)
            return false;

        if (!TryComp<HumanoidAppearanceComponent>(candidate, out var appearance))
            return false;

        return _prototypes.TryIndex(appearance.Species, out var speciesProto) &&
               _prototypes.HasIndex<HumanoidSpeciesBaseSpritesPrototype>(speciesProto.SpriteSet);
    }

    private void ApplyClone(EntityUid uid, Wh40kWarpDoppelgangerComponent comp, EntityUid source, bool isRealPlayer)
    {
        if (TerminatingOrDeleted(uid) ||
            TerminatingOrDeleted(source) ||
            !TryComp<HumanoidAppearanceComponent>(uid, out var targetAppearance) ||
            !TryComp<HumanoidAppearanceComponent>(source, out var sourceAppearance))
        {
            return;
        }

        comp.IsApplyingClone = true;
        try
        {
            PurgeAllEquipment(uid);
            RemComp<ScaleVisualsComponent>(uid);
            _humanoid.CloneAppearance(source, uid, sourceAppearance, targetAppearance);
            CloneClothing(uid, comp, source);
            comp.ClonedSource = source;
            comp.ClonedFromPlayer = isRealPlayer;
        }
        finally
        {
            comp.IsApplyingClone = false;
        }
    }

    private void CloneClothing(EntityUid target, Wh40kWarpDoppelgangerComponent comp, EntityUid source)
    {
        if (!TryComp<InventoryComponent>(source, out var sourceInv) ||
            !TryComp<InventoryComponent>(target, out var targetInv))
        {
            return;
        }

        var spawnCoords = Transform(target).Coordinates;
        foreach (var slot in comp.MirroredSlots)
        {
            if (!_inventory.HasSlot(target, slot, targetInv) ||
                _inventory.TryGetSlotEntity(target, slot, out _, targetInv))
            {
                continue;
            }

            if (!_inventory.TryGetSlotEntity(source, slot, out var worn, sourceInv) ||
                worn is not { Valid: true } sourceItem)
            {
                continue;
            }

            if (!TryGetAllowedPrototypeId(sourceItem, out var protoId))
                continue;

            var clonedItem = SpawnAttachedTo(protoId, spawnCoords);
            SanitizeClonedItem(clonedItem, sourceItem);

            if (!_inventory.TryEquip(target, clonedItem, slot, silent: true, force: true, inventory: targetInv))
            {
                Del(clonedItem);
                continue;
            }

            EnsureComp<Wh40kNpcGearComponent>(clonedItem);
            var unremoveable = EnsureComp<UnremoveableComponent>(clonedItem);
            unremoveable.DeleteOnDrop = true;
            Dirty(clonedItem, unremoveable);
        }
    }

    private bool TryGetAllowedPrototypeId(EntityUid sourceItem, out string protoId)
    {
        protoId = string.Empty;
        if (TerminatingOrDeleted(sourceItem))
            return false;

        var proto = MetaData(sourceItem).EntityPrototype;
        if (proto == null || proto.Abstract)
            return false;

        if (!HasComp<ClothingComponent>(sourceItem) ||
            HasComp<VirtualItemComponent>(sourceItem) ||
            HasComp<GunComponent>(sourceItem) ||
            HasComp<ExplosiveComponent>(sourceItem) ||
            HasComp<LandMineComponent>(sourceItem) ||
            HasComp<GhostRoleComponent>(sourceItem) ||
            HasComp<GhostTakeoverAvailableComponent>(sourceItem) ||
            HasComp<SentienceTargetComponent>(sourceItem) ||
            HasComp<ShuttleComponent>(sourceItem) ||
            HasComp<DockingComponent>(sourceItem) ||
            HasComp<FTLComponent>(sourceItem) ||
            HasComp<FTLDestinationComponent>(sourceItem) ||
            HasComp<BecomesStationComponent>(sourceItem) ||
            HasComp<StationAiCoreComponent>(sourceItem) ||
            HasComp<StationAiHolderComponent>(sourceItem) ||
            HasComp<SubdermalImplantComponent>(sourceItem) ||
            HasComp<CursedMaskComponent>(sourceItem) ||
            HasComp<PilotedClothingComponent>(sourceItem) ||
            HasComp<PdaComponent>(sourceItem) ||
            HasComp<IdCardComponent>(sourceItem) ||
            HasComp<StoreComponent>(sourceItem) ||
            HasComp<UplinkComponent>(sourceItem))
        {
            return false;
        }

        protoId = proto.ID;
        return true;
    }

    private void SanitizeClonedItem(EntityUid clonedItem, EntityUid sourceItem)
    {
        // Remove toggleable/attached links first so ToggleableClothingSystem cleans up spawned sub-pieces.
        RemComp<ToggleableClothingComponent>(clonedItem);
        RemComp<AttachedClothingComponent>(clonedItem);

        // Delete any contents spawned inside bags, belts, headsets, or item slots (StorageFill / StartingItem).
        PurgeItemContainers(clonedItem);

        // Strip storage, container, credential, faction, grant, radio, power, and destructible-drop capabilities.
        RemComp<StorageComponent>(clonedItem);
        RemComp<StorageFillComponent>(clonedItem);
        RemComp<EntityStorageComponent>(clonedItem);
        RemComp<DumpableComponent>(clonedItem);
        RemComp<MagnetPickupComponent>(clonedItem);
        RemComp<HandheldLightComponent>(clonedItem);
        RemComp<PowerCellSlotComponent>(clonedItem);
        RemComp<ItemSlotsComponent>(clonedItem);
        RemComp<EncryptionKeyHolderComponent>(clonedItem);
        RemComp<HeadsetComponent>(clonedItem);
        RemComp<ActiveRadioComponent>(clonedItem);
        RemComp<SuitSensorComponent>(clonedItem);
        RemComp<FactionClothingComponent>(clonedItem);
        RemComp<ClothingGrantComponentComponent>(clonedItem);
        RemComp<ClothingGrantTagComponent>(clonedItem);
        RemComp<StoreComponent>(clonedItem);
        RemComp<UplinkComponent>(clonedItem);
        RemComp<AccessComponent>(clonedItem);
        RemComp<IdCardComponent>(clonedItem);
        RemComp<PdaComponent>(clonedItem);
        RemComp<CartridgeLoaderComponent>(clonedItem);
        RemComp<MagbootsComponent>(clonedItem);
        RemComp<JetpackComponent>(clonedItem);
        RemComp<GasTankComponent>(clonedItem);
        RemComp<BatteryComponent>(clonedItem);
        RemComp<DestructibleComponent>(clonedItem);

        // Mirror visual prefix state (e.g. pulled-down masks or rolled jumpsuits).
        if (TryComp<ClothingComponent>(sourceItem, out var sourceClothing) &&
            TryComp<ClothingComponent>(clonedItem, out var clonedClothing) &&
            sourceClothing.EquippedPrefix != clonedClothing.EquippedPrefix)
        {
            _clothing.SetEquippedPrefix(clonedItem, sourceClothing.EquippedPrefix, clonedClothing);
        }
    }

    private void PurgeItemContainers(EntityUid item)
    {
        if (!TryComp<ContainerManagerComponent>(item, out var manager))
            return;

        var toDelete = new List<EntityUid>();
        foreach (var (containerId, container) in manager.Containers)
        {
            if (containerId.StartsWith("solution@", StringComparison.Ordinal))
                continue;

            foreach (var contained in container.ContainedEntities)
                toDelete.Add(contained);
        }

        foreach (var ent in toDelete)
        {
            if (Exists(ent) && !TerminatingOrDeleted(ent))
                Del(ent);
        }
    }

    private void PurgeAllEquipment(EntityUid uid)
    {
        var toDelete = new List<EntityUid>();

        if (TryComp<InventoryComponent>(uid, out var inventory))
        {
            var slots = _inventory.GetSlotEnumerator((uid, inventory));
            while (slots.MoveNext(out var slot))
            {
                if (slot.ContainedEntity is { Valid: true } item)
                    toDelete.Add(item);
            }
        }

        if (TryComp<HandsComponent>(uid, out var hands))
        {
            foreach (var hand in hands.Hands.Values)
            {
                if (hand.HeldEntity is { Valid: true } held)
                    toDelete.Add(held);
            }
        }

        if (TryComp<ImplantedComponent>(uid, out var implanted) && implanted.ImplantContainer != null)
        {
            foreach (var implant in implanted.ImplantContainer.ContainedEntities)
                toDelete.Add(implant);
        }

        foreach (var item in toDelete)
        {
            if (!Exists(item) || TerminatingOrDeleted(item))
                continue;

            RemComp<UnremoveableComponent>(item);
            Del(item);
        }
    }
}
