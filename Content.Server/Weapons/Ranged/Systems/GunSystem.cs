using Content.Shared._WH40K.ItemRarity;
using Content.Shared._WH40K.Weapons;
using Content.Shared._Emberfall.Weapons.Ranged;
using System.Linq;
using System.Numerics;
using Content.Server._Mono.FireControl;
using Content.Server._Mono.Weapons.Ranged.Systems; // Mono
using Content.Server.Cargo.Systems;
using Content.Server.Particles;
using Content.Server.NPC.Components; // Mono
using Content.Server.Power.EntitySystems;
using Content.Server.Projectiles; // Mono
using Content.Server.Weapons.Ranged.Components;
using Content.Shared._Mono.Weapons.Ranged.Components;
using Content.Shared._Mono.SpaceArtillery;
using Content.Shared._WH40K.ItemRarity.Components;
using Content.Shared._RMC14.Weapons.Ranged.Prediction;
using Content.Shared._Mono.Armor; // Mono
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Explosion.Components;
using Content.Shared.Projectiles;
using Content.Shared.Particles;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared.Effects; // Mono
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using Robust.Shared.Containers;
using Content.Shared.Interaction; // Frontier
using Content.Shared.Examine; // Frontier
using Content.Shared.Hands.Components;
using Content.Shared.Power;

namespace Content.Server.Weapons.Ranged.Systems;

public sealed partial class GunSystem : SharedGunSystem
{
    [Dependency] private Content.Server._Mono.Expeditions.ExpeditionSquadSystem _expeditions = default!; // Mono
    [Dependency] private DamageExamineSystem _damageExamine = default!;
    [Dependency] private PricingSystem _pricing = default!;
    [Dependency] private SharedColorFlashEffectSystem _color = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ParticleSpawnSystem _particles = default!;
    [Dependency] private StaminaSystem _stamina = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private RequireProjectileTargetSystem _requireProjectileTarget = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private ProjectileSystem _serverProjectiles = default!; // Mono
    private EntityQuery<AutoShootGunComponent> _autoShootGunQuery; // Mono
    private EntityQuery<DamageableComponent> _damageableQuery; // Mono

    [Dependency] private EntityQuery<ProjectileComponent> _projectileQuery = default!; // Mono
    [Dependency] private EntityQuery<HitscanBasicDamageComponent> _hitscanDamageQuery = default!; // Mono


    [Dependency] private InfantryShotVisualsSystem _shotVisuals = default!;

    private const float DamagePitchVariation = 0.05f;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GunComponent, ComponentStartup>(OnGunStartup);
        SubscribeLocalEvent<BallisticAmmoProviderComponent, PriceCalculationEvent>(OnBallisticPrice);
        SubscribeLocalEvent<AutoShootGunComponent, ActivateInWorldEvent>(OnActivateGun); // Frontier
        SubscribeLocalEvent<AutoShootGunComponent, ComponentInit>(OnGunInit); // Frontier
        SubscribeLocalEvent<AutoShootGunComponent, ComponentShutdown>(OnGunShutdown); // Frontier
        SubscribeLocalEvent<AutoShootGunComponent, ExaminedEvent>(OnGunExamine); // Frontier
        SubscribeLocalEvent<AutoShootGunComponent, PowerChangedEvent>(OnPowerChange); // Frontier
        SubscribeLocalEvent<AutoShootGunComponent, AnchorStateChangedEvent>(OnAnchorChange); // Frontier
        InitializeTargetAssign();

