using System.Numerics;
using System.Linq;
using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Dialogue.Components;
using Content.Server._WH40K.Localizations;
using Content.Server._WH40K.Phantoms;
using Content.Server._WH40K.Progression;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.NPC.Components;
using Content.Server.NPC.Systems;
using Content.Shared._WH40K.Npcs;
using Content.Shared.Chat;
using Content.Shared.GameTicking;
using Content.Shared.Interaction;
using Content.Shared.SSDIndicator;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Story;

/// <summary>
/// Plays private in-world story cutscenes without teleporting the player or disturbing shared NPCs.
/// </summary>
public sealed partial class Wh40kStoryPrivateSceneSystem : EntitySystem
{
    public const string MarisDebtCheckSceneId = "MarisDebtCheck";
    public const string MarisDebtCloseSceneId = "MarisDebtClose";
    public const string FizzoCargoLaughSceneId = "FizzoCargoLaugh";
    public const string DetaineeQuizRejectSceneId = "DetaineeQuizReject";
    public const string BanditLeaderApproachSceneId = "BanditLeaderApproach";
    private const string PrivateMarisPrototype = "MobWH40KStoryPrivateMaris";
    private const string PrivateFizzoPrototype = "MobWH40KStoryPrivateFizzo";
    private const string FinanceClerkAnchor = "FootfallFinanceClerk";
    private const float WalkArrivalRadius = 0.35f;
    private const float WalkTimeoutSeconds = 5.0f;
    private const float BanditApproachRange = 1.25f;

    [Dependency] private Content.Server._NF.Bank.BankSystem _bank = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private NPCSteeringSystem _steering = default!;
    [Dependency] private RotateToFaceSystem _rotate = default!;
    [Dependency] private Wh40kPhantomSystem _phantoms = default!;
    [Dependency] private IConfigurationManager _configuration = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private WH40KPlayerCultureManager _culture = default!;
    [Dependency] private Wh40kProgressManager _rpgProgress = default!;
    [Dependency] private DialogueSystem _dialogue = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private Robust.Shared.Physics.Systems.SharedPhysicsSystem _physics = default!;

    private readonly Dictionary<NetUserId, ActivePrivateScene> _scenes = new();
    private ISawmill _sawmill = default!;

    public override void Initialize()
    {
        base.Initialize();
        _sawmill = Logger.GetSawmill("wh40k.story.scene");
        _playerManager.PlayerStatusChanged += OnPlayerStatusChanged;
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        Subs.CVar(_configuration, CVars.NetPVS, OnPvsChanged);
    }

    public override void Shutdown()
    {
        _playerManager.PlayerStatusChanged -= OnPlayerStatusChanged;
        base.Shutdown();
    }

