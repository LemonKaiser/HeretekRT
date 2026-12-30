using Content.Server._NF.PublicTransit.Components;
using Content.Server.Chat.Systems;
using Content.Server.DeviceNetwork.Systems;
using Content.Server.GameTicking;
using Content.Server.Screens.Components;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Server.Shuttles.Systems;
using Content.Shared.Chat; // Einstein Engines - Languages
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.GameTicking;
using Content.Shared.Localizations;
using Content.Shared._NF.CCVar;
using Content.Shared.Shuttles.Components;
using Content.Shared.Tiles;
using Robust.Server.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;
using TimedDespawnComponent = Robust.Shared.Spawners.TimedDespawnComponent;
using Content.Server._NF.Station.Systems;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Utility;

namespace Content.Server._NF.PublicTransit;

/// <summary>
/// If enabled, spawns a public trasnport grid as definied by cvar, to act as an automatic transit shuttle between designated grids
/// </summary>
public sealed partial class PublicTransitSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfgManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private MapSystem _map = default!;
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private ShuttleSystem _shuttles = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private LocalizedEntityNameSystem _displayNames = default!;
    [Dependency] private StationRenameWarpsSystems _renameWarps = default!;
    [Dependency] private DockingSystem _dockSystem = default!;
    [Dependency] private DeviceNetworkSystem _deviceNetwork = default!;

    /// <summary>
    /// If enabled then spawns the bus and sets up the bus line.
    /// </summary>
    public bool Enabled { get; private set; }
    public float FlyTime = 50f;
    public int Counter = 0;
    public List<EntityUid> StationList = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StationTransitComponent, MapInitEvent>(OnStationStartup);
        SubscribeLocalEvent<StationTransitComponent, ComponentShutdown>(OnStationShutdown);
        SubscribeLocalEvent<StationTransitOverrideComponent, MapInitEvent>((uid, comp, _) =>
        {
            if (comp.Enabled is { } enabled)
                SetStation(uid, enabled);
        });
        SubscribeLocalEvent<StationTransitOverrideComponent, ComponentShutdown>((uid, _, _) =>
            SetStation(uid, HasComp<StationTransitComponent>(uid)));
        SubscribeLocalEvent<TransitShuttleComponent, ComponentStartup>(OnShuttleStartup);
        SubscribeLocalEvent<TransitShuttleComponent, EntityUnpausedEvent>(OnShuttleUnpaused);
        SubscribeLocalEvent<TransitShuttleComponent, FTLCompletedEvent>(OnShuttleArrival);
        SubscribeLocalEvent<TransitShuttleComponent, FTLTagEvent>(OnShuttleTag);
        SubscribeLocalEvent<RoundStartedEvent>(OnRoundStart);

        Enabled = _cfgManager.GetCVar(NFCCVars.PublicTransit);
        FlyTime = _cfgManager.GetCVar(NFCCVars.PublicTransitFlyTime);
        Counter = 0;
        StationList.Clear();
        _cfgManager.OnValueChanged(NFCCVars.PublicTransit, SetTransit);
        _cfgManager.OnValueChanged(NFCCVars.PublicTransitFlyTime, SetFly);
    }

    public void OnRoundStart(RoundStartedEvent args)
    {
        Counter = 0;
        if (Enabled)
            SetupPublicTransit();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _cfgManager.UnsubValueChanged(NFCCVars.PublicTransitFlyTime, SetFly);
        _cfgManager.UnsubValueChanged(NFCCVars.PublicTransit, SetTransit);
    }


    /// <summary>
    /// Hardcoded snippit to intercept FTL events. It catches the transit shuttle and ensures its looking for the "DockTransit" priority dock.
    /// </summary>
    private void OnShuttleTag(EntityUid uid, TransitShuttleComponent component, ref FTLTagEvent args)
    {
        if (args.Handled)
            return;

        // Just saves mappers forgetting, or ensuring that a non-standard grid forced to be a bus will prioritize the "DockTransit" tagged docks
        args.Handled = true;
        args.Tag = "DockTransit";
    }

    public bool? GetBusStopOverride(EntityUid grid) => CompOrNull<StationTransitOverrideComponent>(grid)?.Enabled;

    public void SetBusStopOverride(EntityUid grid, bool? enabled)
    {
        if (enabled is not { } value)
        {
            RemComp<StationTransitOverrideComponent>(grid);
            return;
        }

        EnsureComp<StationTransitOverrideComponent>(grid).Enabled = value;
        if (!IsPaused(grid) || LifeStage(grid) == EntityLifeStage.MapInitialized)
            SetStation(grid, value);
    }

    public bool TryGetBusStop(EntityUid grid, out bool enabled)
    {
        enabled = false;
        if (!CanServe(grid) || IsPaused(grid))
            return false;

        enabled = StationList.Contains(grid);
        return true;
    }

    private bool CanServe(EntityUid grid) =>
        grid.Valid && !TerminatingOrDeleted(grid) && !EntityManager.IsQueuedForDeletion(grid) &&
        HasComp<MapGridComponent>(grid) && Transform(grid).MapID == _ticker.DefaultMap;

    /// <summary>
    /// Checks to make sure the grid is on the appropriate playfield, i.e., not in mapping space being worked on.
    /// If so, adds the grid to the list of bus stops, but only if its not already there
    /// </summary>
    private void OnStationStartup(EntityUid uid, StationTransitComponent component, MapInitEvent args)
    {
        SetStation(uid, GetBusStopOverride(uid) ?? true);
    }

    /// <summary>
    /// When a bus stop gets deleted in-game, we need to remove it from the list of bus stops, or else we get FTL problems
    /// </summary>
    private void OnStationShutdown(EntityUid uid, StationTransitComponent component, ComponentShutdown args)
    {
        SetStation(uid, GetBusStopOverride(uid) ?? false);
    }

    private void SetStation(EntityUid uid, bool enabled)
    {
        var index = StationList.IndexOf(uid);
        if (enabled && CanServe(uid)) //best solution i could find because of componentinit/mapinit race conditions
        {
            if (index < 0) //if the grid isnt already in
            {
                StationList.Add(uid);
                StationList.Sort((left, right) =>
                {
                    var leftOrder = CompOrNull<StationTransitComponent>(left)?.RouteOrder ?? int.MaxValue;
                    var rightOrder = CompOrNull<StationTransitComponent>(right)?.RouteOrder ?? int.MaxValue;
                    var order = leftOrder.CompareTo(rightOrder);
                    return order != 0 ? order : left.Id.CompareTo(right.Id);
                });
                if (StationList.Count == 1 && Enabled && _ticker.RunLevel == GameRunLevel.InRound)
                    SetupPublicTransit();
            }
            return;
        }

        if (index < 0)
            return;

        StationList.RemoveAt(index);
        if (index < Counter)
            Counter--;

        var shuttles = AllEntityQuery<TransitShuttleComponent>();
        while (shuttles.MoveNext(out _, out var shuttle))
        {
            if (shuttle.NextStation == uid)
                shuttle.NextStation = default;
        }
    }

    /// <summary>
    /// Again, this can and likely should be instructed to mappers to do, but just in case it was either forgotten or we are doing admemes,
    /// we make sure that the bus is (mostly) griefer protected and that it cant be hijacked
    /// </summary>
    private void OnShuttleStartup(EntityUid uid, TransitShuttleComponent component, ComponentStartup args)
    {
        EnsureComp<PreventPilotComponent>(uid);
        var prot = EnsureComp<ProtectedGridComponent>(uid);
        prot.PreventArtifactTriggers = true;
        prot.PreventEmpEvents = true;
        prot.PreventExplosions = true;
        prot.PreventFloorPlacement = true;
        prot.PreventFloorRemoval = true;
        prot.PreventRCDUse = true;

        _displayNames.SetName(uid, component.Name);

        _renameWarps.SyncWarpPointsToGrid(uid);
    }

    /// <summary>
    /// ensuring that pausing the shuttle for any reason doesnt mess up our timing
    /// </summary>
    private void OnShuttleUnpaused(EntityUid uid, TransitShuttleComponent component, ref EntityUnpausedEvent args)
    {
        component.NextTransfer += args.PausedTime;
    }

    private void OnShuttleArrival(EntityUid uid, TransitShuttleComponent comp, ref FTLCompletedEvent args)
    {
        comp.InTransit = false;
        comp.LastArrivalCooldown = TryComp<FTLComponent>(uid, out var ftl) ? ftl.StateTime.Length : TimeSpan.Zero;
        var waitTime = TimeSpan.FromSeconds(_cfgManager.GetCVar(NFCCVars.PublicTransitWaitTime));
        comp.NextTransfer = _timing.CurTime + waitTime;
        if (!EnsureNextStation(comp))
            return;
        SendTransitTimer(uid, comp, comp.NextStation, waitTime, docked: true);

        var consoleQuery = EntityQueryEnumerator<ShuttleConsoleComponent>();

        while (consoleQuery.MoveNext(out var consoleUid, out _))
        {
            if (Transform(consoleUid).GridUid == uid && TryComp(comp.NextStation, out MetaDataComponent? metadata))
            {
                var destinationString = metadata.EntityName;

                _chat.TrySendInGameICMessage(consoleUid, Loc.GetString("public-transit-arrival",
                        ("destination", destinationString), ("waittime", waitTime)),
                    InGameICChatType.Speak, ChatTransmitRange.HideChat, hideLog: true, checkRadioPrefix: false,
                    ignoreActionBlocker: true);
            }
        }
    }

    /// <summary>
    /// Here is our bus stop list handler. Theres probably a better way...
    /// First, sets our output to null just in case
    /// then, makes sure that our counter/index isnt out of range (reaching the end of the list will force you back to the beginning, like a loop)
    /// Then, it checks to make sure that there even is anything in the list
    /// and if so, we return the next station, and then increment our counter for the next time its ran
    /// </summary>
    private bool TryGetNextStation(EntityUid current, out EntityUid station)
    {
        for (var i = 0; i < StationList.Count; i++)
        {
            if (Counter >= StationList.Count)
                Counter = 0;

            station = StationList[Counter++];
            if (station != current && CanServe(station) && !IsPaused(station))
                return true;
        }

        station = default;
        return false;
    }

    internal bool EnsureNextStation(TransitShuttleComponent shuttle)
    {
        if (shuttle.NextStation != shuttle.CurrentStation && TryGetBusStop(shuttle.NextStation, out var enabled) && enabled)
            return true;

        return TryGetNextStation(shuttle.CurrentStation, out shuttle.NextStation);
    }

    /// <summary>
    /// We check the current time every tick, and if its not yet time, we just ignore.
    /// If the timer is ready, we send the shuttle on an FTL journey to the destination it has saved
    /// then we check our bus list, and if it returns true with the next station, we cache it on the component and reset the timer
    /// if it returns false or gives a bad grid, we are just going to FTL back to where we are and try again until theres a proper destination
    /// This could cause unintended behavior, if a destination is deleted while it's next in the cache, the shuttle is going to be stuck in FTL space
    /// However the timer is going to force it to FTL to the next bus stop
    /// If it happens that all bus stops are deleted and we never get a valid stop again, we are going to be stuck FTL'ing forever in ftl space
    /// but at that point, theres nowhere to return to anyway
    /// </summary>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (StationList.Count == 0)
            return;

        var query = EntityQueryEnumerator<TransitShuttleComponent, ShuttleComponent>();
        var curTime = _timing.CurTime;

        while (query.MoveNext(out var uid, out var comp, out var shuttle))
        {
            if (comp.InTransit || comp.NextTransfer > curTime || HasComp<FTLComponent>(uid) || !EnsureNextStation(comp))
                continue;

            // FTL to next station, but only if it exists.
            if (TryStartTransitJump(uid, shuttle, comp, comp.NextStation))
            {
                if (TryGetNextStation(comp.CurrentStation, out var nextStation) && nextStation is { Valid: true } destination)
                    comp.NextStation = destination;
                continue;
            }

            // Do not advance the route when a destination is unavailable. Retry after a short delay.
            comp.NextTransfer = curTime + TimeSpan.FromSeconds(5);
        }

        UpdateArrivalScreens(curTime);
    }

    private bool TryStartTransitJump(
        EntityUid shuttleUid,
        ShuttleComponent shuttle,
        TransitShuttleComponent transit,
        EntityUid destination)
    {
        if (!destination.Valid || Deleted(destination) || !TryComp(destination, out TransformComponent? destinationTransform))
            return false;

        // Public transit facilities may be ordinary grids rather than stations, so they do not
        // necessarily register their map as an FTL destination during StationPostInit.
        if (!_shuttles.TryAddFTLDestination(destinationTransform.MapID, true, false, false, out _))
            return false;

        _dockSystem.UndockDocks(shuttleUid);
        if (!_shuttles.FTLToDock(shuttleUid, shuttle, destination, hyperspaceTime: FlyTime, priorityTag: "DockTransit"))
            return false;

        transit.InTransit = true;
        // The transit flag gates the route update while the FTL component is active. Keep a
        // finite timestamp so pause/unpause adjustments cannot overflow the time serializer.
        transit.NextTransfer = _timing.CurTime + TimeSpan.FromHours(1);
        SendTransitTimer(shuttleUid, transit, destination, TimeSpan.FromSeconds(FlyTime), docked: false);
        transit.CurrentStation = destination;

        AnnounceDeparture(shuttleUid, destination);
        return true;
    }

    private void AnnounceDeparture(EntityUid shuttleUid, EntityUid destination)
    {
        if (!TryComp(destination, out MetaDataComponent? metadata))
            return;

        var destinationString = metadata.EntityName;
        var consoleQuery = EntityQueryEnumerator<ShuttleConsoleComponent>();
        while (consoleQuery.MoveNext(out var consoleUid, out _))
        {
            if (Transform(consoleUid).GridUid != shuttleUid)
                continue;

            _chat.TrySendInGameICMessage(consoleUid, Loc.GetString("public-transit-departure",
                    ("destination", destinationString), ("flytime", FlyTime)),
                InGameICChatType.Speak, ChatTransmitRange.HideChat, hideLog: true, checkRadioPrefix: false,
                ignoreActionBlocker: true);
        }
    }

    private void SendTransitTimer(
        EntityUid shuttleUid,
        TransitShuttleComponent transit,
        EntityUid destination,
        TimeSpan duration,
        bool docked)
    {
        if (!TryComp<DeviceNetworkComponent>(shuttleUid, out var network))
            return;

        var travelTime = TimeSpan.FromSeconds(FlyTime);
        var payload = new NetworkPayload
        {
            [ShuttleTimerMasks.ShuttleMap] = shuttleUid,
            [ShuttleTimerMasks.ShuttleTime] = duration,
            [ShuttleTimerMasks.SourceTime] = docked ? duration : TimeSpan.Zero,
            [ShuttleTimerMasks.DestTime] = docked ? duration + travelTime : duration,
            [ShuttleTimerMasks.Docked] = docked,
        };

        if (transit.CurrentStation.Valid)
            payload[ShuttleTimerMasks.SourceMap] = transit.CurrentStation;

        if (destination.Valid)
            payload[ShuttleTimerMasks.DestMap] = destination;

        _deviceNetwork.QueuePacket(shuttleUid, null, payload, network.TransmitFrequency, network: network.DeviceNetId, device: network);
    }

    /// <summary>
    /// Here is handling a simple CVAR change to enable/disable the system
    /// if the cvar is changed to enabled, we setup the transit system
    /// if its changed to disabled, we delete any bus grids that exist
    /// along with anyone/thing riding the bus
    /// you've been warned
    /// </summary>
    private void SetTransit(bool obj)
    {
        Enabled = obj;

        if (Enabled)
        {
            SetupPublicTransit();
        }
        else
        {
            var shuttleQuery = AllEntityQuery<TransitShuttleComponent>();

            while (shuttleQuery.MoveNext(out var uid, out _))
            {
                QueueDel(uid);
            }
        }
    }

    /// <summary>
    /// Simple cache reflection
    /// </summary>
    private void SetFly(float obj)
    {
        FlyTime = obj;
    }

    /// <summary>
    /// Here is where we handle setting up the transit system, including sanity checks.
    /// This is called multiple times, from a few different sources, to ensure that if the system is activated dynamically
    /// it will still function as intended
    /// </summary>
    private void SetupPublicTransit()
    {
        if (StationList.Count == 0)
            return;

        // If a public bus alraedy exists, we simply return. No need to set up the system again.
        var query = AllEntityQuery<TransitShuttleComponent>();
        while (query.MoveNext(out var euid, out _))
        {
            if (!TerminatingOrDeleted(euid) && !EntityManager.IsQueuedForDeletion(euid))
                return;
        }

        // Spawn the bus onto a dummy map
        var dummyMapUid = _map.CreateMap(out var dummyMap);
        var busMap = new ResPath(_cfgManager.GetCVar(NFCCVars.PublicTransitBusMap));
        if (_loader.TryLoadGrid(dummyMap, busMap, out var shuttleEnt))
        {
            var shuttle = shuttleEnt.Value;
            var shuttleComp = Comp<ShuttleComponent>(shuttle);
            // Here we are making sure that the shuttle has the TransitShuttle comp onto it, in case of dynamically changing the bus grid
            var transitComp = EnsureComp<TransitShuttleComponent>(shuttle);

            //We run our bus station function to try to get a valid station to FTL to. If for some reason, there are no bus stops, we will instead just delete the shuttle
            if (TryGetNextStation(default, out var destination))
            {
                transitComp.NextStation = destination;
                if (!TryStartTransitJump(shuttle, shuttleComp, transitComp, destination))
                    QueueDel(shuttle);
                else
                {
                    // Since the initial cached value of the next station is actually the one we are
                    // starting from, advance once so the first completed stop has a real destination.
                    if (TryGetNextStation(destination, out var firstStop) && firstStop is { Valid: true } firstDestination)
                        transitComp.NextStation = firstDestination;
                }
            }
            else
                QueueDel(shuttle);
        }

        // the FTL sequence takes a few seconds to warm up and send the grid, so we give the temp dummy map
        // some buffer time before calling a self-delete
        var timer = AddComp<TimedDespawnComponent>(dummyMapUid);
        timer.Lifetime = _shuttles.DefaultStartupTime + 15f;
    }
}
