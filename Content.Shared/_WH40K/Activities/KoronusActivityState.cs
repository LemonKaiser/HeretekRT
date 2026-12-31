namespace Content.Shared._WH40K.Activities;

/// <summary>
/// Authoritative lifecycle states for one Koronus activity instance.
/// Terminal states never transition again.
/// </summary>
public enum KoronusActivityState : byte
{
    Candidate,
    Briefed,
    Available,
    Engaged,
    Resolving,
    CleanupPending,
    Archived,
}

public enum KoronusActivityTerminalReason : byte
{
    Completed,
    Defeated,
    Contained,
    Evaded,
    Expired,
    Abandoned,
    SafetyViolation,
    TargetUnreachable,
    ParticipantsLost,
    OwnedEntityMissing,
    ContentAuditFailed,
    RoundEnded,
}

public enum KoronusActivityDayFocus : byte
{
    Neutral,
    Trade,
    Exploration,
    Rescue,
    Warp,
    Raiders,
    TyranidTrace,
    AncientSignal,
}

public enum KoronusActivityMarkerLane : byte
{
    Ambient,
    Route,
    Vessel,
    Surface,
    Orbit,
    Grid,
    Threat,
    Arc,
}

public enum KoronusActivityFamily : byte
{
    State,
    Route,
    VesselSignal,
    Threat,
}

/// <summary>
/// Selects the server-only executor used after an otherwise ordinary activity marker is reached.
/// None preserves the stage-two data-only behaviour.
/// </summary>
public enum KoronusActivityExecutionKind : byte
{
    None,
    SurfaceVoxBeacon,
    SurfaceRescueFlare,
    OrbitAuspexProbe,
    HostileDoppelgangerEcho,
    HostileHormagauntProbe,
    HostileWarpRunnerPack,
    OrbitSecureCacheGrid,
    OrbitSalvageClusterGrid,
    OrbitRescuePodGrid,
    OrbitLostCargoGrid,
    OrbitDerelictWreckGrid,
    RaiderCutterCacheGrid,
    AivoriusBlackBoxSetPiece,
    FoulstoneSurveySetPiece,
    SottosIceRescueSetPiece,
    AivoriusCargoSetPiece,
    FoulstoneMineshaftSetPiece,
    SottosColdRelaySetPiece,
    FoulstoneAssayAnnexSetPiece,
    SottosCryoArchiveSetPiece,
    AivoriusSurveyCutterDockSetPiece,
    ExpeditionMonolith,
    ExpeditionWeaponsCache,
    ExpeditionVault,
    ExpeditionRaiderBoarding,
    ExpeditionWreckSalvage,
    ExpeditionWreckRescue,
    ExpeditionBasaltSurvey,
    ExpeditionSnowRescue,
    ExpeditionCaveSurvey,
    ExpeditionChromiteSurvey,
    ExpeditionScrapSurvey,
    ExpeditionInfestedShip,
    ExpeditionMachineSalvage,
    ExpeditionPromethiumTanker,
    ExpeditionAutomatonGunship,
    ExpeditionImperialHauler,
    ExpeditionHeretekBiolab,
    ExpeditionRuinedCruiser,
    ExpeditionCorruptedForge,
}

/// <summary>
/// Footfall consumers for recovered expedition property, plus a unified Universal intake
/// that accepts all approved trophies and rescued survivors.
/// </summary>
public enum KoronusActivityTrophyConsumer : byte
{
    AivoriusArchive,
    FoulstoneSurvey,
    CargoOfficio,
    MinersGuild,
    Medicae,
    AstropathicRelay,
    Universal,
}

/// <summary>
/// Read-only escalation state of a hostile sector contact. It is kept separately from the
/// generic lifecycle so a threat can be shown as intelligence before it is materialized.
/// </summary>
public enum KoronusActivityThreatState : byte
{
    None,
    Intel,
    Active,
    Contained,
    Defeated,
    Evaded,
    SafetyViolation,
}

public enum KoronusActivityThreatLevel : byte
{
    None,
    Intel,
    Contained,
    Combat,
    Vessel,
}

