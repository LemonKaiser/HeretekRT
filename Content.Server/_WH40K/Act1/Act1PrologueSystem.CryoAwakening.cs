using System.Linq;
using System.Numerics;
using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Localizations;
using Content.Server._WH40K.Quests;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Chat.Systems;
using Content.Server.NPC.Components;
using Content.Server.NPC.Systems;
using Content.Server.Storage.Components;
using Content.Shared._WH40K.Act1;
using Content.Shared.Atmos;
using Content.Shared.Chat;
using Content.Shared.Gravity;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Light.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Rotation;
using Content.Shared.SSDIndicator;
using Content.Shared.Standing;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.EntitySerialization;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server._WH40K.Act1;

public sealed partial class Act1PrologueSystem
{
    public const string CryoRoomPath = "/Maps/_WH40K/Act1/act1_cryo_room.yml";

    private const string CryoPriestPrototype = "MobWH40KAct1CryoPriest";
    private const string CryoDeclanDialogue = "WH40KAct1CryoDeclanDialogue";
    private const string WardrobePropUniformPrototype = "ClothingUniformJumpsuitWanderer";
    private const string MeetMarisQuestId = "Wh40kAct1MeetMarisVeyra";
    private const float DeclanWalkSpeed = 2.2f;
    private const float DeclanWalkAcceleration = 8f;
    private const float DeclanArriveDistance = 0.18f;

    private static readonly SoundSpecifier CryoUnsealSound = new SoundPathSpecifier("/Audio/Items/hiss.ogg");
    private static readonly SoundSpecifier EquipClothesSound = new SoundPathSpecifier("/Audio/Items/jumpsuit_equip.ogg");
    private static readonly TimeSpan DeclanWalkTimeout = TimeSpan.FromSeconds(7);
    private static readonly TimeSpan CryoDialogueTimeout = TimeSpan.FromSeconds(180);
    private static readonly TimeSpan EquipBlackoutPreTransferDelay = TimeSpan.FromSeconds(0.65);
    private static readonly TimeSpan EquipBlackoutPostTransferDelay = TimeSpan.FromSeconds(1.35);

    private static readonly (string LocKey, float PauseSeconds)[] DeclanIntroLines =
    {
        ("heretek-act1-cryo-declan-01", 3.5f),
        ("heretek-act1-cryo-declan-02", 3.8f),
        ("heretek-act1-cryo-declan-03", 2.0f),
    };

    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedEntityStorageSystem _entityStorage = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private NPCSteeringSystem _npcSteering = default!;
    [Dependency] private RotateToFaceSystem _rotate = default!;
    [Dependency] private SharedRotationVisualsSystem _rotationVisuals = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private WH40KPlayerCultureManager _playerCulture = default!;
    [Dependency] private Wh40kQuestSystem _quests = default!;

    private EntityUid _cryoMapUid = EntityUid.Invalid;
    private MapId _cryoMapId = MapId.Nullspace;
    private int _nextCryoSlot;

    /// <summary>
    /// Admin/debug shortcut to replay the Footfall cryo awakening scene without wiping Act I progress or inventory.
    /// </summary>
    public bool TryStartDebugCryoAwakening(ICommonSession session, out string message)
    {
        if (session.AttachedEntity is not { Valid: true } mob || TerminatingOrDeleted(mob))
        {
            message = "У вас нет активного персонажа.";
            return false;
        }

        if (HasComp<Act1PrologueInstanceComponent>(mob))
        {
            message = "Сцена Акта I уже активна для этого персонажа.";
            return false;
        }

        if (!TryFindFootfallArrival(out _))
        {
            message = "На карте не найден MarkerWH40KAct1FootfallArrival.";
            return false;
        }

        var prologue = EnsureComp<Act1PrologueComponent>(mob);
        prologue.Phase = Act1ProloguePhase.CryoAwakening;
        Dirty(mob, prologue);
        EnsureComp<Act1PrologueControlLockComponent>(mob);

        var runtime = EnsureComp<Act1PrologueInstanceComponent>(mob);
        runtime.UserId = session.UserId;
        runtime.IsDebugCryoOnly = true;
        runtime.RevealGrantsMeetMarisQuest = false;
        runtime.CompletionTask = null;

        if (!TryBeginCryoAwakening(session, mob, prologue, runtime))
        {
            RemComp<Act1PrologueControlLockComponent>(mob);
            RemComp<Act1PrologueComponent>(mob);
            RemComp<Act1PrologueInstanceComponent>(mob);
            message = "Не удалось загрузить шаблон крио-комнаты Акта I.";
            return false;
        }

        message = "Сцена пробуждения в стазисе запущена.";
        return true;
    }

