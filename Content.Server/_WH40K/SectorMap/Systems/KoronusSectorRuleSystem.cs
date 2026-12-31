using System.Numerics;
using System.Linq;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Events;
using Content.Server.GameTicking.Rules;
using Content.Server.RoundEnd;
using Content.Server._NF.Shuttles.Components;
using Content.Server._NF.Shuttles.Systems;
using Content.Server.Shuttles.Components;
using Content.Server.Station.Systems;
using Content.Server._WH40K.OperationalDomain;
using Content.Server._WH40K.Bosses;
using Content.Server._WH40K.Activities;
using Content.Shared._Mono.Sector.Components;
using Content.Shared._WH40K.SectorMap;
using Content.Server._WH40K.SectorMap.Components;
using Content.Server._WH40K.VendingMachines.Components;
using Content.Shared._Mono.Ships.Components;
using Content.Shared._NF.Shipyard.Components;
using Content.Shared._WH40K.OperationalDomain.Components;
using Content.Shared._WH40K.SectorMap.BUI;
using Content.Shared._WH40K.SectorMap.Components;
using Content.Shared._WH40K.SectorMap.Prototypes;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Localizations;
using Content.Shared.Maps;
using Content.Shared.Parallax;
using Content.Shared.Tiles;
using Robust.Server.GameObjects;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.SectorMap.Systems;

/// <summary>
/// Replaces the round's main map with Footfall and preloads every configured remote system on a paused map.
/// </summary>
public sealed partial class KoronusSectorRuleSystem : GameRuleSystem<KoronusSectorRuleComponent>
{
    private const int AngularPlacementAttempts = 360;
    private const float ObjectPlacementPadding = 300f;
    private static readonly TimeSpan MapPreloadInterval = TimeSpan.FromMilliseconds(250);

    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private MapSystem _maps = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private LocalizedEntityNameSystem _displayNames = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationSystem _stations = default!;
    [Dependency] private KoronusPlanetarySystem _planetary = default!;
    [Dependency] private KoronusAsteroidFieldSystem _asteroidFields = default!;
    [Dependency] private OperationalDomainSystem _operationalDomains = default!;
    [Dependency] private ForceAnchorSystem _forceAnchor = default!;
    [Dependency] private KoronusInfrastructureSystem _infrastructure = default!;
    [Dependency] private KoronusStationPropertySystem _stationProperty = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private Wh40kBossSpawnSystem _bossSpawns = default!;
    [Dependency] private KoronusActivityDirectorSystem _activities = default!;
    [Dependency] private KoronusWarpEncounterSystem _warp = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<string, HashSet<string>> _warpAdjacency = new();
    private readonly List<KoronusRoutePrototype> _sectorRoutes = new();
    private readonly Queue<(EntityUid Rule, KoronusSystemPrototype System)> _systemPreloadQueue = new();
    private EntityUid? _pendingPostPreloadRule;
    private TimeSpan _nextMapPreload;

    internal bool CanPreloadMap =>
        _timing.TickRemainder < _timing.TickPeriod && _timing.RealTime >= _nextMapPreload;

    internal void DelayMapPreload()
    {
        // Catch-up ticks can run in the same frame, so give the game loop real time between loads.
        _nextMapPreload = _timing.RealTime + MapPreloadInterval;
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LoadingMapsEvent>(OnLoadingMaps);
        SubscribeLocalEvent<PostGameMapLoad>(OnPostGameMapLoad);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeLocalEvent<KoronusGridSafetyProfileComponent, MapInitEvent>(OnGridSafetyMapInit);
    }

    protected override void Added(EntityUid uid, KoronusSectorRuleComponent component,
        GameRuleComponent gameRule, GameRuleAddedEvent args)
    {
        base.Added(uid, component, gameRule, args);

        foreach (var rule in GameTicker.GetAddedGameRules().ToArray())
        {
            if (!GameTicker.IsGameRuleAllowedInCurrentMode(rule))
                GameTicker.EndGameRule(rule);
        }

        _roundEnd.CancelRoundEndCountdown(checkCooldown: false);
    }

    protected override void Ended(EntityUid uid, KoronusSectorRuleComponent component,
        GameRuleComponent gameRule, GameRuleEndedEvent args)
    {
        base.Ended(uid, component, gameRule, args);
        _warp.ClearEncounters();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        ProcessSystemPreloadQueue();
    }

    /// <summary>
    /// Retrieves a loaded system map for future FTL, boundary and residency systems.
    /// </summary>
    public bool TryGetSystemMap(string systemId, out MapId mapId)
    {
        mapId = MapId.Nullspace;
        if (!TryGetSectorRule(out var rule))
            return false;

        return rule.Comp.SystemMaps.TryGetValue(systemId, out mapId) && _maps.MapExists(mapId);
    }

