using System.Linq;
using Content.Server._NF.Bank;
using Content.Server._WH40K.Activities.Components;
using Content.Server._WH40K.Localizations;
using Content.Server._WH40K.SectorMap.Systems;
using Content.Shared._NF.Bank;
using Content.Shared._WH40K.Activities;
using Content.Shared._WH40K.Quests;
using Content.Shared.Containers;
using Content.Shared.DragDrop;
using Content.Shared.Ghost;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;

namespace Content.Server._WH40K.Activities;

/// <summary>
/// Resolves the final, physical Footfall hand-off for recovered expedition trophies and rescued survivors,
/// issuing scripted bank credits on the Footfall map for approved recoveries.
/// </summary>
public sealed partial class KoronusFootfallTrophyReceiverSystem : EntitySystem
{
    private static readonly SoundPathSpecifier PayoutSound = new("/Audio/Effects/chime.ogg", AudioParams.Default.WithVolume(-3f));

    [Dependency] private BankSystem _bank = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private KoronusSectorRuleSystem _sector = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private WH40KPlayerCultureManager _playerCulture = default!;
    [Dependency] private Wh40kQuestItemSystem _questItems = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<KoronusActivityTrophyReceiverComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<KoronusActivityTrophyReceiverComponent, DragDropTargetEvent>(
            OnDragDrop,
            before: [typeof(DragInsertContainerSystem)]);
        SubscribeLocalEvent<KoronusActivityTrophyReceiverComponent, DragInsertContainerSystem.DragInsertContainerDoAfterEvent>(
            OnDragDoAfter,
            before: [typeof(DragInsertContainerSystem)]);
        SubscribeLocalEvent<KoronusActivityTrophyReceiverComponent, ContainerIsInsertingAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<KoronusActivityTrophyReceiverComponent, EntInsertedIntoContainerMessage>(OnPatientInserted);
    }

    private void OnInteractUsing(
        EntityUid uid,
        KoronusActivityTrophyReceiverComponent component,
        InteractUsingEvent args)
    {
        if (args.Handled || !IsLivingAttachedPlayer(args.User))
            return;

        args.Handled = true;
        if (TryAcceptTrophy(uid, args.Used, args.User, out var payout) ||
            TryAcceptPatient(uid, args.Used, args.User, out payout))
        {
            NotifyAccepted(uid, args.User, payout);
            return;
        }

        _popup.PopupEntity(
            _playerCulture.GetPlayerString(args.User, "koronus-activity-delivery-rejected"),
            uid,
            args.User,
            PopupType.SmallCaution);
    }

    private void OnDragDrop(
        EntityUid uid,
        KoronusActivityTrophyReceiverComponent component,
        ref DragDropTargetEvent args)
    {
        if (args.Handled || !AcceptsPatients(component.Consumer) || !CanAcceptPatient(component, args.Dragged))
            return;

        if (IsLivingAttachedPlayer(args.User))
            component.PendingPatientDeliverer = args.User;
    }

    private void OnDragDoAfter(
        EntityUid uid,
        KoronusActivityTrophyReceiverComponent component,
        DragInsertContainerSystem.DragInsertContainerDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Args.Target is not { } patient)
            return;

        if (!AcceptsPatients(component.Consumer) || !CanAcceptPatient(component, patient))
            return;

        if (IsLivingAttachedPlayer(args.User))
            component.PendingPatientDeliverer = args.User;
    }

    private void OnInsertAttempt(
        EntityUid uid,
        KoronusActivityTrophyReceiverComponent component,
        ContainerIsInsertingAttemptEvent args)
    {
        if (!IsFootfallReceiver(uid) ||
            !AcceptsPatients(component.Consumer) ||
            args.Container.ID != component.PatientContainerId ||
            !CanAcceptPatient(component, args.EntityUid))
        {
            args.Cancel();
        }
    }

    private void OnPatientInserted(
        EntityUid uid,
        KoronusActivityTrophyReceiverComponent component,
        EntInsertedIntoContainerMessage args)
    {
        if (!AcceptsPatients(component.Consumer) || args.Container.ID != component.PatientContainerId)
            return;

        var deliverer = component.PendingPatientDeliverer;
        component.PendingPatientDeliverer = null;
        if (deliverer == null || !IsLivingAttachedPlayer(deliverer.Value))
            deliverer = FindNearbyDeliverer(uid);

        if (!TryAcceptPatient(uid, args.Entity, deliverer, out var payout))
            return;

        if (deliverer is { } user)
            NotifyAccepted(uid, user, payout);
    }

    /// <summary>
    /// Authoritative item hand-off used by the interaction handler and integration coverage.
    /// </summary>
    public bool TryAcceptTrophy(EntityUid receiver, EntityUid item)
        => TryAcceptTrophy(receiver, item, null, out _);

    public bool TryAcceptTrophy(EntityUid receiver, EntityUid item, EntityUid? deliverer, out int paidAmount)
    {
        paidAmount = 0;
        if (!TryComp<KoronusActivityTrophyReceiverComponent>(receiver, out var component) ||
            !IsFootfallReceiver(receiver) ||
            !CanAcceptHandItem(component, item))
        {
            return false;
        }

        var prototypeId = MetaData(item).EntityPrototype?.ID;
        QueueDel(item);

        if (deliverer is { } user && prototypeId != null)
            paidAmount = TryCreditReward(user, prototypeId, isRecoveryPatient: false);

        return true;
    }

    /// <summary>
    /// Accepts only the dedicated, already-extracted rescue patient. Ordinary bodies, cargo and
    /// an unresolved activity objective all fail without being moved or deleted.
    /// </summary>
    public bool TryAcceptPatient(EntityUid receiver, EntityUid patient)
        => TryAcceptPatient(receiver, patient, null, out _);

    public bool TryAcceptPatient(EntityUid receiver, EntityUid patient, EntityUid? deliverer, out int paidAmount)
    {
        paidAmount = 0;
        if (!TryComp<KoronusActivityTrophyReceiverComponent>(receiver, out var component) ||
            !IsFootfallReceiver(receiver) ||
            !CanAcceptPatient(component, patient))
        {
            return false;
        }

        var prototypeId = MetaData(patient).EntityPrototype?.ID;
        QueueDel(patient);

        if (deliverer is { } user && prototypeId != null)
            paidAmount = TryCreditReward(user, prototypeId, isRecoveryPatient: true);

        return true;
    }

    private int TryCreditReward(EntityUid user, string prototypeId, bool isRecoveryPatient)
    {
        var amount = KoronusActivityRuntimePolicy.GetFootfallTrophyPayout(prototypeId, isRecoveryPatient);
        if (amount <= 0)
            return 0;

        return _bank.TryBankCredit(user, amount) ? amount : 0;
    }

    private void NotifyAccepted(EntityUid receiver, EntityUid user, int paidAmount)
    {
        _audio.PlayPvs(PayoutSound, receiver);

        var message = paidAmount > 0
            ? _playerCulture.GetPlayerString(
                user,
                "koronus-activity-delivery-accepted-paid",
                ("amount", BankSystemExtensions.ToSpesoString(paidAmount)))
            : _playerCulture.GetPlayerString(user, "koronus-activity-delivery-accepted");

        _popup.PopupEntity(message, receiver, user, PopupType.Medium);
    }

    private EntityUid? FindNearbyDeliverer(EntityUid receiver)
    {
        var receiverPos = _transform.GetMapCoordinates(receiver);
        EntityUid? best = null;
        var bestDistSq = 3.5f * 3.5f;

        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is not { Valid: true } player || !IsLivingAttachedPlayer(player))
                continue;

            var playerPos = _transform.GetMapCoordinates(player);
            if (playerPos.MapId != receiverPos.MapId)
                continue;

            var distSq = (playerPos.Position - receiverPos.Position).LengthSquared();
            if (distSq <= bestDistSq)
            {
                bestDistSq = distSq;
                best = player;
            }
        }

        return best;
    }

    private static bool AcceptsPatients(KoronusActivityTrophyConsumer consumer)
        => consumer is KoronusActivityTrophyConsumer.Medicae or KoronusActivityTrophyConsumer.Universal;

    private bool CanAcceptHandItem(KoronusActivityTrophyReceiverComponent receiver, EntityUid item)
    {
        if (HasComp<KoronusActivityRecoveryPatientComponent>(item) ||
            HasComp<KoronusActivityObjectiveComponent>(item) ||
            HasComp<KoronusActivityOwnedComponent>(item) ||
            TerminatingOrDeleted(item) ||
            EntityManager.IsQueuedForDeletion(item) ||
            _questItems.ContainsQuestItem(item))
        {
            return false;
        }

        return MetaData(item).EntityPrototype?.ID is { } prototypeId &&
               KoronusActivityRuntimePolicy.IsApprovedFootfallTrophy(receiver.Consumer, prototypeId, false);
    }

    private bool CanAcceptPatient(KoronusActivityTrophyReceiverComponent receiver, EntityUid patient)
    {
        if (!AcceptsPatients(receiver.Consumer) ||
            !HasComp<KoronusActivityRecoveryPatientComponent>(patient) ||
            HasComp<KoronusActivityObjectiveComponent>(patient) ||
            HasComp<KoronusActivityOwnedComponent>(patient) ||
            TerminatingOrDeleted(patient) ||
            EntityManager.IsQueuedForDeletion(patient))
        {
            return false;
        }

        return MetaData(patient).EntityPrototype?.ID is { } prototypeId &&
               KoronusActivityRuntimePolicy.IsApprovedFootfallTrophy(receiver.Consumer, prototypeId, true);
    }

    private bool IsFootfallReceiver(EntityUid receiver)
    {
        return _sector.TryGetSystemMap("Footfall", out var footfallMap) &&
               Transform(receiver).MapID == footfallMap;
    }

    private bool IsLivingAttachedPlayer(EntityUid entity)
    {
        return !HasComp<GhostComponent>(entity) &&
               TryComp<MobStateComponent>(entity, out var mob) &&
               mob.CurrentState == MobState.Alive &&
               _players.Sessions.Any(session => session.AttachedEntity == entity);
    }
}