    private bool TryBeginCryoAwakening(
        ICommonSession session,
        EntityUid mob,
        Act1PrologueComponent prologue,
        Act1PrologueInstanceComponent runtime)
    {
        if (!TryCreateCryoRoom(out var room, out var reason))
        {
            Log.Error($"Could not create Act I cryo awakening room for {runtime.UserId}: {reason}");
            return false;
        }

        ClearActiveVisions(runtime);
        if (HasComp<Act1ProloguePersonalLightComponent>(mob))
        {
            _pointLights.RemoveLightDeferred(mob);
            RemComp<Act1ProloguePersonalLightComponent>(mob);
        }

        if (runtime.IsDebugCryoOnly)
        {
            StashDebugGear(mob, runtime);
        }
        else
        {
            ClearActInventory(mob);
        }

        runtime.CryoGrid = room.GridUid;
        runtime.CryoSlot = room.Slot;
        runtime.CryoPriest = room.Priest;
        runtime.CryoLocker = room.Locker;
        runtime.CryoPropClothes = EntityUid.Invalid;
        runtime.CryoPlayerSpot = room.PlayerSpot;
        runtime.CryoTalkSpot = room.TalkSpot;
        runtime.CryoLockerStandSpot = room.LockerStandSpot;
        runtime.AwakeningStep = Act1CryoAwakeningStep.EyeOpen;
        runtime.AwakeningLineIndex = 0;
        runtime.CryoDialogueStarted = false;
        runtime.CryoDialogueCompleted = false;
        runtime.CryoDialogueDeadline = TimeSpan.Zero;
        runtime.RevealGrantsMeetMarisQuest = false;
        runtime.AwakeningMoveStarted = false;
        runtime.AwakeningMoveDeadline = TimeSpan.Zero;
        runtime.AwakeningNextAt = _timing.CurTime +
                                  Act1ProloguePresentationTiming.EyeOpenDuration +
                                  TimeSpan.FromMilliseconds(300);

        _transform.SetCoordinates(mob, Transform(mob), room.PlayerSpot);
        if (runtime.CorridorGrid != EntityUid.Invalid && Exists(runtime.CorridorGrid))
        {
            QueueDel(runtime.CorridorGrid);
            runtime.CorridorGrid = EntityUid.Invalid;
        }

        _controlLock.SetBlockMovement(mob, true);
        _controlLock.SetForceLying(mob, true);
        _rotationVisuals.SetHorizontalAngle(mob, Angle.FromDegrees(-90));
        _standing.Down(mob, playSound: false, dropHeldItems: false);

        SetPhase(mob, prologue, Act1ProloguePhase.CryoAwakening);
        RaiseNetworkEvent(new Act1ProloguePresentationEvent(Act1ProloguePresentationCue.EyeOpen), session.Channel);
        _audio.PlayGlobal(CryoUnsealSound, session, AudioParams.Default.WithVolume(-6f));
        return true;
    }

