using System.Linq;
using System.Numerics;
using Content.Server._WH40K.Activities;
using Content.Server._WH40K.Activities.Components;
using Content.Server._WH40K.Bosses;
using Content.Server._WH40K.ChaosDungeon;
using Content.Server._WH40K.Localizations;
using Content.Server._WH40K.SectorMap;
using Content.Server._WH40K.SectorMap.Components;
using Content.Server._WH40K.SectorMap.Systems;
using Content.Server._WH40K.Weather;
using Content.Server.Administration;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Server.GameTicking;
using Content.Server.Shuttles.Components;
using Content.Server.StationEvents;
using Content.Server.StationEvents.Components;
using Content.Shared._WH40K.Activities;
using Content.Shared._WH40K.Activities.Prototypes;
using Content.Shared._WH40K.Administration.WorldEvents;
using Content.Shared._WH40K.Bosses;
using Content.Shared._WH40K.SectorMap;
using Content.Shared._WH40K.SectorMap.Prototypes;
using Content.Shared._WH40K.Weather;
using Content.Shared.Administration;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Ghost;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Prototypes;
using Content.Shared.Shuttles.Components;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Administration.WorldEvents;

public sealed partial class WorldEventsAdminSystem : EntitySystem
{
    [Dependency] private IAdminManager _admins = default!;
    [Dependency] private IAdminLogManager _logs = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private EuiManager _euis = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private BasicStationEventSchedulerSystem _stationScheduler = default!;
    [Dependency] private MapSystem _maps = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private WH40KPlayerCultureManager _culture = default!;
    [Dependency] private KoronusSectorRuleSystem _sector = default!;
    [Dependency] private KoronusSafetyPolicySystem _safety = default!;
    [Dependency] private KoronusPlanetarySystem _planetary = default!;
    [Dependency] private KoronusActivityDirectorSystem _director = default!;
    [Dependency] private KoronusActivityMaterializationSystem _materializer = default!;
    [Dependency] private KoronusActivityHostileExecutorSystem _hostileExecutor = default!;
    [Dependency] private KoronusActivityGridOpportunityExecutorSystem _gridExecutor = default!;
    [Dependency] private KoronusActivitySetPieceExecutorSystem _setPieceExecutor = default!;
    [Dependency] private KoronusWarpEncounterSystem _warp = default!;
    [Dependency] private KoronusArrivalSystem _arrivals = default!;
    [Dependency] private Wh40kBossEncounterRuleSystem _bossRule = default!;
    [Dependency] private ChaosDungeonSystem _chaosDungeon = default!;
    [Dependency] private WeatherScheduleSystem _weatherSchedule = default!;
    [Dependency] private WolfWeatherSystem _wolfWeather = default!;

    private int _epoch = 1;
    private int _catalogRevision = 1;
    private bool _lastKoronusState;
    private TimeSpan _nextRefresh;
    private GameTick _snapshotTick;
    private readonly Dictionary<string, WorldEventsAdminEuiState> _worldSnapshots = new();
    private readonly Dictionary<string, WorldEventCatalogItem[]> _catalogs = new();

