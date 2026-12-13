using Content.Server._EinsteinEngines.Silicon.Charge;
using Content.Server.Temperature.Components;
using Content.Server.Temperature.Systems;
using Content.Shared._EinsteinEngines.Silicon.Components;
using Content.Shared._WH40K.Synthetics;
using Content.Shared.Atmos;
using Content.Shared.Jittering;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Stunnable;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Synthetics;

/// <summary>
/// Freezes cybernetic/IPC servos below <see cref="StiffTemperature"/>: progressively slows movement
/// and seizes the chassis (knockdown + jitter while remaining conscious) below <see cref="SeizeTemperature"/>.
/// Also provides modest internal chassis heating while powered so sealed voidsuits hold steady in vacuum
/// and chilled chassis recover indoors, while unsuited or unpowered chassis still freeze in space.
/// </summary>
public sealed partial class Wh40kChassisColdSystem : EntitySystem
{
    public const float StiffTemperature = 180f;
    public const float SeizeTemperature = 90f;
    public const float MinTemperature = 60f;
    public const float MaxColdSlowdown = 0.65f;
    public const float ChassisHeatingPerSecond = 2400f;

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan SeizeKnockdown = TimeSpan.FromSeconds(1.5);

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SiliconChargeSystem _siliconCharge = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private TemperatureSystem _temperature = default!;

    private TimeSpan _nextPoll;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        if (now < _nextPoll)
            return;

        _nextPoll = now + PollInterval;
        var pollSeconds = (float) PollInterval.TotalSeconds;
        var query = EntityQueryEnumerator<Wh40kChassisComponent, TemperatureComponent>();
        while (query.MoveNext(out var uid, out var chassis, out var temperature))
        {
            var alive = !_mobState.IsDead(uid);
            if (alive && temperature.CurrentTemperature < Atmospherics.T20C && HasHeatingPower(uid))
            {
                var heatCapacity = _temperature.GetHeatCapacity(uid, temperature);
                var needed = (Atmospherics.T20C - temperature.CurrentTemperature) * heatCapacity;
                var heating = MathF.Min(needed, ChassisHeatingPerSecond * pollSeconds);
                if (heating > 0f)
                    _temperature.ChangeHeat(uid, heating, ignoreHeatResistance: true, temperature);
            }

            var slowdown = ComputeSlowdown(temperature.CurrentTemperature);
            if (MathF.Abs(chassis.ColdSlowdown - slowdown) > 0.01f || slowdown == 0f && chassis.ColdSlowdown != 0f)
            {
                chassis.ColdSlowdown = slowdown;
                Dirty(uid, chassis);
                _speed.RefreshMovementSpeedModifiers(uid);
            }

            if (temperature.CurrentTemperature <= SeizeTemperature && alive)
            {
                _jitter.DoJitter(uid, SeizeKnockdown, refresh: true, amplitude: 8f, frequency: 6f);
                _stun.TryKnockdown(uid, SeizeKnockdown, refresh: true);
            }
        }
    }

    private bool HasHeatingPower(EntityUid uid)
    {
        if (HasComp<Wh40kLowPowerComponent>(uid))
            return false;

        if (!TryComp<SiliconComponent>(uid, out var silicon) || !silicon.BatteryPowered)
            return true;

        return _siliconCharge.TryGetSiliconBattery(uid, out var battery) && battery.CurrentCharge > 0.01f;
    }

    public static float ComputeSlowdown(float temperature)
    {
        if (temperature >= StiffTemperature)
            return 0f;

        var cold = (StiffTemperature - temperature) / (StiffTemperature - MinTemperature);
        return MaxColdSlowdown * Math.Clamp(cold, 0f, 1f);
    }
}