public enum KoronusActivityThreatFamily : byte
{
    None,
    Warp,
    Tyranid,
    Raider,
}

public enum KoronusActivityRisk : byte
{
    Informational,
    Low,
    Moderate,
    High,
}

public enum KoronusActivityReliability : byte
{
    Verified,
    Partial,
    Suspicious,
    Stale,
}

public enum KoronusActivityRejectReason : byte
{
    None,
    DirectorInactive,
    UnknownSystem,
    DisabledSystem,
    NotActivityEligible,
    UnloadedSystem,
    MapMismatch,
    ProtectedArea,
    ProtectedGrid,
    ShuttleInFtl,
    PlanetaryTransit,
    NoLivingParticipants,
    GhostContent,
    UnsafeGridContent,
}

public static class KoronusActivityRuntimePolicy
{
    public const int MinimumActiveActivities = 5;
    public const int MaximumActiveActivities = 8;

    public static bool IsSystemEligible(string systemId, bool enabled, bool activityEligible)
    {
        return enabled && activityEligible && systemId != "Footfall";
    }

    public static int GetInitialPopulation(int eligibleSystemCount, int templateCount)
    {
        return eligibleSystemCount > 0 ? Math.Clamp(templateCount, 0, MinimumActiveActivities) : 0;
    }

    public static bool IsPhysicalExecution(KoronusActivityExecutionKind execution)
    {
        return IsObjectiveExecution(execution) || IsHostileExecution(execution) || IsGridExecution(execution) ||
               IsSetPieceExecution(execution);
    }

    public static bool IsObjectiveExecution(KoronusActivityExecutionKind execution)
    {
        return execution is KoronusActivityExecutionKind.SurfaceVoxBeacon or
            KoronusActivityExecutionKind.SurfaceRescueFlare or
            KoronusActivityExecutionKind.OrbitAuspexProbe;
    }

    public static bool IsHostileExecution(KoronusActivityExecutionKind execution)
    {
        return execution is KoronusActivityExecutionKind.HostileDoppelgangerEcho or
            KoronusActivityExecutionKind.HostileHormagauntProbe or
            KoronusActivityExecutionKind.HostileWarpRunnerPack;
    }

    /// <summary>
    /// A grid activity always builds one new static grid on an already loaded system map. It never
    /// accepts a map path, a shuttle grid, a docking target or a player ship as input.
    /// </summary>
    public static bool IsGridExecution(KoronusActivityExecutionKind execution)
    {
        return execution is KoronusActivityExecutionKind.OrbitSecureCacheGrid or
            KoronusActivityExecutionKind.OrbitSalvageClusterGrid or
            KoronusActivityExecutionKind.OrbitRescuePodGrid or
            KoronusActivityExecutionKind.OrbitLostCargoGrid or
            KoronusActivityExecutionKind.OrbitDerelictWreckGrid or
            KoronusActivityExecutionKind.RaiderCutterCacheGrid;
    }

    /// <summary>
    /// Authored locations and independent expeditions share the extraction lifecycle. Their
    /// layouts and recoverables are code-approved; YAML cannot introduce an arbitrary map or
    /// ghost-driven ship. Only the survey cutter can create a receive-only docking port.
    /// </summary>
    public static bool IsSetPieceExecution(KoronusActivityExecutionKind execution)
    {
        return KoronusExpeditionCatalog.IsExpedition(execution) ||
            execution is KoronusActivityExecutionKind.AivoriusBlackBoxSetPiece or
            KoronusActivityExecutionKind.FoulstoneSurveySetPiece or
            KoronusActivityExecutionKind.SottosIceRescueSetPiece or
            KoronusActivityExecutionKind.AivoriusCargoSetPiece or
            KoronusActivityExecutionKind.FoulstoneMineshaftSetPiece or
            KoronusActivityExecutionKind.SottosColdRelaySetPiece or
            KoronusActivityExecutionKind.FoulstoneAssayAnnexSetPiece or
            KoronusActivityExecutionKind.SottosCryoArchiveSetPiece or
            KoronusActivityExecutionKind.AivoriusSurveyCutterDockSetPiece;
    }

