using Content.Server.Atmos.EntitySystems;
using Content.Server.Parallax;
using Content.Shared._DV.Planet;
using Content.Shared._Mono.PlanetMap;
using Content.Shared.Light.Components;
using Content.Shared.Parallax.Biomes;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._DV.Planet;

public sealed partial class PlanetSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private BiomeSystem _biome = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedMapSystem _map = default!;

    private readonly List<(Vector2i, Tile)> _setTiles = new();

    /// <summary>
    /// Spawn a planet map from a planet prototype.
    /// </summary>
    public EntityUid SpawnPlanet(ProtoId<PlanetPrototype> id, bool runMapInit = true)
    {
        var planet = _proto.Index(id);

        var map = _map.CreateMap(out _, runMapInit: runMapInit);
        _biome.EnsurePlanet(map, _proto.Index(planet.Biome), mapLight: planet.MapLight);

        var cycle = Comp<LightCycleComponent>(map);
        if (!planet.LightCycleEnabled)
        {
            cycle.Enabled = false;
            cycle.InitialOffset = false;
            Dirty(map, cycle);
            RemComp<SunShadowCycleComponent>(map);
        }
        else if (planet.DayDuration is { } dayDuration && planet.NightDuration is { } nightDuration)
        {
            cycle.DayDuration = dayDuration;
            cycle.NightDuration = nightDuration;
            cycle.Duration = dayDuration + nightDuration;
            Dirty(map, cycle);
        }

        // add each marker layer
        var biome = Comp<BiomeComponent>(map);
        foreach (var layer in planet.BiomeMarkerLayers)
        {
            _biome.AddMarkerLayer(map, biome, layer);
        }

        if (planet.AddedComponents is {} added)
            EntityManager.AddComponents(map, added);

        // Mono - world border
        if (planet.BorderRadius is { } borderRadius)
        {
            var border = EnsureComp<PlanetMapBorderComponent>(map);
            border.Radius = borderRadius;
            border.Offset = planet.BorderOffset;
            Dirty(map, border);
        }

        _atmos.SetMapAtmosphere(map, false, planet.Atmosphere);

        _meta.SetEntityName(map, Loc.GetString(planet.MapName));

        return map;
    }

    /// <summary>
    /// Spawns an initialized planet map from a planet prototype and loads a grid onto it.
    /// Optional grid configuration runs before biome reservation and map initialization.
    /// Returns the map entity if loading succeeded.
    /// </summary>
    public EntityUid? LoadPlanet(ProtoId<PlanetPrototype> id, ResPath path,
        Action<Entity<MapGridComponent>>? configureGrid = null)
    {
        var map = SpawnPlanet(id, runMapInit: false);
        var mapId = Comp<MapComponent>(map).MapId;
        if (!_mapLoader.TryLoadGrid(mapId, path, out var grid))
        {
            Log.Error($"Failed to load planet grid {path} for planet {id}!");
            Del(map);
            return null;
        }

        configureGrid?.Invoke(grid.Value);

        // don't want rocks spawning inside the base
        _setTiles.Clear();
        // An authored planet grid can be offset to centre it within the playable surface.
        // Reserve its map-space bounds, otherwise biome features may spawn beneath that grid.
        var aabb = Comp<MapGridComponent>(grid.Value).LocalAABB
            .Translated(Transform(grid.Value).LocalPosition);
        _biome.ReserveTiles(map, aabb.Enlarged(0.2f), _setTiles);

        _map.InitializeMap(map);
        return map;
    }
}
