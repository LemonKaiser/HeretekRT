using Robust.Shared.Serialization;

namespace Content.Shared._WH40K.Story;

/// <summary>
/// Shared constants for the Footfall Act I story progression, persistent department accesses,
/// speedrun unlock bundle, and personal starter ship voucher.
/// </summary>
public static class Wh40kStoryProgression
{
    public const string GlobalMemoryKey = "wh40k_story_global";
    public const string StoryCompletedFlag = "wh40k_act1_story_completed";
    public const string StoryVoucherGrantedFlag = "wh40k_story_voucher_granted";
    public const string StoryFinaleCashGrantedFlag = "wh40k_story_finale_cash_granted";
    public const string AccessFlagPrefix = "wh40k_story_access_";
    public const string StarterShipVoucherPrototype = "Wh40kStoryStarterShipVoucher";
    public const int SpeedrunSkipXp = 1000;
    public const int FinaleXp = 500;
    public const int FinaleCashAmount = 10000;

    public static readonly string[] AllDepartmentAccesses =
    [
        "Janitor",
        "Cargo",
        "Medical",
        "Chemistry",
        "Engineering",
        "Atmospherics",
        "Security",
    ];
}

/// <summary>
/// Hides or restores a shared entity's sprite locally for one player during a private story scene
/// or phantom swap without affecting any other player on the station.
/// </summary>
[Serializable, NetSerializable]
public sealed class Wh40kPrivateSceneHideEntityEvent : EntityEventArgs
{
    public NetEntity Entity { get; }
    public bool Hidden { get; }

    public Wh40kPrivateSceneHideEntityEvent(NetEntity entity, bool hidden)
    {
        Entity = entity;
        Hidden = hidden;
    }
}