    /// <summary>
    /// Only the Aivorius survey cutter may retain a real docking port. Keeping this separate from
    /// the broader set-piece predicate makes a future map profile opt in explicitly.
    /// </summary>
    public static bool IsDockableSetPieceExecution(KoronusActivityExecutionKind execution)
    {
        return execution == KoronusActivityExecutionKind.AivoriusSurveyCutterDockSetPiece ||
               KoronusExpeditionCatalog.TryGet(execution, out var expedition) && expedition.AllowsDocking;
    }

    public static bool RequiresSurface(KoronusActivityExecutionKind execution)
    {
        return execution is KoronusActivityExecutionKind.SurfaceVoxBeacon or
            KoronusActivityExecutionKind.SurfaceRescueFlare or
            KoronusActivityExecutionKind.HostileDoppelgangerEcho or
            KoronusActivityExecutionKind.HostileHormagauntProbe;
    }

    public static bool RequiresSystemLease(KoronusActivityExecutionKind execution)
    {
        return KoronusExpeditionCatalog.IsExpedition(execution) ||
            execution is KoronusActivityExecutionKind.OrbitAuspexProbe or
            KoronusActivityExecutionKind.HostileWarpRunnerPack or
            KoronusActivityExecutionKind.OrbitSecureCacheGrid or
            KoronusActivityExecutionKind.OrbitSalvageClusterGrid or
            KoronusActivityExecutionKind.OrbitRescuePodGrid or
            KoronusActivityExecutionKind.OrbitLostCargoGrid or
            KoronusActivityExecutionKind.OrbitDerelictWreckGrid or
            KoronusActivityExecutionKind.RaiderCutterCacheGrid or
            KoronusActivityExecutionKind.AivoriusBlackBoxSetPiece or
            KoronusActivityExecutionKind.FoulstoneSurveySetPiece or
            KoronusActivityExecutionKind.SottosIceRescueSetPiece or
            KoronusActivityExecutionKind.AivoriusCargoSetPiece or
            KoronusActivityExecutionKind.FoulstoneMineshaftSetPiece or
            KoronusActivityExecutionKind.SottosColdRelaySetPiece or
            KoronusActivityExecutionKind.FoulstoneAssayAnnexSetPiece or
            KoronusActivityExecutionKind.SottosCryoArchiveSetPiece or
            KoronusActivityExecutionKind.AivoriusSurveyCutterDockSetPiece;
    }

    public static bool IsThreatTerminalReason(KoronusActivityTerminalReason reason)
    {
        return reason is KoronusActivityTerminalReason.Defeated or
            KoronusActivityTerminalReason.Contained or
            KoronusActivityTerminalReason.Evaded or
            KoronusActivityTerminalReason.TargetUnreachable or
            KoronusActivityTerminalReason.OwnedEntityMissing or
            KoronusActivityTerminalReason.ContentAuditFailed or
            KoronusActivityTerminalReason.SafetyViolation or
            KoronusActivityTerminalReason.ParticipantsLost;
    }

    /// <summary>
    /// Stage four has no generic hostile prototype pool. Both ids are checked together so a
    /// future YAML weight change cannot turn a known marker into a ghost-capable or structural
    /// damage NPC encounter.
    /// </summary>
    public static bool IsApprovedHostilePrototype(
        KoronusActivityExecutionKind execution,
        string anchorPrototypeId,
        string hostilePrototypeId)
    {
        return execution switch
        {
            KoronusActivityExecutionKind.HostileDoppelgangerEcho =>
                anchorPrototypeId == "KoronusActivityWarpThreatBeacon" &&
                hostilePrototypeId == "MobWH40KWarpDoppelganger",
            KoronusActivityExecutionKind.HostileHormagauntProbe =>
                anchorPrototypeId == "KoronusActivityBiosignalNode" &&
                hostilePrototypeId == "MobHormagaunt",
            KoronusActivityExecutionKind.HostileWarpRunnerPack =>
                anchorPrototypeId == "KoronusActivityRiftProbe" &&
                hostilePrototypeId == "MobWH40KWarpRunner",
            _ => false,
        };
    }

