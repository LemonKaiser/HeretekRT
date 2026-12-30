using Content.Shared._WH40K.ItemRarity;
using Content.Shared.Damage;
using Content.Shared._WH40K.ItemRarity.Components;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared._Crescent.ShipShields;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Shared.Weapons.Hitscan.Systems;

public sealed partial class HitscanBasicDamageSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HitscanBasicDamageComponent, HitscanRaycastFiredEvent>(OnHitscanHit, after: [ typeof(HitscanReflectSystem) ]);
    }

    private void OnHitscanHit(Entity<HitscanBasicDamageComponent> ent, ref HitscanRaycastFiredEvent args)
    {
        if (args.Canceled) // Mono
            return;

        var dmg = ent.Comp.Damage * _damage.UniversalHitscanDamageModifier;

        var weaponDamageMultiplier = 1f;
        var weaponArmorPenetration = 0f;
        if (TryComp<ItemRarityStatsComponent>(args.Gun, out var rarityStats) && rarityStats.Applied)
        {
            weaponDamageMultiplier = rarityStats.EffectiveWeaponDamageMultiplier;
            weaponArmorPenetration = rarityStats.EffectiveWeaponArmorPenetration;
        }

        dmg *= weaponDamageMultiplier;

        var sourceCoordinates = _transform.ToMapCoordinates(args.FromCoordinates);
        var impactCoordinates = new MapCoordinates(
            sourceCoordinates.Position + args.ShotDirection * args.DistanceTried,
            sourceCoordinates.MapId);

        foreach (var hitEntity in args.HitEntities) // Mono edit
        {
            var modify = new HitscanDamageModifyEvent(hitEntity, new DamageSpecifier(dmg),
                ItemRarityStatMath.CombineArmorPenetration(ent.Comp.ArmorPenetration, weaponArmorPenetration));
            RaiseLocalEvent(ent, ref modify);

            if(TryComp<ShipShieldComponent>(hitEntity, out var shield)){ //Mono start - separate shield damage logic
                if (shield.Source is { } source)
                {
                    var spawned = CompOrNull<HitscanSpawnEntityComponent>(ent.Owner)?.SpawnedEntity; // Mono
                    var ev = new ShieldDeflectedHitscanEvent(modify.Damage, args.FromCoordinates, args.ShotDirection * args.DistanceTried, spawned); // Mono
                    RaiseLocalEvent(source, ref ev); // raise on emitter, not shield itself cause our damage logic is there
                    continue;
                }
            } // Mono end

            var damageDealt = _damage.TryChangeDamage(hitEntity,
                modify.Damage,
                origin: args.Shooter ?? args.Gun,
                tool: args.Gun,
                impactDirection: args.ShotDirection,
                armorPenetration: modify.ArmorPenetration,
                ignoreResistances: ent.Comp.IgnoreResistances,
                impactCoordinates: impactCoordinates); // Mono - AP

            if (damageDealt == null)
                continue;

            var damageEvent = new HitscanDamageDealtEvent
            {
                Target = hitEntity, // Mono
                DamageDealt = damageDealt,
            };

            RaiseLocalEvent(ent, ref damageEvent);
        }
    }
}