    public event Action? Changed;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeLocalEvent<KoronusActivityPresentationChangedEvent>(_ => NotifyChanged());
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(_ => InvalidateCatalog());
        _admins.OnPermsChanged += OnPermissionsChanged;
    }

    public override void Shutdown()
    {
        _admins.OnPermsChanged -= OnPermissionsChanged;
        base.Shutdown();
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _epoch++;
        InvalidateCatalog();
    }

    private void OnPermissionsChanged(AdminPermsChangedEventArgs args)
    {
        Changed?.Invoke();
    }

    private void NotifyChanged()
    {
        _worldSnapshots.Clear();
        Changed?.Invoke();
    }

    private void InvalidateCatalog()
    {
        _catalogRevision++;
        _catalogs.Clear();
        _catalogGameRules = null;
        NotifyChanged();
    }

    public bool Authorized(ICommonSession actor) =>
        actor.Status != SessionStatus.Disconnected && _admins.HasAdminFlag(actor, AdminFlags.Fun);

    public string GetActorCulture(ICommonSession actor) => _culture.GetCulture(actor);

    public int CurrentCatalogRevision
    {
        get
        {
            var isKoronus = _ticker.IsKoronusRound;
            if (isKoronus != _lastKoronusState)
            {
                _lastKoronusState = isKoronus;
                _catalogRevision++;
                _catalogs.Clear();
                _worldSnapshots.Clear();
            }

            return _catalogRevision;
        }
    }

    private readonly Dictionary<Robust.Shared.Network.NetUserId, WorldEventsAdminEui> _openEuis = new();
    private static readonly TimeSpan AutoRefreshInterval = TimeSpan.FromSeconds(4);

    public void OpenPanel(ICommonSession player)
    {
        if (_openEuis.TryGetValue(player.UserId, out var existing) && !existing.IsShutDown)
        {
            existing.StateDirty();
            return;
        }

        var eui = new WorldEventsAdminEui();
        _openEuis[player.UserId] = eui;
        _euis.OpenEui(eui, player);
    }

    internal void RegisterEui(ICommonSession player, WorldEventsAdminEui eui)
    {
        _openEuis[player.UserId] = eui;
    }

    internal void UnregisterEui(ICommonSession player, WorldEventsAdminEui eui)
    {
        if (_openEuis.TryGetValue(player.UserId, out var current) && ReferenceEquals(current, eui))
            _openEuis.Remove(player.UserId);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (Changed == null || _timing.CurTime < _nextRefresh)
            return;

        _nextRefresh = _timing.CurTime + AutoRefreshInterval;
        NotifyChanged();
    }

    public WorldEventsAdminEuiState Snapshot(
        ICommonSession actor,
        bool includeCatalog,
        int completedRequest = 0,
        WorldEventsAdminResult? result = null)
    {
        if (!Authorized(actor))
            return new WorldEventsAdminEuiState();

        var revision = CurrentCatalogRevision;
        var culture = GetActorCulture(actor);
        using var scope = _culture.CreateScope(actor);
        var isKoronus = _ticker.IsKoronusRound;

        if (_snapshotTick != _timing.CurTick)
        {
            _snapshotTick = _timing.CurTick;
            _worldSnapshots.Clear();
        }

        if (!_worldSnapshots.TryGetValue(culture, out var world))
        {
            world = BuildWorldSnapshot();
            _worldSnapshots.Add(culture, world);
        }

        WorldEventCatalogItem[]? catalog = null;
        if (includeCatalog && !_catalogs.TryGetValue(culture, out catalog))
        {
            catalog = BuildFullCatalog(isKoronus);
            _catalogs.Add(culture, catalog);
        }

        var shuttles = world.Shuttles;
        if (TryComp<TransformComponent>(actor.AttachedEntity, out var actorTransform) && actorTransform.GridUid is { } grid)
        {
            var netGrid = GetNetEntity(grid);
            var index = Array.FindIndex(shuttles, shuttle => shuttle.Shuttle == netGrid);
            if (index >= 0)
                shuttles = [shuttles[index] with { Name = $"★ {shuttles[index].Name}" }, .. shuttles.Where(shuttle => shuttle.Shuttle != netGrid)];
        }

        return new WorldEventsAdminEuiState
        {
            Epoch = _epoch,
            CatalogRevision = revision,
            CompletedRequest = completedRequest,
            Result = result ?? new(),
            IsKoronusRound = isKoronus,
            RoundDurationText = world.RoundDurationText,
            EventsEnabled = _cfg.GetCVar(CCVars.EventsEnabled),
            WeatherScheduleEnabled = _cfg.GetCVar(WolfWeatherCVars.WeatherSchedule),
            AllowedActions = Enum.GetValues<WorldEventsAdminAction>()
                .Where(a => _admins.HasAdminFlag(actor, WorldEventsAdminAccess.Required(a)))
                .ToArray(),
            Catalog = catalog,
            DynamicStates = world.DynamicStates,
            Director = world.Director,
            ActiveActivities = world.ActiveActivities,
            RecentHistory = world.RecentHistory,
            Shuttles = shuttles,
            Arrivals = world.Arrivals,
            ActiveBosses = world.ActiveBosses,
            ActiveGameRules = world.ActiveGameRules,
            ChaosDungeon = world.ChaosDungeon,
            SurfaceWeathers = world.SurfaceWeathers,
            Systems = world.Systems,
            Routes = world.Routes,
        };
    }

    private WorldEventsAdminEuiState BuildWorldSnapshot()
    {
        var duration = _ticker.RunLevel == GameRunLevel.InRound ? _ticker.RoundDuration() : TimeSpan.Zero;

        var longRun = _director.GetLongRunStatus();
        _director.TryGetStatus(out var dirStatus);
        var nextSpawnSec = longRun.DirectorActive
            ? Math.Max(0, (int) Math.Ceiling((dirStatus.NextSpawnAt - _timing.CurTime).TotalSeconds))
            : 0;

        var directorSnapshot = new WorldEventsDirectorSnapshot(
            longRun.DirectorActive,
            dirStatus.RoundSeed,
            longRun.DayIndex,
            longRun.DayFocus,
            nextSpawnSec,
            dirStatus.ActiveCount,
            KoronusActivityRuntimePolicy.MaximumActiveActivities,
            dirStatus.HistoryCount,
            dirStatus.EligibleRouteCount,
            longRun.ActivityLeases,
            longRun.OwnedEntities,
            longRun.OwnedGrids,
            longRun.OwnedNpcs,
            longRun.OrphanCandidates);

        var activeActivities = BuildActiveActivities();
        var recentHistory = BuildRecentHistory();
        var shuttles = BuildShuttles();
        var arrivals = BuildArrivals();
        var bosses = BuildActiveBosses();
        var rules = BuildActiveGameRules();
        var dungeon = _chaosDungeon.GetAdminStatus();
        var surfaceWeathers = BuildSurfaceWeathers();
        var systems = BuildSystemsOverview();
        var routes = BuildRoutesOverview();
        var dynamicStates = BuildDynamicCatalogStates(activeActivities, shuttles, arrivals, bosses, rules, dungeon, surfaceWeathers);

        return new WorldEventsAdminEuiState
        {
            RoundDurationText = $"{(int) duration.TotalHours:00}:{duration.Minutes:00}:{duration.Seconds:00}",
            DynamicStates = dynamicStates,
            Director = directorSnapshot,
            ActiveActivities = activeActivities,
            RecentHistory = recentHistory,
            Shuttles = shuttles,
            Arrivals = arrivals,
            ActiveBosses = bosses,
            ActiveGameRules = rules,
            ChaosDungeon = dungeon,
            SurfaceWeathers = surfaceWeathers,
            Systems = systems,
            Routes = routes,
        };
    }

    public WorldEventsAdminResult Execute(ICommonSession actor, WorldEventsAdminRequest request)
    {
        using var scope = _culture.CreateScope(actor);

        if (!Authorized(actor) || !_admins.HasAdminFlag(actor, WorldEventsAdminAccess.Required(request.Action)))
            return Fail("wh40k-world-events-denied");

        if (request.Epoch != _epoch)
            return Fail("wh40k-world-events-stale");

        if (!Enum.IsDefined(request.Action))
            return Fail("wh40k-world-events-invalid");

        if (request.Action == WorldEventsAdminAction.Refresh)
        {
            InvalidateCatalog();
            return new WorldEventsAdminResult(Loc.GetString("wh40k-world-events-refreshed"));
        }

        var result = DispatchAction(actor, request);
        _logs.Add(LogType.AdminCommands, LogImpact.High,
            $"WorldEvents panel {actor.Name} ({actor.UserId}): {request.Action} proto={request.PrototypeOrKey} " +
            $"sys={request.SystemId} sec={request.SecondaryId} var={request.Variant} inst={request.InstanceId} " +
            $"ent={request.TargetEntity} map={request.TargetMapId} num={request.Number} flag={request.Flag} -> err={result.Error} '{result.Message}'");
        NotifyChanged();
        return result;
    }

    private WorldEventsAdminResult DispatchAction(ICommonSession actor, WorldEventsAdminRequest req)
    {
        switch (req.Action)
        {
            case WorldEventsAdminAction.ToggleEventsEnabled:
            {
                var next = !_cfg.GetCVar(CCVars.EventsEnabled);
                _cfg.SetCVar(CCVars.EventsEnabled, next);
                return Ok(next ? "wh40k-world-events-msg-events-on" : "wh40k-world-events-msg-events-off");
            }
            case WorldEventsAdminAction.ToggleWeatherSchedule:
            {
                var next = !_cfg.GetCVar(WolfWeatherCVars.WeatherSchedule);
                _cfg.SetCVar(WolfWeatherCVars.WeatherSchedule, next);
                return Ok(next ? "wh40k-world-events-msg-weather-on" : "wh40k-world-events-msg-weather-off");
            }
            case WorldEventsAdminAction.SetDirectorFocus:
            {
                if (!Enum.TryParse<KoronusActivityDayFocus>(req.Variant, true, out var focus) ||
                    !_director.TryAdminSetDayFocus(focus))
                    return Fail("wh40k-world-events-err-no-director");
                return Ok("wh40k-world-events-msg-focus-set", ("focus", focus.ToString()));
            }
            case WorldEventsAdminAction.RollDirectorActivity:
            {
                if (!_director.TryAdminRollRandomActivity(out var created) || created == null)
                    return Fail("wh40k-world-events-err-roll-failed");
                return Ok("wh40k-world-events-msg-activity-started",
                    ("id", created.Id), ("template", created.TemplateId), ("system", created.SystemId));
            }
            case WorldEventsAdminAction.ReconcileDirectorOrphans:
            {
                var removed = _director.ReconcileOrphanedOwnedEntities();
                return Ok("wh40k-world-events-msg-reconciled", ("count", removed));
            }
            case WorldEventsAdminAction.StartActivity:
            {
                var lifetime = req.Number > 0 ? req.Number : (int?) null;
                if (!_director.TryAdminStartActivity(req.PrototypeOrKey, NullIfEmpty(req.SystemId),
                        NullIfEmpty(req.SystemId), NullIfEmpty(req.SecondaryId), lifetime, out var created, out var err) ||
                    created == null)
                {
                    return Fail(string.IsNullOrEmpty(err) ? "wh40k-world-events-invalid" : err);
                }

                var target = created.RouteFromSystem != null
                    ? $"{created.RouteFromSystem} → {created.RouteToSystem}"
                    : created.SystemId;
                return Ok("wh40k-world-events-msg-activity-started",
                    ("id", created.Id), ("template", created.TemplateId), ("system", target));
            }
            case WorldEventsAdminAction.MaterializeActivityNearMe:
            {
                if (actor.AttachedEntity is not { Valid: true } adminEnt || TerminatingOrDeleted(adminEnt))
                    return Fail("wh40k-world-events-err-no-admin-entity");

                if (!_prototypes.TryIndex<KoronusActivityTemplatePrototype>(req.PrototypeOrKey, out var template) ||
                    !KoronusActivityRuntimePolicy.IsPhysicalExecution(template.Execution))
                    return Fail("wh40k-world-events-err-unsupported-execution");

                // Determine which system the admin is currently in so the activity matches their map.
                var adminXform = Transform(adminEnt);
                var inferredSystem = ResolveSystemForMap(adminXform.MapID);
                var targetSys = !string.IsNullOrWhiteSpace(inferredSystem) ? inferredSystem : NullIfEmpty(req.SystemId);
                var lifetime = req.Number > 0 ? req.Number : (int?) null;

                var pendingAsync = false;
                var matErr = "wh40k-world-events-err-unsafe-spawn-area";
                if (!_director.TryAdminStartActivity(template.ID, targetSys, null, null, lifetime,
                        out var instance, out var startErr, Materialize) || instance == null)
                {
                    return Fail(string.IsNullOrEmpty(startErr) ? matErr : startErr);
                }

                return Ok(pendingAsync
                    ? "wh40k-world-events-msg-activity-generating"
                    : "wh40k-world-events-msg-activity-materialized",
                    ("id", instance.Id), ("template", instance.TemplateId), ("system", instance.SystemId));

                bool Materialize(KoronusActivityRuntimeInstance candidate)
                {
                    if (KoronusActivityRuntimePolicy.IsObjectiveExecution(template.Execution))
                        return _materializer.TryAdminMaterializeNear(candidate, template, adminEnt, out matErr);
                    if (KoronusActivityRuntimePolicy.IsHostileExecution(template.Execution))
                        return _hostileExecutor.TryAdminMaterializeNear(candidate, template, adminEnt, out matErr);
                    if (KoronusActivityRuntimePolicy.IsGridExecution(template.Execution))
                        return _gridExecutor.TryAdminMaterializeNear(candidate, template, adminEnt, out matErr);

                    return _setPieceExecutor.TryAdminMaterializeNear(candidate, template, adminEnt, out pendingAsync, out matErr);
                }
            }
            case WorldEventsAdminAction.StopActivity:
            case WorldEventsAdminAction.CompleteActivity:
            {
                var completed = req.Action == WorldEventsAdminAction.CompleteActivity;
                if (!_director.TryAdminStopActivity(req.InstanceId, completed))
                    return Fail("wh40k-world-events-err-activity-not-found");
                return Ok(completed ? "wh40k-world-events-msg-activity-completed" : "wh40k-world-events-msg-activity-stopped",
                    ("id", req.InstanceId));
            }
            case WorldEventsAdminAction.TriggerWarpIncidentNow:
            case WorldEventsAdminAction.QueueWarpIncidentNextJump:
            {
                if (!Enum.TryParse<KoronusWarpIncident>(req.PrototypeOrKey, true, out var incident))
                    return Fail("wh40k-world-events-err-bad-incident");

                var risk = Enum.TryParse<KoronusWarpRisk>(req.Variant, true, out var parsedRisk)
                    ? parsedRisk
                    : KoronusWarpRisk.Dangerous;

                if (!TryResolveShuttle(actor, req.TargetEntity, out var shuttle))
                    return Fail("wh40k-world-events-err-bad-shuttle");

                if (req.Action == WorldEventsAdminAction.TriggerWarpIncidentNow)
                {
                    if (!_warp.TryAdminTriggerNow(shuttle, incident, risk, out var err))
                        return Fail(err);
                    return Ok("wh40k-world-events-msg-warp-triggered",
                        ("incident", incident.ToString()), ("shuttle", Name(shuttle)));
                }

                if (!_warp.TryAdminQueueNextJump(shuttle, incident, risk, out var queueErr))
                    return Fail(queueErr);
                return Ok("wh40k-world-events-msg-warp-queued",
                    ("incident", incident.ToString()), ("shuttle", Name(shuttle)));
            }
            case WorldEventsAdminAction.StopWarpIncident:
            {
                if (!TryResolveShuttle(actor, req.TargetEntity, out var shuttle))
                    return Fail("wh40k-world-events-err-bad-shuttle");
                if (!_warp.AdminStopEncounter(shuttle))
                    return Fail("wh40k-world-events-err-warp-not-active");
                return Ok("wh40k-world-events-msg-warp-stopped", ("shuttle", Name(shuttle)));
            }
            case WorldEventsAdminAction.StartArrival:
            {
                float? lifetime = req.Number > 0 ? Math.Clamp(req.Number, 30, 7200) : null;
                if (!_prototypes.TryIndex<KoronusArrivalPrototype>(req.PrototypeOrKey, out var arrival) ||
                    !_arrivals.TryAdminStart(req.SystemId, arrival, NullIfEmpty(req.Variant), lifetime, req.Flag))
                    return Fail("wh40k-world-events-err-arrival-failed");
                return Ok("wh40k-world-events-msg-arrival-started",
                    ("system", req.SystemId), ("kind", arrival.Kind.ToString()));
            }
            case WorldEventsAdminAction.StopArrival:
            {
                if (!_prototypes.TryIndex<KoronusArrivalPrototype>(req.PrototypeOrKey, out var arrival) ||
                    !_arrivals.TryAdminStop(req.SystemId, arrival))
                    return Fail("wh40k-world-events-err-arrival-not-active");
                return Ok("wh40k-world-events-msg-arrival-stopped",
                    ("system", req.SystemId), ("kind", arrival.Kind.ToString()));
            }
            case WorldEventsAdminAction.SpawnBossEncounter:
            {
                if (!_prototypes.TryIndex<EntityPrototype>(req.PrototypeOrKey, out var proto) || proto.Abstract ||
                    !proto.TryComp<Wh40kBossEncounterRuleComponent>(out var rule, EntityManager.ComponentFactory))
                    return Fail("wh40k-world-events-invalid");

                var bossProto = rule.BossPrototype.Id;
                if (!_bossRule.TryAdminSpawnBoss(bossProto, rule.MinimumSpawnDistance, rule.MaximumSpawnDistance, NullIfEmpty(req.SystemId),
                        actor.AttachedEntity, out var sys, out var err))
                    return Fail(err);
                return Ok("wh40k-world-events-msg-boss-spawned", ("boss", bossProto), ("system", sys));
            }
            case WorldEventsAdminAction.StopBoss:
            {
                if (!TryGetEntity(req.TargetEntity, out var bossUid) || bossUid == null ||
                    !_bossRule.TryAdminRemoveBoss(bossUid.Value))
                    return Fail("wh40k-world-events-err-boss-not-found");
                return Ok("wh40k-world-events-msg-boss-removed");
            }
            case WorldEventsAdminAction.ResetBossEncounterLimit:
                return _bossRule.TryAdminResetEncounterLimit(req.SystemId)
                    ? Ok("wh40k-world-events-msg-boss-limit-reset", ("system", req.SystemId))
                    : Fail("wh40k-world-events-err-boss-limit-reset");
            case WorldEventsAdminAction.StartGameRule:
            {
                if (!_prototypes.TryIndex<EntityPrototype>(req.PrototypeOrKey, out var proto) || !CatalogGameRules.Contains(proto) ||
                    !proto.HasComponent<GameRuleComponent>(EntityManager.ComponentFactory))
                    return Fail("wh40k-world-events-invalid");

                var ent = _ticker.AddGameRule(proto.ID);
                if (HasComp<EndedGameRuleComponent>(ent))
                    return Fail("wh40k-world-events-err-gamerule-blocked");

                if (_ticker.RunLevel == GameRunLevel.InRound && !_ticker.StartGameRule(ent))
                {
                    Del(ent);
                    return Fail("wh40k-world-events-invalid");
                }

                return Ok(HasComp<ActiveGameRuleComponent>(ent)
                    ? "wh40k-world-events-msg-gamerule-started"
                    : "wh40k-world-events-msg-gamerule-queued", ("rule", proto.ID));
            }
            case WorldEventsAdminAction.StopGameRule:
            {
                if (!TryGetEntity(req.TargetEntity, out var ruleUid) || ruleUid == null ||
                    !HasComp<ActiveGameRuleComponent>(ruleUid.Value))
                    return Fail("wh40k-world-events-err-gamerule-not-active");
                if (HasComp<KoronusSectorRuleComponent>(ruleUid.Value))
                    return Fail("wh40k-world-events-err-gamerule-protected");
                if (!_ticker.EndGameRule(ruleUid.Value))
                    return Fail("wh40k-world-events-err-gamerule-not-active");
                return Ok("wh40k-world-events-msg-gamerule-stopped");
            }
            case WorldEventsAdminAction.TriggerSchedulerNow:
            {
                if (!_cfg.GetCVar(CCVars.EventsEnabled))
                    return Fail("wh40k-world-events-err-events-disabled");

                var triggered = 0;
                if (req.TargetEntity != default)
                {
                    if (!TryGetEntity(req.TargetEntity, out var target) || target is not { Valid: true } ||
                        !TryComp<BasicStationEventSchedulerComponent>(target, out var scheduler) ||
                        !_stationScheduler.TryScheduleImmediateCheck((target.Value, scheduler)))
                        return Fail("wh40k-world-events-err-no-scheduler");
                    return Ok("wh40k-world-events-msg-scheduler-triggered", ("count", 1));
                }

                var query = EntityQueryEnumerator<BasicStationEventSchedulerComponent, ActiveGameRuleComponent>();
                while (query.MoveNext(out var uid, out var scheduler, out _))
                {
                    if (_stationScheduler.TryScheduleImmediateCheck((uid, scheduler)))
                        triggered++;
                }

                if (triggered == 0)
                    return Fail("wh40k-world-events-err-no-scheduler");
                return Ok("wh40k-world-events-msg-scheduler-triggered", ("count", triggered));
            }
            case WorldEventsAdminAction.ResetChaosDungeonQuota:
            {
                _chaosDungeon.AdminResetQuota();
                return Ok("wh40k-world-events-msg-dungeon-reset");
            }
            case WorldEventsAdminAction.StopChaosDungeonInstance:
            {
                if (!TryGetEntity(req.TargetEntity, out var shipUid) || shipUid == null ||
                    !_chaosDungeon.TryAdminStopInstance(shipUid.Value))
                    return Fail("wh40k-world-events-err-dungeon-stop-failed");
                return Ok("wh40k-world-events-msg-dungeon-stopped");
            }
            case WorldEventsAdminAction.StartPlanetWeather:
            {
                if (!_maps.TryGetMap(req.TargetMapId, out var mapUid) || !_weatherSchedule.CanSchedule(mapUid.Value))
                    return Fail("wh40k-world-events-err-bad-map");

                if (!string.IsNullOrWhiteSpace(req.Variant))
                {
                    if (!_prototypes.TryIndex<WolfWeatherPrototype>(req.Variant, out var weatherProto))
                        return Fail("wh40k-world-events-invalid");
                    var duration = TimeSpan.FromSeconds(req.Number > 0 ? Math.Clamp(req.Number, 15, 7200) : 300);
                    _wolfWeather.SetWeather(mapUid.Value, weatherProto.ID, duration);
                    return Ok("wh40k-world-events-msg-weather-started", ("weather", weatherProto.ID));
                }

                if ((!string.IsNullOrEmpty(req.PrototypeOrKey) &&
                     (!TryComp<WeatherScheduleComponent>(mapUid, out var schedule) || schedule.Schedule?.Id != req.PrototypeOrKey)) ||
                    !_weatherSchedule.RollNow(mapUid.Value))
                    return Fail("wh40k-world-events-err-weather-roll-failed");
                return Ok("wh40k-world-events-msg-weather-rolled");
            }
            case WorldEventsAdminAction.StopPlanetWeather:
            {
                if (!_maps.TryGetMap(req.TargetMapId, out var mapUid) || !_weatherSchedule.CanSchedule(mapUid.Value))
                    return Fail("wh40k-world-events-err-bad-map");
                _wolfWeather.SetWeather(mapUid.Value, null, null);
                return Ok("wh40k-world-events-msg-weather-cleared");
            }
            case WorldEventsAdminAction.TeleportToTarget:
            {
                return ExecuteTeleport(actor, req);
            }
            case WorldEventsAdminAction.TeleportToChaosDungeonPad:
            {
                if (actor.AttachedEntity is not { Valid: true } admin || TerminatingOrDeleted(admin))
                    return Fail("wh40k-world-events-err-no-admin-entity");
                if (!_planetary.TryGetChaosDungeonPadCoordinates(out var destination))
                    return Fail("wh40k-world-events-err-bad-map");
                UnpauseMapIfPhysical(admin, destination.MapId);
                MoveAdminTo(admin, destination);
                return Ok("wh40k-world-events-msg-teleported");
            }
            default:
                return Fail("wh40k-world-events-invalid");
        }
    }

    private void UnpauseMapIfPhysical(EntityUid admin, MapId mapId)
    {
        if (!HasComp<GhostComponent>(admin))
            _maps.SetPaused(mapId, false);
    }

    private WorldEventsAdminResult ExecuteTeleport(ICommonSession actor, WorldEventsAdminRequest req)
    {
        if (actor.AttachedEntity is not { Valid: true } admin || TerminatingOrDeleted(admin))
            return Fail("wh40k-world-events-err-no-admin-entity");

        // 1. Direct entity target (objective, grid, boss, shuttle, dungeon).
        if (req.TargetEntity != default && TryGetEntity(req.TargetEntity, out var ent) && ent != null && Exists(ent.Value))
        {
            var target = ent.Value;
            var xform = Transform(target);
            if (xform.MapID == MapId.Nullspace)
                return Fail("wh40k-world-events-err-bad-map");

            UnpauseMapIfPhysical(admin, xform.MapID);
            if (TryComp<KoronusPlanetSurfaceMapComponent>(target, out var surfMap))
            {
                MoveAdminTo(admin, new MapCoordinates(surfMap.PlayableBounds.Center, xform.MapID));
                return Ok("wh40k-world-events-msg-teleported");
            }

            if (TryComp<MapGridComponent>(target, out var grid) && !HasComp<MapComponent>(target))
            {
                var worldCenter = Vector2.Transform(grid.LocalAABB.Center, _transform.GetWorldMatrix(target));
                MoveAdminTo(admin, new MapCoordinates(worldCenter, xform.MapID));
                return Ok("wh40k-world-events-msg-teleported");
            }

            var worldPos = _transform.ToMapCoordinates(xform.Coordinates);
            MoveAdminTo(admin, worldPos);
            return Ok("wh40k-world-events-msg-teleported");
        }

        // 2. Surface ID target (e.g. FoulstoneSurface, AivoriusBurningSurface).
        if (!string.IsNullOrWhiteSpace(req.SecondaryId))
        {
            var surfaces = AllEntityQuery<KoronusPlanetSurfaceMapComponent, MapComponent>();
            while (surfaces.MoveNext(out _, out var surface, out var mapComp))
            {
                if (surface.SurfaceId != req.SecondaryId)
                    continue;
                UnpauseMapIfPhysical(admin, mapComp.MapId);
                MoveAdminTo(admin, new MapCoordinates(surface.PlayableBounds.Center, mapComp.MapId));
                return Ok("wh40k-world-events-msg-teleported");
            }
        }

        // 3. MapId target.
        if (req.TargetMapId != MapId.Nullspace && _maps.TryGetMap(req.TargetMapId, out var mapUid))
        {
            UnpauseMapIfPhysical(admin, req.TargetMapId);
            if (TryComp<KoronusPlanetSurfaceMapComponent>(mapUid.Value, out var surface))
            {
                MoveAdminTo(admin, new MapCoordinates(surface.PlayableBounds.Center, req.TargetMapId));
                return Ok("wh40k-world-events-msg-teleported");
            }

            if (_sector.TryGetSystemId(req.TargetMapId, out var sysFromMap) &&
                _sector.TryGetSystemPrototype(sysFromMap, out var sysProtoFromMap))
            {
                var safePos = sysProtoFromMap.NavigationCenter +
                              new Vector2(MathF.Max(1200f, sysProtoFromMap.ArrivalDistance), 0f);
                MoveAdminTo(admin, new MapCoordinates(safePos, req.TargetMapId));
                return Ok("wh40k-world-events-msg-teleported");
            }

            MoveAdminTo(admin, new MapCoordinates(Vector2.Zero, req.TargetMapId));
            return Ok("wh40k-world-events-msg-teleported");
        }

        // 4. System ID target.
        if (!string.IsNullOrWhiteSpace(req.SystemId) &&
            _sector.TryGetSystemMap(req.SystemId, out var sysMapId) &&
            _sector.TryGetSystemPrototype(req.SystemId, out var sysProto))
        {
            UnpauseMapIfPhysical(admin, sysMapId);
            var safeOrbit = sysProto.NavigationCenter + new Vector2(MathF.Max(1200f, sysProto.ArrivalDistance), 0f);
            MoveAdminTo(admin, new MapCoordinates(safeOrbit, sysMapId));
            return Ok("wh40k-world-events-msg-teleported");
        }

        return Fail("wh40k-world-events-err-bad-map");
    }

    private void MoveAdminTo(EntityUid admin, MapCoordinates destination)
    {
        if (TryComp<BuckleComponent>(admin, out var buckle) && buckle.Buckled)
            _buckle.Unbuckle((admin, buckle), null);
        if (TryComp<PullableComponent>(admin, out var pullable))
            _pulling.TryStopPull(admin, pullable);
        if (TryComp<PullerComponent>(admin, out var puller) && puller.Pulling is { } pulled &&
            TryComp<PullableComponent>(pulled, out var targetPull))
            _pulling.TryStopPull(pulled, targetPull);

        if (_containers.TryGetContainingContainer(admin, out var container))
            _containers.Remove(admin, container, force: true, destination: _transform.ToCoordinates(destination));
        else
            _transform.SetMapCoordinates(admin, destination);

        if (TryComp<PhysicsComponent>(admin, out var physics))
        {
            _physics.SetLinearVelocity(admin, Vector2.Zero, body: physics);
            _physics.SetAngularVelocity(admin, 0f, body: physics);
        }
    }

    private bool TryResolveShuttle(ICommonSession actor, NetEntity requested, out EntityUid shuttle)
    {
        shuttle = EntityUid.Invalid;
        if (requested != default)
        {
            if (!TryGetEntity(requested, out var found) || found is not { Valid: true } || !_warp.IsAdminShuttleTarget(found.Value))
                return false;
            shuttle = found.Value;
            return true;
        }

        if (actor.AttachedEntity is { Valid: true } admin &&
            TryComp(admin, out TransformComponent? xform) &&
            xform.GridUid is { Valid: true } grid &&
            _warp.IsAdminShuttleTarget(grid))
        {
            shuttle = grid;
            return true;
        }

        return false;
    }

    private string? ResolveSystemForMap(MapId mapId)
    {
        if (_sector.TryGetSystemId(mapId, out var sysId))
            return sysId;
        if (_maps.TryGetMap(mapId, out var mapUid) &&
            TryComp<KoronusPlanetSurfaceMapComponent>(mapUid.Value, out var surface))
            return surface.SystemId;
        return null;
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private WorldEventsAdminResult Ok(string key, params (string, object)[] args) =>
        new(Loc.GetString(key, args), Error: false);

    private WorldEventsAdminResult Fail(string key, params (string, object)[] args) =>
        new(Loc.GetString(key, args), Error: true);
}
