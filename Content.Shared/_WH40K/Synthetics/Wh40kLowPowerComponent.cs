using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._WH40K.Synthetics;

/// <summary>
/// Applied to a cybernetic/IPC chassis when its battery is empty or missing:
/// the body crawls at 25% speed and runs on a single switchable arm while emergency power lasts.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause(Dirty = true)]
public sealed partial class Wh40kLowPowerComponent : Component
{
    [DataField]
    public float Speed = 0.25f;

    [DataField, AutoNetworkedField]
    public EntityUid? PoweredArm;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan? PowerShutdownAt;

    [DataField]
    public TimeSpan NextSwitch;
}
