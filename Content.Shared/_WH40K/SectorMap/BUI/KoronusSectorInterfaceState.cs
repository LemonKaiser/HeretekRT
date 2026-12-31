using System.Numerics;
using Content.Shared.Shuttles.Systems;
using Content.Shared.Timing;
using Content.Shared._Mono.Sector.Datums;
using Content.Shared._WH40K.Activities;
using Robust.Shared.Maths;
using Robust.Shared.Serialization;

namespace Content.Shared._WH40K.SectorMap.BUI;

/// <summary>
/// Authored Koronus topology exposed by a shuttle console. The server remains authoritative for every jump.
/// </summary>
[Serializable, NetSerializable]
public sealed class KoronusSectorInterfaceState
{
    public bool Available;
    public bool CanJump;
    public string? CurrentSystem;
    public List<KoronusSectorNodeState> Systems;
    public List<KoronusSectorRouteState> Routes;
    public List<KoronusActivityMarkerState> ActivityMarkers;
    public List<KoronusActivityDossierState> ActivityDossiers;
    public List<KoronusStrategicOutpostState> StrategicOutposts;
    public KoronusSectorTravelState? WarpTravel;

    public KoronusSectorInterfaceState(
        bool available,
        bool canJump,
        string? currentSystem,
        List<KoronusSectorNodeState> systems,
        List<KoronusSectorRouteState> routes,
        KoronusSectorTravelState? warpTravel = null,
        List<KoronusActivityMarkerState>? activityMarkers = null,
        List<KoronusActivityDossierState>? activityDossiers = null,
        List<KoronusStrategicOutpostState>? strategicOutposts = null)
    {
        Available = available;
        CanJump = canJump;
        CurrentSystem = currentSystem;
        Systems = systems;
        Routes = routes;
        ActivityMarkers = activityMarkers ?? [];
        ActivityDossiers = activityDossiers ?? [];
        StrategicOutposts = strategicOutposts ?? [];
        WarpTravel = warpTravel;
    }

    public static KoronusSectorInterfaceState Unavailable() => new(false, false, null, new(), new());
}

/// <summary>
/// Presentation-only information about a Koronus jump already accepted by the server.
/// It never authorizes navigation; the server validates every new request separately.
/// </summary>
[Serializable, NetSerializable]
public sealed class KoronusSectorTravelState
{
    public string OriginSystem;
    public string DestinationSystem;
    public FTLState State;
    public StartEndTime StateTime;
    public KoronusWarpRisk Risk;
    public KoronusWarpIncident Incident;

    public KoronusSectorTravelState(
        string originSystem,
        string destinationSystem,
        FTLState state,
        StartEndTime stateTime,
        KoronusWarpRisk risk = KoronusWarpRisk.Stable,
        KoronusWarpIncident incident = KoronusWarpIncident.None)
    {
        OriginSystem = originSystem;
        DestinationSystem = destinationSystem;
        State = state;
        StateTime = stateTime;
        Risk = risk;
        Incident = incident;
    }
}

[Serializable, NetSerializable]
public sealed class KoronusSectorNodeState
{
    public string Id;
    public string Name;
    public Vector2 Position;
    public bool Enabled;
    public bool Current;
    public bool Reachable;

    public KoronusSectorNodeState(string id, string name, Vector2 position, bool enabled, bool current, bool reachable)
    {
        Id = id;
        Name = name;
        Position = position;
        Enabled = enabled;
        Current = current;
        Reachable = reachable;
    }
}

[Serializable, NetSerializable]
public sealed class KoronusSectorRouteState
{
    public string From;
    public string To;
    public string RouteClass;
    public bool Enabled;
    public float TravelTimeMultiplier;
    public bool Bidirectional;

    public KoronusSectorRouteState(string from, string to, string routeClass, bool enabled,
        float travelTimeMultiplier = 1f, bool bidirectional = true)
    {
        From = from;
        To = to;
        RouteClass = routeClass;
        Enabled = enabled;
        TravelTimeMultiplier = travelTimeMultiplier;
        Bidirectional = bidirectional;
    }
}

[Serializable, NetSerializable]
public sealed class KoronusStrategicOutpostState
{
    public string SystemId;
    public string OutpostName;
    public SectorControl Control;
    public string? OwnerId;
    public string? OwnerName;
    public Color? OwnerColor;
    public int Fuel;
    public int Munitions;
    public int Parts;
    public bool HasDrydock;
    public Vector2? LocalSignalOffset;

    public KoronusStrategicOutpostState(
        string systemId,
        string outpostName,
        SectorControl control,
        string? ownerId,
        string? ownerName,
        Color? ownerColor,
        int fuel,
        int munitions,
        int parts,
        bool hasDrydock,
        Vector2? localSignalOffset = null)
    {
        SystemId = systemId;
        OutpostName = outpostName;
        Control = control;
        OwnerId = ownerId;
        OwnerName = ownerName;
        OwnerColor = ownerColor;
        Fuel = fuel;
        Munitions = munitions;
        Parts = parts;
        HasDrydock = hasDrydock;
        LocalSignalOffset = localSignalOffset;
    }
}
