using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Warp;

/// <summary>
/// Turns a warp doppelganger into a hostile reflection of a living crewmember,
/// locking all mirrored clothing against stripping and dissolving the doppelganger
/// and all of its gear completely upon death.
/// </summary>
[RegisterComponent]
public sealed partial class Wh40kWarpDoppelgangerComponent : Component
{
    /// <summary>
    /// Visual dissolution effect spawned where the doppelganger dies.
    /// </summary>
    [DataField]
    public EntProtoId DissolveEffect = "WH40KWarpDissolveEffect";

    /// <summary>
    /// Additional warp dissolution sound played when the doppelganger dissolves.
    /// </summary>
    [DataField]
    public SoundSpecifier? DissolveSound = new SoundPathSpecifier(
        "/Audio/Effects/teleport_departure.ogg",
        AudioParams.Default.WithVolume(-4f).WithVariation(0.08f));

    /// <summary>
    /// Delay between retry checks while waiting for a living player to mirror.
    /// </summary>
    [DataField]
    public TimeSpan RetryInterval = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// Visible worn clothing slots mirrored from the cloned humanoid.
    /// Pockets, wallets, IDs, and suit storage are intentionally omitted.
    /// </summary>
    [DataField]
    public List<string> MirroredSlots =
    [
        "jumpsuit",
        "outerClothing",
        "shoes",
        "gloves",
        "balaclava",
        "mask",
        "eyes",
        "ears",
        "head",
        "helmetcover",
        "helmetattachment",
        "neck",
        "neck2",
        "neck3",
        "leftarmband",
        "rightarmband",
        "belt",
        "back",
    ];

    /// <summary>
    /// True once this doppelganger has mirrored a real attached player.
    /// </summary>
    [ViewVariables]
    public bool ClonedFromPlayer;

    /// <summary>
    /// Entity currently mirrored by this doppelganger, if any.
    /// </summary>
    [ViewVariables]
    public EntityUid? ClonedSource;

    /// <summary>
    /// Next simulation time to search for a living player if not yet cloned to one.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextRetryAt;

    /// <summary>
    /// Guard preventing double dissolution when both death and gib events fire.
    /// </summary>
    [ViewVariables]
    public bool Dissolved;

    /// <summary>
    /// Allows internal slot insertion while applying mirrored gear.
    /// </summary>
    [ViewVariables]
    public bool IsApplyingClone;
}
