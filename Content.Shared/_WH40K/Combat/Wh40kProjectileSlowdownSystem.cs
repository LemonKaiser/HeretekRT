using Content.Shared.Movement.Systems;
using Content.Shared.StatusEffect;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._WH40K.Combat;

public sealed partial class Wh40kProjectileSlowdownSystem : EntitySystem
{
    private static readonly ProtoId<StatusEffectPrototype> EffectId = "Wh40kProjectileSlowdown";
    private static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(1.25);
    private const float InitialScale = 0.25f;
    private const float MaxInitialPenalty = 0.08f;
    private const float RepeatPenalty = 0.01f;
    private const float MaxPenalty = 0.15f;

    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<Wh40kProjectileSlowdownComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<Wh40kProjectileSlowdownComponent, ComponentShutdown>(OnShutdown);
    }

    public void Apply(
        EntityUid target,
        TimeSpan duration,
        float walkMultiplier,
        float sprintMultiplier,
        StatusEffectsComponent status)
    {
        var walk = Math.Clamp((1f - walkMultiplier) * InitialScale, 0f, MaxInitialPenalty);
        var sprint = Math.Clamp((1f - sprintMultiplier) * InitialScale, 0f, MaxInitialPenalty);
        if (duration <= TimeSpan.Zero || (walk == 0f && sprint == 0f) ||
            !_status.CanApplyEffect(target, "SlowedDown", status))
            return;

        var time = duration < MaxDuration ? duration : MaxDuration;
        if (!_status.TryAddStatusEffect<Wh40kProjectileSlowdownComponent>(target, EffectId.Id, time, refresh: true, status))
            return;

        var slowdown = Comp<Wh40kProjectileSlowdownComponent>(target);
        var walkPenalty = Accumulate(slowdown.WalkPenalty, walk);
        var sprintPenalty = Accumulate(slowdown.SprintPenalty, sprint);
        if (walkPenalty == slowdown.WalkPenalty && sprintPenalty == slowdown.SprintPenalty)
            return;

        slowdown.WalkPenalty = walkPenalty;
        slowdown.SprintPenalty = sprintPenalty;
        Dirty(target, slowdown);
        _movement.RefreshMovementSpeedModifiers(target);
    }

    private static float Accumulate(float current, float initial)
    {
        if (initial == 0f)
            return current;

        return current == 0f ? initial : MathF.Min(current + RepeatPenalty, MaxPenalty);
    }

    private void OnRefreshSpeed(Entity<Wh40kProjectileSlowdownComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.ModifySpeed(1f - ent.Comp.WalkPenalty, 1f - ent.Comp.SprintPenalty);
    }

    private void OnShutdown(Entity<Wh40kProjectileSlowdownComponent> ent, ref ComponentShutdown args)
    {
        _movement.RefreshMovementSpeedModifiers(ent);
    }
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(Wh40kProjectileSlowdownSystem))]
public sealed partial class Wh40kProjectileSlowdownComponent : Component
{
    [DataField, AutoNetworkedField] public float WalkPenalty;
    [DataField, AutoNetworkedField] public float SprintPenalty;
}
