using System.Numerics;
using Content.Server._WH40K.ChaosDungeon;
using Content.Shared._WH40K.Bosses;
using Content.Shared._WH40K.SectorMap.Prototypes;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Random;

namespace Content.Server._WH40K.Bosses;

public sealed partial class Wh40kBossEncounterRuleSystem
{
    [Dependency] private MapSystem _maps = default!;

    public bool TryAdminSpawnBoss(
        string bossPrototype,
        float minDistance,
        float maxDistance,
        string? preferredSystemId,
        EntityUid? adminEntity,
        out string spawnedSystemId,
        out string errorKey)
    {
        spawnedSystemId = "";
        errorKey = "";

        // 1. If a specific system is chosen, spawn in that system (around admin if present there, otherwise around navigation center).
        if (!string.IsNullOrWhiteSpace(preferredSystemId))
        {
            if (preferredSystemId == "Footfall" ||
                !_sector.TryGetSystemPrototype(preferredSystemId, out var targetSys) ||
                !targetSys.Enabled ||
                !_sector.TryGetSystemMap(preferredSystemId, out var sysMapId) ||
                !_maps.TryGetMap(sysMapId, out var sysMapUid))
            {
                errorKey = "wh40k-world-events-err-system-ineligible";
                return false;
            }

            if (!_spawns.CanSpawnEncounter(sysMapUid.Value))
            {
                errorKey = "wh40k-world-events-err-boss-already-on-map";
                return false;
            }

            var anchor = targetSys.NavigationCenter;
            if (adminEntity is { Valid: true } admin &&
                TryComp(admin, out TransformComponent? adminXform) &&
                adminXform.MapID == sysMapId)
            {
                anchor = _transform.GetWorldPosition(adminXform);
            }

            if (TrySpawnAround(sysMapUid.Value, sysMapId, targetSys, bossPrototype, anchor, minDistance, maxDistance))
            {
                _maps.SetPaused(sysMapId, false);
                spawnedSystemId = targetSys.ID;
                return true;
            }

            errorKey = "wh40k-world-events-err-unsafe-spawn-area";
            return false;
        }

        // 2. If admin is currently in an eligible Koronus space system, spawn relative to admin.
        if (adminEntity is { Valid: true } actor &&
            TryComp(actor, out TransformComponent? actorXform) &&
            actorXform.MapUid is { } actorMapUid &&
            _sector.TryGetSystemId(actorXform.MapID, out var actorSysId) &&
            actorSysId != "Footfall" &&
            _sector.TryGetSystemPrototype(actorSysId, out var actorSys) &&
            actorSys.Enabled)
        {
            if (!_spawns.CanSpawnEncounter(actorMapUid))
            {
                errorKey = "wh40k-world-events-err-boss-already-on-map";
                return false;
            }

            var origin = _transform.GetWorldPosition(actorXform);
            if (TrySpawnAround(actorMapUid, actorXform.MapID, actorSys, bossPrototype, origin, minDistance, maxDistance))
            {
                spawnedSystemId = actorSys.ID;
                return true;
            }
        }

        // 3. Fallback: try standard random living player selection across external systems.
        var tempComp = new Wh40kBossEncounterRuleComponent
        {
            BossPrototype = bossPrototype,
            Chance = 1f,
            MinimumSpawnDistance = minDistance,
            MaximumSpawnDistance = maxDistance,
        };
        if (TrySpawnEncounter(tempComp))
        {
            spawnedSystemId = "auto";
            return true;
        }

        errorKey = "wh40k-world-events-err-no-boss-target";
        return false;
    }

    private bool TrySpawnAround(
        EntityUid mapUid,
        MapId mapId,
        KoronusSystemPrototype system,
        string bossPrototype,
        Vector2 origin,
        float minDistance,
        float maxDistance)
    {
        var minD = MathF.Max(80f, MathF.Min(minDistance, maxDistance));
        var maxD = MathF.Max(minD + 20f, MathF.Max(minDistance, maxDistance));
        var boundary = system.BoundaryRadius * system.WarningFraction - SpawnClearance;
        if (boundary <= 0f)
            return false;

        for (var attempt = 0; attempt < 48; attempt++)
        {
            var position = origin + RobustRandom.NextAngle().ToVec() * RobustRandom.NextFloat(minD, maxD);
            var coordinates = new MapCoordinates(position, mapId);
            if (Vector2.DistanceSquared(position, system.NavigationCenter) > boundary * boundary ||
                !IsClearSpawn(coordinates))
            {
                continue;
            }

            if (_spawns.EnsureEncounter(mapUid, bossPrototype, position))
                return true;
        }

        return false;
    }

    public bool TryAdminRemoveBoss(EntityUid boss)
    {
        if (TerminatingOrDeleted(boss) || !HasComp<Wh40kBossComponent>(boss) ||
            HasComp<ChaosDungeonArenaMemberComponent>(boss))
            return false;

        var minions = AllEntityQuery<Wh40kBossMinionComponent>();
        while (minions.MoveNext(out var minionUid, out var minion))
        {
            if (minion.Boss == boss)
                QueueDel(minionUid);
        }

        QueueDel(boss);
        if (Transform(boss).MapUid is { } map && TryComp<Wh40kBossSpawnedComponent>(map, out var spawned))
            spawned.Spawned = false;

        return true;
    }

    public bool TryAdminResetEncounterLimit(string systemId)
    {
        if (systemId == "Footfall" || !_sector.TryGetSystemMap(systemId, out var mapId) ||
            !_maps.TryGetMap(mapId, out var map) || !TryComp<Wh40kBossSpawnedComponent>(map, out var spawned) ||
            !spawned.Spawned)
            return false;

        var bosses = AllEntityQuery<Wh40kBossComponent, TransformComponent>();
        var dead = new List<EntityUid>();
        while (bosses.MoveNext(out var uid, out _, out var transform))
        {
            if (transform.MapID != mapId || TerminatingOrDeleted(uid))
                continue;
            if (!TryComp<MobStateComponent>(uid, out var mob) || mob.CurrentState != MobState.Dead ||
                HasComp<ChaosDungeonArenaMemberComponent>(uid))
                return false;

            dead.Add(uid);
        }

        foreach (var boss in dead)
            TryAdminRemoveBoss(boss);
        spawned.Spawned = false;
        return true;
    }
}
