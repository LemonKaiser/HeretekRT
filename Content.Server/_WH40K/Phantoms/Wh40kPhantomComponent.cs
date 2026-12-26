using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._WH40K.Phantoms;

/// <summary>
/// Marks an independently private root. Ordinary children inherit its visibility through their transform.
/// </summary>
[RegisterComponent]
public sealed partial class Wh40kPhantomComponent : Component
{
    public NetUserId User;
    public float? OwnerRange;
    public bool AllowBystanders;
    public bool Suspended;
}

/// <summary>
/// Only raised for exposed roots that explicitly allow spectators. The owning system decides who qualifies.
/// </summary>
[ByRefEvent]
public readonly record struct Wh40kPhantomBystandersEvent(
    EntityUid Source,
    ICommonSession Owner,
    float Range,
    HashSet<ICommonSession> Viewers);
