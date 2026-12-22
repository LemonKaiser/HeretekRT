using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Body.Components;
using Content.Shared._WH40K.Npcs;
using Content.Server.Carrying;
using Content.Server.Access.Systems;
using Content.Server.Humanoid.Systems;
using Content.Shared.Actions.Events;
using Content.Shared.Clothing;
using Content.Shared.Inventory;
using Content.Shared.Body.Systems;
using Content.Shared.Body.Components;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Part;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.Hypospray.Events;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Flash;
using Content.Shared.Interaction.Components;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition;
using Content.Shared.Physics;
using Content.Shared.Rejuvenate;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Localization;

namespace Content.Server._WH40K.Npcs;

/// <summary>Reuse Godmode and Unremoveable for authored NPCs and their private equipment.</summary>
public sealed partial class Wh40kNpcProtectionSystem : EntitySystem
{
    private const double CoarseHomeInterval = 5;
    private const double PreciseHomeInterval = 600;
    private const float PreciseHomeRadius = 1f;

    [Dependency] private SharedGodmodeSystem _godmode = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedBodySystem _bodySystem = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private Wh40kNpcAnchorSystem _anchors = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IdCardSystem _idCards = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;

    private double _coarseHomeElapsed;
    private double _preciseHomeElapsed;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, MapInitEvent>(OnInit,
            after: [typeof(LoadoutSystem), typeof(RandomHumanoidAppearanceSystem)]);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, RejuvenateEvent>(OnRejuvenate, after: [typeof(DamageableSystem)]);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, ContainerGettingInsertedAttemptEvent>(OnInsert);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, EntInsertedIntoContainerMessage>(OnGearInserted);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, CuffAttemptEvent>(OnCuffAttempt);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, DisarmAttemptEvent>(OnDisarmAttempt);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, FlashAttemptEvent>(OnFlashAttempt);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, TargetBeforeHyposprayInjectsEvent>(OnHyposprayAttempt);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, InjectorTargetAttemptEvent>(OnInjectorAttempt);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, ForceFeedAttemptEvent>(OnForceFeedAttempt);
        SubscribeLocalEvent<Wh40kNpcProtectionComponent, TryIgniteEvent>(OnIgniteAttempt);
        SubscribeLocalEvent<Wh40kNpcSpawnComponent, MapInitEvent>(OnSpawn,
            after: [typeof(LoadoutSystem), typeof(RandomHumanoidAppearanceSystem)]);
    }

    private void OnStartup(EntityUid uid, Wh40kNpcProtectionComponent comp, ComponentStartup ev)
        => ApplyProtection(uid, comp, initialize: true);

    private void ApplyProtection(EntityUid uid, Wh40kNpcProtectionComponent comp, bool initialize = false)
    {
        // Native starting-gear internals checks require a respirator; disable both as one protected-NPC policy.
        RemComp<InternalsComponent>(uid);
        RemComp<RespiratorComponent>(uid);
        RemComp<BarotraumaComponent>(uid);

        if (comp.PreserveDamage)
        {
            EnsureComp<GodmodeComponent>(uid);
        }
        else if (initialize || !HasComp<GodmodeComponent>(uid))
        {
            // Enabling godmode rejuvenates the entire body. Existing protection only needs
            // to be restored when the component is missing, not reapplied every second.
            _godmode.EnableGodmode(uid);
        }

        foreach (var (id, _) in _bodySystem.GetBodyChildren(uid))
            EnsureComp<GodmodeComponent>(id);
    }

    private void OnInit(EntityUid uid, Wh40kNpcProtectionComponent comp, MapInitEvent ev)
    {
        comp.Home ??= Transform(uid).Coordinates;
        RemCompDeferred<CarriableComponent>(uid);
        RemComp<InternalsComponent>(uid);
        RemComp<RespiratorComponent>(uid);
        RemComp<BarotraumaComponent>(uid);
        LockContents(uid);
        UpdateIdentity(uid);

        if (comp.PreserveDamage && TryComp<DamageableComponent>(uid, out var damageable))
        {
            comp.PreservedDamage ??= new DamageSpecifier(damageable.Damage);
            _damageable.DamageChanged(uid, damageable, damageable.Damage);
        }
    }

    private void OnRejuvenate(EntityUid uid, Wh40kNpcProtectionComponent comp, RejuvenateEvent ev)
    {
        if (comp.PreserveDamage && comp.PreservedDamage != null && TryComp<DamageableComponent>(uid, out var damageable))
            _damageable.SetDamage(uid, damageable, comp.PreservedDamage);
    }

    private void OnGearInserted(EntityUid uid, Wh40kNpcProtectionComponent comp, EntInsertedIntoContainerMessage ev)
    {
        LockContents(uid);
        UpdateIdentity(uid);
    }

    private void UpdateIdentity(EntityUid uid)
    {
        // Resolve the worn credential (including PDAs), never a card held for somebody else.
        if (!_inventory.TryGetSlotEntity(uid, "id", out var worn) ||
            !_idCards.TryGetIdCard(worn.Value, out var card))
        {
            return;
        }

        var name = Name(uid);
        LocId? ownerNameKey = null;
        if (MetaData(uid).EntityPrototype is { } prototype)
        {
            var key = prototype.CustomLocalizationID ?? $"ent-{prototype.ID}";
            if (Loc.TryGetString(key, out var authoredName) && name == authoredName)
                ownerNameKey = key;
        }

        _idCards.TryChangeFullName(card, name, card, ownerNameKey: ownerNameKey);
    }

    public void LockContents(EntityUid owner)
    {
        if (!TryComp(owner, out ContainerManagerComponent? manager)) return;
        foreach (var (containerId, container) in manager.Containers)
        {
            if (containerId.StartsWith("solution@", StringComparison.Ordinal))
                continue;

            foreach (var item in container.ContainedEntities)
            {
                if (HasComp<BodyPartComponent>(item) ||
                    HasComp<OrganComponent>(item) ||
                    HasComp<ContainedSolutionComponent>(item))
                    continue;

                EnsureComp<Wh40kNpcGearComponent>(item);
                EnsureComp<UnremoveableComponent>(item).DeleteOnDrop = false;
                LockContents(item);
            }
        }
    }

    private void OnInsert(EntityUid uid, Wh40kNpcProtectionComponent comp, ContainerGettingInsertedAttemptEvent ev) => ev.Cancel();

    private void OnCuffAttempt(EntityUid uid, Wh40kNpcProtectionComponent comp, ref CuffAttemptEvent args)
    {
        if (args.User != uid || args.Target != uid)
            args.Cancel();
    }

    private void OnDisarmAttempt(EntityUid uid, Wh40kNpcProtectionComponent comp, DisarmAttemptEvent args) => args.Cancel();

    private void OnFlashAttempt(EntityUid uid, Wh40kNpcProtectionComponent comp, ref FlashAttemptEvent args) => args.Cancelled = true;

    private void OnHyposprayAttempt(EntityUid uid, Wh40kNpcProtectionComponent comp, TargetBeforeHyposprayInjectsEvent args) => args.Cancel();

    private void OnInjectorAttempt(EntityUid uid, Wh40kNpcProtectionComponent comp, ref InjectorTargetAttemptEvent args) => args.Cancel();

    private void OnForceFeedAttempt(EntityUid uid, Wh40kNpcProtectionComponent comp, ref ForceFeedAttemptEvent args) => args.Cancel();

    private void OnIgniteAttempt(EntityUid uid, Wh40kNpcProtectionComponent comp, ref TryIgniteEvent args) => args.Cancelled = true;

    private void OnSpawn(EntityUid uid, Wh40kNpcSpawnComponent comp, MapInitEvent ev)
    {
        if (!TryComp(uid, out Wh40kNpcAnchorComponent? anchor) ||
            !_anchors.TryGetAnchor(anchor.Anchor, out var marker) || marker != uid || _anchors.HasRegisteredBody(anchor.Anchor)) return;
        var xform = Transform(uid);
        SpawnAttachedTo(comp.Prototype, xform.Coordinates, rotation: xform.LocalRotation);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _coarseHomeElapsed += frameTime;
        _preciseHomeElapsed += frameTime;
        if (_coarseHomeElapsed < CoarseHomeInterval)
            return;
        _coarseHomeElapsed %= CoarseHomeInterval;

        var checkPreciseHome = _preciseHomeElapsed >= PreciseHomeInterval;
        if (checkPreciseHome)
            _preciseHomeElapsed %= PreciseHomeInterval;

        var query = EntityQueryEnumerator<Wh40kNpcProtectionComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            // Startup, MapInit, and EntInsertedIntoContainer already apply protection and lock gear.
            // Only restore protection here if something stripped GodmodeComponent externally.
            if (!HasComp<GodmodeComponent>(uid))
                ApplyProtection(uid, comp);

            if (comp.PreserveDamage && comp.PreservedDamage != null &&
                TryComp<DamageableComponent>(uid, out var damageable) && damageable.Damage.Empty)
            {
                _damageable.SetDamage(uid, damageable, comp.PreservedDamage);
            }

            var home = comp.Home;
            if (TryComp(uid, out Wh40kNpcIdentityComponent? identity))
            {
                if (_anchors.TryGetAnchor(identity.Anchor, out var marker)) home = Transform(marker).Coordinates;
            }
            if (home is not {} point || !point.IsValid(EntityManager)) continue;
            var destination = _transform.ToMapCoordinates(point);
            var current = _transform.GetMapCoordinates(uid, xform);
            var sameMap = current.MapId == destination.MapId;
            var distanceSquared = (current.Position - destination.Position).LengthSquared();
            var coarseReturn = !sameMap || distanceSquared > comp.HomeRadius * comp.HomeRadius;
            if (!coarseReturn && (!checkPreciseHome || !sameMap ||
                                  distanceSquared <= PreciseHomeRadius * PreciseHomeRadius || !IsHomeTileClear(uid, point)))
                continue;

            // Detach native seat/relay state before home recovery.
            if (TryComp<BuckleComponent>(uid, out var buckle) && buckle.Buckled)
                _buckle.Unbuckle((uid, buckle), null);
            _transform.SetCoordinates(uid, point);
        }
    }

    private bool IsHomeTileClear(EntityUid uid, EntityCoordinates point)
    {
        if (!_turf.TryGetTileRef(point, out var tile) || tile.Value.Tile.IsEmpty)
        {
            var mapCoords = _transform.ToMapCoordinates(point);
            foreach (var other in _lookup.GetEntitiesInRange<MobStateComponent>(mapCoords, 0.5f))
            {
                if (other.Owner != uid)
                    return false;
            }

            return true;
        }

        if (_turf.IsTileBlocked(tile.Value, CollisionGroup.MobMask))
            return false;

        foreach (var other in _lookup.GetEntitiesInTile(tile.Value, LookupFlags.Static | LookupFlags.Dynamic | LookupFlags.Sundries))
        {
            if (other != uid && (HasComp<MobStateComponent>(other) ||
                                 TryComp<StrapComponent>(other, out var strap) && strap.BuckledEntities.Count > 0))
                return false;
        }

        return true;
    }
}
