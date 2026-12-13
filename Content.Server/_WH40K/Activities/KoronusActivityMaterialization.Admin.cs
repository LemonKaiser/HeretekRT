using Content.Server._WH40K.SectorMap.Components;
using Content.Shared._WH40K.Activities;
using Content.Shared._WH40K.Activities.Prototypes;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.Server._WH40K.Activities;

public sealed partial class KoronusActivityMaterializationSystem
{
    public bool TryAdminMaterializeNear(
        KoronusActivityRuntimeInstance instance,
        KoronusActivityTemplatePrototype template,
        EntityUid adminEntity,
        out string errorKey)
    {
        errorKey = "";
        if (!TryComp(adminEntity, out TransformComponent? transform))
        {
            errorKey = "wh40k-world-events-err-no-admin-entity";
            return false;
        }

        var mapCoords = _transform.ToMapCoordinates(transform.Coordinates);
        ReachedTarget target;
        switch (template.Execution)
        {
            case KoronusActivityExecutionKind.SurfaceVoxBeacon:
            case KoronusActivityExecutionKind.SurfaceRescueFlare:
                if (!TryComp<KoronusPlanetSurfaceMapComponent>(_maps.GetMapOrInvalid(transform.MapID), out var surface) ||
                    surface.SystemId != instance.SystemId ||
                    surface.TerrainGrid == EntityUid.Invalid)
                {
                    errorKey = "wh40k-world-events-err-need-surface-map";
                    return false;
                }

                target = new ReachedTarget(adminEntity, transform.MapID, mapCoords.Position, surface.TerrainGrid, surface.PlayableBounds);
                break;

            case KoronusActivityExecutionKind.OrbitAuspexProbe:
                if (!_sector.TryGetSystemMap(instance.SystemId, out var systemMap) || systemMap != transform.MapID)
                {
                    errorKey = "wh40k-world-events-err-need-orbit-map";
                    return false;
                }

                target = new ReachedTarget(adminEntity, transform.MapID, mapCoords.Position, null, null);
                break;

            default:
                errorKey = "wh40k-world-events-err-unsupported-execution";
                return false;
        }

        TryMaterialize(instance, template, target);
        if (instance.State == KoronusActivityState.Engaged)
            return true;

        errorKey = "wh40k-world-events-err-unsafe-spawn-area";
        return false;
    }
}

public sealed partial class KoronusActivityHostileExecutorSystem
{
    public bool TryAdminMaterializeNear(
        KoronusActivityRuntimeInstance instance,
        KoronusActivityTemplatePrototype template,
        EntityUid adminEntity,
        out string errorKey)
    {
        errorKey = "";
        if (!TryComp(adminEntity, out TransformComponent? transform))
        {
            errorKey = "wh40k-world-events-err-no-admin-entity";
            return false;
        }

        var mapCoords = _transform.ToMapCoordinates(transform.Coordinates);
        ThreatTarget target;
        if (KoronusActivityRuntimePolicy.RequiresSurface(template.Execution))
        {
            if (!TryComp<KoronusPlanetSurfaceMapComponent>(_maps.GetMapOrInvalid(transform.MapID), out var surface) ||
                surface.SystemId != instance.SystemId ||
                surface.TerrainGrid == EntityUid.Invalid)
            {
                errorKey = "wh40k-world-events-err-need-surface-map";
                return false;
            }

            target = new ThreatTarget(transform.MapID, mapCoords.Position, surface.TerrainGrid, surface.PlayableBounds);
        }
        else
        {
            if (!_sector.TryGetSystemMap(instance.SystemId, out var systemMap) || systemMap != transform.MapID)
            {
                errorKey = "wh40k-world-events-err-need-orbit-map";
                return false;
            }

            target = new ThreatTarget(transform.MapID, mapCoords.Position, null, null);
        }

        TryMaterializeThreat(instance, template, target);
        if (instance.State == KoronusActivityState.Engaged)
        {
            // Give admin solo testing a generous grace period before auto-evade when below MinimumLivingParticipants.
            instance.LastThreatParticipantAt = _timing.CurTime + TimeSpan.FromMinutes(30);
            return true;
        }

        errorKey = "wh40k-world-events-err-unsafe-spawn-area";
        return false;
    }
}

