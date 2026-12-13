using Content.Shared.Inventory;

namespace Content.Shared.Temperature;

public sealed class ModifyChangedTemperatureEvent : EntityEventArgs, IInventoryRelayEvent
{
    public SlotFlags TargetSlots { get; } = ~SlotFlags.POCKET;

    /// <summary>Requested heat transfer in joules, after thermal protection modifiers.</summary>
    public float TemperatureDelta;

    /// <summary>Ambient temperature in kelvin when the transfer comes from the environment.</summary>
    public readonly float? AmbientTemperature;

    /// <summary>Maximum positive transfer in joules, applied after all modifiers.</summary>
    public float MaximumHeating = float.PositiveInfinity;

    /// <summary>
    /// Signed heat transfer in joules moving the body back toward its normal comfortable temperature
    /// (positive when warming a cold body, negative when cooling a hot body, zero otherwise).
    /// Protective gear should not block recovery toward normal temperature.
    /// </summary>
    public readonly float RecoveryDelta;

    public ModifyChangedTemperatureEvent(float temperature, float? ambientTemperature = null, float recoveryDelta = 0f)
    {
        TemperatureDelta = temperature;
        AmbientTemperature = ambientTemperature;
        RecoveryDelta = recoveryDelta;
    }
}

public sealed class OnTemperatureChangeEvent : EntityEventArgs
{
    public readonly float CurrentTemperature;
    public readonly float LastTemperature;
    public readonly float TemperatureDelta;

    public OnTemperatureChangeEvent(float current, float last, float delta)
    {
        CurrentTemperature = current;
        LastTemperature = last;
        TemperatureDelta = delta;
    }
}