    private void UpdateCryoAwakening(
        ICommonSession session,
        EntityUid mob,
        Act1PrologueComponent prologue,
        Act1PrologueInstanceComponent runtime)
    {
        var priest = runtime.CryoPriest;
        var locker = runtime.CryoLocker;
        var now = _timing.CurTime;

        switch (runtime.AwakeningStep)
        {
            case Act1CryoAwakeningStep.EyeOpen:
                if (now < runtime.AwakeningNextAt)
                    return;

                _popup.PopupEntity(_playerCulture.GetPlayerString(mob, "heretek-act1-cryo-sense-01"), mob, mob, PopupType.Small);
                SetAwakeningStep(runtime, Act1CryoAwakeningStep.DeclanApproach, TimeSpan.Zero);
                StartDeclanWalk(priest, runtime.CryoTalkSpot, runtime);
                break;

            case Act1CryoAwakeningStep.DeclanApproach:
                if (!UpdateDeclanWalk(priest, runtime.CryoTalkSpot, runtime))
                    return;

                _rotate.TryFaceCoordinates(priest, _transform.GetWorldPosition(mob));
                runtime.AwakeningLineIndex = 0;
                SetAwakeningStep(runtime, Act1CryoAwakeningStep.DeclanIntroLines, TimeSpan.FromSeconds(0.9));
                break;

            case Act1CryoAwakeningStep.DeclanIntroLines:
                if (now < runtime.AwakeningNextAt)
                    return;

                if (runtime.AwakeningLineIndex < DeclanIntroLines.Length)
                {
                    var (locKey, pauseSeconds) = DeclanIntroLines[runtime.AwakeningLineIndex++];
                    SpeakDeclanLine(mob, priest, locKey);

                    if (runtime.AwakeningLineIndex < DeclanIntroLines.Length)
                        runtime.AwakeningNextAt = now + TimeSpan.FromSeconds(pauseSeconds);
                    else
                        SetAwakeningStep(runtime, Act1CryoAwakeningStep.PlayerStandUp, TimeSpan.FromSeconds(pauseSeconds));
                }
                else
                {
                    SetAwakeningStep(runtime, Act1CryoAwakeningStep.PlayerStandUp, TimeSpan.Zero);
                }
                break;

            case Act1CryoAwakeningStep.PlayerStandUp:
                if (now < runtime.AwakeningNextAt)
                    return;

                _controlLock.SetForceLying(mob, false);
                _rotationVisuals.ResetHorizontalAngle(mob);
                _standing.Stand(mob, force: true);
                if (!Deleted(priest))
                    _rotate.TryFaceCoordinates(mob, _transform.GetWorldPosition(priest));
                _popup.PopupEntity(_playerCulture.GetPlayerString(mob, "heretek-act1-cryo-sense-02"), mob, mob, PopupType.Small);
                SetAwakeningStep(runtime, Act1CryoAwakeningStep.DeclanDialogue, TimeSpan.FromSeconds(1.5));
                runtime.CryoDialogueDeadline = runtime.AwakeningNextAt + TimeSpan.FromSeconds(8);
                break;

            case Act1CryoAwakeningStep.DeclanDialogue:
                if (now < runtime.AwakeningNextAt)
                    return;

                if (runtime.CryoDialogueCompleted)
                {
                    SetAwakeningStep(runtime, Act1CryoAwakeningStep.DeclanWardrobeLine, TimeSpan.FromSeconds(0.7));
                    break;
                }

                if (Deleted(priest) || now >= runtime.CryoDialogueDeadline)
                {
                    Log.Warning($"Act I cryo dialogue unavailable or timed out for {runtime.UserId}, continuing to wardrobe sequence.");
                    _dialogue.CloseScriptedDialogue(session, priest, CryoDeclanDialogue);
                    SetAwakeningStep(runtime, Act1CryoAwakeningStep.DeclanWardrobeLine, TimeSpan.FromSeconds(0.7));
                    break;
                }

                if (_dialogue.IsInDialogue(session))
                    break;

                // Bound retries even when the priest is present but cannot start the conversation.
                runtime.AwakeningNextAt = now + TimeSpan.FromSeconds(0.5);
                if (_dialogue.TryStartScriptedDialogue(session, priest, CryoDeclanDialogue) && !runtime.CryoDialogueStarted)
                {
                    runtime.CryoDialogueStarted = true;
                    runtime.CryoDialogueDeadline = now + CryoDialogueTimeout;
                }
                break;

            case Act1CryoAwakeningStep.DeclanWardrobeLine:
                if (now < runtime.AwakeningNextAt)
                    return;

                SpeakDeclanLine(mob, priest, "heretek-act1-cryo-declan-08");
                SetAwakeningStep(runtime, Act1CryoAwakeningStep.DeclanWalkToLocker, TimeSpan.FromSeconds(2.0));
                break;

            case Act1CryoAwakeningStep.DeclanWalkToLocker:
                if (now < runtime.AwakeningNextAt)
                    return;

                if (!runtime.AwakeningMoveStarted)
                {
                    StartDeclanWalk(priest, runtime.CryoLockerStandSpot, runtime);
                    return;
                }

                if (!Deleted(priest))
                    _rotate.TryFaceCoordinates(mob, _transform.GetWorldPosition(priest));

                if (!UpdateDeclanWalk(priest, runtime.CryoLockerStandSpot, runtime))
                    return;

                if (!Deleted(locker))
                    _rotate.TryFaceCoordinates(priest, _transform.GetWorldPosition(locker));
                SetAwakeningStep(runtime, Act1CryoAwakeningStep.LockerOpen, TimeSpan.FromSeconds(0.6));
                break;

            case Act1CryoAwakeningStep.LockerOpen:
                if (now < runtime.AwakeningNextAt)
                    return;

                if (!Deleted(locker))
                    _entityStorage.OpenStorage(locker);
                SetAwakeningStep(runtime, Act1CryoAwakeningStep.LockerTakeClothes, TimeSpan.FromSeconds(1.0));
                break;

            case Act1CryoAwakeningStep.LockerTakeClothes:
                if (now < runtime.AwakeningNextAt)
                    return;

                if (!Deleted(priest) && !Deleted(locker))
                {
                    var prop = SpawnAttachedTo(WardrobePropUniformPrototype, Transform(locker).Coordinates);
                    if (_hands.TryPickupAnyHand(priest, prop))
                        runtime.CryoPropClothes = prop;
                    else
                        QueueDel(prop);
                }

                SetAwakeningStep(runtime, Act1CryoAwakeningStep.LockerClose, TimeSpan.FromSeconds(0.8));
                break;

            case Act1CryoAwakeningStep.LockerClose:
                if (now < runtime.AwakeningNextAt)
                    return;

                if (!Deleted(locker))
                    _entityStorage.CloseStorage(locker);
                SetAwakeningStep(runtime, Act1CryoAwakeningStep.DeclanReturn, TimeSpan.FromSeconds(0.6));
                break;

            case Act1CryoAwakeningStep.DeclanReturn:
                if (now < runtime.AwakeningNextAt)
                    return;

                if (!runtime.AwakeningMoveStarted)
                {
                    StartDeclanWalk(priest, runtime.CryoTalkSpot, runtime);
                    return;
                }

                if (!Deleted(priest))
                    _rotate.TryFaceCoordinates(mob, _transform.GetWorldPosition(priest));

                if (!UpdateDeclanWalk(priest, runtime.CryoTalkSpot, runtime))
                    return;

                if (!Deleted(priest))
                {
                    _rotate.TryFaceCoordinates(priest, _transform.GetWorldPosition(mob));
                    _rotate.TryFaceCoordinates(mob, _transform.GetWorldPosition(priest));
                }

                SetAwakeningStep(runtime, Act1CryoAwakeningStep.DeclanOfferLine, TimeSpan.FromSeconds(0.6));
                break;

            case Act1CryoAwakeningStep.DeclanOfferLine:
                if (now < runtime.AwakeningNextAt)
                    return;

                SpeakDeclanLine(mob, priest, "heretek-act1-cryo-declan-09");
                SetAwakeningStep(runtime, Act1CryoAwakeningStep.EquipBlackout, TimeSpan.FromSeconds(2.2));
                runtime.AwakeningMoveStarted = false;
                break;

            case Act1CryoAwakeningStep.EquipBlackout:
                if (!runtime.AwakeningMoveStarted)
                {
                    if (now < runtime.AwakeningNextAt)
                        return;

                    runtime.AwakeningMoveStarted = true;
                    RaiseNetworkEvent(new Act1ProloguePresentationEvent(Act1ProloguePresentationCue.QuickFadeToBlack), session.Channel);
                    _audio.PlayGlobal(EquipClothesSound, session, AudioParams.Default.WithVolume(-4f));
                    if (!runtime.IsDebugCryoOnly)
                        runtime.CompletionTask = _progress.CompleteAct1Async(runtime.UserId);
                    runtime.AwakeningNextAt = now +
                                              Act1ProloguePresentationTiming.QuickFadeToBlackDuration +
                                              EquipBlackoutPreTransferDelay;
                    return;
                }

                if (now < runtime.AwakeningNextAt || runtime.CompletionTask is { IsCompleted: false })
                    return;

                if (runtime.CryoPropClothes != EntityUid.Invalid && Exists(runtime.CryoPropClothes))
                {
                    QueueDel(runtime.CryoPropClothes);
                    runtime.CryoPropClothes = EntityUid.Invalid;
                }

                if (runtime.IsDebugCryoOnly)
                {
                    TransferDebugCryoAwakening(mob, runtime);
                    runtime.RevealGrantsMeetMarisQuest = false;
                    SetAwakeningStep(runtime, Act1CryoAwakeningStep.EquipBlackoutReveal, EquipBlackoutPostTransferDelay);
                    return;
                }

                if (runtime.CompletionTask is { IsFaulted: true } or { IsCanceled: true })
                    Log.Error($"Act I completion database operation failed for {runtime.UserId}; finishing cryo awakening anyway.");

                if (FinishInstance(
                        session,
                        mob,
                        runtime,
                        sendFadeFromBlack: false,
                        sendQuickFadeFromBlack: false,
                        grantMeetMarisQuest: true,
                        deferReveal: true))
                {
                    SetAwakeningStep(runtime, Act1CryoAwakeningStep.EquipBlackoutReveal, EquipBlackoutPostTransferDelay);
                }
                else
                {
                    RaiseNetworkEvent(new Act1ProloguePresentationEvent(Act1ProloguePresentationCue.QuickFadeFromBlack), session.Channel);
                    RemoveCompletedInstance(mob, runtime);
                }
                break;

            case Act1CryoAwakeningStep.EquipBlackoutReveal:
                if (now < runtime.AwakeningNextAt)
                    return;

                if (runtime.RevealGrantsMeetMarisQuest)
                    GrantMeetMarisQuestWithLogging(session.UserId);

                RaiseNetworkEvent(new Act1ProloguePresentationEvent(Act1ProloguePresentationCue.QuickFadeFromBlack), session.Channel);
                RemComp<Act1PrologueControlLockComponent>(mob);
                RemComp<Act1PrologueComponent>(mob);
                RemComp<Act1PrologueInstanceComponent>(mob);
                break;
        }
    }

