using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Content.Server._WH40K.SectorMap.Components;
using Content.Shared.Maps;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Utility;

namespace Content.Server._WH40K.SectorMap.Systems;

public sealed partial class KoronusSectorRuleSystem
{
    [Dependency] private IResourceManager _resources = default!;

    private (ResPath Path, Task<MappingDataNode?> Data)? _preparedStartMap;

    private void PrepareStartMap()
    {
        _preparedStartMap = null;
        if (!GameTicker.LobbyEnabled || GameTicker.Preset is not { } preset)
            return;

        foreach (var ruleId in preset.Rules)
        {
            if (!_prototypes.TryIndex(ruleId, out var rule) ||
                !rule.TryComp<KoronusSectorRuleComponent>(out var sectorRule, EntityManager.ComponentFactory) ||
                !_prototypes.TryIndex(sectorRule.Sector, out var sector) ||
                !_prototypes.TryIndex<GameMapPrototype>(sector.StartGameMap, out var map) ||
                map.IsGrid)
            {
                continue;
            }

            var path = map.MapPath.ToRootedPath();
            if (_resources.UserData.Exists(path) || !_resources.TryContentFileRead(path, out var stream))
                return;

            // Only parse YAML here. The map loader creates and starts entities on the game thread.
            _preparedStartMap = (path, Task.Run(() => ReadStartMap(path, stream)));
            return;
        }
    }

    private MappingDataNode? ReadStartMap(ResPath path, Stream stream)
    {
        try
        {
            using (stream)
            using (var reader = new StreamReader(stream, leaveOpen: true))
            {
                var documents = DataNodeParser.ParseYamlStream(reader).ToArray();
                return documents.Length == 1 ? documents[0].Root as MappingDataNode : null;
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"Could not prepare {path}: {ex.Message}");
            return null;
        }
    }

    internal bool TryTakeStartMap(ResPath path, [NotNullWhen(true)] out MappingDataNode? map)
    {
        map = null;
        if (_preparedStartMap is not { } prepared || prepared.Path != path.ToRootedPath())
            return false;

        _preparedStartMap = null;
        if (!prepared.Data.IsCompletedSuccessfully || _resources.UserData.Exists(prepared.Path))
            return false;

        map = prepared.Data.GetAwaiter().GetResult();
        return map != null;
    }
}
