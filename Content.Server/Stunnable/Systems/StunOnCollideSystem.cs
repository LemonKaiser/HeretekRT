using Content.Server.Stunnable.Components;
using Content.Shared._WH40K.Combat;
using Content.Shared.Projectiles;
using Content.Shared.Standing;
using Content.Shared.StatusEffect;
using JetBrains.Annotations;
using Robust.Shared.Physics.Dynamics;
using Content.Shared.Throwing;
using Robust.Shared.Physics.Events;

namespace Content.Server.Stunnable
{
    [UsedImplicitly]
    internal sealed partial class StunOnCollideSystem : EntitySystem
    {
        [Dependency] private StunSystem _stunSystem = default!;
        [Dependency] private Wh40kProjectileSlowdownSystem _projectileSlowdown = default!;

        public override void Initialize()
        {
            base.Initialize();
            SubscribeLocalEvent<StunOnCollideComponent, StartCollideEvent>(HandleCollide);
            SubscribeLocalEvent<StunOnCollideComponent, ThrowDoHitEvent>(HandleThrow);
        }

        private void TryDoCollideStun(EntityUid uid, StunOnCollideComponent component, EntityUid target)
        {

            if (TryComp<StatusEffectsComponent>(target, out var status))
            {
                // Mono Start
                var stunned = _stunSystem.TryStun(target, TimeSpan.FromSeconds(component.StunAmount), true, status);

                _stunSystem.TryKnockdown(target, TimeSpan.FromSeconds(component.KnockdownAmount), true,
                    status, dropHeldItems: !stunned);
                // Mono End

                var slowdownDuration = TimeSpan.FromSeconds(component.SlowdownAmount);
                if (HasComp<ProjectileComponent>(uid))
                {
                    _projectileSlowdown.Apply(target, slowdownDuration,
                        component.WalkSpeedMultiplier, component.RunSpeedMultiplier, status);
                }
                else
                {
                    _stunSystem.TrySlowdown(target, slowdownDuration, true,
                        component.WalkSpeedMultiplier, component.RunSpeedMultiplier, status);
                }
            }
        }
        private void HandleCollide(EntityUid uid, StunOnCollideComponent component, ref StartCollideEvent args)
        {
            if (args.OurFixtureId != component.FixtureID)
                return;

            TryDoCollideStun(uid, component, args.OtherEntity);
        }

        private void HandleThrow(EntityUid uid, StunOnCollideComponent component, ThrowDoHitEvent args)
        {
            TryDoCollideStun(uid, component, args.Target);
        }
    }
}