public sealed partial class KoronusActivityGridOpportunityExecutorSystem
{
    public bool TryAdminMaterializeNear(
        KoronusActivityRuntimeInstance instance,
        KoronusActivityTemplatePrototype template,
        EntityUid adminEntity,
        out string errorKey)
    {
        errorKey = "";
        if (!TryGetProfile(template, out var profile))
        {
            errorKey = "wh40k-world-events-err-unsupported-execution";
            return false;
        }

        if (!TryComp(adminEntity, out TransformComponent? transform))
        {
            errorKey = "wh40k-world-events-err-no-admin-entity";
            return false;
        }

        if (!_sector.TryGetSystemMap(instance.SystemId, out var systemMap) || transform.MapID != systemMap)
        {
            errorKey = "wh40k-world-events-err-need-orbit-map";
            return false;
        }

        var position = _transform.ToMapCoordinates(transform.Coordinates).Position;
        if (!TryFindSafeSpawn(instance, systemMap, position, out var spawnBand))
        {
            errorKey = "wh40k-world-events-err-unsafe-spawn-area";
            return false;
        }

        var context = new ActivitySpawnContext(
            systemMap,
            instance.SystemId,
            spawnBand,
            instance.Id,
            GetDeterministicValue(instance.Id, 0x5EEDu));

        TryMaterialize(instance, template, profile, context);
        if (instance.State == KoronusActivityState.Engaged)
            return true;

        errorKey = "wh40k-world-events-err-unsafe-spawn-area";
        return false;
    }
}

public sealed partial class KoronusActivitySetPieceExecutorSystem
{
    public bool TryAdminMaterializeNear(
        KoronusActivityRuntimeInstance instance,
        KoronusActivityTemplatePrototype template,
        EntityUid adminEntity,
        out bool pendingAsync,
        out string errorKey)
    {
        pendingAsync = false;
        errorKey = "";
        if (!TryGetProfile(template, instance.ContentSeed, out var profile))
        {
            errorKey = "wh40k-world-events-err-unconfigured-expedition";
            return false;
        }

        if (!TryComp(adminEntity, out TransformComponent? transform))
        {
            errorKey = "wh40k-world-events-err-no-admin-entity";
            return false;
        }

        var position = _transform.ToMapCoordinates(transform.Coordinates).Position;
        EntityUid? terrainGrid = null;
        Box2? bounds = null;

        if (profile.SurfaceId == null)
        {
            if (!_sector.TryGetSystemMap(instance.SystemId, out var systemMap) || transform.MapID != systemMap)
            {
                errorKey = "wh40k-world-events-err-need-orbit-map";
                return false;
            }
        }
        else
        {
            var mapUid = _maps.GetMapOrInvalid(transform.MapID);
            if (!TryComp<KoronusPlanetSurfaceMapComponent>(mapUid, out var surface) ||
                surface.SystemId != instance.SystemId ||
                surface.SurfaceId != profile.SurfaceId)
            {
                errorKey = "wh40k-world-events-err-need-specific-surface";
                return false;
            }

            terrainGrid = surface.TerrainGrid;
            bounds = surface.PlayableBounds;
        }

        if (!TryFindSafeSpawn(instance, profile, transform.MapID, position, terrainGrid, bounds, out var center))
        {
            errorKey = "wh40k-world-events-err-unsafe-spawn-area";
            return false;
        }

        var context = new SetPieceSpawnContext(
            transform.MapID,
            instance.SystemId,
            center,
            terrainGrid,
            Math.Max(1, template.MinimumLivingParticipants));

        if (KoronusExpeditionCatalog.IsExpedition(template.Execution))
        {
            QueueExpedition(instance, template.Execution, context);
            pendingAsync = true;
            return true;
        }

        TryMaterialize(instance, template, profile, context);
        if (instance.State == KoronusActivityState.Engaged)
            return true;

        errorKey = "wh40k-world-events-err-unsafe-spawn-area";
        return false;
    }

    private bool IsAdminExpeditionContextValid(
        KoronusActivityRuntimeInstance instance,
        in SetPieceProfile profile,
        in SetPieceSpawnContext context)
    {
        return _maps.MapExists(context.MapId) &&
               _sector.TryGetSystemMap(instance.SystemId, out var mapId) && mapId == context.MapId &&
               IsSafeSpawn(instance.SystemId, profile, mapId, context.Center, null, null);
    }

    public bool TryGetSpawnedActivityGrid(long instanceId, out EntityUid grid)
    {
        if (TryGetSetPieceGrid(instanceId, out grid, out _))
            return true;

        grid = EntityUid.Invalid;
        return false;
    }
}
