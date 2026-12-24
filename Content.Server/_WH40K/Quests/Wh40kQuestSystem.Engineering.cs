using System.Linq;
using Content.Server.Light.EntitySystems;
using Content.Shared.Light.Components;
using Content.Server._WH40K.Story;
using Content.Server.Lathe;
using Content.Server.Particles;
using Content.Shared._WH40K.PersistentInventory;
using Content.Shared._WH40K.Quests;
using Content.Shared.Interaction;
using Content.Shared.Popups;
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
        var util = EnsureComp<Wh40kQuestUtilityItemComponent>(args.Produced);
        util.User = spawned.User;
        util.Attempt = spawned.Attempt;
        EnsureComp<Wh40kQuestItemComponent>(args.Produced);
        EnsureComp<NoPersistentInventoryComponent>(args.Produced);
        if (spawned.Private)
        {
            SetPrivateVisibility(args.Produced);
            if (_players.TryGetSessionById(spawned.User, out var session))
            {
                SetPrivateForceSend(args.Produced, session, true);
                MarkUtilityChildren(args.Produced, spawned.User, spawned.Attempt, session);
            }
        }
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
        if (!TryActor(util.User, out var session, out var owner) || owner != actor ||
            !_accounts.TryGetValue(util.User, out var account) || account.State == null ||
            account.State.Attempts.Find(v => v.Id == util.Attempt && v.Status == Wh40kQuestStatus.Active) is not { } attempt ||
            IsExpired(attempt) || !TryStage(attempt, out _, out var stage))
            return false;

        var matchingGoals = stage.Objectives
            .Where(g => g.Type == Wh40kQuestObjectiveType.CraftDeliver &&
                        !string.IsNullOrWhiteSpace(g.Target) &&
                        MatchesNpc(target, g.Target) &&
                        attempt.Progress.GetValueOrDefault(g.Id) < g.Count)
            .ToList();
        if (matchingGoals.Count == 0)
            return false;

        var accepted = new List<(EntityUid Entity, string GoalId)>();
        var remaining = matchingGoals.ToDictionary(g => g.Id, g => g.Count - attempt.Progress.GetValueOrDefault(g.Id), StringComparer.Ordinal);

        void Collect(EntityUid entity)
        {
            if (TerminatingOrDeleted(entity) || !TryComp<Wh40kQuestUtilityItemComponent>(entity, out var entityUtil) ||
                entityUtil.User != util.User || entityUtil.Attempt != util.Attempt)
                return;

            if (TryComp<ContainerManagerComponent>(entity, out var containers))
            {
                foreach (var container in containers.Containers.Values)
                {
                    foreach (var child in container.ContainedEntities.ToArray())
                        Collect(child);
                }
            }

            var protoId = MetaData(entity).EntityPrototype?.ID;
            var goal = matchingGoals.FirstOrDefault(g => remaining[g.Id] > 0 && MatchesCraftObjective(g, protoId));
            if (goal == null)
                return;

            remaining[goal.Id]--;
            accepted.Add((entity, goal.Id));
        }

        Collect(item);
        if (accepted.Count == 0)
            return false;

        foreach (var (ent, _) in accepted)
        {
            if (TryComp<ContainerManagerComponent>(ent, out var entContainers))
            {
                foreach (var container in entContainers.Containers.Values)
                {
                    foreach (var child in container.ContainedEntities.ToArray())
                    {
                        if (!HasComp<Wh40kQuestUtilityItemComponent>(child))
                        {
                            _containers.Remove(child, container, force: true);
                            _transform.SetCoordinates(child, Transform(actor).Coordinates);
                        }
                    }
                }
            }
            SetPrivateForceSend(ent, session, false);
            QueueDel(ent);
        }

        _audio.PlayGlobal("/Audio/Effects/Cargo/ping.ogg", session);
        EntityManager.System<Wh40kStoryPrivateSceneSystem>()
            .SendPrivateSpeech(session, target, _questCulture.GetPlayerString(actor, "wh40k-act1-khepra-q1-accept-item"));

        var user = util.User;
        var attemptId = attempt.Id;
        var stageId = stage.Id;
        var credits = accepted.Select(a => (a.GoalId, Key: $"{stageId}:{a.GoalId}:craft:{Guid.NewGuid():N}")).ToList();
        _ = RunAsync(user, async current =>
        {
            var curAttempt = current.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active && v.StageId == stageId);
            if (curAttempt == null || !TryStage(curAttempt, out _, out var curStage))
                return false;

            var any = false;
            foreach (var (goalId, key) in credits)
            {
                curAttempt = current.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active && v.StageId == stageId);
                if (curAttempt == null || curStage.Objectives.Find(g => g.Id == goalId) is not { } curGoal)
                    break;
                if (await CreditAsync(user, current, curAttempt, curGoal, key))
                    any = true;
            }

            if (any && TryActor(user, out _, out _))
                RequestWorldRefresh(user);
            return any;
        });

        return true;
    }

    public void HandInCraftedFromInventory(NetUserId user, EntityUid actor, EntityUid npc, ProtoId<Wh40kQuestPrototype> questId)
    {
        if (!TryActor(user, out var session, out var owner) || owner != actor ||
            !_accounts.TryGetValue(user, out var account) || account.State == null ||
            account.State.Attempts.Find(v => v.QuestId == questId.Id && v.Status == Wh40kQuestStatus.Active) is not { } attempt ||
            IsExpired(attempt) || !TryStage(attempt, out _, out var stage))
            return;

        var matchingGoals = stage.Objectives
            .Where(g => g.Type == Wh40kQuestObjectiveType.CraftDeliver &&
                        !string.IsNullOrWhiteSpace(g.Target) &&
                        MatchesNpc(npc, g.Target) &&
                        attempt.Progress.GetValueOrDefault(g.Id) < g.Count)
            .ToList();
        if (matchingGoals.Count == 0)
            return;

        var visited = new HashSet<EntityUid>();
        var accepted = new List<(EntityUid Entity, string GoalId)>();
        var remaining = matchingGoals.ToDictionary(g => g.Id, g => g.Count - attempt.Progress.GetValueOrDefault(g.Id), StringComparer.Ordinal);

        void Scan(EntityUid entity)
        {
            if (TerminatingOrDeleted(entity) || !visited.Add(entity))
                return;

            if (TryComp<ContainerManagerComponent>(entity, out var containers))
            {
                foreach (var container in containers.Containers.Values)
                {
                    foreach (var child in container.ContainedEntities.ToArray())
                        Scan(child);
                }
            }

            if (!TryComp<Wh40kQuestUtilityItemComponent>(entity, out var util) ||
                util.User != user || util.Attempt != attempt.Id)
                return;

            var protoId = MetaData(entity).EntityPrototype?.ID;
            var goal = matchingGoals.FirstOrDefault(g => remaining[g.Id] > 0 && MatchesCraftObjective(g, protoId));
            if (goal == null)
                return;

            remaining[goal.Id]--;
            accepted.Add((entity, goal.Id));
        }

        foreach (var held in _hands.EnumerateHeld(actor).ToArray())
            Scan(held);
        if (_inventory.TryGetSlotEntity(actor, "pocket1", out var p1))
            Scan(p1.Value);
        if (_inventory.TryGetSlotEntity(actor, "pocket2", out var p2))
            Scan(p2.Value);
        if (_inventory.TryGetSlotEntity(actor, "back", out var back))
            Scan(back.Value);
        if (_inventory.TryGetSlotEntity(actor, "belt", out var belt))
            Scan(belt.Value);

        if (accepted.Count == 0)
            return;

        foreach (var (ent, _) in accepted)
        {
            if (TryComp<ContainerManagerComponent>(ent, out var entContainers))
            {
                foreach (var container in entContainers.Containers.Values)
                {
                    foreach (var child in container.ContainedEntities.ToArray())
                    {
                        if (!HasComp<Wh40kQuestUtilityItemComponent>(child))
                        {
                            _containers.Remove(child, container, force: true);
                            _transform.SetCoordinates(child, Transform(actor).Coordinates);
                        }
                    }
                }
            }
            SetPrivateForceSend(ent, session, false);
            QueueDel(ent);
        }

        _audio.PlayGlobal("/Audio/Effects/Cargo/ping.ogg", session);

        var attemptId = attempt.Id;
        var stageId = stage.Id;
        var credits = accepted.Select(a => (a.GoalId, Key: $"{stageId}:{a.GoalId}:craft:{Guid.NewGuid():N}")).ToList();
        _ = RunAsync(user, async current =>
        {
            var curAttempt = current.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active && v.StageId == stageId);
            if (curAttempt == null || !TryStage(curAttempt, out _, out var curStage))
                return false;

            var any = false;
            foreach (var (goalId, key) in credits)
            {
                curAttempt = current.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active && v.StageId == stageId);
                if (curAttempt == null || curStage.Objectives.Find(g => g.Id == goalId) is not { } curGoal)
                    break;
                if (await CreditAsync(user, current, curAttempt, curGoal, key))
                    any = true;
            }

            if (any && TryActor(user, out _, out _))
                RequestWorldRefresh(user);
            return any;
        });
    }

    private void OnFaultyConduitInteractHand(EntityUid uid, Wh40kQuestFaultyConduitComponent comp, InteractHandEvent args)
    {
        if (args.Handled || !TryComp<Wh40kQuestSpawnedComponent>(uid, out var spawned) || !IsQuestOwner(args.User, spawned))
            return;

        var key = comp.Stage switch
        {
            0 => "wh40k-act1-conduit-need-screwdriver",
            1 => "wh40k-act1-conduit-need-wirecutter",
            _ => "wh40k-act1-conduit-need-multitool",
        };
        _questPopup.PopupEntity(Loc.GetString(key), uid, args.User);
        args.Handled = true;
    }

    private void OnFaultyConduitInteractUsing(EntityUid uid, Wh40kQuestFaultyConduitComponent comp, InteractUsingEvent args)
    {
        if (args.Handled || comp.Stage >= 3 ||
            !TryComp<Wh40kQuestSpawnedComponent>(uid, out var spawned) || !IsQuestOwner(args.User, spawned))
            return;

        var requiredQuality = comp.Stage switch
        {
            0 => "Screwing",
            1 => "Cutting",
            _ => "Pulsing",
        };

        if (!TryComp<ToolComponent>(args.Used, out var tool) || !_questTools.HasQuality(args.Used, requiredQuality, tool))
        {
            var key = comp.Stage switch
            {
                0 => "wh40k-act1-conduit-need-screwdriver",
                1 => "wh40k-act1-conduit-need-wirecutter",
                _ => "wh40k-act1-conduit-need-multitool",
            };
            _questPopup.PopupEntity(Loc.GetString(key), uid, args.User);
            args.Handled = true;
            return;
        }

        _questTools.UseTool(args.Used, args.User, uid, 1.5f, requiredQuality,
            new Wh40kQuestConduitStepDoAfterEvent { ExpectedStage = comp.Stage });
        args.Handled = true;
    }

    private void OnFaultyConduitDoAfter(EntityUid uid, Wh40kQuestFaultyConduitComponent comp, Wh40kQuestConduitStepDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.ExpectedStage != comp.Stage ||
            !TryComp<Wh40kQuestSpawnedComponent>(uid, out var spawned) || !IsQuestOwner(args.User, spawned))
            return;

        args.Handled = true;
        comp.Stage++;
        _questAppearance.SetData(uid, Wh40kQuestConduitVisuals.RepairStage, comp.Stage);
        if (TryComp<PointLightComponent>(uid, out var light))
            _questLighting.SetColor(uid, comp.Stage == 3 ? Color.LimeGreen : Color.Orange, light);
        if (comp.Stage >= 2 && _players.TryGetSessionById(spawned.User, out var operatorSession))
            _questParticles.Spawn(_transform.GetMapCoordinates(uid), "HrtPrinterSparksBurst", recipient: operatorSession);

        var popupKey = $"wh40k-act1-conduit-step-{Math.Clamp(comp.Stage, 1, 3)}";
        _questPopup.PopupEntity(_questCulture.GetPlayerString(args.User, popupKey), uid, args.User);

        if (comp.Stage < 3)
            return;

        if (TryGetItemObjective(uid, spawned, Wh40kQuestObjectiveType.RepairConduit, out var slot, out var goal))
        {
            slot.PendingObjective = goal.Id;
            _ = CreditWorldObjectiveAsync(spawned.User, spawned.Attempt, slot);
        }
    }
}