    private void OnCryoPriestDialogueCompleted(Entity<Act1CryoPriestComponent> priest, ref DialogueCompletedEvent args)
    {
        if (!TryComp<Act1PrologueComponent>(args.Initiator, out var prologue) ||
            !TryComp<Act1PrologueInstanceComponent>(args.Initiator, out var runtime) ||
            prologue.Phase != Act1ProloguePhase.CryoAwakening ||
            runtime.CryoPriest != priest.Owner ||
            !string.Equals(args.DialogueId, CryoDeclanDialogue, StringComparison.Ordinal))
        {
            return;
        }

        runtime.CryoDialogueCompleted = true;
    }

    private void TransferDebugCryoAwakening(EntityUid mob, Act1PrologueInstanceComponent runtime)
    {
        if (TryFindFootfallArrival(out var arrival))
        {
            _controlLock.SetForceLying(mob, false);
            _standing.Stand(mob, force: true);
            _transform.SetCoordinates(mob, Transform(mob), arrival);
            _rotate.TryFaceAngle(mob, Angle.FromDegrees(90));
        }
        else
        {
            _controlLock.SetForceLying(mob, false);
            _standing.Stand(mob, force: true);
        }

        RestoreDebugGear(mob, runtime);
        CleanupCryoRoomGrid(runtime);
    }

