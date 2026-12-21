using System.Numerics;
using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._WH40K.Fauna;

public enum NpcLungeMovement : byte
{
    Leap,
    GroundCharge,
}

[RegisterComponent, AutoGenerateComponentPause, Access(typeof(Wh40kNpcSpecialAttackSystem))]
public sealed partial class Wh40kNpcLungeComponent : Component
{
    [DataField]
    public NpcLungeMovement Movement;

    [DataField]
    public float MinimumRange = 1.5f;

    [DataField]
    public float Range = 5f;

    [DataField]
    public float ImpactRange = 1.25f;

    [DataField]
    public float Speed = 8f;

    [DataField]
    public TimeSpan Windup;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(8);

    [DataField]
    public DamageSpecifier Damage = new();

    [DataField]
    public float StaminaDamage;

    [DataField]
    public bool Disarm;

    [DataField]
    public bool PlayersOnly;

    [DataField]
    public SoundSpecifier? LaunchSound;

    [DataField]
    public SoundSpecifier? WindupSound;

    [DataField]
    public SoundSpecifier? ImpactSound;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextAttempt;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? LaunchAt;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? ChargeEndsAt;

    public EntityUid? Target;
    public Vector2 ChargeStart;
    public Vector2 ChargeDirection;
    public float ChargeDistance;
}