    /// <summary>
    /// The grid executor has a deliberately closed objective catalogue. A template cannot redirect
    /// it to arbitrary map content merely by changing a prototype id in YAML.
    /// </summary>
    public static bool IsApprovedGridObjective(
        KoronusActivityExecutionKind execution,
        string objectivePrototypeId)
    {
        return execution switch
        {
            KoronusActivityExecutionKind.OrbitSecureCacheGrid =>
                objectivePrototypeId == "KoronusActivitySecureCache",
            KoronusActivityExecutionKind.OrbitSalvageClusterGrid =>
                objectivePrototypeId == "KoronusActivitySalvageBlackBox",
            KoronusActivityExecutionKind.OrbitRescuePodGrid =>
                objectivePrototypeId == "KoronusActivityRescuePodLog",
            KoronusActivityExecutionKind.OrbitLostCargoGrid =>
                objectivePrototypeId == "KoronusActivityLostCargoManifest",
            KoronusActivityExecutionKind.OrbitDerelictWreckGrid =>
                objectivePrototypeId == "KoronusActivityDerelictCogitator",
            KoronusActivityExecutionKind.RaiderCutterCacheGrid =>
                objectivePrototypeId == "KoronusActivityRaiderCutterCache",
            _ => false,
        };
    }

    /// <summary>
    /// Returns the only sector system in which an authored set piece can be advertised. This
    /// prevents a broad template weight or a future selector change from moving a surface ruin
    /// into Footfall or an unrelated system.
    /// </summary>
    public static bool TryGetSetPieceSystem(
        KoronusActivityExecutionKind execution,
        out string systemId)
    {
        switch (execution)
        {
            case KoronusActivityExecutionKind.AivoriusBlackBoxSetPiece:
                systemId = "Aivorius";
                return true;
            case KoronusActivityExecutionKind.FoulstoneSurveySetPiece:
                systemId = "Trinnitos";
                return true;
            case KoronusActivityExecutionKind.SottosIceRescueSetPiece:
                systemId = "SottosTomb";
                return true;
            case KoronusActivityExecutionKind.AivoriusCargoSetPiece:
                systemId = "Aivorius";
                return true;
            case KoronusActivityExecutionKind.FoulstoneMineshaftSetPiece:
                systemId = "Trinnitos";
                return true;
            case KoronusActivityExecutionKind.SottosColdRelaySetPiece:
                systemId = "SottosTomb";
                return true;
            case KoronusActivityExecutionKind.FoulstoneAssayAnnexSetPiece:
                systemId = "Trinnitos";
                return true;
            case KoronusActivityExecutionKind.SottosCryoArchiveSetPiece:
                systemId = "SottosTomb";
                return true;
            case KoronusActivityExecutionKind.AivoriusSurveyCutterDockSetPiece:
                systemId = "Aivorius";
                return true;
            default:
                systemId = string.Empty;
                return false;
        }
    }

    /// <summary>
    /// Surface-only set pieces have a second fixed boundary. Aivorius is intentionally orbit-only
    /// so the black box cannot cause an unrelated planetary surface to load or receive content.
    /// </summary>
    public static bool IsApprovedSetPieceSurface(
        KoronusActivityExecutionKind execution,
        string? surfaceId)
    {
        if (KoronusExpeditionCatalog.IsExpedition(execution))
            return surfaceId == null;

        return execution switch
        {
            KoronusActivityExecutionKind.AivoriusBlackBoxSetPiece => surfaceId == null,
            KoronusActivityExecutionKind.FoulstoneSurveySetPiece => surfaceId == "FoulstoneSurface",
            KoronusActivityExecutionKind.SottosIceRescueSetPiece => surfaceId == "SottosTombIceSurface",
            KoronusActivityExecutionKind.AivoriusCargoSetPiece => surfaceId == null,
            KoronusActivityExecutionKind.FoulstoneMineshaftSetPiece => surfaceId == "FoulstoneSurface",
            KoronusActivityExecutionKind.SottosColdRelaySetPiece => surfaceId == "SottosTombIceSurface",
            KoronusActivityExecutionKind.FoulstoneAssayAnnexSetPiece => surfaceId == "FoulstoneSurface",
            KoronusActivityExecutionKind.SottosCryoArchiveSetPiece => surfaceId == "SottosTombIceSurface",
            KoronusActivityExecutionKind.AivoriusSurveyCutterDockSetPiece => surfaceId == null,
            _ => false,
        };
    }