    private void CleanupCryoRoomGrid(Act1PrologueInstanceComponent runtime)
    {
        if (runtime.CryoGrid != EntityUid.Invalid && Exists(runtime.CryoGrid))
            QueueDel(runtime.CryoGrid);

        runtime.CryoGrid = EntityUid.Invalid;
        runtime.CryoPriest = EntityUid.Invalid;
        runtime.CryoLocker = EntityUid.Invalid;
    }

    private List<SlotDefinition> GetOrderedInventorySlots(EntityUid mob)
    {
        if (!_inventory.TryGetSlots(mob, out var slots))
            return [];

        var byName = slots.ToDictionary(slot => slot.Name, StringComparer.Ordinal);
        int GetDepth(SlotDefinition slot)
        {
            var depth = 0;
            var current = slot;
            while (current.DependsOn != null &&
                   depth < slots.Length &&
                   byName.TryGetValue(current.DependsOn, out var parent))
            {
                depth++;
                current = parent;
            }

            return depth;
        }

        return slots.OrderBy(GetDepth).ToList();
    }

    private void StashDebugGear(EntityUid mob, Act1PrologueInstanceComponent runtime)
    {
        runtime.DebugStashedGear.Clear();
        runtime.DebugStashedHands.Clear();

        if (TryComp<HandsComponent>(mob, out var hands))
        {
            foreach (var hand in hands.Hands.Values.ToArray())
            {
                if (hand.HeldEntity is not { } held || TerminatingOrDeleted(held))
                    continue;

                if (!_hands.TryDrop(mob, hand, checkActionBlocker: false, doDropInteraction: false, handsComp: hands))
                    continue;

                _transform.DetachEntity(held, Transform(held));
                runtime.DebugStashedHands.Add((hand.Name, held));
            }
        }

        // Unequip dependent slots (id/PDA, wallet, pockets, helmet attachments) before their parent slot (jumpsuit/head)
        // so SS14 does not auto-drop them into the world when the parent clothing is removed.
        var orderedSlots = GetOrderedInventorySlots(mob);
        for (var i = orderedSlots.Count - 1; i >= 0; i--)
        {
            var slot = orderedSlots[i];
            if (!_inventory.TryGetSlotEntity(mob, slot.Name, out var item))
                continue;

            if (!_inventory.TryUnequip(mob, slot.Name, silent: true, force: true, checkDoafter: false))
                continue;

            _transform.DetachEntity(item.Value, Transform(item.Value));
            runtime.DebugStashedGear.Add((slot.Name, item.Value));
        }
    }