        _autoShootGunQuery = GetEntityQuery<AutoShootGunComponent>(); // Mono
        _damageableQuery = GetEntityQuery<DamageableComponent>(); // Mono
    }

    private void OnGunStartup(Entity<GunComponent> gun, ref ComponentStartup args) => RefreshModifiers((gun, gun));

    private void OnBallisticPrice(EntityUid uid, BallisticAmmoProviderComponent component, ref PriceCalculationEvent args)
    {
        if (string.IsNullOrEmpty(component.Proto) || component.UnspawnedCount == 0 || component.InfiniteUnspawned) // Mono
            return;

        if (!ProtoManager.TryIndex<EntityPrototype>(component.Proto, out var proto))
        {
            Log.Error($"Unable to find fill prototype for price on {component.Proto} on {ToPrettyString(uid)}");
            return;
        }

        // Probably good enough for most.
        var price = _pricing.GetEstimatedPrice(proto);
        args.Price += price * component.UnspawnedCount;
    }

    public override void Shoot(EntityUid gunUid, GunComponent gun, List<(EntityUid? Entity, IShootable Shootable)> ammo,
        EntityCoordinates fromCoordinates, EntityCoordinates toCoordinates, out bool userImpulse, EntityUid? user = null, bool throwItems = false)
    {
        userImpulse = true;

        if (user != null)
        {
            var selfEvent = new SelfBeforeGunShotEvent(user.Value, (gunUid, gun), ammo);
            RaiseLocalEvent(user.Value, selfEvent);
            if (selfEvent.Cancelled)
            {
                userImpulse = false;
                return;
            }
        }

        var fromMap = TransformSystem.ToMapCoordinates(fromCoordinates);
        // Mono Start
        var aim = TransformSystem.ToMapCoordinates(toCoordinates);
        var toMap = aim.Position;
        var zShot = throwItems || gun.PhaseProjectiles || HasComp<FireControllableComponent>(gunUid)
            ? null
            : TryComp<NPCRangedCombatComponent>(user, out var ranged) && ranged.DeckGun == gunUid &&
              ranged.DeckShot is { } shot && shot.Aim == aim.Position && shot.Origin == fromMap.Position
                ? shot
                : _serverProjectiles.PlanZShot(user, fromMap, aim);
        // Mono End
        var mapDirection = toMap - fromMap.Position;
        var mapAngle = mapDirection.ToAngle();

        // If applicable, this ensures the projectile is parented to grid on spawn, instead of the map.
        // get gun's fromEnt-relative velocity
        // Mono Start
        var fromEnt = GetProjectileOrigin(gunUid, fromCoordinates, fromMap, out var gunVelocity);
        var predicted = !throwItems && user is { } shooter && HasComp<ActorComponent>(shooter) &&
                        !HasComp<FireControllableComponent>(gunUid) && CanPredictGun(shooter, (gunUid, gun));
        var random = predicted ? ShotRandom(gunUid) : default;
        // Mono End

        // I must be high because this was getting tripped even when true.
        // DebugTools.Assert(direction != Vector2.Zero);
        var shotProjectiles = new List<EntityUid>(ammo.Count);
        byte muzzleProfile = 0;
        if (!throwItems)
            _shotVisuals.ResolveShot(gunUid, out muzzleProfile);

        var offset = -1f; // Mono
        foreach (var (ent, shootable) in ammo)
        {
            offset = offset == -1f ? 0f : offset + 1f / ammo.Count;
            // Mono - move into foreach
            var angle = GetRecoilAngle((gunUid, gun), mapDirection.ToAngle(), predicted, ref random); // Mono
            // Update shot based on the recoil
            toMap = fromMap.Position + angle.ToVec() * mapDirection.Length();
            mapDirection = toMap - fromMap.Position;

            // pneumatic cannon doesn't shoot bullets it just throws them, ignore ammo handling
            if (throwItems && ent != null)
            {
                ShootOrThrow(ent.Value, mapDirection, gunVelocity, gun, gunUid, user, offset);
                continue;
            }

            switch (shootable)
            {
                // Cartridge shoots something else
                case CartridgeAmmoComponent cartridge:
                    if (!cartridge.Spent)
                    {
                        var uid = SpawnAttachedTo(cartridge.Prototype, fromEnt);
                        // Mono - check for muzzle flash of gun
                        var muzzleFlash = cartridge.MuzzleFlash;
                        if (gun.MuzzleFlash != null)
                            muzzleFlash = gun.MuzzleFlash;
                        CreateAndFireProjectiles(uid, offset, muzzleFlash, cartridge.SoundGunshot);

                        RaiseLocalEvent(ent!.Value, new AmmoShotEvent()
                        {
                            FiredProjectiles = shotProjectiles,
                            User = user,
                        });

                        SetCartridgeSpent(ent.Value, cartridge, true);

                        if (cartridge.DeleteOnSpawn)
                            Del(ent.Value);
                    }
                    else
                    {
                        userImpulse = false;
                        Audio.PlayPredicted(gun.SoundEmpty, gunUid, user);
                    }

                    // Something like ballistic might want to leave it in the container still
                    if (!cartridge.DeleteOnSpawn && !Containers.IsEntityInContainer(ent!.Value))
                        EjectCartridge(ent.Value, angle, false); //Mono: false: prevents shotguns from overlapping ejection sound

                    Dirty(ent!.Value, cartridge);
                    break;
                // Ammo shoots itself
                case AmmoComponent newAmmo:
                    if (ent == null)
                        break;
                    // Mono - check for muzzle flash of gun
                    var newMuzzleFlash = newAmmo.MuzzleFlash;
                    if (gun.MuzzleFlash != null)
                        newMuzzleFlash = gun.MuzzleFlash;
                    CreateAndFireProjectiles(ent.Value, offset, newMuzzleFlash);

                    break;

                case HitscanAmmoComponent hitscanammo:
                    if (ent == null)
                        break;
                    CreateAndFireProjectiles(ent.Value, offset);

                    Del(ent);
                    break;

                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        // Mono Start
        if (user is { } firingUser && shotProjectiles.Count > 0)
        {
            var fired = new ArmorGunFiredEvent();
            RaiseLocalEvent(firingUser, ref fired);
        }
        // Mono End

        RaiseLocalEvent(gunUid, new AmmoShotEvent()
        {
            FiredProjectiles = shotProjectiles,
            User = user,
        });

        void CreateAndFireProjectiles(EntityUid ammoEnt, float offset = 0f, EntProtoId? muzzle = null, SoundSpecifier? sound = null)
        {
            if (TryComp<ProjectileSpreadComponent>(ammoEnt, out var ammoSpreadComp))
            {
                // Mono Start
                var spread = GetPelletSpread(gunUid, ammoSpreadComp);
                var buckshot = IsBuckshot(ammoEnt);
                for (var i = 0; i < ammoSpreadComp.Count; i++)
                {
                    var pellet = i == 0 ? ammoEnt : SpawnAttachedTo(ammoSpreadComp.Proto, fromEnt);
                    var angle = PelletAngle(mapAngle, spread, i, ammoSpreadComp.Count);
                    var pelletVisual = buckshot ? (i == 0 || i == ammoSpreadComp.Count / 2 || i == ammoSpreadComp.Count - 1 ? WH40KPelletVisual.Tracer : WH40KPelletVisual.Plain) : WH40KPelletVisual.Default;
                    ShootOrThrow(pellet, angle.ToVec(), gunVelocity, gun, gunUid, user, offset, fromCoordinates, pelletVisual, ammoEnt, zShot);
                    shotProjectiles.Add(pellet);
                }
                // Mono End
            }
            else
            {
                ShootOrThrow(ammoEnt, mapDirection, gunVelocity, gun, gunUid, user, offset, fromCoordinates, zShot: zShot, predicted: predicted);
                shotProjectiles.Add(ammoEnt);
            }
            MuzzleFlash(gunUid, muzzle, mapDirection.ToAngle(), user);
            var shotSound = sound ?? gun.SoundGunshotModified;
            if (HasComp<FireControllableComponent>(gunUid))
                Audio.PlayPvs(shotSound, gunUid);
            else
                PlayGunshot(gunUid, user, fromMap, shotSound, muzzleProfile, ammoSpreadComp != null);
            _expeditions.HearShot(user, fromMap, shotSound);
        }
    }

    private bool IsBuckshot(EntityUid projectile)
    {
        return _projectileQuery.TryComp(projectile, out var round) && round.Damage.DamageDict.ContainsKey("Piercing") &&
               TryComp<TracerComponent>(projectile, out var tracer) && tracer.Color == Color.White &&
               !HasComp<ShipWeaponProjectileComponent>(projectile) && !HasComp<ExplosiveComponent>(projectile);
    }

    private void ShootOrThrow(EntityUid uid, Vector2 mapDirection, Vector2 gunVelocity, GunComponent gun, EntityUid gunUid, EntityUid? user,
                              float offset = 0f, EntityCoordinates? fromCoordinates = null, WH40KPelletVisual pelletVisual = WH40KPelletVisual.Default, EntityUid? spreadSource = null,
                              SharedProjectileSystem.ZShot? zShot = null, bool predicted = false)
    // Mono End
    {
        if (gun.Target is { } target && !TerminatingOrDeleted(target))
        {
            var targeted = EnsureComp<TargetedProjectileComponent>(uid);
            targeted.Target = target;
            Dirty(uid, targeted);
        }

        // mono
        var damageModifier = new GunDamageModifierEvent(gun.DamageModifier);
        RaiseLocalEvent(gunUid, ref damageModifier);

        if (HasComp<HitscanAmmoComponent>(uid))
        {
            if (_hitscanDamageQuery.TryComp(uid, out var hitscanDamageComp))
                hitscanDamageComp.Damage *= damageModifier.Modifier;

            ShootHitscan(
                uid,
                fromCoordinates,
                mapDirection,
                gunUid,
                user,
                // Mono Start
                gun.Target,
                zShot is { } plan ? Projectiles.GetZShotDestination(plan, mapDirection) : null,
                predicted);
                // Mono End

            return;
        }

        // Do a throw
        if (!_projectileQuery.TryComp(uid, out var projectileComp))
        {
            RemoveShootable(uid);
            // TODO: Someone can probably yeet this a billion miles so need to pre-validate input somewhere up the call stack.
            ThrowingSystem.TryThrow(uid, mapDirection, gun.ProjectileSpeedModified, user);
            return;
        }

        var pelletVisualChanged = projectileComp.PelletVisual != pelletVisual;
        projectileComp.PelletVisual = pelletVisual;
        projectileComp.SpreadSource = spreadSource;
        projectileComp.Damage *= damageModifier.Modifier;
        if (TryComp<ItemRarityStatsComponent>(gunUid, out var rarityStats) && rarityStats.Applied)
            projectileComp.ArmorPenetration = ItemRarityStatMath.CombineArmorPenetration(
                projectileComp.ArmorPenetration, rarityStats.EffectiveWeaponArmorPenetration);

        ShootProjectile(uid,
            mapDirection,
            gunVelocity,
            gunUid,
            user,
            gun.ProjectileSpeedModified,
            offset); // Mono - add offset
        if (pelletVisualChanged)
            Dirty(uid, projectileComp);

        // Mono Start
        if (zShot is { } shot)
            _serverProjectiles.ArmZShot((uid, projectileComp), shot);

        if (gun.PhaseProjectiles && HasComp<FireControllableComponent>(gunUid))
            EnsureComp<ProjectileGridPhaseComponent>(uid);
        // Mono End
    }

    protected override void Popup(string message, EntityUid? uid, EntityUid? user) { }

    protected override void CreateEffect(EntityUid gunUid, MuzzleFlashEvent message, EntityUid? user = null)
    {
        if (!message.IsBallistic && IsEnergyMuzzle(message.Prototype))
        {
            var gunCoordinates = _transform.GetMapCoordinates(gunUid);
            var muzzleCoordinates = new MapCoordinates(
                gunCoordinates.Position + message.Angle.ToVec() * 0.35f,
                gunCoordinates.MapId);
            _particles.Spawn(
                muzzleCoordinates,
                "HrtMuzzleFlashEnergy",
                parameters: new ParticleSpawnParameters(EmitAngle: message.Angle),
                rateLimitSource: gunUid,
                cooldown: TimeSpan.FromMilliseconds(65));
        }

        var filter = Filter.Pvs(gunUid, message.IsBallistic ? 1f : 0.6f, EntityManager);

        // A fire control operator does not predict the server-side mounted shot.
        if ((!message.IsBallistic || !HasComp<FireControllableComponent>(gunUid)) &&
            TryComp<ActorComponent>(user, out var actor))
            filter.RemovePlayer(actor.PlayerSession);

        RaiseNetworkEvent(message, filter);
    }

    private static bool IsEnergyMuzzle(string prototype)
    {
        return prototype.Contains("laser", StringComparison.OrdinalIgnoreCase) ||
               prototype.Contains("plasma", StringComparison.OrdinalIgnoreCase) ||
               prototype.Contains("energy", StringComparison.OrdinalIgnoreCase) ||
               prototype.Contains("omni", StringComparison.OrdinalIgnoreCase) ||
               prototype.Contains("disabler", StringComparison.OrdinalIgnoreCase) ||
               prototype.Contains("taser", StringComparison.OrdinalIgnoreCase) ||
               prototype.Contains("ion", StringComparison.OrdinalIgnoreCase) ||
               prototype.Contains("xray", StringComparison.OrdinalIgnoreCase);
    }

    public override void PlayImpactSound(EntityUid otherEntity, DamageSpecifier? modifiedDamage, SoundSpecifier? weaponSound, bool forceWeaponSound, Robust.Shared.Player.Filter? filter = null, Entity<ProjectileComponent, PhysicsComponent>? projectile = null)
    {
        DebugTools.Assert(!Deleted(otherEntity), "Impact sound entity was deleted");

        filter ??= Filter.Pvs(otherEntity, entityManager: EntityManager);

        // Like projectiles and melee,
        // 1. Entity specific sound
        // 2. Ammo's sound
        // 3. Nothing
        var playedSound = false;

        if (!forceWeaponSound && modifiedDamage != null && modifiedDamage.GetTotal() > 0 && TryComp<RangedDamageSoundComponent>(otherEntity, out var rangedSound))
        {
            var type = SharedMeleeWeaponSystem.GetHighestDamageSound(modifiedDamage, ProtoManager);

            if (type != null && rangedSound.SoundTypes?.TryGetValue(type, out var damageSoundType) == true)
            {
                Audio.PlayPvs(damageSoundType, otherEntity, AudioParams.Default.WithVariation(DamagePitchVariation));
                playedSound = true;
            }
            else if (type != null && rangedSound.SoundGroups?.TryGetValue(type, out var damageSoundGroup) == true)
            {
                Audio.PlayPvs(damageSoundGroup, otherEntity, AudioParams.Default.WithVariation(DamagePitchVariation));
                playedSound = true;
            }
        }

        if (!playedSound && weaponSound != null)
        {
            Audio.PlayPvs(weaponSound, otherEntity);
        }
    }
}
