using Content.Shared._Crescent.ShipShields;
using Content.Shared.Damage;
using Content.Shared.Explosion.EntitySystems;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Robust.Shared.Network;

namespace Content.Shared.Weapons.Hitscan.Systems;

public sealed partial class HitscanSpawnEntitySystem : EntitySystem
{
    [Dependency] private SharedExplosionSystem _explosion = default!;
    [Dependency] private INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HitscanSpawnEntityComponent, HitscanRaycastFiredEvent>(OnHitscanHit, after: [ typeof(HitscanReflectSystem) ]);
    }

    private void OnHitscanHit(Entity<HitscanSpawnEntityComponent> ent, ref HitscanRaycastFiredEvent args)
    {
        if (args.Canceled)
            return;

        if (_net.IsClient)
            return;

        foreach (var hitEntity in args.HitEntities)
        {
            if (TryComp<ShipShieldComponent>(hitEntity, out var shield))
            {
                if (shield.Source is { } source)
                {
                    var shieldHit = new ShieldDeflectedHitscanExplosionEvent(ent.Comp.SpawnedEntity);
                    RaiseLocalEvent(source, ref shieldHit);
                }

                // Shield coordinates can point at the ship's center.
                continue;
            }

            SpawnAttachedTo(ent.Comp.SpawnedEntity, Transform(hitEntity).Coordinates);
        }
    }
}