    private void RestoreDebugGear(EntityUid mob, Act1PrologueInstanceComponent runtime)
    {
        if (runtime.DebugStashedGear.Count == 0 && runtime.DebugStashedHands.Count == 0)
            return;

        var coords = Transform(mob).Coordinates;

        // Re-equip in reverse order: parent slots (jumpsuit/head) first, dependent slots (id/PDA, wallet, pockets) last.
        for (var i = runtime.DebugStashedGear.Count - 1; i >= 0; i--)
        {
            var (slot, item) = runtime.DebugStashedGear[i];
            if (TerminatingOrDeleted(item))
                continue;

            _transform.SetCoordinates(item, Transform(item), coords);
            _inventory.TryEquip(mob, item, slot, silent: true, force: true);
        }

        runtime.DebugStashedGear.Clear();

        foreach (var (handName, item) in runtime.DebugStashedHands)
        {
            if (TerminatingOrDeleted(item))
                continue;

            _transform.SetCoordinates(item, Transform(item), coords);
            if (!_hands.TryPickup(mob, item, handName, checkActionBlocker: false))
                _hands.TryPickupAnyHand(mob, item);
        }

        runtime.DebugStashedHands.Clear();
    }

    private void SetAwakeningStep(Act1PrologueInstanceComponent runtime, Act1CryoAwakeningStep next, TimeSpan delay)
    {
        runtime.AwakeningStep = next;
        runtime.AwakeningMoveStarted = false;
        runtime.AwakeningMoveDeadline = TimeSpan.Zero;
        runtime.AwakeningNextAt = _timing.CurTime + delay;
    }

