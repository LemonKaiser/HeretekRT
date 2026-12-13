using Content.Shared._WH40K.Activities;
using Content.Shared._WH40K.SectorMap;
using Content.Shared._WH40K.SectorMap.Prototypes;
using Content.Shared.Administration;
using Content.Shared.Eui;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._WH40K.Administration.WorldEvents;

[Serializable, NetSerializable]
public enum WorldEventCategory : byte
{
    WarpIncident,
    SectorSetPiece,
    SectorEncounter,
    SectorIntelRoute,
    SectorArrival,
    BossAndGameRule,
    PlanetaryCycle,
}

[Serializable, NetSerializable]
public enum WorldEventControlKind : byte
{
    ActivityTemplate,
    WarpIncident,
    SectorArrival,
    BossEncounter,
    GameRule,
    ChaosDungeon,
    WeatherSchedule,
}

[Serializable, NetSerializable]
public enum WorldEventsAdminAction : byte
{
    Refresh,
    ToggleEventsEnabled,
    ToggleWeatherSchedule,
    SetDirectorFocus,
    RollDirectorActivity,
    ReconcileDirectorOrphans,
    StartActivity,
    MaterializeActivityNearMe,
    StopActivity,
    CompleteActivity,
    TriggerWarpIncidentNow,
    QueueWarpIncidentNextJump,
    StopWarpIncident,
    StartArrival,
    StopArrival,
    SpawnBossEncounter,
    StopBoss,
    StartGameRule,
    StopGameRule,
    TriggerSchedulerNow,
    ResetChaosDungeonQuota,
    StopChaosDungeonInstance,
    StartPlanetWeather,
    StopPlanetWeather,
    TeleportToTarget,
    TeleportToChaosDungeonPad,
    ResetBossEncounterLimit,
}

public static class WorldEventsAdminAccess
{
    public static AdminFlags Required(WorldEventsAdminAction action) => AdminFlags.Fun | (action switch
    {
        WorldEventsAdminAction.ToggleEventsEnabled or
            WorldEventsAdminAction.ToggleWeatherSchedule => AdminFlags.Server,
        WorldEventsAdminAction.StartArrival or
            WorldEventsAdminAction.StopArrival or
            WorldEventsAdminAction.TeleportToTarget or
            WorldEventsAdminAction.TeleportToChaosDungeonPad => AdminFlags.Admin,
        _ => AdminFlags.None,
    });
}

[Serializable, NetSerializable]
public sealed record WorldEventParameter(string Label, string Value);

[Serializable, NetSerializable]
public sealed record WorldEventCatalogItem(
    string Key,
    string PrototypeId,
    WorldEventCategory Category,
    WorldEventControlKind ControlKind,
    string Title,
    string Summary,
    string WhereShort,
    string WhereDetailed,
    string ChanceOrWeightSummary,
    bool NaturalInCurrentMode,
    string AvailabilityNote,
    WorldEventParameter[] Settings,
    string[] EligibleSystems,
    string? FixedSurfaceId,
    bool IsRouteScoped,
    bool SupportsMaterializeNearAdmin,
    string[] Variants,
    int DefaultDurationSeconds);

[Serializable, NetSerializable]
public sealed record WorldEventCatalogDynamicState(
    string Key,
    int ActiveCount,
    int EffectiveWeight,
    int CooldownSecondsLeft);

[Serializable, NetSerializable]
public sealed record WorldEventsDirectorSnapshot(
    bool Active,
    int RoundSeed,
    int DayIndex,
    KoronusActivityDayFocus DayFocus,
    int NextSpawnSeconds,
    int ActiveCount,
    int MaxActive,
    int HistoryCount,
    int EligibleRoutes,
    int Leases,
    int OwnedEntities,
    int OwnedGrids,
    int OwnedNpcs,
    int OrphanCandidates);

[Serializable, NetSerializable]
public sealed record WorldActiveActivityInfo(
    long InstanceId,
    string TemplateId,
    string Title,
    string TargetLabel,
    string SystemId,
    KoronusActivityState State,
    KoronusActivityExecutionKind Execution,
    int SecondsLeft,
    bool HasObjective,
    NetEntity TeleportTarget);

[Serializable, NetSerializable]
public sealed record WorldActivityHistoryInfo(
    long InstanceId,
    string TemplateId,
    string Title,
    string TargetLabel,
    string Reason,
    string TimeLabel);

[Serializable, NetSerializable]
public sealed record WorldShuttleInfo(
    NetEntity Shuttle,
    string Name,
    string LocationLabel,
    bool InFtl,
    bool InProtectedZone,
    int LivingCrew,
    KoronusWarpIncident ActiveIncident,
    KoronusWarpIncident PlannedIncident,
    KoronusWarpRisk Risk,
    bool Triggered,
    bool WaveSpawned,
    bool Resolved,
    int SecondsLeft,
    int AliveBoarders);

[Serializable, NetSerializable]
public sealed record WorldArrivalStatusInfo(
    string SystemId,
    string SystemName,
    KoronusArrivalKind Kind,
    string TemplateId,
    int NextSeconds,
    int ArrivalSeconds,
    int DepartureSeconds,
    bool ActiveOrIncoming,
    int GridCount,
    NetEntity FirstGrid);

