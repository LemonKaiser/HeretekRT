using System.Numerics;
using System.Text.Json.Serialization.Metadata;
using Content.Shared.CCVar;
using Content.Shared.Damage.Components;
using Content.Shared.Inventory;
using Content.Shared.Movement.Components;
using Content.Shared.Standing; // Mono
using Robust.Shared.Configuration;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared.Movement.Systems
{
    public sealed partial class MovementSpeedModifierSystem : EntitySystem
    {
        [Dependency] private IGameTiming _timing = default!;
        [Dependency] private SharedPhysicsSystem _physics = default!;
        [Dependency] private   IConfigurationManager _configManager = default!;

        private static readonly TimeSpan SpeedTransitionDuration = TimeSpan.FromMilliseconds(180);
        private static readonly TimeSpan MaxSpeedTransitionLead = TimeSpan.FromMilliseconds(67);

        private float _frictionModifier;
        private float _airDamping;
        private float _offGridDamping;

        private TimeSpan SimulationTime => _physics.EffectiveCurTime ?? _timing.CurTime;

        public override void Initialize()
        {
            base.Initialize();
            SubscribeLocalEvent<MovementSpeedModifierComponent, MapInitEvent>(OnModMapInit);
            // Mono
            SubscribeLocalEvent<MovementSpeedModifierComponent, DownedEvent>(OnPostureChanged);
            SubscribeLocalEvent<MovementSpeedModifierComponent, StoodEvent>(OnPostureChanged);

            Subs.CVar(_configManager, CCVars.TileFrictionModifier, value => _frictionModifier = value, true);
            Subs.CVar(_configManager, CCVars.AirFriction, value => _airDamping = value, true);
            Subs.CVar(_configManager, CCVars.OffgridFriction, value => _offGridDamping = value, true);
        }

        private void OnModMapInit(Entity<MovementSpeedModifierComponent> ent, ref MapInitEvent args)
        {
            // TODO: Dirty these smarter.
            ent.Comp.WeightlessAcceleration = ent.Comp.BaseWeightlessAcceleration;
            ent.Comp.WeightlessModifier = ent.Comp.BaseWeightlessModifier;
            ent.Comp.WeightlessFriction = _airDamping * ent.Comp.BaseWeightlessFriction;
            ent.Comp.WeightlessFrictionNoInput = _airDamping * ent.Comp.BaseWeightlessFriction;
            ent.Comp.OffGridFriction = _offGridDamping * ent.Comp.BaseWeightlessFriction;
            ent.Comp.Acceleration = ent.Comp.BaseAcceleration;
            ent.Comp.Friction = _frictionModifier * ent.Comp.BaseFriction;
            ent.Comp.FrictionNoInput = _frictionModifier * ent.Comp.BaseFriction;
            Dirty(ent);
        }

        // Mono
        private void OnPostureChanged(EntityUid uid, MovementSpeedModifierComponent component, EntityEventArgs args)
        {
            RefreshMovementSpeedModifiers(uid, component, alsoFriction: true);
        }

        // Mono
        public void RefreshWeightlessModifiers(EntityUid uid, MovementSpeedModifierComponent? move = null)
        {
            if (!Resolve(uid, ref move, false))
                return;

            if (_timing.ApplyingState)
                return;

            var ev = new RefreshWeightlessModifiersEvent()
            {
                WeightlessAcceleration = move.BaseWeightlessAcceleration,
                WeightlessAccelerationMod = 1.0f,
                WeightlessModifier = move.BaseWeightlessModifier,
                WeightlessModifierMod = 1.0f,
                WeightlessFriction = move.BaseWeightlessFriction,
                WeightlessFrictionMod = 1.0f,
                WeightlessFrictionNoInput = move.BaseWeightlessFriction,
                WeightlessFrictionNoInputMod = 1.0f,
            };

            RaiseLocalEvent(uid, ref ev);

            ev.WeightlessAcceleration *= ev.WeightlessAccelerationMod;
            ev.WeightlessModifier *= ev.WeightlessModifierMod;
            ev.WeightlessFriction *= _airDamping * ev.WeightlessFrictionMod;
            ev.WeightlessFrictionNoInput *= _airDamping * ev.WeightlessFrictionNoInputMod;
            if (MathHelper.CloseTo(ev.WeightlessAcceleration, move.WeightlessAcceleration) &&
                MathHelper.CloseTo(ev.WeightlessModifier, move.WeightlessModifier) &&
                MathHelper.CloseTo(ev.WeightlessFriction, move.WeightlessFriction) &&
                MathHelper.CloseTo(ev.WeightlessFrictionNoInput, move.WeightlessFrictionNoInput))
            {
                return;
            }

            if (!MathHelper.CloseTo(ev.WeightlessModifier, move.WeightlessModifier))
                StartSpeedTransition(uid, move, weightless: true);

            move.WeightlessAcceleration = ev.WeightlessAcceleration * ev.WeightlessAccelerationMod;
            move.WeightlessModifier = ev.WeightlessModifier;
            move.WeightlessFriction = ev.WeightlessFriction;
            move.WeightlessFrictionNoInput = ev.WeightlessFrictionNoInput;
            Dirty(uid, move);
        }

        public void RefreshMovementSpeedModifiers(EntityUid uid, MovementSpeedModifierComponent? move = null,
            bool alsoFriction = false) // Mono
        {
            if (!Resolve(uid, ref move, false))
                return;

            if (_timing.ApplyingState)
                return;

            var ev = new RefreshMovementSpeedModifiersEvent
            {
                IgnoreSlowdown = TryComp<GodmodeComponent>(uid, out var godmode)
                    && godmode.LifeStage <= ComponentLifeStage.Running,
            };
            RaiseLocalEvent(uid, ev);

            // Mono
            if (alsoFriction)
            {
                RefreshFrictionModifiers(uid, move);
                RefreshWeightlessModifiers(uid, move);
            }

            if (MathHelper.CloseTo(ev.WalkSpeedModifier, move.WalkSpeedModifier) &&
                MathHelper.CloseTo(ev.SprintSpeedModifier, move.SprintSpeedModifier))
                return;

            StartSpeedTransition(uid, move, weightless: false);
            move.WalkSpeedModifier = ev.WalkSpeedModifier;
            move.SprintSpeedModifier = ev.SprintSpeedModifier;
            Dirty(uid, move);
        }

        public void ChangeBaseSpeed(EntityUid uid, float baseWalkSpeed, float baseSprintSpeed, float acceleration, MovementSpeedModifierComponent? move = null)
        {
            if (!Resolve(uid, ref move, false))
                return;

            if (!MathHelper.CloseTo(move.BaseWalkSpeed, baseWalkSpeed) ||
                !MathHelper.CloseTo(move.BaseSprintSpeed, baseSprintSpeed))
            {
                StartSpeedTransition(uid, move, weightless: false);
                StartSpeedTransition(uid, move, weightless: true);
            }

            move.BaseWalkSpeed = baseWalkSpeed;
            move.BaseSprintSpeed = baseSprintSpeed;
            // Mono
            if (!MathHelper.CloseTo(move.BaseAcceleration, acceleration))
            {
                move.BaseAcceleration = acceleration;
                RefreshFrictionModifiers(uid, move);
            }

            Dirty(uid, move);
        }

        /// <summary>
        /// Gets the speeds used for movement at the current physics step.
        /// </summary>
        public (float Walk, float Sprint) GetMovementSpeeds(MovementSpeedModifierComponent? move, bool weightless)
        {
            if (move == null)
                return (MovementSpeedModifierComponent.DefaultBaseWalkSpeed, MovementSpeedModifierComponent.DefaultBaseSprintSpeed);

            var speeds = GetMovementSpeeds(move, weightless, SimulationTime);
            return (speeds.X, speeds.Y);
        }

        private static Vector2 GetMovementSpeeds(MovementSpeedModifierComponent move, bool weightless, TimeSpan now)
        {
            var target = weightless
                ? new Vector2(move.WeightlessWalkSpeed, move.WeightlessSprintSpeed)
                : new Vector2(move.CurrentWalkSpeed, move.CurrentSprintSpeed);
            var start = weightless ? move.WeightlessTransitionStart : move.GroundTransitionStart;
            if (start == null || now - start.Value >= SpeedTransitionDuration)
                return target;

            var progress = Math.Clamp((float) ((now - start.Value) / SpeedTransitionDuration), 0f, 1f);
            var from = weightless ? move.WeightlessTransitionFrom : move.GroundTransitionFrom;
            return Vector2.Lerp(from, target, progress * progress * (3f - 2f * progress));
        }

        private void StartSpeedTransition(EntityUid uid, MovementSpeedModifierComponent move, bool weightless)
        {
            if (_timing.ApplyingState || !Initialized(uid))
                return;

            var now = SimulationTime;
            var from = GetMovementSpeeds(move, weightless, now);
            var previousStart = weightless ? move.WeightlessTransitionStart : move.GroundTransitionStart;
            // Publish a new transition before it affects physics so prediction can replay it from the beginning.
            var start = now + TimeSpan.FromTicks(Math.Min(2 * _timing.TickPeriod.Ticks, MaxSpeedTransitionLead.Ticks));
            if (previousStart is { } previous && now - previous < SpeedTransitionDuration)
                start = previous > now ? previous : now;

            if (weightless)
            {
                move.WeightlessTransitionFrom = from;
                move.WeightlessTransitionStart = start;
            }
            else
            {
                move.GroundTransitionFrom = from;
                move.GroundTransitionStart = start;
            }
        }

        public void RefreshFrictionModifiers(EntityUid uid, MovementSpeedModifierComponent? move = null)
        {
            if (!Resolve(uid, ref move, false))
                return;

            if (_timing.ApplyingState)
                return;

            var ev = new RefreshFrictionModifiersEvent()
            {
                Friction = move.BaseFriction,
                FrictionNoInput = move.BaseFriction,
                Acceleration = move.BaseAcceleration,
            };
            RaiseLocalEvent(uid, ref ev);

            ev.Friction *= _frictionModifier;
            ev.FrictionNoInput *= _frictionModifier;
            if (MathHelper.CloseTo(ev.Friction, move.Friction)
                && MathHelper.CloseTo(ev.FrictionNoInput, move.FrictionNoInput)
                && MathHelper.CloseTo(ev.Acceleration, move.Acceleration))
                return;

            move.Friction = ev.Friction;
            move.FrictionNoInput = ev.FrictionNoInput;
            move.Acceleration = ev.Acceleration;

            Dirty(uid, move);
        }

        public void ChangeBaseFriction(EntityUid uid, float friction, float frictionNoInput, float acceleration, MovementSpeedModifierComponent? move = null)
        {
            if (!Resolve(uid, ref move, false))
                return;

            move.BaseFriction = friction;
            move.FrictionNoInput = frictionNoInput;
            move.BaseAcceleration = acceleration;
            Dirty(uid, move);
        }
    }

    /// <summary>
    ///     Raised on an entity to determine its new movement speed. Any system that wishes to change movement speed
    ///     should hook into this event and set it then. If you want this event to be raised,
    ///     call <see cref="MovementSpeedModifierSystem.RefreshMovementSpeedModifiers"/>.
    /// </summary>
    public sealed class RefreshMovementSpeedModifiersEvent : EntityEventArgs, IInventoryRelayEvent
    {
        public SlotFlags TargetSlots { get; } = ~SlotFlags.POCKET;

        public float WalkSpeedModifier { get; private set; } = 1.0f;
        public float SprintSpeedModifier { get; private set; } = 1.0f;

        /// <summary>
        /// Ignore each slowing factor individually, preserving independent speed boosts.
        /// </summary>
        public bool IgnoreSlowdown { get; init; }

        public void ModifySpeed(float walk, float sprint)
        {
            if (IgnoreSlowdown)
            {
                walk = MathF.Max(walk, 1f);
                sprint = MathF.Max(sprint, 1f);
            }

            WalkSpeedModifier *= walk;
            SprintSpeedModifier *= sprint;
        }

        public void ModifySpeed(float mod)
        {
            ModifySpeed(mod, mod);
        }
    }

    [ByRefEvent]
    public record struct RefreshWeightlessModifiersEvent : IInventoryRelayEvent // Mono
    {
        public float WeightlessAcceleration;
        public float WeightlessAccelerationMod;

        public float WeightlessModifier;
        public float WeightlessModifierMod;

        public float WeightlessFriction;
        public float WeightlessFrictionMod;

        public float WeightlessFrictionNoInput;
        public float WeightlessFrictionNoInputMod;

        public void ModifyFriction(float friction, float noInput)
        {
            WeightlessFrictionMod *= friction;
            WeightlessFrictionNoInputMod *= noInput;
        }

        public void ModifyFriction(float friction)
        {
            ModifyFriction(friction, friction);
        }

        public void ModifyAcceleration(float acceleration, float modifier)
        {
            WeightlessAccelerationMod *= acceleration;
            WeightlessModifierMod *= modifier;
        }

        public void ModifyAcceleration(float modifier)
        {
            ModifyAcceleration(modifier, modifier);
        }
        SlotFlags IInventoryRelayEvent.TargetSlots => ~SlotFlags.POCKET;
    }
    [ByRefEvent]
    public record struct RefreshFrictionModifiersEvent : IInventoryRelayEvent
    {
        public float Friction;
        public float FrictionNoInput;
        public float Acceleration;

        public void ModifyFriction(float friction, float noInput)
        {
            Friction *= friction;
            FrictionNoInput *= noInput;
        }

        public void ModifyFriction(float friction)
        {
            ModifyFriction(friction, friction);
        }

        public void ModifyAcceleration(float acceleration)
        {
            Acceleration *= acceleration;
        }
        SlotFlags IInventoryRelayEvent.TargetSlots =>  ~SlotFlags.POCKET;
    }
}