    /// <summary>
    /// The recovered item is an objective, not a loot table. Pairing execution and prototype here
    /// ensures a YAML edit cannot turn a set-piece marker into an arbitrary item spawn.
    /// </summary>
    public static bool IsApprovedSetPieceObjective(
        KoronusActivityExecutionKind execution,
        string objectivePrototypeId)
    {
        if (KoronusExpeditionCatalog.TryGet(execution, out var expedition))
            return objectivePrototypeId == expedition.Objective;

        return execution switch
        {
            KoronusActivityExecutionKind.AivoriusBlackBoxSetPiece =>
                objectivePrototypeId == "KoronusMissionBlackBox",
            KoronusActivityExecutionKind.FoulstoneSurveySetPiece =>
                objectivePrototypeId == "KoronusFoulstoneSurveyCase",
            KoronusActivityExecutionKind.SottosIceRescueSetPiece =>
                objectivePrototypeId == "KoronusSottosRescuePatient",
            KoronusActivityExecutionKind.AivoriusCargoSetPiece =>
                objectivePrototypeId == "KoronusAivoriusCargoManifest",
            KoronusActivityExecutionKind.FoulstoneMineshaftSetPiece =>
                objectivePrototypeId == "KoronusFoulstoneMineCore",
            KoronusActivityExecutionKind.SottosColdRelaySetPiece =>
                objectivePrototypeId == "KoronusSottosRelayCipher",
            KoronusActivityExecutionKind.FoulstoneAssayAnnexSetPiece =>
                objectivePrototypeId == "KoronusFoulstoneAssaySample",
            KoronusActivityExecutionKind.SottosCryoArchiveSetPiece =>
                objectivePrototypeId == "KoronusSottosCryoSample",
            KoronusActivityExecutionKind.AivoriusSurveyCutterDockSetPiece =>
                objectivePrototypeId == "KoronusAivoriusCutterFlightLog",
            _ => false,
        };
    }

    public static bool IsApprovedSetPieceHostile(KoronusActivityExecutionKind execution, string prototype)
    {
        if (KoronusExpeditionCatalog.TryGet(execution, out var expedition))
            return expedition.Guardian == prototype;

        return execution switch
        {
            KoronusActivityExecutionKind.AivoriusBlackBoxSetPiece or
            KoronusActivityExecutionKind.AivoriusCargoSetPiece or
            KoronusActivityExecutionKind.FoulstoneSurveySetPiece or
            KoronusActivityExecutionKind.AivoriusSurveyCutterDockSetPiece => prototype == "MobWH40KActivityRaiderDeckhand",
            KoronusActivityExecutionKind.FoulstoneMineshaftSetPiece or
            KoronusActivityExecutionKind.FoulstoneAssayAnnexSetPiece => prototype == "MobHormagaunt",
            KoronusActivityExecutionKind.SottosCryoArchiveSetPiece or
            KoronusActivityExecutionKind.SottosIceRescueSetPiece => prototype == "MobWH40KWarpDoppelganger",
            KoronusActivityExecutionKind.SottosColdRelaySetPiece => prototype == "MobWH40KWarpSpitter",
            _ => false,
        };
    }