    private void OnPvsChanged(bool enabled)
    {
        if (enabled)
            return;

        foreach (var scene in _scenes.Values.Where(s => s.SpawnedActor).ToArray())
        {
            _scenes.Remove(scene.Session.UserId);
            CleanupScene(scene, notifyDialogue: true);
            if (!TerminatingOrDeleted(scene.Actor))
                Del(scene.Actor);
        }
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        foreach (var scene in _scenes.Values.ToArray())
            CleanupScene(scene, notifyDialogue: false);
        _scenes.Clear();
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
    {
        if (e.NewStatus == SessionStatus.Disconnected)
            CancelScene(e.Session.UserId);
    }

    public bool StartScene(ICommonSession session, EntityUid player, EntityUid realNpc, string sceneId)
    {
        CancelScene(session.UserId);

        if (Deleted(player) || Deleted(realNpc))
            return false;

        if (!_phantoms.Enabled && sceneId is FizzoCargoLaughSceneId or MarisDebtCheckSceneId or MarisDebtCloseSceneId)
            return false;

        if (sceneId == FizzoCargoLaughSceneId)
            return StartFizzoLaughScene(session, player, realNpc);

        if (sceneId == DetaineeQuizRejectSceneId)
            return StartDetaineeRejectScene(session, player, realNpc);

        if (sceneId == BanditLeaderApproachSceneId)
            return StartBanditApproachScene(session, player, realNpc);

        if (sceneId != MarisDebtCheckSceneId && sceneId != MarisDebtCloseSceneId)
        {
            _sawmill.Warning($"Unknown private story scene id '{sceneId}'.");
            return false;
        }

        var isCloseScene = sceneId == MarisDebtCloseSceneId;

        var clerk = FindAnchorOnSameGrid(realNpc, FinanceClerkAnchor);
        if (clerk == null)
        {
            _sawmill.Warning($"Could not find NPC anchor '{FinanceClerkAnchor}' near {ToPrettyString(realNpc)} for scene '{sceneId}'.");
            return false;
        }

        var marisXform = Transform(realNpc);
        var marisCoords = marisXform.Coordinates;
        var marisRot = marisXform.LocalRotation;
        var clerkCoords = Transform(clerk.Value).Coordinates;
        var approachCoords = clerkCoords.Offset(new Vector2(-1f, 0f));
        EntityCoordinates? aisleCoords = null;
        if (marisCoords.EntityId == approachCoords.EntityId
            && MathF.Abs(marisCoords.X - approachCoords.X) > 0.3f
            && MathF.Abs(marisCoords.Y - approachCoords.Y) > 0.3f)
        {
            aisleCoords = new EntityCoordinates(marisCoords.EntityId, marisCoords.X, approachCoords.Y);
        }

        var actor = SpawnAttachedTo(PrivateMarisPrototype, marisCoords);
        RemComp<SSDIndicatorComponent>(actor);
        if (TryComp<Robust.Shared.Physics.FixturesComponent>(actor, out var fixtures))
        {
            foreach (var (id, fixture) in fixtures.Fixtures)
                _physics.SetCollisionMask(actor, id, fixture, 0, fixtures);
        }

        _phantoms.Register(actor, session.UserId, replaces: realNpc);
        _transform.SetLocalRotation(actor, marisRot);

        _scenes[session.UserId] = new ActivePrivateScene(
            session,
            player,
            realNpc,
            clerk.Value,
            actor,
            marisCoords,
            marisRot,
            clerkCoords,
            approachCoords,
            _timing.CurTime + TimeSpan.FromSeconds(0.45),
            isCloseScene ? MarisSceneStep.CloseStartDelay : MarisSceneStep.StartDelay,
            aisleCoords: aisleCoords);
        return true;
    }

    private bool StartFizzoLaughScene(ICommonSession session, EntityUid player, EntityUid realNpc)
    {
        var xform = Transform(realNpc);
        var actor = SpawnAttachedTo(PrivateFizzoPrototype, xform.Coordinates);
        RemComp<SSDIndicatorComponent>(actor);

        _phantoms.Register(actor, session.UserId, replaces: realNpc);
        _transform.SetLocalRotation(actor, xform.LocalRotation);

        _scenes[session.UserId] = new ActivePrivateScene(
            session,
            player,
            realNpc,
            realNpc,
            actor,
            xform.Coordinates,
            xform.LocalRotation,
            xform.Coordinates,
            xform.Coordinates,
            _timing.CurTime,
            MarisSceneStep.FizzoTurnLeft);
        return true;
    }

    private bool StartDetaineeRejectScene(ICommonSession session, EntityUid player, EntityUid realNpc)
    {
        var xform = Transform(realNpc);
        SendPrivateSpeech(session, realNpc, _culture.GetPlayerString(player, "wh40k-act1-detainee-quiz-reject"));

        _scenes[session.UserId] = new ActivePrivateScene(
            session,
            player,
            realNpc,
            realNpc,
            realNpc,
            xform.Coordinates,
            xform.LocalRotation,
            xform.Coordinates,
            xform.Coordinates,
            _timing.CurTime + TimeSpan.FromSeconds(2.0),
            MarisSceneStep.Finish,
            spawnedActor: false);
        return true;
    }

    private bool StartBanditApproachScene(ICommonSession session, EntityUid player, EntityUid realNpc)
    {
        var xform = Transform(realNpc);
        if (TryComp<PhysicsComponent>(player, out var physics))
            _physics.SetLinearVelocity(player, Vector2.Zero, body: physics);

        _rotate.TryFaceCoordinates(realNpc, _transform.GetMapCoordinates(player).Position);
        _scenes[session.UserId] = new ActivePrivateScene(
            session,
            player,
            realNpc,
            realNpc,
            realNpc,
            xform.Coordinates,
            xform.LocalRotation,
            xform.Coordinates,
            new EntityCoordinates(player, Vector2.Zero),
            _timing.CurTime + TimeSpan.FromSeconds(0.35),
            MarisSceneStep.BanditSpeech,
            spawnedActor: false);
        return true;
    }

    public void CancelScene(NetUserId userId)
    {
        if (!_scenes.Remove(userId, out var scene))
            return;

        CleanupScene(scene, notifyDialogue: false);
    }

    public override void Update(float frameTime)
    {
        if (_scenes.Count == 0)
            return;

        var now = _timing.CurTime;
        foreach (var (userId, scene) in _scenes.ToArray())
        {
            if (Deleted(scene.Player) || Deleted(scene.Actor) || Deleted(scene.RealMaris) || Deleted(scene.Clerk)
                || scene.Session.Status != SessionStatus.InGame || scene.Session.AttachedEntity != scene.Player)
            {
                _scenes.Remove(userId);
                CleanupScene(scene, notifyDialogue: true);
                continue;
            }

            AdvanceScene(userId, scene, now);
        }
    }

    private void AdvanceScene(NetUserId userId, ActivePrivateScene scene, TimeSpan now)
    {
        switch (scene.Step)
        {
            case MarisSceneStep.StartDelay:
                if (now < scene.NextAt)
                    return;
                if (scene.AisleCoords is { } outAisle)
                {
                    RegisterWalk(scene.Actor, outAisle);
                    scene.Step = MarisSceneStep.WalkToAisle;
                }
                else
                {
                    RegisterWalk(scene.Actor, scene.ApproachCoords);
                    scene.Step = MarisSceneStep.WalkToClerk;
                }
                scene.NextAt = now + TimeSpan.FromSeconds(WalkTimeoutSeconds);
                return;

            case MarisSceneStep.WalkToAisle:
                if (scene.AisleCoords is { } targetAisle && !HasArrived(scene.Actor, targetAisle) && now < scene.NextAt)
                    return;
                StopWalk(scene.Actor);
                if (scene.AisleCoords is { } snapAisle && !HasArrived(scene.Actor, snapAisle))
                    _transform.SetCoordinates(scene.Actor, snapAisle);
                RegisterWalk(scene.Actor, scene.ApproachCoords);
                scene.Step = MarisSceneStep.WalkToClerk;
                scene.NextAt = now + TimeSpan.FromSeconds(WalkTimeoutSeconds);
                return;

            case MarisSceneStep.WalkToClerk:
                if (!HasArrived(scene.Actor, scene.ApproachCoords) && now < scene.NextAt)
                    return;
                StopWalk(scene.Actor);
                if (!HasArrived(scene.Actor, scene.ApproachCoords))
                    _transform.SetCoordinates(scene.Actor, scene.ApproachCoords);
                _rotate.TryFaceCoordinates(scene.Actor, _transform.ToMapCoordinates(scene.ClerkCoords).Position);
                scene.Step = MarisSceneStep.LineMarisAsk;
                scene.NextAt = now + TimeSpan.FromSeconds(0.7);
                return;

            case MarisSceneStep.LineMarisAsk:
                if (now < scene.NextAt)
                    return;
                SendPrivateLine(scene, scene.Actor, "wh40k-act1-maris-scene-01", ("name", Name(scene.Player)));
                scene.Step = MarisSceneStep.ClerkLookupAudio;
                scene.NextAt = now + TimeSpan.FromSeconds(1.3);
                return;

            case MarisSceneStep.ClerkLookupAudio:
                if (now < scene.NextAt)
                    return;
                PlayPrivateSound(scene, "/Audio/Machines/Keyboard/keyboard2.ogg", -5f);
                scene.Step = MarisSceneStep.LineClerkOrigin;
                scene.NextAt = now + TimeSpan.FromSeconds(2.0);
                return;

            case MarisSceneStep.LineClerkOrigin:
                if (now < scene.NextAt)
                    return;
                PlayPrivateSound(scene, "/Audio/Machines/quickbeep.ogg", -8f);
                SendPrivateLine(scene, scene.Clerk, GetOriginLineKey(scene.Session.UserId));
                scene.Step = MarisSceneStep.LineClerkLost;
                scene.NextAt = now + TimeSpan.FromSeconds(4.2);
                return;

            case MarisSceneStep.LineClerkLost:
                if (now < scene.NextAt)
                    return;
                SendPrivateLine(scene, scene.Clerk, "wh40k-act1-maris-scene-02");
                scene.Step = MarisSceneStep.LineClerkDebtLow;
                scene.NextAt = now + TimeSpan.FromSeconds(4.0);
                return;

            case MarisSceneStep.LineClerkDebtLow:
                if (now < scene.NextAt)
                    return;
                PlayPrivateSound(scene, "/Audio/Machines/Keyboard/keyboard3.ogg", -7f);
                SendPrivateLine(scene, scene.Clerk, "wh40k-act1-maris-scene-03");
                scene.Step = MarisSceneStep.LineClerkDebtHigh;
                scene.NextAt = now + TimeSpan.FromSeconds(3.2);
                return;

            case MarisSceneStep.LineClerkDebtHigh:
                if (now < scene.NextAt)
                    return;
                PlayPrivateSound(scene, "/Audio/Effects/Cargo/beep.ogg", -6f);
                if (_bank.TryGetBalance(scene.Player, out var balance))
                {
                    if (balance >= 0)
                        SendPrivateLine(scene, scene.Clerk, "wh40k-act1-maris-scene-paid");
                    else
                        SendPrivateLine(scene, scene.Clerk, "wh40k-act1-maris-scene-04", ("debt", -(long) balance));
                }
                else
                    SendPrivateLine(scene, scene.Clerk, "wh40k-act1-maris-scene-offline");
                scene.Step = MarisSceneStep.FacePlayer;
                scene.NextAt = now + TimeSpan.FromSeconds(3.6);
                return;

            case MarisSceneStep.FacePlayer:
                if (now < scene.NextAt)
                    return;
                _rotate.TryFaceCoordinates(scene.Actor, _transform.GetMapCoordinates(scene.Player).Position);
                scene.Step = MarisSceneStep.FaceClerkBack;
                scene.NextAt = now + TimeSpan.FromSeconds(1.2);
                return;

            case MarisSceneStep.FaceClerkBack:
                if (now < scene.NextAt)
                    return;
                _rotate.TryFaceCoordinates(scene.Actor, _transform.ToMapCoordinates(scene.ClerkCoords).Position);
                SendPrivateLine(scene, scene.Actor, "wh40k-act1-maris-scene-05");
                scene.Step = MarisSceneStep.StartWalkBack;
                scene.NextAt = now + TimeSpan.FromSeconds(2.4);
                return;

            case MarisSceneStep.StartWalkBack:
                if (now < scene.NextAt)
                    return;
                if (scene.AisleCoords is { } backAisle)
                {
                    RegisterWalk(scene.Actor, backAisle);
                    scene.Step = MarisSceneStep.WalkBackToAisle;
                }
                else
                {
                    RegisterWalk(scene.Actor, scene.MarisHomeCoords);
                    scene.Step = MarisSceneStep.WalkBackToChair;
                }
                scene.NextAt = now + TimeSpan.FromSeconds(WalkTimeoutSeconds);
                return;

            case MarisSceneStep.WalkBackToAisle:
                if (scene.AisleCoords is { } targetBackAisle && !HasArrived(scene.Actor, targetBackAisle) && now < scene.NextAt)
                    return;
                StopWalk(scene.Actor);
                if (scene.AisleCoords is { } snapBackAisle && !HasArrived(scene.Actor, snapBackAisle))
                    _transform.SetCoordinates(scene.Actor, snapBackAisle);
                RegisterWalk(scene.Actor, scene.MarisHomeCoords);
                scene.Step = MarisSceneStep.WalkBackToChair;
                scene.NextAt = now + TimeSpan.FromSeconds(WalkTimeoutSeconds);
                return;

            case MarisSceneStep.WalkBackToChair:
                if (!HasArrived(scene.Actor, scene.MarisHomeCoords) && now < scene.NextAt)
                    return;
                StopWalk(scene.Actor);
                if (!HasArrived(scene.Actor, scene.MarisHomeCoords))
                    _transform.SetCoordinates(scene.Actor, scene.MarisHomeCoords);
                _transform.SetLocalRotation(scene.Actor, scene.MarisHomeRot);
                scene.Step = MarisSceneStep.Finish;
                scene.NextAt = now + TimeSpan.FromSeconds(0.5);
                return;

            case MarisSceneStep.FizzoTurnLeft:
                if (now < scene.NextAt)
                    return;
                _transform.SetLocalRotation(scene.Actor, Transform(scene.Actor).LocalRotation + Angle.FromDegrees(-90));
                scene.Step = MarisSceneStep.FizzoTurnRight;
                scene.NextAt = now + TimeSpan.FromSeconds(0.42);
                return;

            case MarisSceneStep.FizzoTurnRight:
                if (now < scene.NextAt)
                    return;
                _transform.SetLocalRotation(scene.Actor, Transform(scene.Actor).LocalRotation + Angle.FromDegrees(180));
                scene.Step = MarisSceneStep.FizzoLaugh;
                scene.NextAt = now + TimeSpan.FromSeconds(0.42);
                return;

            case MarisSceneStep.FizzoLaugh:
                if (now < scene.NextAt)
                    return;
                _rotate.TryFaceCoordinates(scene.Actor, _transform.GetMapCoordinates(scene.Player).Position);
                PlayPrivateSound(scene, "/Audio/_WH40K/Dialogue/horse_laugh.ogg", 0f);
                SendPrivateLine(scene, scene.Actor, "wh40k-act1-fizzo-scene-laugh");
                scene.Step = MarisSceneStep.Finish;
                scene.NextAt = now + TimeSpan.FromSeconds(1.8);
                return;

            case MarisSceneStep.BanditSpeech:
                if (now < scene.NextAt)
                    return;
                SendPrivateLine(scene, scene.Actor, "wh40k-act1-bandit-approach-speech");
                scene.Step = MarisSceneStep.BanditStartWalk;
                scene.NextAt = now + TimeSpan.FromSeconds(1.2);
                return;

            case MarisSceneStep.BanditStartWalk:
                if (now < scene.NextAt)
                    return;
                if (!HasArrived(scene.Actor, scene.ApproachCoords, BanditApproachRange))
                {
                    scene.HadMovementMarker = HasComp<DialogueMovementActiveComponent>(scene.Actor);
                    EnsureComp<DialogueMovementActiveComponent>(scene.Actor);
                    scene.ControlsRealActorMovement = true;
                    RegisterWalk(scene.Actor, scene.ApproachCoords, BanditApproachRange, directMove: false);
                }
                scene.Step = MarisSceneStep.BanditWalk;
                scene.NextAt = now + TimeSpan.FromSeconds(WalkTimeoutSeconds);
                return;

            case MarisSceneStep.BanditWalk:
                if (!HasArrived(scene.Actor, scene.ApproachCoords, BanditApproachRange + 0.15f) && now < scene.NextAt)
                    return;
                StopRealActorMovement(scene);
                _rotate.TryFaceCoordinates(scene.Actor, _transform.GetMapCoordinates(scene.Player).Position);
                scene.Step = MarisSceneStep.Finish;
                scene.NextAt = now + TimeSpan.FromSeconds(0.3);
                return;

            case MarisSceneStep.CloseStartDelay:
                if (now < scene.NextAt)
                    return;
                if (scene.AisleCoords is { } closeOutAisle)
                {
                    RegisterWalk(scene.Actor, closeOutAisle);
                    scene.Step = MarisSceneStep.CloseWalkToAisle;
                }
                else
                {
                    RegisterWalk(scene.Actor, scene.ApproachCoords);
                    scene.Step = MarisSceneStep.CloseWalkToClerk;
                }
                scene.NextAt = now + TimeSpan.FromSeconds(WalkTimeoutSeconds);
                return;

            case MarisSceneStep.CloseWalkToAisle:
                if (scene.AisleCoords is { } closeTargetAisle && !HasArrived(scene.Actor, closeTargetAisle) && now < scene.NextAt)
                    return;
                StopWalk(scene.Actor);
                if (scene.AisleCoords is { } closeSnapAisle && !HasArrived(scene.Actor, closeSnapAisle))
                    _transform.SetCoordinates(scene.Actor, closeSnapAisle);
                RegisterWalk(scene.Actor, scene.ApproachCoords);
                scene.Step = MarisSceneStep.CloseWalkToClerk;
                scene.NextAt = now + TimeSpan.FromSeconds(WalkTimeoutSeconds);
                return;

            case MarisSceneStep.CloseWalkToClerk:
                if (!HasArrived(scene.Actor, scene.ApproachCoords) && now < scene.NextAt)
                    return;
                StopWalk(scene.Actor);
                if (!HasArrived(scene.Actor, scene.ApproachCoords))
                    _transform.SetCoordinates(scene.Actor, scene.ApproachCoords);
                _rotate.TryFaceCoordinates(scene.Actor, _transform.ToMapCoordinates(scene.ClerkCoords).Position);
                scene.Step = MarisSceneStep.CloseLineMarisAsk;
                scene.NextAt = now + TimeSpan.FromSeconds(0.6);
                return;

            case MarisSceneStep.CloseLineMarisAsk:
                if (now < scene.NextAt)
                    return;
                SendPrivateLine(scene, scene.Actor, "wh40k-act1-maris-close-scene-01", ("name", Name(scene.Player)));
                scene.Step = MarisSceneStep.CloseLineClerkSeals;
                scene.NextAt = now + TimeSpan.FromSeconds(3.8);
                return;

            case MarisSceneStep.CloseLineClerkSeals:
                if (now < scene.NextAt)
                    return;
                PlayPrivateSound(scene, "/Audio/Machines/Keyboard/keyboard2.ogg", -5f);
                SendPrivateLine(scene, scene.Clerk, "wh40k-act1-maris-close-scene-02");
                scene.Step = MarisSceneStep.CloseLineClerkZero;
                scene.NextAt = now + TimeSpan.FromSeconds(4.0);
                return;

            case MarisSceneStep.CloseLineClerkZero:
                if (now < scene.NextAt)
                    return;
                PlayPrivateSound(scene, "/Audio/Machines/quickbeep.ogg", -8f);
                PlayPrivateSound(scene, "/Audio/Effects/Cargo/ping.ogg", -5f);
                SendPrivateLine(scene, scene.Clerk, "wh40k-act1-maris-close-scene-03");
                scene.Step = MarisSceneStep.CloseLineMarisVoucher;
                scene.NextAt = now + TimeSpan.FromSeconds(4.0);
                return;

            case MarisSceneStep.CloseLineMarisVoucher:
                if (now < scene.NextAt)
                    return;
                PlayPrivateSound(scene, "/Audio/Machines/Keyboard/keyboard3.ogg", -7f);
                SendPrivateLine(scene, scene.Actor, "wh40k-act1-maris-close-scene-04");
                scene.Step = MarisSceneStep.CloseFacePlayer;
                scene.NextAt = now + TimeSpan.FromSeconds(3.4);
                return;

            case MarisSceneStep.CloseFacePlayer:
                if (now < scene.NextAt)
                    return;
                _rotate.TryFaceCoordinates(scene.Actor, _transform.GetMapCoordinates(scene.Player).Position);
                scene.Step = MarisSceneStep.CloseStartWalkBack;
                scene.NextAt = now + TimeSpan.FromSeconds(1.2);
                return;

            case MarisSceneStep.CloseStartWalkBack:
                if (now < scene.NextAt)
                    return;
                if (scene.AisleCoords is { } closeBackAisle)
                {
                    RegisterWalk(scene.Actor, closeBackAisle);
                    scene.Step = MarisSceneStep.CloseWalkBackToAisle;
                }
                else
                {
                    RegisterWalk(scene.Actor, scene.MarisHomeCoords);
                    scene.Step = MarisSceneStep.CloseWalkBackToChair;
                }
                scene.NextAt = now + TimeSpan.FromSeconds(WalkTimeoutSeconds);
                return;

            case MarisSceneStep.CloseWalkBackToAisle:
                if (scene.AisleCoords is { } closeTargetBackAisle && !HasArrived(scene.Actor, closeTargetBackAisle) && now < scene.NextAt)
                    return;
                StopWalk(scene.Actor);
                if (scene.AisleCoords is { } closeSnapBackAisle && !HasArrived(scene.Actor, closeSnapBackAisle))
                    _transform.SetCoordinates(scene.Actor, closeSnapBackAisle);
                RegisterWalk(scene.Actor, scene.MarisHomeCoords);
                scene.Step = MarisSceneStep.CloseWalkBackToChair;
                scene.NextAt = now + TimeSpan.FromSeconds(WalkTimeoutSeconds);
                return;

            case MarisSceneStep.CloseWalkBackToChair:
                if (!HasArrived(scene.Actor, scene.MarisHomeCoords) && now < scene.NextAt)
                    return;
                StopWalk(scene.Actor);
                if (!HasArrived(scene.Actor, scene.MarisHomeCoords))
                    _transform.SetCoordinates(scene.Actor, scene.MarisHomeCoords);
                _transform.SetLocalRotation(scene.Actor, scene.MarisHomeRot);
                scene.Step = MarisSceneStep.Finish;
                scene.NextAt = now + TimeSpan.FromSeconds(0.5);
                return;

            case MarisSceneStep.Finish:
                if (now < scene.NextAt)
                    return;
                _scenes.Remove(userId);
                CleanupScene(scene, notifyDialogue: true);
                return;
        }
    }

    private void CleanupScene(ActivePrivateScene scene, bool notifyDialogue)
    {
        StopRealActorMovement(scene);
        if (scene.SpawnedActor)
        {
            if (!Deleted(scene.Actor))
            {
                StopWalk(scene.Actor);
                QueueDel(scene.Actor);
            }
        }

        if (notifyDialogue)
            _dialogue.CompletePrivateScene(scene.Session.UserId);
    }

    private void PlayPrivateSound(ActivePrivateScene scene, string path, float volumeDb)
    {
        if (scene.Session.Status != SessionStatus.InGame)
            return;

        _audio.PlayGlobal(new SoundPathSpecifier(path), scene.Session, AudioParams.Default.WithVolume(volumeDb));
    }

    private void RegisterWalk(EntityUid actor, EntityCoordinates coords, float? range = null, bool directMove = true)
    {
        var steering = _steering.Register(actor, coords);
        steering.DirectMove = directMove;
        if (range is { } arrivalRange)
            steering.Range = arrivalRange;
    }

    private void StopRealActorMovement(ActivePrivateScene scene)
    {
        if (!scene.ControlsRealActorMovement)
            return;

        scene.ControlsRealActorMovement = false;
        if (TerminatingOrDeleted(scene.Actor))
            return;

        StopWalk(scene.Actor);
        if (!scene.HadMovementMarker)
            RemComp<DialogueMovementActiveComponent>(scene.Actor);
        if (TryComp<PhysicsComponent>(scene.Actor, out var physics))
            _physics.SetLinearVelocity(scene.Actor, Vector2.Zero, body: physics);
    }

    private void StopWalk(EntityUid actor)
    {
        if (!Deleted(actor))
            _steering.Unregister(actor);
    }

    private bool HasArrived(EntityUid actor, EntityCoordinates target, float radius = WalkArrivalRadius)
    {
        var actorCoords = _transform.ToMapCoordinates(Transform(actor).Coordinates);
        var targetCoords = _transform.ToMapCoordinates(target);
        return actorCoords.MapId == targetCoords.MapId
               && (actorCoords.Position - targetCoords.Position).Length() <= radius;
    }

    public void SendPrivateSpeech(ICommonSession session, EntityUid speaker, string message)
    {
        if (Deleted(speaker) || session.Status != SessionStatus.InGame)
            return;

        var wrapped = _chat.WrapMessage(
            "chat-manager-entity-say-wrap-message",
            InGameICChatType.Speak,
            speaker,
            Name(speaker),
            message,
            null,
            obfuscated: false);
        _chatManager.ChatMessageToOne(ChatChannel.Local, message, wrapped, speaker, hideChat: false, session.Channel);
    }

    private void SendPrivateLine(ActivePrivateScene scene, EntityUid speaker, string locKey, params (string, object)[] args)
    {
        if (Deleted(speaker) || scene.Session.Status != SessionStatus.InGame)
            return;

        var text = _culture.GetPlayerString(scene.Player, locKey, args);
        SendPrivateSpeech(scene.Session, speaker, text);
    }

    private string GetOriginLineKey(NetUserId userId)
    {
        if (!_rpgProgress.TryGetAccount(userId, out var account))
            return "wh40k-act1-maris-scene-origin-default";

        return account.Foundation.OriginId switch
        {
            "astra-militarum-commander" => "wh40k-act1-maris-scene-origin-commander",
            "commissar" => "wh40k-act1-maris-scene-origin-commissar",
            "crime-lord" => "wh40k-act1-maris-scene-origin-crime-lord",
            "ministorum-priest" => "wh40k-act1-maris-scene-origin-priest",
            "navy-officer" => "wh40k-act1-maris-scene-origin-navy",
            "noble" => "wh40k-act1-maris-scene-origin-noble",
            "sanctioned-psyker" => "wh40k-act1-maris-scene-origin-psyker",
            "arbitrator" => "wh40k-act1-maris-scene-origin-arbitrator",
            _ => "wh40k-act1-maris-scene-origin-default",
        };
    }

    private EntityUid? FindAnchorOnSameGrid(EntityUid reference, string anchor)
    {
        var refXform = Transform(reference);
        var query = EntityQueryEnumerator<Wh40kNpcIdentityComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var identity, out var xform))
        {
            if (identity.Anchor == anchor
                && xform.MapID == refXform.MapID
                && xform.GridUid == refXform.GridUid)
            {
                return uid;
            }
        }

