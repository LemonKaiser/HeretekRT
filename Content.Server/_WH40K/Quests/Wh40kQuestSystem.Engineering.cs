using System.Linq;
using System.Threading.Tasks;
using Content.Server.Light.EntitySystems;
using Content.Shared.Light.Components;
using Content.Server._WH40K.Story;
using Content.Server.Lathe;
using Content.Server.Particles;
using Content.Shared._WH40K.Quests;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Storage;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    [Dependency] private LightReplacerSystem _questLightReplacer = default!;
    [Dependency] private PoweredLightSystem _questPoweredLight = default!;
    [Dependency] private SharedAppearanceSystem _questAppearance = default!;
    [Dependency] private SharedPointLightSystem _questLighting = default!;
    [Dependency] private ParticleSpawnSystem _questParticles = default!;
    [Dependency] private SharedToolSystem _questTools = default!;
    [Dependency] private SharedPopupSystem _questPopup = default!;

    // Before the five repairs had individual objectives the save only recorded their count.
    // Preserve completed work in prototype order, including attempts already ready to turn in.
    internal static Wh40kQuestAttempt RestoreConduitProgress(Wh40kQuestAttempt attempt, Wh40kQuestStage stage)
    {
        if (attempt.QuestId != "Wh40kAct1EngQ3" || !attempt.Progress.TryGetValue("conduits", out var count))
            return attempt;

        var progress = new Dictionary<string, int>(attempt.Progress);
        progress.Remove("conduits");
        foreach (var goal in stage.Objectives.Where(g => g.Type == Wh40kQuestObjectiveType.RepairConduit))
        {
            if (count <= 0)
                break;
            if (progress.TryAdd(goal.Id, 1))
                count--;
        }
        return attempt with { Progress = progress };
    }

    private bool TryRepairQuestLight(EntityUid replacer, EntityUid target, EntityUid actor)
    {
        var oldBulb = _questPoweredLight.GetBulb(target);
        if (TryComp<LightBulbComponent>(oldBulb, out var bulb) && bulb.State == LightBulbState.Normal)
            return true;

        if (!_questLightReplacer.TryReplaceBulb(replacer, target, actor))
            return false;

        if (oldBulb is { } broken)
            QueueDel(broken);
        return true;
    }

    private void InitializeEngineering()
    {
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, LatheEntityProducedEvent>(OnQuestLatheProduced);
        SubscribeLocalEvent<Wh40kQuestFaultyConduitComponent, InteractHandEvent>(OnFaultyConduitInteractHand, before: BeforePoweredLight);
        SubscribeLocalEvent<Wh40kQuestFaultyConduitComponent, InteractUsingEvent>(OnFaultyConduitInteractUsing, before: BeforePoweredLight);
        SubscribeLocalEvent<Wh40kQuestFaultyConduitComponent, Wh40kQuestConduitStepDoAfterEvent>(OnFaultyConduitDoAfter);
    }

    private void OnQuestLatheProduced(EntityUid uid, Wh40kQuestSpawnedComponent spawned, LatheEntityProducedEvent args)
    {
        if (!_scenes.TryGetValue((spawned.User, spawned.Attempt), out var scene))
        {
            QueueDel(args.Produced);
            return;
        }

        RegisterUtility(args.Produced, spawned.User, spawned.Attempt, spawned.QuestId, true, scene);
        MarkUtilityChildren(args.Produced, spawned.User, spawned.Attempt, spawned.QuestId, true, scene);
    }

    private static bool MatchesCraftObjective(Wh40kQuestObjective goal, string? protoId)
    {
        if (string.IsNullOrWhiteSpace(protoId))
            return false;
        if (goal.Prototype?.Id == protoId)
            return true;
        return goal.AcceptedPrototypes.Any(p => p.Id == protoId);
    }

    private bool TryHandInCraftedItem(EntityUid actor, EntityUid item, Wh40kQuestUtilityItemComponent util, EntityUid target)
    {
        if (!TryActor(util.User, out _, out var owner) || owner != actor ||
            !_accounts.TryGetValue(util.User, out var account) ||
            account.State?.Attempts.Find(v => v.Id == util.Attempt && v.Status == Wh40kQuestStatus.Active) is not { } attempt ||
            !TryStage(attempt, out _, out var stage) ||
            !stage.Objectives.Any(g => g.Type == Wh40kQuestObjectiveType.CraftDeliver &&
                g.Target != null && MatchesNpc(target, g.Target)))
            return false;

        _ = HandInCraftedAsync(util.User, actor, target, attempt.Id, item);
        return true;
    }

    public Task<bool> HandInCraftedFromInventoryAsync(NetUserId user, EntityUid actor, EntityUid npc, ProtoId<Wh40kQuestPrototype> questId)
    {
        if (!_accounts.TryGetValue(user, out var account) ||
            account.State?.Attempts.Find(v => v.QuestId == questId.Id && v.Status == Wh40kQuestStatus.Active) is not { } attempt)
            return Task.FromResult(false);

        return HandInCraftedAsync(user, actor, npc, attempt.Id, null);
    }

    private Task<bool> HandInCraftedAsync(NetUserId user, EntityUid actor, EntityUid npc, Guid attemptId, EntityUid? item)
    {
        if (_operations.IsStopping)
            return Task.FromResult(false);

        // Scan inside the account gate so simultaneous requests cannot count the same part twice.
        var operation = RunAsync(user, async account =>
        {
            if (!CanTalk(user, actor, npc) || item != null && !_hands.IsHolding(actor, item.Value, out _) ||
                account.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active) is not { } attempt ||
                IsExpired(attempt) || !TryStage(attempt, out _, out var stage))
                return false;

            var goals = stage.Objectives.Where(g => g.Type == Wh40kQuestObjectiveType.CraftDeliver &&
                g.Target != null && MatchesNpc(npc, g.Target)).ToArray();
            if (goals.Length == 0)
                return false;

            var visited = new HashSet<EntityUid>();
            var accepted = new List<EntityUid>();
            var next = attempt;
            void Scan(EntityUid entity)
            {
                if (TerminatingOrDeleted(entity) || !visited.Add(entity) ||
                    next.StageId != stage.Id || next.Status != Wh40kQuestStatus.Active)
                    return;

                if (TryComp<ContainerManagerComponent>(entity, out var containers))
                {
                    foreach (var container in containers.Containers.Values)
                    {
                        foreach (var child in container.ContainedEntities)
                            Scan(child);
                    }
                }

                if (!TryComp<Wh40kQuestUtilityItemComponent>(entity, out var util) ||
                    util.User != user || util.Attempt != attemptId || next.StageId != stage.Id)
                    return;

                var proto = MetaData(entity).EntityPrototype?.ID;
                foreach (var goal in goals)
                {
                    if (!MatchesCraftObjective(goal, proto) || WithCredit(next, goal, null) is not { } updated)
                        continue;

                    next = updated;
                    accepted.Add(entity);
                    break;
                }
            }

            if (item != null)
                Scan(item.Value);
            else
            {
                foreach (var held in _hands.EnumerateHeld(actor))
                    Scan(held);
                foreach (var slot in new[] { "pocket1", "pocket2", "back", "belt" })
                {
                    if (_inventory.TryGetSlotEntity(actor, slot, out var equipped))
                        Scan(equipped.Value);
                }
            }

            if (accepted.Count == 0 || !await WriteAsync(user, account, next))
                return false;

            _scenes.TryGetValue((user, attemptId), out var scene);
            foreach (var entity in accepted)
            {
                if (TerminatingOrDeleted(entity))
                    continue;

                scene?.UtilityItems.Remove(entity);
                EjectStoredItems(entity);
                QueueDel(entity);
            }

            OnProgressSaved(user, account, attempt, next);
            if (TryActor(user, out var session, out var currentActor) && currentActor == actor)
            {
                _audio.PlayGlobal(QuestProgressSound, session);
                if (item != null && !TerminatingOrDeleted(npc))
                    EntityManager.System<Wh40kStoryPrivateSceneSystem>()
                        .SendPrivateSpeech(session, npc, _questCulture.GetPlayerString(actor, "wh40k-act1-khepra-q1-accept-item"));
                RequestWorldRefresh(user);
            }
            return true;
        });
        _operations.TrackWork(operation);
        return operation;
    }

    private void EjectStoredItems(EntityUid entity)
    {
        if (!TryComp<StorageComponent>(entity, out var storage))
            return;

        // A crafted toolbox or a loaned kit can hold personal items.
        var position = _transform.GetMoverCoordinates(entity);
        foreach (var child in storage.Container.ContainedEntities.ToArray())
        {
            if (TerminatingOrDeleted(child) || EntityManager.IsQueuedForDeletion(child) ||
                HasComp<Wh40kQuestLoanComponent>(entity) && HasComp<Wh40kQuestUtilityItemComponent>(child))
                continue;
            if (_containers.Remove(child, storage.Container, force: true))
                _transform.SetCoordinates(child, position);
        }
    }

    private static readonly Wh40kQuestConduitStep[] DefaultConduitSteps =
    [
        new() { Quality = "Screwing", NeedLoc = "wh40k-act1-conduit-need-screwdriver", DoneLoc = "wh40k-act1-conduit-step-1", Duration = 1.5f, Sparks = false },
        new() { Quality = "Cutting", NeedLoc = "wh40k-act1-conduit-need-wirecutter", DoneLoc = "wh40k-act1-conduit-step-2", Duration = 1.5f, Sparks = true },
        new() { Quality = "Pulsing", NeedLoc = "wh40k-act1-conduit-need-multitool", DoneLoc = "wh40k-act1-conduit-step-3", Duration = 1.5f, Sparks = true },
    ];

    private static IReadOnlyList<Wh40kQuestConduitStep> GetConduitSteps(Wh40kQuestFaultyConduitComponent comp)
        => comp.Steps.Count > 0 ? comp.Steps : DefaultConduitSteps;

    private void OnFaultyConduitInteractHand(EntityUid uid, Wh40kQuestFaultyConduitComponent comp, InteractHandEvent args)
    {
        if (args.Handled || !TryComp<Wh40kQuestSpawnedComponent>(uid, out var spawned) || !IsQuestOwner(args.User, spawned))
            return;

        var steps = GetConduitSteps(comp);
        if (comp.Stage >= steps.Count)
            return;

        _questPopup.PopupEntity(_questCulture.GetPlayerString(args.User, steps[comp.Stage].NeedLoc), uid, args.User);
        args.Handled = true;
    }

    private void OnFaultyConduitInteractUsing(EntityUid uid, Wh40kQuestFaultyConduitComponent comp, InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<Wh40kQuestSpawnedComponent>(uid, out var spawned) || !IsQuestOwner(args.User, spawned))
            return;

        var steps = GetConduitSteps(comp);
        if (comp.Stage >= steps.Count)
            return;

        var step = steps[comp.Stage];
        if (!TryComp<ToolComponent>(args.Used, out var tool) || !_questTools.HasQuality(args.Used, step.Quality, tool))
        {
            _questPopup.PopupEntity(_questCulture.GetPlayerString(args.User, step.NeedLoc), uid, args.User);
            args.Handled = true;
            return;
        }

        _questTools.UseTool(args.Used, args.User, uid, step.Duration, step.Quality,
            new Wh40kQuestConduitStepDoAfterEvent { ExpectedStage = comp.Stage });
        args.Handled = true;
    }

    private void OnFaultyConduitDoAfter(EntityUid uid, Wh40kQuestFaultyConduitComponent comp, Wh40kQuestConduitStepDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.ExpectedStage != comp.Stage ||
            !TryComp<Wh40kQuestSpawnedComponent>(uid, out var spawned) || !IsQuestOwner(args.User, spawned))
            return;

        var steps = GetConduitSteps(comp);
        if (comp.Stage >= steps.Count)
            return;

        var step = steps[comp.Stage];
        args.Handled = true;
        comp.Stage++;
        var done = comp.Stage >= steps.Count;
        _questAppearance.SetData(uid, Wh40kQuestConduitVisuals.RepairStage, comp.Stage);
        if (TryComp<PointLightComponent>(uid, out var light))
            _questLighting.SetColor(uid, done ? Color.LimeGreen : Color.Orange, light);
        if (step.Sparks || done)
            _questParticles.Spawn(uid, "HrtPrinterSparksBurst");

        _questPopup.PopupEntity(_questCulture.GetPlayerString(args.User, step.DoneLoc), uid, args.User);

        if (!done)
            return;

        if (TryGetItemObjective(uid, spawned, Wh40kQuestObjectiveType.RepairConduit, out var slot, out var goal))
        {
            slot.PendingObjective = goal.Id;
            _ = CreditWorldObjectiveAsync(spawned.User, spawned.Attempt, slot);
        }
    }
}
