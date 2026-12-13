using System.Linq;
using Content.Shared._WH40K.SectorMap.Prototypes;

namespace Content.Server._WH40K.SectorMap.Systems;

public sealed partial class KoronusArrivalSystem
{
    public bool TryAdminStart(
        string systemId,
        KoronusArrivalPrototype template,
        string? variant,
        float? lifetimeSeconds,
        bool immediateSpawn)
    {
        var kind = template.Kind;
        var mapPath = kind == KoronusArrivalKind.Object ? variant : null;
        var groupId = kind == KoronusArrivalKind.Tau ? variant : null;
        if (mapPath != null && !template.Maps.Contains(mapPath) ||
            groupId != null && !template.Groups.Any(group => group.Id == groupId))
            return false;

        if (!TryStart(systemId, mapPath, lifetimeSeconds, _timing.CurTime, template.ID, groupId))
            return false;

        if (immediateSpawn &&
            _states.TryGetValue((systemId, kind), out var state) &&
            state.LeaseId != 0 &&
            _sector.TryGetSystemPrototype(systemId, out var system))
        {
            state.ArrivalAt = null;
            if (!TrySpawn(system, state))
            {
                Finish(systemId, state);
                return false;
            }

            state.DepartureAt = _timing.CurTime + TimeSpan.FromSeconds(state.Lifetime);
        }

        return true;
    }

    public bool TryAdminStop(string systemId, KoronusArrivalPrototype template)
    {
        if (!_states.TryGetValue((systemId, template.Kind), out var state) || state.LeaseId == 0 || state.Settings.ID != template.ID)
            return false;

        Finish(systemId, state);
        return true;
    }
}