[Serializable, NetSerializable]
public sealed record WorldActiveBossInfo(
    NetEntity Boss,
    string PrototypeId,
    string Name,
    string LocationLabel,
    MapId MapId,
    string Coordinates,
    bool Dead);

[Serializable, NetSerializable]
public sealed record WorldActiveGameRuleInfo(
    NetEntity RuleEntity,
    string PrototypeId,
    string Title,
    bool IsScheduler,
    int NextSchedulerSeconds,
    bool Stoppable);

[Serializable, NetSerializable]
public sealed record WorldChaosDungeonInstanceInfo(
    NetEntity Ship,
    string ShipName,
    string State,
    MapId MapId,
    int Participants,
    int SecondsLeft,
    bool BossAlive,
    NetEntity TeleportTarget);

[Serializable, NetSerializable]
public sealed record WorldChaosDungeonStatus(
    int UsedSlots,
    int MaxSlots,
    int RefreshSecondsLeft,
    WorldChaosDungeonInstanceInfo[] Instances);

[Serializable, NetSerializable]
public sealed record WorldSurfaceWeatherInfo(
    MapId MapId,
    string SurfaceId,
    string SurfaceName,
    string SystemId,
    string ScheduleId,
    string CurrentWeather,
    int WeatherSecondsLeft,
    int NextChangeSeconds,
    bool Paused,
    NetEntity TeleportTarget);

[Serializable, NetSerializable]
public sealed record WorldSectorSystemOverview(
    string SystemId,
    string Name,
    MapId MapId,
    bool Loaded,
    bool Paused,
    bool ActivityEligible,
    bool ArrivalsEligible,
    bool BossEligible,
    string SafetySummary,
    string FixedEventsSummary,
    string PlanetsSummary);

[Serializable, NetSerializable]
public sealed record WorldWarpRouteOverview(
    string RouteId,
    string FromId,
    string FromName,
    string ToId,
    string ToName,
    bool Bidirectional,
    bool ActivityEligible,
    string BaseClass,
    KoronusWarpRisk EffectiveRisk,
    int IncidentChancePercent,
    float TravelMultiplier,
    string PossibleIncidentsSummary);

[Serializable, NetSerializable]
public sealed record WorldEventsAdminResult(string Message = "", bool Error = false);

[Serializable, NetSerializable]
public sealed class WorldEventsAdminEuiState : EuiStateBase
{
    public int Epoch { get; init; }
    public int CatalogRevision { get; init; }
    public bool Busy { get; init; }
    public int CompletedRequest { get; init; }
    public bool IsKoronusRound { get; init; }
    public string RoundDurationText { get; init; } = "";
    public bool EventsEnabled { get; init; }
    public bool WeatherScheduleEnabled { get; init; }
    public WorldEventsAdminAction[] AllowedActions { get; init; } = [];
    public WorldEventCatalogItem[]? Catalog { get; init; }
    public WorldEventCatalogDynamicState[] DynamicStates { get; init; } = [];
    public WorldEventsDirectorSnapshot Director { get; init; } = new(false, 0, 0, KoronusActivityDayFocus.Neutral, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    public WorldActiveActivityInfo[] ActiveActivities { get; init; } = [];
    public WorldActivityHistoryInfo[] RecentHistory { get; init; } = [];
    public WorldShuttleInfo[] Shuttles { get; init; } = [];
    public WorldArrivalStatusInfo[] Arrivals { get; init; } = [];
    public WorldActiveBossInfo[] ActiveBosses { get; init; } = [];
    public WorldActiveGameRuleInfo[] ActiveGameRules { get; init; } = [];
    public WorldChaosDungeonStatus ChaosDungeon { get; init; } = new(0, 3, 0, []);
    public WorldSurfaceWeatherInfo[] SurfaceWeathers { get; init; } = [];
    public WorldSectorSystemOverview[] Systems { get; init; } = [];
    public WorldWarpRouteOverview[] Routes { get; init; } = [];
    public WorldEventsAdminResult Result { get; init; } = new();
}

[Serializable, NetSerializable]
public sealed class WorldEventsAdminRequest(
    WorldEventsAdminAction action,
    int epoch,
    string prototypeOrKey = "",
    string systemId = "",
    string secondaryId = "",
    string variant = "",
    long instanceId = 0,
    NetEntity targetEntity = default,
    MapId targetMapId = default,
    int number = 0,
    bool flag = false,
    int requestId = 0) : EuiMessageBase
{
    public WorldEventsAdminAction Action { get; } = action;
    public int Epoch { get; } = epoch;
    public string PrototypeOrKey { get; } = prototypeOrKey;
    public string SystemId { get; } = systemId;
    public string SecondaryId { get; } = secondaryId;
    public string Variant { get; } = variant;
    public long InstanceId { get; } = instanceId;
    public NetEntity TargetEntity { get; } = targetEntity;
    public MapId TargetMapId { get; } = targetMapId;
    public int Number { get; } = number;
    public bool Flag { get; } = flag;
    public int RequestId { get; } = requestId;
}
