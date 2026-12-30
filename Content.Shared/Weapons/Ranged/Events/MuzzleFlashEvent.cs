using Robust.Shared.Serialization;

namespace Content.Shared.Weapons.Ranged.Events;

/// <summary>
/// Requests a muzzle effect after a shot.
/// </summary>
[Serializable, NetSerializable]
public sealed class MuzzleFlashEvent : EntityEventArgs
{
    public NetEntity Uid;
    public string Prototype;

    public Angle Angle;

    public bool IsBallistic => Prototype is "MuzzleFlashEffect" or "MuzzleFlashEffectSmall";
    public bool IsSmall => Prototype == "MuzzleFlashEffectSmall";

    // Mono Start
    public byte InfantryStyle;

    public MuzzleFlashEvent(NetEntity uid, string prototype, Angle angle, byte infantryStyle = 0)
    {
        Uid = uid;
        Prototype = prototype;
        Angle = angle;
        InfantryStyle = infantryStyle;
    }
    // Mono End
}
