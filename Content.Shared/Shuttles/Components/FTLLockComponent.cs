using Robust.Shared.GameStates;

namespace Content.Shared.Shuttles.Components;

/// <summary>
/// Controls whether a shuttle follows a docked shuttle into FTL or undocks automatically.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FTLLockComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Enabled = true;
}
