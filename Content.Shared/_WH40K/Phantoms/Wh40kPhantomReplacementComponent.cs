using Robust.Shared.GameStates;

namespace Content.Shared._WH40K.Phantoms;

/// <summary>
/// The shared original is hidden locally only while this replacement is in the client's PVS.
/// A raw network id lets either entity enter or leave PVS first.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class Wh40kPhantomReplacementComponent : Component
{
    [AutoNetworkedField] public NetEntity Original;
}