    private void StartDeclanWalk(EntityUid priest, EntityCoordinates destination, Act1PrologueInstanceComponent runtime)
    {
        runtime.AwakeningMoveStarted = true;
        runtime.AwakeningMoveDeadline = _timing.CurTime + DeclanWalkTimeout;
        if (Deleted(priest))
            return;

        _movementSpeed.ChangeBaseSpeed(priest, DeclanWalkSpeed, DeclanWalkSpeed, DeclanWalkAcceleration);
        var steering = _npcSteering.Register(priest, destination);
        steering.Range = 0.14f;
        steering.DirectMove = true;
        steering.InRangeMaxSpeed = DeclanWalkSpeed;
        steering.Status = SteeringStatus.Moving;
        steering.FailedPathCount = 0;
    }

    private bool UpdateDeclanWalk(EntityUid priest, EntityCoordinates destination, Act1PrologueInstanceComponent runtime)
    {
        if (Deleted(priest))
            return true;

        var reached = Transform(priest).Coordinates.TryDistance(EntityManager, destination, out var distance) &&
                      distance <= DeclanArriveDistance;
        if (reached)
        {
            _npcSteering.Unregister(priest);
            return true;
        }

        if (_timing.CurTime >= runtime.AwakeningMoveDeadline)
        {
            _npcSteering.Unregister(priest);
            _transform.SetCoordinates(priest, Transform(priest), destination);
            return true;
        }

        return false;
    }

    private void SpeakDeclanLine(EntityUid playerMob, EntityUid priest, string locKey)
    {
        if (Deleted(priest))
            return;

        var message = _playerCulture.GetPlayerString(playerMob, locKey);
        _chat.TrySendInGameICMessage(
            priest,
            message,
            InGameICChatType.Speak,
            hideChat: false,
            hideLog: true,
            checkRadioPrefix: false,
            ignoreActionBlocker: true);
    }