    public bool HasSector(string sectorId)
        => TryGetSectorRule(out var rule) && rule.Comp.Sector.Id == sectorId;

    public bool IsMapInSector(string sectorId, MapId mapId)
        => TryGetSectorRule(out var rule) && rule.Comp.Sector.Id == sectorId && rule.Comp.SystemMaps.Values.Contains(mapId);

    /// <summary>
    /// Registers a map created by the Koronus bootstrap. Keeping the mutation here makes the runtime
    /// map index usable by other server systems without exposing the rule component for writes.
    /// </summary>
    public void RegisterSystemMap(Entity<KoronusSectorRuleComponent> rule, string systemId, MapId mapId)
    {
        rule.Comp.SystemMaps[systemId] = mapId;
    }

    /// <summary>
    /// Resolves the authored system that owns a loaded runtime map.
    /// </summary>
    public bool TryGetSystemId(MapId mapId, out string systemId)
    {
        if (TryGetSectorRule(out var rule))
        {
            foreach (var (id, loadedMap) in rule.Comp.SystemMaps)
            {
                if (loadedMap == mapId)
                {
                    systemId = id;
                    return true;
                }
            }
        }

        systemId = string.Empty;
        return false;
    }

    /// <summary>
    /// Resolves a preloaded planetary surface map. Surface maps are intentionally kept separate
    /// from orbital system maps so their safety profile can cover the whole landing world.
    /// </summary>
    public bool TryGetSurfaceId(MapId mapId, out string surfaceId)
    {
        if (TryGetSectorRule(out var rule))
        {
            foreach (var (id, loadedMap) in rule.Comp.SurfaceMaps)
            {
                if (loadedMap == mapId)
                {
                    surfaceId = id;
                    return true;
                }
            }
        }

        surfaceId = string.Empty;
        return false;
    }

    /// <summary>
    /// Checks the fixed authored warp graph. Routes are directional unless explicitly marked bidirectional.
    /// </summary>
    public bool HasWarpRoute(string fromSystem, string toSystem)
    {
        if (!TryGetSectorRule(out var rule) || HasComp<EndedGameRuleComponent>(rule))
            return false;

        EnsureTopology(rule.Comp.Sector);
        return _warpAdjacency.TryGetValue(fromSystem, out var destinations) && destinations.Contains(toSystem);
    }

    /// <summary>
    /// Produces only presentation data. Navigation requests are always validated again on the server.
    /// </summary>
    public KoronusSectorInterfaceState GetInterfaceState(MapId currentMap, bool canJump)
    {
        if (!TryGetSectorRule(out var rule))
            return KoronusSectorInterfaceState.Unavailable();
        if (TryGetSystemId(currentMap, out var currentSystem))
            return GetInterfaceState(currentSystem, canJump);
        if (_maps.TryGetMap(currentMap, out var map) &&
            TryComp<KoronusPlanetSurfaceMapComponent>(map.Value, out var surface))
            return GetInterfaceState(surface.SystemId, false);
        return KoronusSectorInterfaceState.Unavailable();
    }

