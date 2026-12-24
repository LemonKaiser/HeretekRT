using System.Linq;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Server._WH40K.Progression;
using Content.Server._WH40K.Story;
using Content.Shared._Shitmed.Medical.Surgery.Conditions;
using Content.Shared._Shitmed.Medical.Surgery.Steps.Parts;
using Content.Shared._WH40K.PersistentInventory;
using Content.Shared._WH40K.Quests;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Gibbing.Events;
using Content.Shared.Interaction;
using Robust.Shared.Network;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    [Dependency] private BloodstreamSystem _questBloodstream = default!;
    [Dependency] private DamageableSystem _questDamage = default!;
    [Dependency] private SharedBodySystem _questBody = default!;

    private void InitializePatients()
    {
        SubscribeLocalEvent<Wh40kQuestPatientComponent, BeforeDamageChangedEvent>(OnPatientDamage);
        SubscribeLocalEvent<Wh40kQuestPatientComponent, PreventCollideEvent>(OnPatientCollide);
        SubscribeLocalEvent<Wh40kQuestPatientComponent, GibbingAttemptEvent>(OnPrivateBodyGibAttempt);
        SubscribeLocalEvent<Wh40kQuestPatientComponent, SurgeryValidEvent>(OnPrivateBodySurgeryValid);
        SubscribeLocalEvent<Wh40kQuestPatientComponent, InteractUsingEvent>(OnPatientInteractUsing, before: BeforePoweredLight);
        SubscribeLocalEvent<Wh40kQuestSurgeryPatientComponent, BeforeDamageChangedEvent>(OnSurgeryPatientDamage);
        SubscribeLocalEvent<Wh40kQuestSurgeryPatientComponent, PreventCollideEvent>(OnSurgeryPatientCollide);
        SubscribeLocalEvent<Wh40kQuestSurgeryPatientComponent, GibbingAttemptEvent>(OnPrivateBodyGibAttempt);
        SubscribeLocalEvent<Wh40kUsefulHealingCompletedEvent>(OnQuestTreatment);
        SubscribeLocalEvent<Wh40kQuestPatientTreatedEvent>(OnQuestPatientTreated);
    }

    private void PreparePatient(EntityUid uid, Wh40kQuestPatientComponent patient)
    {
        PreparePrivateBody(uid);
        if (TryComp<DamageableComponent>(uid, out var damage))
            _questDamage.SetDamage(uid, damage, damage.Damage + patient.InitialDamage);
        if (patient.InitialBleeding > 0)
            _questBloodstream.TryModifyBleedAmount(uid, patient.InitialBleeding);
        patient.Initialized = true;
    }

    private void PrepareSurgeryPatient(EntityUid uid, Wh40kQuestSurgeryPatientComponent surgery, NetUserId user, Guid attempt, ICommonSession session)
    {
        PreparePrivateBody(uid);
        surgery.RequiredOtherOrgans.Clear();
        if (TryComp<BodyComponent>(uid, out var body))
        {
            var bodyParts = _questBody.GetBodyChildren(uid, body).ToList();
            surgery.InitialBodyPartCount = bodyParts.Count;
            foreach (var (partId, _) in bodyParts)
            {
                var partUtil = EnsureComp<Wh40kQuestUtilityItemComponent>(partId);
                partUtil.User = user;
                partUtil.Attempt = attempt;
                EnsureComp<Wh40kQuestItemComponent>(partId);
                EnsureComp<NoPersistentInventoryComponent>(partId);
                SetPrivateVisibility(partId);
                SetPrivateForceSend(partId, session, true);
            }

            foreach (var (organ, _) in _questBody.GetBodyOrgans(uid, body))
            {
                var util = EnsureComp<Wh40kQuestUtilityItemComponent>(organ);
                util.User = user;
                util.Attempt = attempt;
                EnsureComp<Wh40kQuestItemComponent>(organ);
                EnsureComp<NoPersistentInventoryComponent>(organ);
                SetPrivateVisibility(organ);
                SetPrivateForceSend(organ, session, true);

                var protoId = MetaData(organ).EntityPrototype?.ID;
                if (string.IsNullOrWhiteSpace(protoId) ||
                    protoId == surgery.HealthyLungsPrototype ||
                    protoId == surgery.BurnedLungsPrototype)
                    continue;
                surgery.RequiredOtherOrgans.Add(protoId);
            }
        }
        surgery.LastHintPhase = -1;
        surgery.Initialized = true;
    }

    private void OnPatientCollide(EntityUid uid, Wh40kQuestPatientComponent patient, ref PreventCollideEvent args)
        => PreventPrivateCollide(uid, ref args);

    private void OnSurgeryPatientCollide(EntityUid uid, Wh40kQuestSurgeryPatientComponent patient, ref PreventCollideEvent args)
        => PreventPrivateCollide(uid, ref args);

    private void OnPatientInteractUsing(EntityUid uid, Wh40kQuestPatientComponent patient, InteractUsingEvent args)
    {
        if (TryComp<Wh40kQuestSpawnedComponent>(uid, out var owner) && IsQuestOwner(args.User, owner))
            patient.Treated = true;
    }

    internal bool CanInjectQuestPatient(EntityUid actor, EntityUid injector, EntityUid target)
    {
        return TryComp<Wh40kQuestPatientComponent>(target, out var patient) &&
            TryComp<Wh40kQuestSpawnedComponent>(target, out var owner) && owner.Private && IsQuestOwner(actor, owner) &&
            TryComp<Wh40kQuestUtilityItemComponent>(injector, out var item) &&
            item.User == owner.User && item.Attempt == owner.Attempt &&
            MetaData(injector).EntityPrototype is { } prototype &&
            patient.TreatmentInjectors.Contains(new EntProtoId(prototype.ID)) &&
            _hands.IsHolding(actor, injector, out _) && _interaction.InRangeUnobstructed(actor, target);
    }

    internal bool CanOperateOnQuestPatient(EntityUid actor, Entity<Wh40kQuestSurgeryPatientComponent> patient)
    {
        return patient.Comp.Initialized &&
            TryComp<Wh40kQuestSpawnedComponent>(patient.Owner, out var owner) && owner.Private && IsQuestOwner(actor, owner) &&
            _interaction.InRangeUnobstructed(actor, patient.Owner);
    }

    private void OnPatientDamage(EntityUid uid, Wh40kQuestPatientComponent patient, ref BeforeDamageChangedEvent args)
    {
        if (!patient.Initialized)
            return;

        if (args.Damage.AnyPositive())
        {
            args.Cancelled = true;
            return;
        }

        if (args.Origin is { } healer)
        {
            if (!CanAccessQuestEntity(uid, healer))
                args.Cancelled = true;
        }
        else if (!patient.Treated)
        {
            args.Cancelled = true;
        }
    }

    private void OnSurgeryPatientDamage(EntityUid uid, Wh40kQuestSurgeryPatientComponent patient, ref BeforeDamageChangedEvent args)
    {
        if (patient.Initialized && args.Damage.AnyPositive())
            args.Cancelled = true;
    }

    private void OnQuestTreatment(Wh40kUsefulHealingCompletedEvent args)
    {
        MarkPatientTreated(args.Helper, args.Target);
        OnDailyUsefulHealing(args);
    }

    private void OnQuestPatientTreated(Wh40kQuestPatientTreatedEvent args)
    {
        MarkPatientTreated(args.Helper, args.Target);
        RecordRecentMedicalHelper(args.Helper, args.Target);
    }

    private void MarkPatientTreated(EntityUid helper, EntityUid target)
    {
        if (TryComp<Wh40kQuestPatientComponent>(target, out var patient) &&
            TryComp<Wh40kQuestSpawnedComponent>(target, out var owner) && IsQuestOwner(helper, owner))
            patient.Treated = true;
    }

    private QuestSlot? FindRecoveredPatient(QuestScene scene, Wh40kQuestStage stage)
    {
        foreach (var goal in stage.Objectives)
        {
            if (goal.Type != Wh40kQuestObjectiveType.Heal)
                continue;

            foreach (var slot in scene.Slots.Values)
            {
                if (slot.Target != goal.Target || slot.PendingObjective != null || slot.Entity is not { } uid || TerminatingOrDeleted(uid) ||
                    !TryComp<Wh40kQuestPatientComponent>(uid, out var patient) || !patient.Treated || !_mobs.IsAlive(uid) ||
                    !TryComp<DamageableComponent>(uid, out var damage) || damage.TotalDamage > 0 ||
                    !TryComp<BloodstreamComponent>(uid, out var blood) || blood.BleedAmount > 0 ||
                    _questBody.GetBodyChildren(uid).Any(part => TryComp<DamageableComponent>(part.Id, out var partDamage) &&
                        partDamage.TotalDamage > part.Component.MinIntegrity))
                    continue;

                slot.PendingObjective = goal.Id;
                return slot;
            }
        }

        return null;
    }

    private QuestSlot? UpdateSurgeryPatients(NetUserId user, ICommonSession session, EntityUid actor,
        Wh40kQuestAttempt attempt, QuestScene scene, Wh40kQuestStage stage)
    {
        foreach (var goal in stage.Objectives)
        {
            if (goal.Type != Wh40kQuestObjectiveType.Surgery)
                continue;

            foreach (var slot in scene.Slots.Values)
            {
                if (slot.Target != goal.Target || slot.PendingObjective != null ||
                    slot.Entity is not { } uid || TerminatingOrDeleted(uid) ||
                    !TryComp<Wh40kQuestSurgeryPatientComponent>(uid, out var surgery) || !surgery.Initialized ||
                    !TryComp<BodyComponent>(uid, out var body))
                    continue;

                var organs = _questBody.GetBodyOrgans(uid, body).ToList();
                var bodyParts = _questBody.GetBodyChildren(uid, body).ToList();
                var organProtos = new HashSet<string>(StringComparer.Ordinal);
                var healthyLungsUid = EntityUid.Invalid;
                foreach (var (organ, _) in organs)
                {
                    if (MetaData(organ).EntityPrototype?.ID is { } pid)
                    {
                        organProtos.Add(pid);
                        if (pid == surgery.HealthyLungsPrototype)
                            healthyLungsUid = organ;
                    }
                }

                // Fail immediately if any non-lung original organ or body part was removed.
                var missingOther = surgery.RequiredOtherOrgans.Any(req => !organProtos.Contains(req)) ||
                                   (surgery.InitialBodyPartCount > 0 && bodyParts.Count < surgery.InitialBodyPartCount);
                if (missingOther)
                {
                    var attemptId = attempt.Id;
                    _ = RunAsync(user, async account =>
                    {
                        if (account.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active) is not { } active)
                            return false;
                        return await FailAsync(user, account, active,
                            new Wh40kQuestFailure { Outcome = "wrong-organ", RetryAfterSeconds = 0 }, "wrong-organ");
                    });
                    return null;
                }

                var hasBurnedLungs = organProtos.Contains(surgery.BurnedLungsPrototype);
                var hasHealthyLungs = organProtos.Contains(surgery.HealthyLungsPrototype);
                var lungsReadyToClose = hasHealthyLungs &&
                    (healthyLungsUid == EntityUid.Invalid || !HasComp<OrganReattachedComponent>(healthyLungsUid));

                var incisionOpen = false;
                var bleedersClamped = false;
                var skinRetracted = false;
                var ribcageOpen = false;
                foreach (var (partId, partComp) in bodyParts)
                {
                    if (partComp.PartType != BodyPartType.Torso)
                        continue;
                    incisionOpen = HasComp<IncisionOpenComponent>(partId);
                    bleedersClamped = HasComp<BleedersClampedComponent>(partId);
                    skinRetracted = HasComp<SkinRetractedComponent>(partId);
                    ribcageOpen = HasComp<RibcageOpenComponent>(partId);
                    break;
                }

                int phase;
                if (hasHealthyLungs && !incisionOpen && !ribcageOpen)
                    phase = 5;
                else if (lungsReadyToClose)
                    phase = 4;
                else if (hasHealthyLungs || (!hasBurnedLungs && !hasHealthyLungs))
                    phase = 3;
                else if (ribcageOpen)
                    phase = 2;
                else if (incisionOpen && bleedersClamped && skinRetracted)
                    phase = 1;
                else
                    phase = 0;

                if (phase != surgery.LastHintPhase && phase is >= 0 and < 5)
                {
                    if (Within(actor, Transform(uid).Coordinates, 4.5f) &&
                        FindAnchor(surgery.AssistantAnchor, actor) is { } assistant)
                    {
                        surgery.LastHintPhase = phase;
                        var key = $"wh40k-act1-surgeon-hint-{phase}";
                        EntityManager.System<Wh40kStoryPrivateSceneSystem>()
                            .SendPrivateSpeech(session, assistant, _questCulture.GetPlayerString(actor, key));
                    }
                }

                if (phase == 5)
                {
                    slot.PendingObjective = goal.Id;
                    return slot;
                }
            }
        }

        return null;
    }
}

public sealed class Wh40kQuestPatientTreatedEvent(EntityUid helper, EntityUid target) : EntityEventArgs
{
    public EntityUid Helper { get; } = helper;
    public EntityUid Target { get; } = target;
}
