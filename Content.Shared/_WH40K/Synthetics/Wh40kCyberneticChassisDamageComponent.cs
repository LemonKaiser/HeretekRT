using Content.Shared.Damage;
using Content.Shared.Body.Part;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._WH40K.Synthetics;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class Wh40kCyberneticChassisDamageComponent : Component
{
    [DataField]
    public FixedPoint2 ArmorCapacity = 60;

    [DataField]
    public FixedPoint2 ArmorDamage;

    [DataField]
    public bool PowerShutdown;

    [DataField]
    public bool CoreMelted;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    public TimeSpan? NextOverheatDamage;

    public float ArmorFraction => ArmorCapacity > 0 ? Math.Clamp(1f - (ArmorDamage / ArmorCapacity).Float(), 0f, 1f) : 0f;

    public static float GetPartCapacity(BodyPartComponent part) => part.PartType == BodyPartType.Torso ? 180f : 120f;
}

[RegisterComponent]
public sealed partial class Wh40kCyberneticChassisHeadComponent : Component;

[RegisterComponent]
public sealed partial class Wh40kCyberneticChassisInternalComponent : Component
{
    [DataField]
    public int MaxDamage;
}

[ByRefEvent]
public record struct Wh40kCyberneticChassisIncomingDamageEvent(
    DamageSpecifier Damage,
    bool IgnoreResistances,
    DamageableSystem.DamageOriginFlag? OriginFlag,
    float ArmorPenetration);