    /// <summary>
    /// Produces presentation data while the shuttle is on the technical FTL map.
    /// <paramref name="currentSystem"/> remains the departure system until arrival completes.
    /// </summary>
    public KoronusSectorInterfaceState GetInterfaceState(
        string currentSystem,
        bool canJump,
        KoronusSectorTravelState? warpTravel = null)
    {
        if (!TryGetSectorRule(out var rule))
            return KoronusSectorInterfaceState.Unavailable();

        EnsureTopology(rule.Comp.Sector);

        var systems = new List<KoronusSectorNodeState>();
        foreach (var system in _prototypes.EnumeratePrototypes<KoronusSystemPrototype>())
        {
            if (system.Sector != rule.Comp.Sector)
                continue;

            var isCurrent = system.ID == currentSystem;
            var available = IsSystemAvailable(rule.Comp, system.ID);
            var reachable = !isCurrent && available && system.Enabled && HasWarpRoute(currentSystem, system.ID);
            systems.Add(new KoronusSectorNodeState(
                system.ID,
                system.DisplayName,
                system.UiPosition,
                system.Enabled && available,
                isCurrent,
                reachable));
        }

        systems.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));

        var routes = new List<KoronusSectorRouteState>();
        foreach (var route in _sectorRoutes)
        {
            var available = IsSystemAvailable(rule.Comp, route.From) &&
                            IsSystemAvailable(rule.Comp, route.To);
            routes.Add(new KoronusSectorRouteState(route.From, route.To,
                KoronusWarpRoutePolicy.GetRouteClass(GetWarpRisk(route.From, route.To)), route.Enabled && available,
                GetWarpTravelTimeMultiplier(route.From, route.To), route.Bidirectional));
        }

        return new KoronusSectorInterfaceState(true, canJump, currentSystem, systems, routes, warpTravel);
    }

    /// <summary>
    /// Resolves an authored multiplier for the FTL travel phase, falling back to the distance between
    /// two systems on the normalized sector map when the route does not override it.
    /// </summary>
    public float GetWarpTravelTimeMultiplier(string originSystem, string destinationSystem)
    {
        _activities.GetRouteModifiers(originSystem, destinationSystem, out _, out var activityMultiplier);
        if (TryGetSectorRule(out var rule))
        {
            EnsureTopology(rule.Comp.Sector);
            foreach (var route in _sectorRoutes)
            {
                var matchesDirection = route.From == originSystem && route.To == destinationSystem;
                var matchesReverseDirection = route.Bidirectional &&
                                             route.From == destinationSystem &&
                                             route.To == originSystem;
                if (!route.Enabled || (!matchesDirection && !matchesReverseDirection))
                    continue;

                if (route.TravelTimeMultiplier is > 0f)
                    return route.TravelTimeMultiplier.Value * activityMultiplier;
            }
        }

        if (!TryGetSystemPrototype(originSystem, out var origin) ||
            !TryGetSystemPrototype(destinationSystem, out var destination))
        {
            return 1.5f * activityMultiplier;
        }

        var distance = Vector2.Distance(origin.UiPosition, destination.UiPosition);
        return Math.Clamp(1.3f + distance * 10f, 1.5f, 4.5f) * activityMultiplier;
    }

    public KoronusWarpRisk GetWarpRisk(string from, string to)
    {
        if (TryGetSectorRule(out var rule))
            EnsureTopology(rule.Comp.Sector);
        var route = _sectorRoutes.FirstOrDefault(candidate => candidate.Enabled &&
            ((candidate.From == from && candidate.To == to) ||
             candidate.Bidirectional && candidate.From == to && candidate.To == from));
        _activities.GetRouteModifiers(from, to, out var modifier, out _);
        return KoronusWarpRoutePolicy.GetRisk(route?.RouteClass ?? "Stable", modifier);
    }

    /// <summary>
    /// Resolves the authored configuration of a loaded Koronus system.
    /// </summary>
    public bool TryGetSystemPrototype(string systemId, out KoronusSystemPrototype system)
    {
        if (_prototypes.TryIndex<KoronusSystemPrototype>(systemId, out var prototype))
        {
            system = prototype;
            return true;
        }

        system = default!;
        return false;
    }

    /// <summary>
    /// Returns the fixed authored angle or the server-selected per-round angle for a randomized
    /// static body. All authoritative position checks go through this method.
    /// </summary>
    public float GetCelestialBodyPositionAngle(
        KoronusSystemPrototype system,
        KoronusCelestialBodyPrototype body)
    {
        if (TryGetSystemMap(system.ID, out var mapId) &&
            _maps.TryGetMap(mapId, out var mapUid) &&
            TryComp<KoronusPlanetarySystemVisualComponent>(mapUid.Value, out var visual) &&
            visual.PositionAngleOverrides.TryGetValue(body.ID, out var angle))
        {
            return angle;
        }

        return body.OrbitPhase;
    }

    private void OnLoadingMaps(LoadingMapsEvent ev)
    {
        if (!TryGetSectorRule(out var rule))
            return;

        var sector = _prototypes.Index(rule.Comp.Sector);

        // DefaultMap is deliberately only Footfall. Every other system receives its own MapId below.
        ev.Maps.Clear();
        ev.Maps.Add(_prototypes.Index<GameMapPrototype>(sector.StartGameMap));

        rule.Comp.WaitingForStartMap = true;
        rule.Comp.SystemMaps.Clear();
        RebuildTopology(rule.Comp.Sector);
    }

    private void OnPostGameMapLoad(PostGameMapLoad ev)
    {
        if (!TryGetSectorRule(out var rule) || !rule.Comp.WaitingForStartMap)
            return;

        var sector = _prototypes.Index(rule.Comp.Sector);
        if (ev.GameMap.ID != sector.StartGameMap)
            return;

        var startSystem = _prototypes.Index(sector.StartSystem);
        RegisterSystemMap(rule, startSystem.ID, ev.Map);
        if (_maps.TryGetMap(ev.Map, out var startMap))
        {
            ConfigureStartSystemGrids(startMap.Value, ev.Grids, startSystem);
            LoadStartSystemAdditionalGrids(ev.Map, startSystem);
            _displayNames.SetName(startMap.Value, startSystem.DisplayName);
            ConfigureSystemMap(startMap.Value, startSystem);
            _asteroidFields.EnsureField(startMap.Value, startSystem);
        }
        else
            Log.Error($"Could not resolve Footfall map {ev.Map} for Koronus boundary setup.");

        rule.Comp.WaitingForStartMap = false;

        // Load remote systems that host playable initial stations immediately so round-start
        // job assignment sees them before SpawnPlayers runs. Stagger all remaining remote
        // systems so round start does not stall the main thread for several seconds.
        _systemPreloadQueue.Clear();
        foreach (var system in _prototypes.EnumeratePrototypes<KoronusSystemPrototype>())
        {
            if (!system.Enabled || system.Sector != rule.Comp.Sector || system.ID == startSystem.ID)
                continue;

            if (system.InitialStation != null && system.InitialStation.gridComponents.Count == 0)
            {
                LoadSystem(rule, system);
                continue;
            }

            _systemPreloadQueue.Enqueue((rule.Owner, system));
        }

        EntityManager.System<KoronusSafetyHazardCleanupSystem>().CleanupHostileNpcs();

        if (_systemPreloadQueue.Count == 0)
        {
            _pendingPostPreloadRule = null;
            _planetary.PreloadSurfaces(rule);
        }
        else
        {
            _pendingPostPreloadRule = rule.Owner;
        }

        DelayMapPreload();
    }

    private void ProcessSystemPreloadQueue()
    {
        if (!CanPreloadMap)
            return;

        while (_systemPreloadQueue.TryDequeue(out var entry))
        {
            if (TerminatingOrDeleted(entry.Rule) ||
                !TryComp<KoronusSectorRuleComponent>(entry.Rule, out var ruleComp))
                continue;

            if (ruleComp.SystemMaps.ContainsKey(entry.System.ID))
                continue;

            LoadSystem((entry.Rule, ruleComp), entry.System);
            DelayMapPreload();
            return;
        }

        if (_pendingPostPreloadRule is not { } pendingRule)
            return;

        _pendingPostPreloadRule = null;
        if (TerminatingOrDeleted(pendingRule) ||
            !TryComp<KoronusSectorRuleComponent>(pendingRule, out var comp))
            return;

        _planetary.PreloadSurfaces((pendingRule, comp));
        EntityManager.System<KoronusSafetyHazardCleanupSystem>().CleanupHostileNpcs();
    }

    private void LoadStartSystemAdditionalGrids(MapId mapId, KoronusSystemPrototype system)
    {
        foreach (var additionalGrid in system.AdditionalGrids)
        {
            if (!_mapLoader.TryLoadGrid(mapId, additionalGrid.MapPath, out var loadedGrid))
            {
                Log.Error($"Failed to load additional grid for start system {system.ID} from {additionalGrid.MapPath}.");
                continue;
            }

            if (additionalGrid.SpawnDistance > 0f)
            {
                var halfDiagonal = GetGridHalfDiagonal(loadedGrid.Value.Comp);
                var position = GetSafeGridSpawnPosition(system, additionalGrid.SpawnDistance, halfDiagonal);
                _transform.SetCoordinates(loadedGrid.Value.Owner, new EntityCoordinates(_maps.GetMap(mapId), position));
            }

            _displayNames.SetName(loadedGrid.Value.Owner, GetGridNameKey(system, additionalGrid.DisplayName));
            ConfigureAdditionalGrid(loadedGrid.Value.Owner, additionalGrid);
        }
    }

    internal void LoadSystem(Entity<KoronusSectorRuleComponent> rule, KoronusSystemPrototype system)
    {
        var deferMapInit = system.InitialStation is { gridComponents.Count: > 0 };
        var mapUid = _maps.CreateMap(out var mapId, runMapInit: !deferMapInit);
        var options = DeserializationOptions.Default with
        {
            InitializeMaps = !deferMapInit,
            PauseMaps = true,
        };

        Entity<MapGridComponent>? grid = null;
        if (system.InitialGridPath != null)
        {
            // Some facilities are authored with a map root and loose entities around the grid.
            var loadOptions = new MapLoadOptions { MergeMap = mapId, DeserializationOptions = options };
            if (!_mapLoader.TryLoadGeneric(system.InitialGridPath.Value, out var loaded, loadOptions) ||
                loaded.Grids.Count != 1)
            {
                if (loaded != null)
                    _mapLoader.Delete(loaded);
                QueueDel(mapUid);
                Log.Error($"Failed to load Koronus system {system.ID} from {system.InitialGridPath}.");
                return;
            }

            grid = loaded.Grids.Single();

            if (system.InitialGridSpawnDistance > 0f)
            {
                var halfDiagonal = GetGridHalfDiagonal(grid.Value.Comp);
                var position = GetSafeInitialGridSpawnPosition(system, halfDiagonal);
                var offset = position - Transform(grid.Value.Owner).LocalPosition;
                _transform.SetCoordinates(grid.Value.Owner, new EntityCoordinates(mapUid, position));

                foreach (var uid in loaded.Entities)
                {
                    if (Exists(uid) && uid != grid.Value.Owner && TryComp(uid, out TransformComponent? xform) && xform.ParentUid == mapUid)
                        _transform.SetLocalPosition(uid, xform.LocalPosition + offset, xform);
                }
            }
        }

        _displayNames.SetName(mapUid, system.DisplayName);
        if (grid is { } initialGrid)
        {
            var name = GetGridNameKey(system, system.InitialGridDisplayName);
            if (system.InitialStation is { } station)
            {
                var stationUid = _stations.InitializeNewStation(station, [initialGrid.Owner], KoronusLocalization.GetString(name));
                _displayNames.SetName(stationUid, name);
            }

            if (deferMapInit)
                _maps.InitializeMap(mapId);

            ConfigureInitialGrid(initialGrid.Owner, system);
            _displayNames.SetName(initialGrid.Owner, name);

            if (HasComp<StrategicOutpostComponent>(initialGrid.Owner))
                EnsureComp<FTLBeaconComponent>(initialGrid.Owner);
        }
        else if (deferMapInit)
        {
            _maps.InitializeMap(mapId);
        }

        var additionalOptions = options with { InitializeMaps = true };
        foreach (var additionalGrid in system.AdditionalGrids)
        {
            if (!_mapLoader.TryLoadGrid(mapId, additionalGrid.MapPath, out var loadedGrid, additionalOptions))
            {
                QueueDel(mapUid);
                Log.Error($"Failed to load additional grid for Koronus system {system.ID} from {additionalGrid.MapPath}.");
                return;
            }

            if (additionalGrid.SpawnDistance > 0f)
            {
                var halfDiagonal = GetGridHalfDiagonal(loadedGrid.Value.Comp);
                var position = GetSafeGridSpawnPosition(system, additionalGrid.SpawnDistance, halfDiagonal);
                _transform.SetCoordinates(loadedGrid.Value.Owner, new EntityCoordinates(mapUid, position));
            }

            _displayNames.SetName(loadedGrid.Value.Owner, GetGridNameKey(system, additionalGrid.DisplayName));
            ConfigureAdditionalGrid(loadedGrid.Value.Owner, additionalGrid);
        }
        ConfigureSystemMap(mapUid, system);
        _maps.SetPaused(mapId, system.PauseWhenEmpty);
        RegisterSystemMap(rule, system.ID, mapId);
        _asteroidFields.EnsureField(mapUid, system);
    }

    internal static Vector2 GetInitialGridSpawnPosition(KoronusSystemPrototype system, Angle angle)
    {
        var distance = Math.Max(0f, system.InitialGridSpawnDistance);
        return system.NavigationCenter + angle.ToWorldVec() * distance;
    }

    private void ConfigureStartSystemGrids(
        EntityUid mapUid,
        IReadOnlyList<EntityUid> grids,
        KoronusSystemPrototype system)
    {
        var loadedGrids = new List<(EntityUid Grid, Vector2 Position)>();
        foreach (var grid in grids)
        {
            if (TerminatingOrDeleted(grid) || Transform(grid).MapID == MapId.Nullspace)
                continue;

            loadedGrids.Add((grid, _transform.GetWorldPosition(Transform(grid))));
        }

        if (loadedGrids.Count == 0)
            return;

        if (system.InitialGridSpawnDistance > 0f)
        {
            var facilityRadius = 0f;
            foreach (var (grid, position) in loadedGrids)
            {
                if (!TryComp<MapGridComponent>(grid, out var mapGrid))
                    continue;

                facilityRadius = MathF.Max(
                    facilityRadius,
                    Vector2.Distance(loadedGrids[0].Position, position) + GetGridHalfDiagonal(mapGrid));
            }

            var destination = GetSafeInitialGridSpawnPosition(system, facilityRadius);
            var translation = destination - loadedGrids[0].Position;
            foreach (var (grid, position) in loadedGrids)
                _transform.SetCoordinates(grid, new EntityCoordinates(mapUid, position + translation));
        }

        var gridName = GetGridNameKey(system, system.InitialGridDisplayName);
        var renamedStations = new HashSet<EntityUid>();
        foreach (var (grid, _) in loadedGrids)
        {
            if (_stations.GetOwningStation(grid) is { } station && renamedStations.Add(station))
            {
                _stations.RenameStation(station, KoronusLocalization.GetString(gridName), false);
                _displayNames.SetName(station, gridName);
            }
            _displayNames.SetName(grid, gridName);

            TryMarkKoronusBootstrapVesselDomain(grid);
            ConfigureInitialGrid(grid, system);
        }
    }

    /// <summary>
    /// The Koronus start-map bootstrap is the only map-loading path allowed to promote an authored
    /// starting ship. A normal shuttle is intentionally ignored unless it has an explicit vessel
    /// marker or one of the existing ship ownership markers.
    /// </summary>
    internal bool TryMarkKoronusBootstrapVesselDomain(EntityUid grid)
    {
        if (_stations.GetOwningStation(grid) != null ||
            (!HasComp<OperationalDomainVesselComponent>(grid) &&
             !HasComp<VesselComponent>(grid) &&
             !HasComp<ShipOwnershipComponent>(grid)))
        {
            return false;
        }

        return _operationalDomains.TryMarkVesselDomain(grid);
    }

    /// <summary>
    /// Applies protection only to authored facility grids. Procedural terrain and generated
    /// asteroid content are loaded through different paths and never enter this method.
    /// </summary>
    private void ConfigureInitialGrid(EntityUid grid, KoronusSystemPrototype system)
    {
        if (system.AutoRestockInitialGrid)
            EnsureComp<AutoVendingRestockComponent>(grid);

        ConfigureGrid(
            grid,
            system.InitialGridSafetyProfile,
            system.InitialGridSafetyRadius);
    }

    private void ConfigureAdditionalGrid(EntityUid grid, KoronusAdditionalGridDefinition additionalGrid)
    {
        if (additionalGrid.AutoRestock)
            EnsureComp<AutoVendingRestockComponent>(grid);

        ConfigureGrid(
            grid,
            additionalGrid.SafetyProfile,
            additionalGrid.SafetyRadius);
    }

    private void ConfigureGrid(
        EntityUid grid,
        ProtoId<KoronusSafetyProfilePrototype>? safetyProfile,
        float safetyRadius)
    {
        if (safetyProfile is not { } profile)
            return;

        var localSafety = EnsureComp<KoronusGridSafetyProfileComponent>(grid);
        localSafety.Profile = profile;
        ApplyStationProtection(grid, _prototypes.Index(profile).Station);

        if (safetyRadius > 0f)
        {
            var zone = EnsureComp<KoronusSafetyZoneComponent>(grid);
            zone.Profile = profile;
            zone.Radius = safetyRadius;
            zone.ShowBoundary = true;
            Dirty(grid, zone);
        }
    }

    private void OnGridSafetyMapInit(Entity<KoronusGridSafetyProfileComponent> ent, ref MapInitEvent args)
    {
        // Runtime configuration assigns the profile after adding the component.
        if (string.IsNullOrEmpty(ent.Comp.Profile.Id))
            return;

        ApplyStationProtection(ent.Owner, _prototypes.Index(ent.Comp.Profile).Station);
    }

    private void ApplyStationProtection(EntityUid grid, KoronusStationProtectionDefinition station)
    {
        if (!HasComp<MapGridComponent>(grid))
            return;

        if (station.ProtectStation)
        {
            EnsureComp<KoronusProtectedFacilityComponent>(grid);
            var protectedGrid = EnsureComp<ProtectedGridComponent>(grid);
            protectedGrid.PreventFloorRemoval = true;
            protectedGrid.PreventFloorPlacement = true;
            protectedGrid.PreventRCDUse = true;
            protectedGrid.PreventEmpEvents = true;
            protectedGrid.PreventExplosions = true;
            protectedGrid.PreventArtifactTriggers = station.BlockArtifactTriggers;
        }

        if (station.ProtectProperty)
            _stationProperty.ProtectGrid(grid);

        if (station.LockInfrastructureControls)
            _infrastructure.ProtectGrid(grid);

        if (station.AnchorGrid)
        {
            EnsureComp<ForceAnchorComponent>(grid);
            _forceAnchor.EnsureGridAnchored(grid);
        }
    }

    private static string GetGridNameKey(KoronusSystemPrototype system, string? gridDisplayName) =>
        string.IsNullOrWhiteSpace(gridDisplayName) ? system.DisplayName : gridDisplayName;

    private Vector2 GetSafeInitialGridSpawnPosition(KoronusSystemPrototype system, float facilityRadius)
    {
        return GetSafeGridSpawnPosition(system, system.InitialGridSpawnDistance, facilityRadius);
    }

    private Vector2 GetSafeGridSpawnPosition(
        KoronusSystemPrototype system,
        float spawnDistance,
        float facilityRadius)
    {
        var startingAngle = _random.NextFloat(0f, 360f);
        for (var attempt = 0; attempt < AngularPlacementAttempts; attempt++)
        {
            var angle = (startingAngle + attempt) % 360f;
            var position = system.NavigationCenter + Angle.FromDegrees(angle).ToWorldVec() * Math.Max(0f, spawnDistance);
            if (IsInitialGridPositionClear(system, position, facilityRadius))
                return position;
        }

        Log.Warning($"No collision-free authored-grid angle was found in system {system.ID}; using the random fallback.");
        return system.NavigationCenter + Angle.FromDegrees(startingAngle).ToWorldVec() * Math.Max(0f, spawnDistance);
    }

    private bool IsInitialGridPositionClear(
        KoronusSystemPrototype system,
        Vector2 position,
        float facilityRadius,
        bool includeRandomBodies = false)
    {
        foreach (var body in _prototypes.EnumeratePrototypes<KoronusCelestialBodyPrototype>())
        {
            // Random bodies are placed after the facility and will avoid it themselves.
            if (body.System != system.ID || body.RandomizePositionAngle && !includeRandomBodies)
                continue;

            var angle = includeRandomBodies ? GetCelestialBodyPositionAngle(system, body) : body.OrbitPhase;
            var bodyPosition = GetCelestialBodyPosition(system, body, angle);
            var clearance = facilityRadius + GetBodyPlacementRadius(body) + ObjectPlacementPadding;
            if (Vector2.DistanceSquared(position, bodyPosition) <= clearance * clearance)
                return false;
        }

        return true;
    }

    internal void ConfigureSystemMap(EntityUid mapUid, KoronusSystemPrototype system)
    {
        var runtime = EnsureComp<KoronusSystemMapComponent>(mapUid);
        runtime.SystemId = system.ID;

        var parallax = EnsureComp<ParallaxComponent>(mapUid);
        parallax.Parallax = system.Parallax;
        Dirty(mapUid, parallax);

        if (!system.ShowSafetyBoundaries)
        {
            foreach (var grid in _maps.GetAllGrids(Comp<MapComponent>(mapUid).MapId))
            {
                if (!TryComp<KoronusSafetyZoneComponent>(grid.Owner, out var zone) || !zone.ShowBoundary)
                    continue;

                zone.ShowBoundary = false;
                Dirty(grid.Owner, zone);
            }
        }

        KoronusPlanetarySystemVisualComponent? visual = null;
        if (system.SpaceMode == KoronusSpaceMode.Planetary)
        {
            foreach (var body in _prototypes.EnumeratePrototypes<KoronusCelestialBodyPrototype>())
            {
                if (body.System != system.ID)
                    continue;

                visual ??= EnsureComp<KoronusPlanetarySystemVisualComponent>(mapUid);
                if (body.RandomizePositionAngle && !visual.PositionAngleOverrides.ContainsKey(body.ID))
                    visual.PositionAngleOverrides[body.ID] = GetRandomBodyPositionAngle(mapUid, system, body, visual);
            }
        }
        else
        {
            RemComp<KoronusPlanetarySystemVisualComponent>(mapUid);
        }

        if (visual != null)
        {
            visual.SystemId = system.ID;
            Dirty(mapUid, visual);
        }

        var boundary = EnsureComp<KoronusSystemBoundaryComponent>(mapUid);
        boundary.Origin = system.NavigationCenter;
        boundary.Radius = system.BoundaryRadius;
        boundary.WarningFraction = system.WarningFraction;
        boundary.CleanupDelay = system.CleanupDelay;
        boundary.WarningAnnouncementCooldown = system.WarningAnnouncementCooldown;
        Dirty(mapUid, boundary);
        if (system.BossPrototype is { } boss)
            _bossSpawns.EnsureEncounter(mapUid, boss, system.BossPosition);
    }

    private float GetRandomBodyPositionAngle(
        EntityUid mapUid,
        KoronusSystemPrototype system,
        KoronusCelestialBodyPrototype body,
        KoronusPlanetarySystemVisualComponent visual)
    {
        var mapId = Comp<MapComponent>(mapUid).MapId;
        var startingAngle = _random.NextFloat(0f, 360f);
        for (var attempt = 0; attempt < AngularPlacementAttempts; attempt++)
        {
            var angle = (startingAngle + attempt) % 360f;
            var position = GetCelestialBodyPosition(system, body, angle);
            var clear = true;

            foreach (var grid in _maps.GetAllGrids(mapId))
            {
                var transform = Transform(grid.Owner);
                var gridOrigin = _transform.GetWorldPosition(transform);
                var gridRotation = _transform.GetWorldRotation(transform);
                var gridCenter = gridOrigin + gridRotation.RotateVec(grid.Comp.LocalAABB.Center);
                var clearance = GetBodyPlacementRadius(body) +
                                GetGridHalfDiagonal(grid.Comp) +
                                ObjectPlacementPadding;
                if (Vector2.DistanceSquared(position, gridCenter) >= clearance * clearance)
                    continue;

                clear = false;
                break;
            }

            if (!clear)
                continue;

            foreach (var otherBody in _prototypes.EnumeratePrototypes<KoronusCelestialBodyPrototype>())
            {
                if (otherBody.System != system.ID || otherBody.ID == body.ID)
                    continue;

                float otherAngle;
                if (otherBody.RandomizePositionAngle)
                {
                    if (!visual.PositionAngleOverrides.TryGetValue(otherBody.ID, out otherAngle))
                        continue;
                }
                else
                {
                    otherAngle = otherBody.OrbitPhase;
                }

                var otherPosition = GetCelestialBodyPosition(system, otherBody, otherAngle);
                var clearance = GetBodyPlacementRadius(body) +
                                GetBodyPlacementRadius(otherBody) +
                                ObjectPlacementPadding;
                if (Vector2.DistanceSquared(position, otherPosition) >= clearance * clearance)
                    continue;

                clear = false;
                break;
            }

            if (clear)
                return angle;
        }

        Log.Warning($"No collision-free random angle was found for celestial body {body.ID}; using the random fallback.");
        return startingAngle;
    }

    private static Vector2 GetCelestialBodyPosition(
        KoronusSystemPrototype system,
        KoronusCelestialBodyPrototype body,
        float positionAngle)
    {
        if (body.OrbitRadius <= 0f)
            return system.NavigationCenter;

        var radians = positionAngle * MathF.PI / 180f;
        return system.NavigationCenter +
               new Vector2(MathF.Cos(radians), MathF.Sin(radians)) * body.OrbitRadius;
    }

    private static float GetBodyPlacementRadius(KoronusCelestialBodyPrototype body)
    {
        return MathF.Max(MathF.Max(0f, body.NavVisualRadius), MathF.Max(0f, body.LandingApproachRadius));
    }

    private static float GetGridHalfDiagonal(MapGridComponent grid)
    {
        return (grid.LocalAABB.TopRight - grid.LocalAABB.Center).Length();
    }

    private bool IsSystemAvailable(KoronusSectorRuleComponent rule, string systemId)
    {
        return rule.SystemMaps.TryGetValue(systemId, out var mapId) &&
               _maps.MapExists(mapId);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _systemPreloadQueue.Clear();
        _pendingPostPreloadRule = null;
        _nextMapPreload = default;
        PrepareStartMap();

        if (!TryGetSectorRule(out var rule))
            return;

        rule.Comp.WaitingForStartMap = true;
        rule.Comp.SystemMaps.Clear();
        rule.Comp.SurfaceMaps.Clear();
        rule.Comp.LandingReservations.Clear();
        _warpAdjacency.Clear();
        _sectorRoutes.Clear();
    }

    private void EnsureTopology(ProtoId<KoronusSectorPrototype> sector)
    {
        if (_sectorRoutes.Count > 0)
            return;

        RebuildTopology(sector);
    }

    private void RebuildTopology(ProtoId<KoronusSectorPrototype> sector)
    {
        _warpAdjacency.Clear();
        _sectorRoutes.Clear();

        foreach (var route in _prototypes.EnumeratePrototypes<KoronusRoutePrototype>())
        {
            if (route.Sector != sector)
                continue;

            _sectorRoutes.Add(route);
            if (!route.Enabled)
                continue;

            AddWarpRoute(route.From, route.To);
            if (route.Bidirectional)
                AddWarpRoute(route.To, route.From);
        }
    }

    private void AddWarpRoute(string fromSystem, string toSystem)
    {
        if (!_warpAdjacency.TryGetValue(fromSystem, out var destinations))
        {
            destinations = new HashSet<string>();
            _warpAdjacency[fromSystem] = destinations;
        }

        destinations.Add(toSystem);
    }

    private bool TryGetSectorRule(out Entity<KoronusSectorRuleComponent> rule)
    {
        var query = EntityQueryEnumerator<KoronusSectorRuleComponent>();
        if (query.MoveNext(out var uid, out var component))
        {
            rule = (uid, component);
            return true;
        }

        rule = default;
        return false;
    }
}
