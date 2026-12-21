using System.Numerics;
using Content.Shared.Maps;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Fauna;

public sealed partial class Wh40kFaunaSpawnerSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private ITileDefinitionManager _tiles = default!;

    private static readonly TimeSpan BlockedRetry = TimeSpan.FromSeconds(5);

    public override void Initialize()
    {
        SubscribeLocalEvent<Wh40kFaunaSpawnerComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<Wh40kFaunaSpawnerComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextSpawn = _timing.CurTime;
    }

    public override void Update(float frameTime)
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<Wh40kFaunaSpawnerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var spawner, out var transform))
        {
            if (now < spawner.NextSpawn || MetaData(uid).EntityLifeStage < EntityLifeStage.MapInitialized)
                continue;

            spawner.LivingMobs.RemoveAll(mob => TerminatingOrDeleted(mob) || _mobs.IsDead(mob));
            if (spawner.LivingMobs.Count < spawner.Population)
                FillPopulation(spawner, transform.Coordinates);

            spawner.NextSpawn = now + (spawner.LivingMobs.Count == 0
                ? BlockedRetry
                : spawner.RespawnInterval);
        }
    }

    private void FillPopulation(Wh40kFaunaSpawnerComponent spawner, EntityCoordinates origin)
    {
        // Search outwards from the marker and use each tile at most once in this refill.
        for (var radius = 0; radius <= spawner.SpawnRadius; radius++)
        {
            for (var x = -radius; x <= radius; x++)
            for (var y = -radius; y <= radius; y++)
            {
                if (Math.Max(Math.Abs(x), Math.Abs(y)) != radius)
                    continue;

                var location = origin.Offset(new Vector2(x, y));
                if (!_turf.TryGetTileRef(location, out var tile) || tile.Value.Tile.IsEmpty ||
                    (spawner.AllowedTiles.Count > 0 && !spawner.AllowedTiles.Contains(_tiles[tile.Value.Tile.TypeId].ID)) ||
                    _turf.IsTileBlocked(tile.Value, CollisionGroup.MobMask))
                    continue;

                spawner.LivingMobs.Add(SpawnAtPosition(spawner.Mob, location));
                if (spawner.LivingMobs.Count >= spawner.Population)
                    return;
            }
        }
    }
}
