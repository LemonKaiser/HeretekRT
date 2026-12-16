using Robust.Shared.GameStates;

namespace Content.Shared.Localizations;

/// <summary>
/// Keeps the authored name of a runtime entity available to clients in every culture.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(LocalizedEntityNameSystem))]
public sealed partial class LocalizedEntityNameComponent : Component
{
    [DataField, AutoNetworkedField]
    public string NameKey = string.Empty;

    [DataField, AutoNetworkedField]
    public string MetadataName = string.Empty;

    [DataField, AutoNetworkedField]
    public string? Designation;
}
