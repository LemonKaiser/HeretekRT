using Content.Shared.Maps;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._WH40K.Fauna;

[RegisterComponent, AutoGenerateComponentPause, Access(typeof(Wh40kFaunaSpawnerSystem))]
public sealed partial class Wh40kFaunaSpawnerComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Mob;

    [DataField(required: true)]
    public TimeSpan RespawnInterval;

    [DataField]
    public int Population = 1;

    [DataField]
    public int SpawnRadius;

    [DataField]
    public List<ProtoId<ContentTileDefinition>> AllowedTiles = [];

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextSpawn;

    public readonly List<EntityUid> LivingMobs = new();
}
