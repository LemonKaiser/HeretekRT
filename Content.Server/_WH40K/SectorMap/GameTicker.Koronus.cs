using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server._WH40K.Bosses;
using Content.Server._WH40K.SectorMap.Components;
using Content.Server._WH40K.SectorMap.Systems;
using Robust.Shared.EntitySerialization;
using Robust.Shared.Map.Components;

namespace Content.Server.GameTicking;

public sealed partial class GameTicker
{
    [Dependency] private KoronusSectorRuleSystem _koronusSector = default!;

    public bool IsKoronusRound => IsGameRuleAdded<KoronusSectorRuleComponent>();

    private bool TryLoadPreparedRoundMap(
        PreGameMapLoad load,
        [NotNullWhen(true)] out Entity<MapComponent>? map,
        [NotNullWhen(true)] out HashSet<Entity<MapGridComponent>>? grids)
    {
        var path = load.GameMap.MapPath;
        if (!_koronusSector.TryTakeStartMap(path, out var data))
            return _loader.TryLoadMap(path, out map, out grids, load.Options, load.Offset, load.Rotation);

        map = null;
        grids = null;
        var options = new MapLoadOptions
        {
            DeserializationOptions = load.Options,
            Offset = load.Offset,
            Rotation = load.Rotation,
            ExpectedCategory = FileCategory.Map,
        };
        if (!_loader.TryLoadGeneric(data, path.ToString(), out var loaded, options))
            return false;

        if (loaded.Maps.Count != 1)
        {
            _loader.Delete(loaded);
            return false;
        }

        map = loaded.Maps.Single();
        grids = loaded.Grids;
        return true;
    }

    public bool IsGameRuleAllowedInCurrentMode(EntityUid rule)
    {
        return !IsKoronusRound ||
               HasComp<KoronusSectorRuleComponent>(rule) ||
               HasComp<Wh40kBossEncounterRuleComponent>(rule);
    }
}