    /// <summary>
    /// Footfall never grants an automatic payout. A hand-off is accepted only by its designated
    /// counter, and only after the recovered root has been detached from its activity instance.
    /// </summary>
    public static bool IsApprovedFootfallTrophy(
        KoronusActivityTrophyConsumer consumer,
        string prototypeId,
        bool isRecoveryPatient)
    {
        if (consumer == KoronusActivityTrophyConsumer.Universal)
            return GetFootfallTrophyPayout(prototypeId, isRecoveryPatient) > 0;

        foreach (var expedition in KoronusExpeditionCatalog.Profiles)
        {
            if (expedition.Consumer == consumer && expedition.Objective == prototypeId)
                return isRecoveryPatient == (prototypeId == "KoronusExpeditionSurvivor");
        }

        return consumer switch
        {
            KoronusActivityTrophyConsumer.AivoriusArchive =>
                !isRecoveryPatient && prototypeId is "KoronusMissionBlackBox" or "KoronusAivoriusCutterFlightLog" or "KoronusExpeditionDataCore",
            KoronusActivityTrophyConsumer.FoulstoneSurvey =>
                !isRecoveryPatient && prototypeId is "KoronusFoulstoneSurveyCase" or "KoronusFoulstoneAssaySample",
            KoronusActivityTrophyConsumer.CargoOfficio =>
                !isRecoveryPatient && prototypeId is "KoronusAivoriusCargoManifest" or "KoronusExpeditionContrabandLedger" or "KoronusExpeditionSealedBonds",
            KoronusActivityTrophyConsumer.MinersGuild =>
                !isRecoveryPatient && prototypeId is "KoronusFoulstoneMineCore" or "KoronusExpeditionOreCore",
            KoronusActivityTrophyConsumer.Medicae =>
                isRecoveryPatient && prototypeId is "KoronusSottosRescuePatient" or "KoronusExpeditionSurvivor",
            KoronusActivityTrophyConsumer.AstropathicRelay =>
                !isRecoveryPatient && prototypeId is "KoronusSottosRescuePod" or "KoronusSottosRelayCipher" or "KoronusSottosCryoSample" or "KoronusExpeditionRelicCasket" or "KoronusExpeditionXenoSample",
            _ => false,
        };
    }

    public static int GetFootfallTrophyPayout(string prototypeId, bool isRecoveryPatient)
    {
        if (isRecoveryPatient)
        {
            return prototypeId switch
            {
                "KoronusSottosRescuePatient" => 25000,
                "KoronusExpeditionSurvivor" => 25000,
                _ => 0,
            };
        }

        return prototypeId switch
        {
            "KoronusExpeditionRelicCasket" => 30000,
            "KoronusExpeditionDataCore" => 30000,
            "KoronusExpeditionXenoSample" => 30000,
            "KoronusExpeditionContrabandLedger" => 30000,
            "KoronusExpeditionSealedBonds" => 30000,
            "KoronusExpeditionOreCore" => 30000,
            "KoronusAivoriusCutterFlightLog" => 20000,
            "KoronusSottosCryoSample" => 20000,
            "KoronusFoulstoneAssaySample" => 20000,
            "KoronusSottosRelayCipher" => 20000,
            "KoronusMissionBlackBox" => 15000,
            "KoronusFoulstoneSurveyCase" => 15000,
            "KoronusSottosRescuePod" => 15000,
            "KoronusAivoriusCargoManifest" => 15000,
            "KoronusFoulstoneMineCore" => 15000,
            _ => 0,
        };
    }
}

public static class KoronusActivityLifecycle
{
    public static bool IsTerminal(KoronusActivityState state)
    {
        return state == KoronusActivityState.Archived;
    }

    public static bool CanTransition(KoronusActivityState from, KoronusActivityState to)
    {
        if (from == to || IsTerminal(from))
            return false;

        return from switch
        {
            KoronusActivityState.Candidate => to is KoronusActivityState.Briefed or KoronusActivityState.CleanupPending,
            KoronusActivityState.Briefed => to is KoronusActivityState.Available or KoronusActivityState.CleanupPending,
            KoronusActivityState.Available => to is KoronusActivityState.Engaged or KoronusActivityState.CleanupPending,
            KoronusActivityState.Engaged => to is KoronusActivityState.Resolving or KoronusActivityState.CleanupPending,
            KoronusActivityState.Resolving => to == KoronusActivityState.CleanupPending,
            KoronusActivityState.CleanupPending => to == KoronusActivityState.Archived,
            _ => false,
        };
    }
}
