using System.Linq;
using Content.Server._WH40K.Activities;
using Content.Server._WH40K.SectorMap.Components;
using Content.Server.Shuttles.Components;
using Content.Shared._WH40K.Activities;
using Content.Shared._WH40K.SectorMap;
using Content.Shared._WH40K.SectorMap.Prototypes;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._WH40K.SectorMap.Systems;

public sealed partial class KoronusWarpEncounterSystem
{
    [Dependency] private KoronusSafetyPolicySystem _safety = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly Dictionary<EntityUid, (KoronusWarpIncident Incident, KoronusWarpRisk Risk)> _adminQueuedNextJump = new();

    public bool IsAdminShuttleTarget(EntityUid shuttle) =>
        !TerminatingOrDeleted(shuttle) && HasComp<MapGridComponent>(shuttle) && !HasComp<MapComponent>(shuttle) &&
        (HasComp<ShuttleComponent>(shuttle) || HasComp<FTLComponent>(shuttle) || HasComp<KoronusWarpEncounterComponent>(shuttle));

    public (bool HasEncounter, KoronusWarpRisk Risk, KoronusWarpIncident ActiveIncident, KoronusWarpIncident PlannedIncident,
        bool Triggered, bool WaveSpawned, bool Resolved, int SecondsLeft, int AliveBoarders) GetAdminState(EntityUid shuttle)
    {
        if (TryComp<KoronusWarpEncounterComponent>(shuttle, out var encounter))
        {
            var seconds = encounter.Triggered
                ? Math.Max(0, (int) Math.Ceiling((encounter.ExpiresAt - _timing.CurTime).TotalSeconds))
                : 0;
            var boarders = encounter.OwnedEntities.Count(entity =>
                Exists(entity) && TryComp<MobStateComponent>(entity, out var mob) && mob.CurrentState != MobState.Dead);
            var planned = _adminQueuedNextJump.TryGetValue(shuttle, out var queued)
                ? queued.Incident
                : encounter.Triggered ? KoronusWarpIncident.None : encounter.PlannedIncident;
            var incident = encounter.Resolved ? KoronusWarpIncident.None : encounter.Incident;
            return (true, encounter.Risk, incident, planned, encounter.Triggered,
                encounter.WaveSpawned, encounter.Resolved, seconds, boarders);
        }

        if (_adminQueuedNextJump.TryGetValue(shuttle, out var nextJump))
            return (false, nextJump.Risk, KoronusWarpIncident.None, nextJump.Incident, false, false, false, 0, 0);

        return (false, KoronusWarpRisk.Stable, KoronusWarpIncident.None, KoronusWarpIncident.None, false, false, false, 0, 0);
    }

    public bool IsShuttleInProtectedZone(EntityUid shuttle)
    {
        if (_safety.HasRule(shuttle, KoronusSafetyRule.StationProtection))
            return true;

        var xform = Transform(shuttle);
        return _safety.HasRule(xform.MapID, _transform.GetWorldPosition(xform),
            KoronusSafetyRule.HostileNpcAutoCleanup | KoronusSafetyRule.StationProtection);
    }

    public bool TryAdminTriggerNow(EntityUid shuttle, KoronusWarpIncident incident, KoronusWarpRisk risk, out string errorKey)
    {
        errorKey = "";
        if (incident == KoronusWarpIncident.None || !Enum.IsDefined(incident) || !Enum.IsDefined(risk))
        {
            errorKey = "wh40k-world-events-err-bad-incident";
            return false;
        }

        if (!IsAdminShuttleTarget(shuttle) || !TryComp<MapGridComponent>(shuttle, out var grid))
        {
            errorKey = "wh40k-world-events-err-bad-shuttle";
            return false;
        }

        if (_safety.HasRule(shuttle, KoronusSafetyRule.StationProtection))
        {
            errorKey = "wh40k-world-events-err-protected-station";
            return false;
        }

        var xform = Transform(shuttle);
        if (_safety.IsFootfallSpace(shuttle) || KoronusWarpRoutePolicy.HasBreach(incident) &&
            _safety.HasRule(xform.MapID, _transform.GetWorldPosition(xform), KoronusSafetyRule.HostileNpcAutoCleanup))
        {
            errorKey = "wh40k-world-events-err-shuttle-in-safezone";
            return false;
        }

        var position = System.Numerics.Vector2.Zero;
        if (KoronusWarpRoutePolicy.HasBreach(incident) && !TryFindDeckPosition(shuttle, grid, out position))
        {
            errorKey = "wh40k-world-events-err-no-deck-tile";
            return false;
        }

        _adminQueuedNextJump.Remove(shuttle);
        if (HasComp<KoronusWarpEncounterComponent>(shuttle))
            RemComp<KoronusWarpEncounterComponent>(shuttle);

        var encounter = EnsureComp<KoronusWarpEncounterComponent>(shuttle);
        encounter.Risk = risk;
        encounter.PlannedIncident = incident;
        encounter.Incident = incident;
        encounter.Triggered = true;
        encounter.ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(EncounterDurationSeconds);

        Announce(shuttle, $"koronus-warp-incident-{incident.ToString().ToLowerInvariant()}");
        _audio.PlayPvs(new SoundPathSpecifier("/Audio/Ambience/anomaly_drone.ogg"), shuttle);

        if (!KoronusWarpRoutePolicy.HasBreach(incident))
        {
            ApplyDisturbance(shuttle, encounter);
            RaiseLocalEvent(new KoronusActivityPresentationChangedEvent());
            return true;
        }

        var rift = SpawnAttachedTo("KoronusWarpRift", new EntityCoordinates(shuttle, position));
        EnsureComp<KoronusWarpRiftComponent>(rift).Shuttle = shuttle;
        encounter.Rift = rift;
        encounter.OwnedEntities.Add(rift);
        encounter.BreachAt = _timing.CurTime + TimeSpan.FromSeconds(BreachDelaySeconds);
        RaiseLocalEvent(new KoronusActivityPresentationChangedEvent());
        return true;
    }

    public bool TryAdminQueueNextJump(EntityUid shuttle, KoronusWarpIncident incident, KoronusWarpRisk risk, out string errorKey)
    {
        errorKey = "";
        if (incident == KoronusWarpIncident.None || !Enum.IsDefined(incident) || !Enum.IsDefined(risk))
        {
            errorKey = "wh40k-world-events-err-bad-incident";
            return false;
        }

        if (!IsAdminShuttleTarget(shuttle) ||
            _safety.HasRule(shuttle, KoronusSafetyRule.StationProtection))
        {
            errorKey = "wh40k-world-events-err-bad-shuttle";
            return false;
        }

        _adminQueuedNextJump[shuttle] = (incident, risk);
        return true;
    }

    public bool AdminStopEncounter(EntityUid shuttle)
    {
        var removed = _adminQueuedNextJump.Remove(shuttle);
        if (!HasComp<KoronusWarpEncounterComponent>(shuttle))
            return removed;

        RemComp<KoronusWarpEncounterComponent>(shuttle);
        return true;
    }
}