        return null;
    }

    private enum MarisSceneStep : byte
    {
        StartDelay,
        WalkToAisle,
        WalkToClerk,
        LineMarisAsk,
        ClerkLookupAudio,
        LineClerkOrigin,
        LineClerkLost,
        LineClerkDebtLow,
        LineClerkDebtHigh,
        FacePlayer,
        FaceClerkBack,
        StartWalkBack,
        WalkBackToAisle,
        WalkBackToChair,
        FizzoTurnLeft,
        FizzoTurnRight,
        FizzoLaugh,
        BanditSpeech,
        BanditStartWalk,
        BanditWalk,
        CloseStartDelay,
        CloseWalkToAisle,
        CloseWalkToClerk,
        CloseLineMarisAsk,
        CloseLineClerkSeals,
        CloseLineClerkZero,
        CloseLineMarisVoucher,
        CloseFacePlayer,
        CloseStartWalkBack,
        CloseWalkBackToAisle,
        CloseWalkBackToChair,
        Finish,
    }

    private sealed class ActivePrivateScene
    {
        public ICommonSession Session { get; }
        public EntityUid Player { get; }
        public EntityUid RealMaris { get; }
        public EntityUid Clerk { get; }
        public EntityUid Actor { get; }
        public EntityCoordinates MarisHomeCoords { get; }
        public Angle MarisHomeRot { get; }
        public EntityCoordinates ClerkCoords { get; }
        public EntityCoordinates ApproachCoords { get; }
        public EntityCoordinates? AisleCoords { get; }
        public MarisSceneStep Step { get; set; }
        public TimeSpan NextAt { get; set; }
        public bool SpawnedActor { get; }
        public bool ControlsRealActorMovement { get; set; }
        public bool HadMovementMarker { get; set; }

        public ActivePrivateScene(
            ICommonSession session,
            EntityUid player,
            EntityUid realMaris,
            EntityUid clerk,
            EntityUid actor,
            EntityCoordinates marisHomeCoords,
            Angle marisHomeRot,
            EntityCoordinates clerkCoords,
            EntityCoordinates approachCoords,
            TimeSpan nextAt,
            MarisSceneStep step = MarisSceneStep.StartDelay,
            bool spawnedActor = true,
            EntityCoordinates? aisleCoords = null)
        {
            Session = session;
            Player = player;
            RealMaris = realMaris;
            Clerk = clerk;
            Actor = actor;
            MarisHomeCoords = marisHomeCoords;
            MarisHomeRot = marisHomeRot;
            ClerkCoords = clerkCoords;
            ApproachCoords = approachCoords;
            AisleCoords = aisleCoords;
            NextAt = nextAt;
            Step = step;
            SpawnedActor = spawnedActor;
        }
    }
}