    private bool TryCreateCryoRoom(out CryoRoomInstance room, out string reason)
    {
        room = default;
        reason = string.Empty;

        if (!EnsureSharedCryoMap(out var mapId))
        {
            reason = "Could not create shared cryo awakening map.";
            return false;
        }

        var slot = _nextCryoSlot++;
        var options = DeserializationOptions.Default with { InitializeMaps = true };
        if (!_mapLoader.TryLoadGrid(mapId, new ResPath(CryoRoomPath), out var grid, options, GetCorridorOffset(slot)))
        {
            reason = $"Could not load cryo room template at {CryoRoomPath}.";
            return false;
        }

        var gridUid = grid.Value.Owner;
        RemComp<ImplicitRoofComponent>(gridUid);
        _meta.SetEntityName(gridUid, $"Act I cryo room {slot}");

        var markers = new Dictionary<Act1PrologueMarkerRole, EntityCoordinates>();
        var markerEntities = new List<EntityUid>();
        var markerQuery = EntityQueryEnumerator<Act1PrologueMarkerComponent, TransformComponent>();
        while (markerQuery.MoveNext(out var markerUid, out var marker, out var transform))
        {
            if (transform.GridUid != gridUid)
                continue;

            markers[marker.Role] = transform.Coordinates;
            markerEntities.Add(markerUid);
        }

        foreach (var markerUid in markerEntities)
            QueueDel(markerUid);

        if (!markers.TryGetValue(Act1PrologueMarkerRole.CryoAwakeningPlayer, out var playerSpot) ||
            !markers.TryGetValue(Act1PrologueMarkerRole.CryoAwakeningPriest, out var priestSpot) ||
            !markers.TryGetValue(Act1PrologueMarkerRole.CryoAwakeningLocker, out var lockerSpot))
        {
            QueueDel(gridUid);
            reason = "Cryo room template is missing required Act I markers.";
            return false;
        }

        var locker = EntityUid.Invalid;
        var storageQuery = EntityQueryEnumerator<EntityStorageComponent, TransformComponent>();
        while (storageQuery.MoveNext(out var candidate, out _, out var transform))
        {
            if (transform.GridUid != gridUid)
                continue;

            if (transform.Coordinates.TryDistance(EntityManager, lockerSpot, out var dist) && dist <= 0.6f)
            {
                locker = candidate;
                break;
            }
        }

        if (locker == EntityUid.Invalid)
        {
            QueueDel(gridUid);
            reason = "Cryo room template is missing the wardrobe locker.";
            return false;
        }

        var priest = SpawnAttachedTo(CryoPriestPrototype, priestSpot);
        RemComp<SSDIndicatorComponent>(priest);
        _movementSpeed.ChangeBaseSpeed(priest, DeclanWalkSpeed, DeclanWalkSpeed, DeclanWalkAcceleration);

        var talkSpot = new EntityCoordinates(gridUid, playerSpot.Position + new Vector2(1f, 0f));
        var lockerStandSpot = new EntityCoordinates(gridUid, lockerSpot.Position + new Vector2(0f, -1f));
        room = new CryoRoomInstance(gridUid, slot, priest, locker, playerSpot, talkSpot, lockerStandSpot);
        return true;
    }

    private bool EnsureSharedCryoMap(out MapId mapId)
    {
        if (_cryoMapUid != EntityUid.Invalid && Exists(_cryoMapUid) &&
            TryComp<MapComponent>(_cryoMapUid, out var existingMap))
        {
            mapId = existingMap.MapId;
            return true;
        }

        _cryoMapUid = _maps.CreateMap(out _cryoMapId, runMapInit: true);
        _meta.SetEntityName(_cryoMapUid, "Act I cryo awakening space");

        var gravity = EnsureComp<GravityComponent>(_cryoMapUid);
        gravity.Enabled = true;
        gravity.Inherent = true;
        Dirty(_cryoMapUid, gravity);

        var mixture = new GasMixture(Atmospherics.CellVolume)
        {
            Temperature = Atmospherics.T20C,
        };
        mixture.SetMoles(Gas.Oxygen, Atmospherics.OxygenMolesStandard);
        mixture.SetMoles(Gas.Nitrogen, Atmospherics.NitrogenMolesStandard);
        _atmosphere.SetMapAtmosphere(_cryoMapUid, space: false, mixture);

        mapId = _cryoMapId;
        return true;
    }

    private void DeleteSharedCryoMap()
    {
        if (_cryoMapUid != EntityUid.Invalid && Exists(_cryoMapUid))
            QueueDel(_cryoMapUid);

        _cryoMapUid = EntityUid.Invalid;
        _cryoMapId = MapId.Nullspace;
    }

    private readonly record struct CryoRoomInstance(
        EntityUid GridUid,
        int Slot,
        EntityUid Priest,
        EntityUid Locker,
        EntityCoordinates PlayerSpot,
        EntityCoordinates TalkSpot,
        EntityCoordinates LockerStandSpot);
}
