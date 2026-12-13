using System.Linq;
using Content.Shared._WH40K.Administration.WorldEvents;
using Content.Shared.Mobs.Components;

namespace Content.Server._WH40K.ChaosDungeon;

public sealed partial class ChaosDungeonSystem
{
    public WorldChaosDungeonStatus GetAdminStatus()
    {
        var refreshLeft = _refreshAt is { } deadline
            ? Math.Max(0, (int) Math.Ceiling((deadline - _timing.CurTime).TotalSeconds))
            : 0;

        var list = new List<WorldChaosDungeonInstanceInfo>();
        foreach (var instance in _instances.Values)
        {
            if (TerminatingOrDeleted(instance.Owner))
                continue;

            var data = instance.Comp;
            var shipName = Exists(data.SourceShip) ? Name(data.SourceShip) : data.SourceShip.ToString();
            var targetTime = data.State == ChaosDungeonInstanceState.Completed ? data.ExtractionAt : data.ExpiresAt;
            var left = targetTime > _timing.CurTime
                ? (int) Math.Ceiling((targetTime - _timing.CurTime).TotalSeconds)
                : 0;
            var bossAlive = Exists(data.Boss) && TryComp<MobStateComponent>(data.Boss, out _) && !_mobState.IsDead(data.Boss);
            var teleportTarget = Exists(data.DungeonGrid)
                ? GetNetEntity(data.DungeonGrid)
                : GetNetEntity(instance.Owner);

            var shipNet = Exists(data.SourceShip) ? GetNetEntity(data.SourceShip) : NetEntity.Invalid;
            list.Add(new WorldChaosDungeonInstanceInfo(
                shipNet,
                shipName,
                data.State.ToString(),
                data.MapId,
                data.Participants.Count,
                left,
                bossAlive,
                teleportTarget));
        }

        return new WorldChaosDungeonStatus(_started, SlotsPerCycle, refreshLeft, list.ToArray());
    }

    public void AdminResetQuota()
    {
        ResetAttemptQuota();
    }

    public bool TryAdminStopInstance(EntityUid ship)
    {
        if (!_instances.TryGetValue(ship, out var instance) || TerminatingOrDeleted(instance.Owner))
            return false;

        if (instance.Comp.State == ChaosDungeonInstanceState.Arriving)
        {
            CancelPreparedLanding(ship);
            return !_instances.ContainsKey(ship);
        }

        FinishInstance(instance, ChaosDungeonInstanceState.Escaped);
        return !_instances.ContainsKey(ship);
    }
}
