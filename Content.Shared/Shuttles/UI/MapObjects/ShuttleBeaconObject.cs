using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared.Shuttles.UI.MapObjects;

[Serializable, NetSerializable]
public readonly record struct ShuttleBeaconObject(
    NetEntity Entity,
    NetCoordinates Coordinates,
    string FallbackName,
    string? NameKey = null) : IMapObject
{
    public string Name => NameKey != null && Loc.TryGetString(NameKey, out var name) ? name : FallbackName;
    public bool HideButton => false;
}
