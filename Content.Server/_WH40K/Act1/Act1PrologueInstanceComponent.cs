using Content.Shared._WH40K.Act1;
using Content.Shared._WH40K.CharacterCreation;
using Content.Shared.Preferences;
using Robust.Shared.Map;
using Robust.Shared.Network;
using System.Threading.Tasks;

namespace Content.Server._WH40K.Act1;

public enum Act1CryoAwakeningStep : byte
{
    None,
    EyeOpen,
    DeclanApproach,
    DeclanIntroLines,
    PlayerStandUp,
    DeclanDialogue,
    DeclanWardrobeLine,
    DeclanWalkToLocker,
    LockerOpen,
    LockerTakeClothes,
    LockerClose,
    DeclanReturn,
    DeclanOfferLine,
    EquipBlackout,
    EquipBlackoutReveal,
}

/// <summary>
/// Server-only ownership record for a disposable corridor on the shared Act I map.
/// </summary>
[RegisterComponent, Access(typeof(Act1PrologueSystem))]
public sealed partial class Act1PrologueInstanceComponent : Component
{
    public EntityUid CorridorGrid = EntityUid.Invalid;
    public int CorridorSlot = -1;
    public EntityCoordinates EchoAnchor = EntityCoordinates.Invalid;
    public EntityUid Echo = EntityUid.Invalid;
    public NetUserId UserId;
    public List<EntityCoordinates> VisionAnchors = new();
    public List<EntityUid> ActiveVisions = new();
    public int NextVisionIndex;
    public int CorridorBeatIndex;
    public TimeSpan VisionSequenceDeadline;
    public bool VisionDialoguePending;
    public bool VisionDialogueCompleted;
    public bool FractureDialogueStarted;
    public bool FractureDialogueCompleted;
    public TimeSpan FractureStartedAt;
    public TimeSpan FractureMaxReachedAt;
    public float LastFractureProgress = -1f;
    public TimeSpan PhaseEndsAt;
    public bool IntroPresentationStarted;
    public HumanoidCharacterProfile? PostPrologueProfile;
    public string PostPrologueJob = "Wanderer";
    public Task<Wh40kPlayerProgressSnapshot>? CompletionTask;

    public EntityUid CryoGrid = EntityUid.Invalid;
    public int CryoSlot = -1;
    public EntityUid CryoPriest = EntityUid.Invalid;
    public EntityUid CryoLocker = EntityUid.Invalid;
    public EntityUid CryoPropClothes = EntityUid.Invalid;
    public EntityCoordinates CryoPlayerSpot = EntityCoordinates.Invalid;
    public EntityCoordinates CryoTalkSpot = EntityCoordinates.Invalid;
    public EntityCoordinates CryoLockerStandSpot = EntityCoordinates.Invalid;
    public Act1CryoAwakeningStep AwakeningStep = Act1CryoAwakeningStep.None;
    public int AwakeningLineIndex;
    public bool CryoDialogueStarted;
    public bool CryoDialogueCompleted;
    public TimeSpan CryoDialogueDeadline;
    public TimeSpan AwakeningNextAt;
    public TimeSpan AwakeningMoveDeadline;
    public bool AwakeningMoveStarted;
    public bool IsDebugCryoOnly;
    public bool RevealGrantsMeetMarisQuest;
    public List<(string Slot, EntityUid Item)> DebugStashedGear = new();
    public List<(string HandName, EntityUid Item)> DebugStashedHands = new();
}
