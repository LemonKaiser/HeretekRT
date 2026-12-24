using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Content.Server._WH40K.Activities;
using Content.Server._WH40K.Dialogue;
using Content.Server._WH40K.Npcs;
using Content.Server._WH40K.Story;
using Content.Server.Atmos.Piping.Unary.Components;
using Content.Server.Cargo.Components;
using Content.Server.Fluids.Components;
using Content.Server.Fluids.EntitySystems;
using Content.Server.KillTracking;
using Content.Server.Light.Components;
using Content.Server.Light.EntitySystems;
using Content.Shared._WH40K.Npcs;
using Content.Shared._WH40K.PersistentInventory;
using Content.Shared._WH40K.Quests;
using Content.Shared._WH40K.Story;
using Content.Shared.Buckle;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Light.Components;
using Content.Shared.Maps;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Physics;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestSystem
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private Wh40kQuestRouteSystem _routes = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ActivitySafetyGuard _safety = default!;
    [Dependency] private ActivityContentAudit _contentAudit = default!;
    [Dependency] private Wh40kNpcAnchorSystem _npcAnchors = default!;
    [Dependency] private SharedBuckleSystem _questBuckle = default!;
    [Dependency] private TurfSystem _questTurf = default!;
    [Dependency] private SpraySystem _questSpray = default!;

    private readonly Dictionary<(NetUserId User, Guid Attempt), QuestScene> _scenes = new();
    private readonly Dictionary<Guid, QuestWork> _work = new();
    private Guid _worldEpoch = Guid.NewGuid();
    private static readonly Type[] BeforePoweredLight = [typeof(PoweredLightSystem)];

    private void InitializeWorld()
    {
        InitializeQuestItems();
        InitializePrivateCombat();
        InitializePatients();
        InitializeEngineering();
        InitializeSecurity();
        InitializeDaily();
        SubscribeLocalEvent<Wh40kQuestAnchorComponent, InteractHandEvent>(OnAnchorInteract, before: BeforePoweredLight);
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, InteractHandEvent>(OnSpawnInteract, before: BeforePoweredLight);
        SubscribeLocalEvent<Wh40kQuestSpawnedComponent, InteractUsingEvent>(OnQuestFixtureInteractUsing, before: BeforePoweredLight);
        SubscribeLocalEvent<Wh40kQuestWorkEvent>(OnWorkFinished);
        SubscribeLocalEvent<KillReportedEvent>(OnKill);
        SubscribeLocalEvent<DialogueStartedEvent>(OnDialogueStarted);
        SubscribeNetworkEvent<Wh40kQuestTargetClickEvent>(OnPersonalInteract);
        InitializeLoans();
        InitializeDungeon();
    }

    private void UpdateWorld(NetUserId user, ICommonSession session, EntityUid actor, QuestAccount account)
    {
        var state = account.State!;
        foreach (var attempt in state.Attempts.Where(value => value.Status == Wh40kQuestStatus.Active))
        {
            if (!TryStage(attempt, out var quest, out var stage))
                continue;

            var scene = Scene(user, attempt.Id, stage.Id);
            if (scene.Slots.Values.FirstOrDefault(slot => slot.PendingObjective != null) is { } pending)
            {
                _ = CreditWorldObjectiveAsync(user, attempt.Id, pending);
                break;
            }

            if (scene.Slots.Values.Any(slot => TerminatingOrDeleted(slot.Anchor) ||
                (slot.Entity == null || slot.Visibility != Wh40kQuestVisibility.OwnerOnly ||
                    HasComp<Wh40kQuestPrivateCombatComponent>(slot.Entity) || HasComp<Wh40kQuestPatientComponent>(slot.Entity) ||
                    HasComp<Wh40kQuestSurgeryPatientComponent>(slot.Entity)) &&
                Transform(slot.Anchor).MapID != Transform(actor).MapID))
            {
                ClearWorld(user, attempt.Id, keepAttemptLoans: true);
                continue;
            }
            if (scene.Slots.Values.FirstOrDefault(slot => slot.Entity is { } entity && TerminatingOrDeleted(entity)) is { } lost)
            {
                _ = RecordSpawnKillAsync(user, attempt.Id, lost, false);
                break;
            }
            if (FindRecoveredPatient(scene, stage) is { } recovered)
            {
                _ = CreditWorldObjectiveAsync(user, attempt.Id, recovered);
                break;
            }
            if (UpdateSurgeryPatients(user, session, actor, attempt, scene, stage) is { } operated)
            {
                _ = CreditWorldObjectiveAsync(user, attempt.Id, operated);
                break;
            }
            var reagentGoal = stage.Objectives.FirstOrDefault(goal =>
                goal.Type == Wh40kQuestObjectiveType.DeliverReagent &&
                attempt.Progress.GetValueOrDefault(goal.Id) < goal.Count &&
                !string.IsNullOrWhiteSpace(goal.Reagent) &&
                HasReagentInInventory(actor, goal.Reagent, FixedPoint2.New(goal.ReagentAmount)));
            if (reagentGoal != null)
            {
                var key = $"{stage.Id}:{reagentGoal.Id}:reagent";
                var attemptId = attempt.Id;
                var stageId = stage.Id;
                var goalId = reagentGoal.Id;
                _ = RunAsync(user, async current =>
                {
                    var curAttempt = current.State!.Attempts.Find(v => v.Id == attemptId && v.Status == Wh40kQuestStatus.Active && v.StageId == stageId);
                    if (curAttempt == null || !TryStage(curAttempt, out _, out var curStage) ||
                        curStage.Objectives.Find(g => g.Id == goalId) is not { } curGoal)
                        return false;
                    return await CreditAsync(user, current, curAttempt, curGoal, key);
                });
                break;
            }
            UpdateLoans(user, session, actor, attempt.Id, scene, quest, stage);
            if (stage.Spawns.Count > 0 && !SceneReady(attempt, stage, scene) && CanMaterialize(stage))
            {
                _ = RunAsync(user, current => MaterializeAsync(user, actor, current, attempt.Id));
                break;
            }

            UpdateBanditConvoy(actor, scene, stage);
            if (TryCreditConvoyCapture(user, session, actor, attempt.Id, scene, stage))
                break;

            if (FindCapture(actor, scene, stage) is { } complete)
            {
                _ = CreditWorldObjectiveAsync(user, attempt.Id, complete);
                break;
            }

            if (FindPalletDelivery(session, scene, stage) is { } hauled)
            {
                _ = CreditWorldObjectiveAsync(user, attempt.Id, hauled);
                break;
            }

            var reached = stage.Objectives.FirstOrDefault(goal => goal.Type == Wh40kQuestObjectiveType.ReachArea &&
                attempt.Progress.GetValueOrDefault(goal.Id) < goal.Count && FindAnchor(goal.Target!, actor) is { } anchor &&
                Within(actor, Transform(anchor).Coordinates, Comp<Wh40kQuestAnchorComponent>(anchor).Radius));
            if (reached != null)
            {
                var key = $"{stage.Id}:{reached.Id}:area";
                _ = RunAsync(user, current => CreditReachedAreaAsync(user, actor, current, attempt.Id, stage.Id, reached.Id, key));
                break;
            }
        }

        var personal = new List<Wh40kQuestTargetView>();
        foreach (var ((owner, _), scene) in _scenes)
        {
            if (owner != user)
                continue;
            foreach (var slot in scene.Slots.Values)
            {
                if (slot.Visibility == Wh40kQuestVisibility.OwnerOnly && slot.Entity is { } entity)
                {
                    if (!TerminatingOrDeleted(entity))
                        UpdatePrivateVisibility(actor, session, entity);
                    if (slot.CompanionEntity is { } companion && !TerminatingOrDeleted(companion))
                        UpdatePrivateVisibility(actor, session, companion);
                    continue;
                }

                if (slot.Visibility != Wh40kQuestVisibility.OwnerOnly || TerminatingOrDeleted(slot.Anchor) ||
                    !Within(actor, Transform(slot.Anchor).Coordinates, 8f) ||
                    !_interaction.InRangeUnobstructed(actor, slot.Anchor, range: 8f))
                    continue;
                personal.Add(new Wh40kQuestTargetView(slot.Id, GetNetCoordinates(Transform(slot.Anchor).Coordinates),
                    slot.Prototype, slot.Outline));
            }
        }

        var tracked = state.Attempts.Find(value => value.Id == account.Tracked && value.IsOpen);
        EntityUid? routeTarget = null;
        var preferred = account.Route is { View: not null } current && current.Attempt == tracked?.Id &&
            current.Grid == Transform(actor).GridUid ? current.Target : null;
        List<Wh40kQuestGuidanceView> guidances = tracked == null ? [] : GetGuidances(actor, user, tracked, preferred, out routeTarget);
        if (account.UseRoute && tracked != null && guidances.Count == 1 && TryQuest(tracked.QuestId, out var trackedQuest) &&
            UsesRoute(trackedQuest, tracked.Status) && TryGetEntity(guidances[0].Coordinates.NetEntity, out var parent) && parent is { } targetParent)
        {
            var target = guidances[0].Coordinates;
            var route = _routes.Update(actor, tracked.Id, new EntityCoordinates(targetParent, target.Position), ref account.Route, routeTarget);
            if (route != null)
                guidances[0] = guidances[0] with { Route = route };
        }
        else
        {
            Wh40kQuestRouteSystem.Reset(ref account.Route);
        }

        var guidance = guidances.Count > 0 ? guidances[0] : null;
        var guidanceChanged = guidance == null ? account.LastGuidance != null : !guidance.Matches(account.LastGuidance);
        var guidancesChanged = guidances.Count != account.LastGuidances.Count ||
                               guidances.Where((g, i) => !g.Matches(account.LastGuidances[i])).Any();
        if (guidanceChanged || guidancesChanged || !personal.SequenceEqual(account.LastPersonal))
        {
            account.LastGuidance = guidance;
            account.LastGuidances = guidances;
            account.LastPersonal = personal;
            RaiseNetworkEvent(new Wh40kQuestTargetViewEvent(guidance, personal, guidances), session);
        }
    }

    internal static bool UsesRoute(Wh40kQuestPrototype quest, Wh40kQuestStatus status) =>
        status != Wh40kQuestStatus.Active || !quest.MultiTargetGuidance;

    private QuestSlot? FindPalletDelivery(ICommonSession session, QuestScene scene, Wh40kQuestStage stage)
    {
        foreach (var goal in stage.Objectives)
        {
            if (goal.Type != Wh40kQuestObjectiveType.HaulToPallet)
                continue;

            foreach (var slot in scene.Slots.Values)
            {
                if (slot.Target != goal.Target || slot.PendingObjective != null ||
                    slot.Entity is not { } crate || TerminatingOrDeleted(crate))
                    continue;

                var crateCoords = _transform.ToMapCoordinates(Transform(crate).Coordinates);
                if (crateCoords.MapId == MapId.Nullspace)
                    continue;

                var onPallet = false;
                var pallets = EntityQueryEnumerator<CargoPalletComponent, TransformComponent>();
                while (pallets.MoveNext(out _, out var pallet, out var palletXform))
                {
                    if ((pallet.PalletType & BuySellType.Sell) == 0 || palletXform.MapID != crateCoords.MapId)
                        continue;
                    var palletPos = _transform.GetWorldPosition(palletXform);
                    if ((palletPos - crateCoords.Position).LengthSquared() <= 0.9f * 0.9f)
                    {
                        onPallet = true;
                        break;
                    }
                }

                if (!onPallet)
                    continue;

                if (TryComp<PullableComponent>(crate, out var pullable) && pullable.BeingPulled)
                    _questPulling.TryStopPull(crate, pullable);
                _audio.PlayGlobal("/Audio/Effects/Cargo/ping.ogg", session);
                slot.PendingObjective = goal.Id;
                return slot;
            }
        }
        return null;
    }

    private List<Wh40kQuestGuidanceView> GetGuidances(EntityUid actor, NetUserId user, Wh40kQuestAttempt attempt,
        EntityUid? preferred, out EntityUid? routeTarget)
    {
        routeTarget = null;
        if (!TryStage(attempt, out var quest, out var stage))
            return [];

        if (attempt.Status == Wh40kQuestStatus.Active && quest.MultiTargetGuidance)
        {
            var result = new List<Wh40kQuestGuidanceView>();
            foreach (var goal in stage.Objectives)
            {
                if (goal.Target is not { } role || goal.Guidance == Wh40kQuestGuidance.None ||
                    attempt.Progress.GetValueOrDefault(goal.Id) >= EffectiveCount(attempt, goal))
                    continue;

                if (BuildSingleObjectiveGuidance(actor, user, attempt, goal, role) is { } view)
                    result.Add(view);
            }
            return result;
        }

        if (attempt.Status == Wh40kQuestStatus.Active)
        {
            var origin = _transform.ToMapCoordinates(Transform(actor).Coordinates);
            var actorGrid = Transform(actor).GridUid;
            foreach (var goal in stage.Objectives)
            {
                if (goal.Type == Wh40kQuestObjectiveType.HaulToPallet && goal.Guidance != Wh40kQuestGuidance.None &&
                    attempt.Progress.GetValueOrDefault(goal.Id) < EffectiveCount(attempt, goal) &&
                    _scenes.TryGetValue((user, attempt.Id), out var scene) &&
                    TryComp<PullerComponent>(actor, out var puller) && puller.Pulling is { } pulled &&
                    scene.Slots.Values.Any(s => s.Entity == pulled && s.Target == goal.Target))
                {
                    if (FindClosestSellPallet(origin) is { } palletUid)
                    {
                        routeTarget = palletUid;
                        var px = Transform(palletUid);
                        var worldPos = _transform.GetWorldPosition(px);
                        return [new Wh40kQuestGuidanceView(attempt.Id, GetNetCoordinates(px.Coordinates),
                            [new Wh40kQuestGuidanceMarker(GetNetEntity(palletUid), null)],
                            new MapCoordinates(worldPos, px.MapID))];
                    }
                }

                if (goal.OffGridWaypoint is { } waypoint && actorGrid != null &&
                    goal.Guidance != Wh40kQuestGuidance.None && attempt.Progress.GetValueOrDefault(goal.Id) < EffectiveCount(attempt, goal) &&
                    FindAnchor(waypoint, actor) is { } boardingAnchor && Transform(boardingAnchor).GridUid == actorGrid)
                {
                    routeTarget = boardingAnchor;
                    return [BuildTargetGuidance(attempt, boardingAnchor, goal.Guidance)];
                }
            }
        }

        return GetGuidance(actor, user, attempt, preferred, out routeTarget) is { } single ? [single] : [];
    }

    private EntityUid? FindClosestSellPallet(MapCoordinates origin)
    {
        EntityUid? best = null;
        var bestDist = float.PositiveInfinity;
        var query = EntityQueryEnumerator<CargoPalletComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var pallet, out var xform))
        {
            if ((pallet.PalletType & BuySellType.Sell) == 0 || xform.MapID != origin.MapId)
                continue;
            var dist = (_transform.GetWorldPosition(xform) - origin.Position).LengthSquared();
            if (dist < bestDist)
            {
                bestDist = dist;
                best = uid;
            }
        }
        return best;
    }

    private Wh40kQuestGuidanceView? BuildSingleObjectiveGuidance(EntityUid actor, NetUserId user,
        Wh40kQuestAttempt attempt, Wh40kQuestObjective goal, string role)
    {
        var origin = _transform.ToMapCoordinates(Transform(actor).Coordinates);
        var key = new ProtoId<Wh40kNpcAnchorPrototype>(role);
        if (_npcAnchors.TryGetAnchor(key, out var npcAnchor) && Transform(npcAnchor).MapID == origin.MapId)
        {
            var target = goal.Guidance == Wh40kQuestGuidance.Exact &&
                         _npcAnchors.TryGetBody(key, out var body) && Transform(body).MapID == origin.MapId
                ? body
                : npcAnchor;
            return BuildTargetGuidance(attempt, target, goal.Guidance);
        }

        if (FindAnchor(role, actor) is { } anchor && Transform(anchor).MapID == origin.MapId)
            return BuildTargetGuidance(attempt, anchor, goal.Guidance);

        return null;
    }

    private Wh40kQuestGuidanceView BuildTargetGuidance(Wh40kQuestAttempt attempt, EntityUid target, Wh40kQuestGuidance guidance)
    {
        var transform = Transform(target);
        List<Wh40kQuestGuidanceMarker> markers = guidance == Wh40kQuestGuidance.Exact ? [new(GetNetEntity(target), null)] : [];
        return new Wh40kQuestGuidanceView(attempt.Id, GetNetCoordinates(transform.Coordinates), markers,
            new MapCoordinates(_transform.GetWorldPosition(transform), transform.MapID));
    }

    private Wh40kQuestGuidanceView? GetGuidance(EntityUid actor, NetUserId user, Wh40kQuestAttempt attempt,
        EntityUid? preferred, out EntityUid? routeTarget)
    {
        routeTarget = null;
        if (!TryStage(attempt, out var quest, out var stage))
            return null;

        var origin = _transform.ToMapCoordinates(Transform(actor).Coordinates);
        var roles = new Dictionary<string, Wh40kQuestGuidance>(StringComparer.Ordinal);
        var markers = new List<Wh40kQuestGuidanceMarker>();
        NetCoordinates? closest = null;
        EntityUid? closestEntity = null;
        MapCoordinates? closestMap = null;
        var closestDistance = float.PositiveInfinity;

        void Consider(EntityUid target, Wh40kQuestGuidance mode, Guid? personalSlot = null)
        {
            if (TerminatingOrDeleted(target) || !TryComp(target, out TransformComponent? xform) || xform.MapID != origin.MapId)
                return;

            var worldPosition = _transform.GetWorldPosition(xform);
            var distance = target == preferred ? -1f : (worldPosition - origin.Position).LengthSquared();
            if (distance < closestDistance)
            {
                closest = GetNetCoordinates(xform.Coordinates);
                closestEntity = target;
                closestMap = new MapCoordinates(worldPosition, xform.MapID);
                closestDistance = distance;
            }

            if (mode != Wh40kQuestGuidance.Exact)
                return;

            var marker = new Wh40kQuestGuidanceMarker(personalSlot == null ? GetNetEntity(target) : null, personalSlot);
            if (!markers.Contains(marker))
                markers.Add(marker);
        }

        if (attempt.Status == Wh40kQuestStatus.ReadyToTurnIn && quest.TurnIn.Guidance != Wh40kQuestGuidance.None)
        {
            IEnumerable<string> receivers = quest.TurnIn.Receivers.Count == 0 ? [quest.Issuer] : quest.TurnIn.Receivers;
            foreach (var role in receivers)
            {
                roles[role] = quest.TurnIn.Guidance;
                var key = new ProtoId<Wh40kNpcAnchorPrototype>(role);
                if (!_npcAnchors.TryGetAnchor(key, out var anchor) || Transform(anchor).MapID != origin.MapId)
                    continue;

                if (quest.TurnIn.Guidance == Wh40kQuestGuidance.Exact &&
                    _npcAnchors.TryGetBody(key, out var body) && Transform(body).MapID == origin.MapId)
                    Consider(body, Wh40kQuestGuidance.Exact);
                else
                    Consider(anchor, Wh40kQuestGuidance.Area);
            }
        }
        else if (attempt.Status == Wh40kQuestStatus.Active)
        {
            foreach (var goal in stage.Objectives)
            {
                if (goal.Target is not { } role || goal.Guidance == Wh40kQuestGuidance.None ||
                    attempt.Progress.GetValueOrDefault(goal.Id) >= EffectiveCount(attempt, goal))
                    continue;
                if (goal.Type == Wh40kQuestObjectiveType.Capture && goal.CaptureDestination is { } destination &&
                    IsCaptureReadyForDropoff(actor, user, attempt, goal))
                    role = destination;
                if (goal.Guidance == Wh40kQuestGuidance.Exact || !roles.ContainsKey(role))
                    roles[role] = goal.Guidance;
            }

            if (_scenes.TryGetValue((user, attempt.Id), out var scene))
            {
                foreach (var slot in scene.Slots.Values)
                {
                    if (!roles.TryGetValue(slot.Target, out var mode))
                        continue;

                    if (mode == Wh40kQuestGuidance.Area)
                        Consider(slot.Anchor, mode);
                    else if (slot.Entity is { } entity)
                        Consider(entity, mode);
                    else if (slot.Visibility == Wh40kQuestVisibility.OwnerOnly)
                        Consider(slot.Anchor, mode, slot.Id);
                }
            }

            // Fallback guidance to anchor group before spawn materializes (e.g. distant bandit hideout).
            foreach (var goal in stage.Objectives)
            {
                if (goal.Target is not { } gTarget || goal.Guidance == Wh40kQuestGuidance.None ||
                    attempt.Progress.GetValueOrDefault(goal.Id) >= EffectiveCount(attempt, goal) ||
                    !roles.TryGetValue(gTarget, out var mode))
                    continue;

                if (stage.Spawns.Find(s => s.Target == gTarget) is not { } spawn)
                    continue;

                var hasSceneSlot = _scenes.TryGetValue((user, attempt.Id), out var sc) &&
                    sc.Slots.Values.Any(s => s.Target == gTarget);
                if (hasSceneSlot)
                    continue;

                foreach (var anchor in FindGroup(spawn.AnchorGroup, actor, mapWide: true))
                    Consider(anchor, mode);
            }
        }

        if (roles.Count > 0)
        {
            foreach (var (role, mode) in roles)
            {
                var key = new ProtoId<Wh40kNpcAnchorPrototype>(role);
                if (!_npcAnchors.TryGetAnchor(key, out var npcAnchor) || Transform(npcAnchor).MapID != origin.MapId)
                    continue;

                if (mode == Wh40kQuestGuidance.Exact &&
                    _npcAnchors.TryGetBody(key, out var body) && Transform(body).MapID == origin.MapId)
                    Consider(body, Wh40kQuestGuidance.Exact);
                else
                    Consider(npcAnchor, Wh40kQuestGuidance.Area);
            }

            var query = EntityQueryEnumerator<Wh40kQuestAnchorComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out var anchor, out var transform))
            {
                if (transform.MapID == origin.MapId && roles.TryGetValue(anchor.Id, out var mode))
                    Consider(uid, mode);
            }
        }

        routeTarget = closestEntity;
        return closest is { } coordinates ? new Wh40kQuestGuidanceView(attempt.Id, coordinates, markers, closestMap) : null;
    }

    private async Task<bool> MaterializeAsync(NetUserId user, EntityUid actor, QuestAccount account, Guid id)
    {
        var attempt = account.State!.Attempts.Find(value => value.Id == id && value.Status == Wh40kQuestStatus.Active);
        if (attempt == null || !TryActor(user, out var session, out var currentActor) || currentActor != actor ||
            !TryStage(attempt, out var quest, out var stage) || !CanMaterialize(stage))
            return false;

        var scene = Scene(user, id, stage.Id);
        var anchors = new Dictionary<string, string>(attempt.Anchors);
        var spawnPlans = new List<(Wh40kQuestSpawn Spawn, string Key, EntityUid Anchor, TileRef? Floor)>();
        var occupied = scene.Slots.Values.Where(slot => slot.Floor.HasValue).Select(slot => slot.Floor!.Value).ToHashSet();
        foreach (var spawn in stage.Spawns)
        {
            if (!spawn.SupportSpawn && stage.Objectives.Any(goal => goal.Target == spawn.Target && attempt.Progress.GetValueOrDefault(goal.Id) >= EffectiveCount(attempt, goal)))
                continue;

            var hostile = IsCombatSpawn(stage, spawn);
            var candidates = FindGroup(spawn.AnchorGroup, actor, mapWide: !hostile && spawn.Visibility == Wh40kQuestVisibility.OwnerOnly);
            for (var index = 0; index < spawn.Count; index++)
            {
                var key = $"{spawn.Id}:{index}";
                if (SlotDone(attempt, stage, spawn.Target, key) || scene.Slots.ContainsKey(key))
                    continue;


                var used = scene.Slots.Values.Select(value => value.Anchor).Concat(spawnPlans.Select(value => value.Anchor));
                var eligible = candidates.Where(candidate => !used.Contains(candidate) &&
                    CanUseSpawnAnchor(spawn, candidate, hostile));
                foreach (var anchor in eligible.OrderByDescending(candidate =>
                             Comp<Wh40kQuestAnchorComponent>(candidate).Id == anchors.GetValueOrDefault(key)))
                {
                    var floor = spawn.ScatterOnFloor ? FindClearQuestFloor(anchor, occupied) : null;
                    if (spawn.ScatterOnFloor && floor == null)
                        continue;

                    anchors[key] = Comp<Wh40kQuestAnchorComponent>(anchor).Id;
                    spawnPlans.Add((spawn, key, anchor, floor));
                    if (floor is { } reserved)
                        occupied.Add(reserved);
                    break;
                }

                if (spawnPlans.Count == 0 || spawnPlans[^1].Key != key)
                    return false;
            }
        }

        if (anchors.Any(pair => attempt.Anchors.GetValueOrDefault(pair.Key) != pair.Value))
        {
            attempt = attempt with { Anchors = anchors };
            if (!await WriteAsync(user, account, attempt) || !TryActor(user, out session, out currentActor) ||
                currentActor != actor || !_scenes.TryGetValue((user, id), out var currentScene) || scene != currentScene)
                return false;
        }
        var spawnedOk = await RunOnMainThreadAsync(() =>
        {
            if (!TryActor(user, out var mSession, out var mActor) || mActor != actor ||
                !_scenes.TryGetValue((user, id), out var mScene) || mScene != scene)
                return false;

            foreach (var (spawn, key, anchor, floor) in spawnPlans)
            {
                var hostile = IsCombatSpawn(stage, spawn);
                if (TerminatingOrDeleted(anchor) || Transform(anchor).MapID != Transform(mActor).MapID ||
                    !CanUseSpawnAnchor(spawn, anchor, hostile))
                    return false;

                var index = int.TryParse(key.AsSpan(key.LastIndexOf(':') + 1), out var parsedIdx) ? parsedIdx : 0;
                var slotPrototype = spawn.Prototypes.Count > 0
                    ? spawn.Prototypes[Math.Abs(index) % spawn.Prototypes.Count]
                    : spawn.Prototype;
                var slot = new QuestSlot(Guid.NewGuid(), key, spawn.Target, anchor, slotPrototype.Id, spawn.Visibility,
                    spawn.Outline)
                {
                    OwnerUser = user,
                    Floor = floor,
                };
                if (spawn.Visibility == Wh40kQuestVisibility.Shared || spawn.ServerEntity)
                {
                    var anchorCoords = floor is { } tile ? _questTurf.GetTileCenter(tile) : Transform(anchor).Coordinates;
                    var anchorRot = Transform(anchor).LocalRotation;
                    if (floor != null)
                        anchorRot += Angle.FromDegrees(_questRandom.NextFloat(-180f, 180f));
                    EntityUid? hiddenEntity = null;
                    if (spawn.HideRealPrototype is { } hideProto)
                        hiddenEntity = FindRealEntityNear(anchorCoords, hideProto.Id, 0.65f);
                    if (hiddenEntity == null)
                    {
                        foreach (var hp in spawn.HideRealPrototypes)
                        {
                            hiddenEntity = FindRealEntityNear(anchorCoords, hp.Id, 0.65f);
                            if (hiddenEntity != null)
                                break;
                        }
                    }
                    if (hiddenEntity is { } toHide)
                    {
                        slot.HiddenRealEntity = toHide;
                        if (spawn.Visibility == Wh40kQuestVisibility.OwnerOnly)
                            RaiseNetworkEvent(new Wh40kPrivateSceneHideEntityEvent(GetNetEntity(toHide), true), mSession);
                    }

                    if (spawn.CompanionFurniture is { } companionProto)
                    {
                        var furniture = SpawnAttachedTo(companionProto, anchorCoords, rotation: anchorRot);
                        slot.CompanionEntity = furniture;
                        var furnitureOwner = EnsureComp<Wh40kQuestSpawnedComponent>(furniture);
                        furnitureOwner.User = user;
                        furnitureOwner.Attempt = id;
                        furnitureOwner.Slot = slot.Id;
                        furnitureOwner.Private = spawn.Visibility == Wh40kQuestVisibility.OwnerOnly;
                        EnsureComp<NoPersistentInventoryComponent>(furniture);
                        if (furnitureOwner.Private)
                        {
                            SetPrivateVisibility(furniture);
                            UpdatePrivateVisibility(mActor, mSession, furniture);
                        }
                    }

                    var entity = SpawnAttachedTo(slotPrototype, anchorCoords, rotation: anchorRot);
                    var valid = hostile ? _contentAudit.TryPrepareHostile(entity, out _) : _contentAudit.TryValidateEntity(entity, out _);
                    if (!valid)
                    {
                        QueueDel(entity);
                        if (slot.CompanionEntity is { } badFurniture)
                            QueueDel(badFurniture);
                        if (slot.HiddenRealEntity is { } unhide)
                            RaiseNetworkEvent(new Wh40kPrivateSceneHideEntityEvent(GetNetEntity(unhide), false), mSession);
                        return false;
                    }
                    slot.Entity = entity;
                    var owner = EnsureComp<Wh40kQuestSpawnedComponent>(entity);
                    owner.User = user;
                    owner.Attempt = id;
                    owner.Slot = slot.Id;
                    owner.Private = spawn.Visibility == Wh40kQuestVisibility.OwnerOnly;
                    if (TryComp<Wh40kQuestPatientComponent>(entity, out var patient))
                        PreparePatient(entity, patient);
                    if (TryComp<Wh40kQuestSurgeryPatientComponent>(entity, out var surgery))
                        PrepareSurgeryPatient(entity, surgery, user, id, mSession);
                    if (owner.Private && TryComp<Content.Server.Chemistry.Components.ReagentDispenserComponent>(entity, out var dispenser))
                    {
                        var itemSlots = EntityManager.System<Content.Shared.Containers.ItemSlots.ItemSlotsSystem>();
                        if (dispenser.PackPrototypeId is { } packId &&
                            _prototypes.TryIndex<Content.Shared.Chemistry.Dispenser.ReagentDispenserInventoryPrototype>(packId, out var packProto))
                        {
                            for (var i = 0; i < packProto.Inventory.Count && i < dispenser.StorageSlots.Count; i++)
                            {
                                var s = dispenser.StorageSlots[i];
                                if (s.Item != null || s.ContainerSlot == null)
                                    continue;
                                var jug = SpawnAttachedTo(packProto.Inventory[i], Transform(entity).Coordinates);
                                if (!_containers.Insert(jug, s.ContainerSlot))
                                    QueueDel(jug);
                            }
                        }
                        foreach (var s in dispenser.StorageSlots)
                            itemSlots.SetLock(entity, s, true);
                        MarkUtilityChildren(entity, user, id, mSession);
                    }
                    if (slot.CompanionEntity is { } strapTarget)
                        _questBuckle.TryBuckle(entity, entity, strapTarget);
                    if (owner.Private)
                    {
                        SetPrivateVisibility(entity);
                        if (hostile)
                        {
                            PreparePrivateCombatTarget(entity, mActor,
                                pacified: string.Equals(attempt.PacifiedStage, stage.Id, StringComparison.Ordinal));
                            UpdatePrivateVisibility(mActor, mSession, entity);
                        }
                        else if (patient != null || surgery != null)
                        {
                            UpdatePrivateVisibility(mActor, mSession, entity);
                        }
                    }
                    if (HasComp<ItemComponent>(entity))
                        EnsureComp<Wh40kQuestItemComponent>(entity);
                    if (stage.Objectives.Any(goal => goal.Target == spawn.Target && goal.Type == Wh40kQuestObjectiveType.CollectTrash))
                        EnsureComp<Wh40kQuestCollectableTrashComponent>(entity);
                    EnsureComp<NoPersistentInventoryComponent>(entity);
                    if (hostile || patient != null)
                        EntityManager.System<KillTrackingSystem>().TrackDeath(entity);
                }
                scene.Slots.Add(key, slot);
            }
            return true;
        });
        if (!spawnedOk)
            return false;

        if (quest.Timer is { } timer && attempt.Deadline == null &&
            (timer.StartAtStage == stage.Id || timer.StartAtStage == null && stage == quest.Stages[0]))
            return await WriteAsync(user, account, attempt with
            {
                Deadline = DateTime.UtcNow.AddSeconds(timer.DurationSeconds),
                LastServerEpoch = _persistentInventory.ServerEpoch.Value,
            });
        return true;
    }

    private TileRef? FindClearQuestFloor(EntityUid anchor, HashSet<TileRef> occupied)
    {
        var transform = Transform(anchor);
        if (transform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var map) ||
            !_maps.TryGetTileRef(grid, map, transform.Coordinates, out var origin))
            return null;

        for (var radius = 0; radius <= 2; radius++)
        {
            for (var x = -radius; x <= radius; x++)
            {
                for (var y = -radius; y <= radius; y++)
                {
                    if (Math.Max(Math.Abs(x), Math.Abs(y)) != radius ||
                        !_maps.TryGetTileRef(grid, map, origin.GridIndices + new Vector2i(x, y), out var tile) ||
                        tile.Tile.IsEmpty || _questTurf.IsSpace(tile) || occupied.Contains(tile) ||
                        _questTurf.IsTileBlocked(tile, CollisionGroup.MobMask) || HasQuestFloorFixture(grid, map, tile))
                        continue;

                    return tile;
                }
            }
        }

        return null;
    }

    private bool HasQuestFloorFixture(EntityUid grid, MapGridComponent map, TileRef tile)
    {
        // Vents and drains occupy the floor sprite even though they don't block movement.
        var fixtures = _maps.GetAnchoredEntities(grid, map, tile.GridIndices);
        while (fixtures.MoveNext(out var fixture))
        {
            if (HasComp<GasVentPumpComponent>(fixture.Value) ||
                HasComp<GasVentScrubberComponent>(fixture.Value) ||
                HasComp<GasPassiveVentComponent>(fixture.Value) ||
                HasComp<DrainComponent>(fixture.Value))
                return true;
        }

        return false;
    }

    private void OnAnchorInteract(EntityUid uid, Wh40kQuestAnchorComponent anchor, InteractHandEvent args)
    {
        if (!args.Handled && TryBeginInteraction(args.User, anchor.Id, uid, null))
            args.Handled = true;
    }

    private void OnSpawnInteract(EntityUid uid, Wh40kQuestSpawnedComponent spawned, InteractHandEvent args)
    {
        if (!args.Handled && TrySlot(spawned.User, spawned.Attempt, spawned.Slot, out var slot) &&
            slot.Entity == uid && (TryBeginInteraction(args.User, slot.Target, uid, slot) || HasComp<PoweredLightComponent>(uid)))
            args.Handled = true;
    }

    private void OnQuestFixtureInteractUsing(EntityUid uid, Wh40kQuestSpawnedComponent spawned, InteractUsingEvent args)
    {
        if (HasComp<PoweredLightComponent>(uid))
            args.Handled = true;
    }

    private void OnPersonalInteract(Wh40kQuestTargetClickEvent args, EntitySessionEventArgs session)
    {
        var user = session.SenderSession.UserId;
        if (!TryActor(user, out _, out var actor))
            return;
        foreach (var ((owner, _), scene) in _scenes)
        {
            if (owner != user)
                continue;
            var slot = scene.Slots.Values.FirstOrDefault(value => value.Id == args.Id &&
                value.Visibility == Wh40kQuestVisibility.OwnerOnly && value.Entity == null);
            if (slot != null && !TerminatingOrDeleted(slot.Anchor))
            {
                TryBeginInteraction(actor, slot.Target, null, slot);
                return;
            }
        }
    }

    private bool TryBeginInteraction(EntityUid actor, string role, EntityUid? target, QuestSlot? slot, EntityUid? tool = null)
    {
        if (!_players.TryGetSessionByEntity(actor, out var session) || !TryActor(session.UserId, out _, out var body) || body != actor ||
            !_accounts.TryGetValue(session.UserId, out var account) || account.State == null ||
            (target ?? slot?.Anchor) is not { } entity || !_interaction.InRangeUnobstructed(actor, entity, range: 2f) ||
            slot?.PendingObjective != null || _work.Values.Any(value => value.Actor == actor))
            return false;

        foreach (var attempt in account.State.Attempts)
        {
            if (attempt.Status != Wh40kQuestStatus.Active || IsExpired(attempt) || !TryStage(attempt, out var quest, out var stage) ||
                !_scenes.TryGetValue((session.UserId, attempt.Id), out var scene) ||
                slot != null && !scene.Slots.ContainsValue(slot) || !SceneReady(attempt, stage, scene) ||
                quest.Timer is { } timer && (timer.StartAtStage == null || timer.StartAtStage == stage.Id) && attempt.Deadline == null)
                continue;

            var goal = stage.Objectives.FirstOrDefault(value => value.Type == Wh40kQuestObjectiveType.Interact &&
                value.Target == role && attempt.Progress.GetValueOrDefault(value.Id) < EffectiveCount(attempt, value) &&
                (slot != null || stage.Spawns.All(spawn => spawn.Target != role)));
            if (goal == null)
                continue;
            if (!CanUseLoan(actor, scene, goal.RequiredLoan, tool))
            {
                if (goal.RequiredLoan != null && scene.Loans.ContainsKey(goal.RequiredLoan))
                {
                    _questPopup.PopupEntity(_questCulture.GetPlayerString(actor, "wh40k-quest-need-tool-in-hand"),
                        entity, actor, Content.Shared.Popups.PopupType.Small);
                }
                continue;
            }

            var key = $"{stage.Id}:{goal.Id}:{slot?.Key ?? role}";
            if (attempt.Credits.Contains(key))
                continue;

            if (goal.RequiredLoan is { } loanId)
                tool = scene.Loans.GetValueOrDefault(loanId);
            var work = new QuestWork(session.UserId, actor, attempt.Id, stage.Id, goal.Id, key, slot?.Id, target);
            if (goal.DurationSeconds <= 0)
            {
                _ = FinishWorkAsync(work);
                return true;
            }

            var workId = Guid.NewGuid();
            _work.Add(workId, work);
            if (_doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, actor, goal.DurationSeconds,
                new Wh40kQuestWorkEvent { WorkId = workId }, tool, target) { Broadcast = true, BreakOnMove = true, BreakOnDamage = true, NeedHand = true }))
                return true;

            _work.Remove(workId);
        }
        return false;
    }

    private void OnWorkFinished(Wh40kQuestWorkEvent args)
    {
        if (_work.Remove(args.WorkId, out var work) && !args.Cancelled && args.User == work.Actor)
            _ = FinishWorkAsync(work);
    }

    private Task<bool> FinishWorkAsync(QuestWork work)
    {
        return RunAsync(work.User, async account =>
        {
            if (!TryActor(work.User, out var session, out var body) || body != work.Actor ||
                !_scenes.TryGetValue((work.User, work.Attempt), out var scene) || scene.Stage != work.Stage)
                return false;

            QuestSlot? slot = null;
            if (work.Slot is { } id && !TrySlot(work.User, work.Attempt, id, out slot))
                return false;
            var target = work.Target ?? slot?.Anchor;
            if (target is not { } entity || TerminatingOrDeleted(entity) ||
                !_interaction.InRangeUnobstructed(body, entity, range: 2f))
                return false;

            var attempt = account.State!.Attempts.Find(value => value.Id == work.Attempt);
            var goal = attempt != null && TryStage(attempt, out _, out var stage)
                ? stage.Objectives.Find(value => value.Id == work.Objective)
                : null;
            if (attempt == null || goal == null || !CanUseLoan(body, scene, goal.RequiredLoan))
                return false;
            var interactionCoordinates = Transform(entity).Coordinates;
            var repairedLight = false;
            if (goal.RequiredLoan is { } loan && scene.Loans.TryGetValue(loan, out var tool))
            {
                if (TryComp<SprayComponent>(tool, out var spray))
                {
                    if (!_questSpray.TrySprayOnSurface((tool, spray), body, _transform.GetMapCoordinates(entity), session))
                        return false;
                    if (slot != null)
                        slot.PendingObjective = goal.Id;
                }
                if (HasComp<LightReplacerComponent>(tool))
                {
                    if (!TryRepairQuestLight(tool, entity, body))
                        return false;
                    repairedLight = true;
                    if (slot != null)
                        slot.PendingObjective = goal.Id;
                }
            }
            if (!await CreditAsync(work.User, account, attempt, goal, work.Credit))
                return false;
            if (goal.InteractionSound is { } sound && !TerminatingOrDeleted(body))
                _audio.PlayStatic(sound, body, interactionCoordinates);

            if (slot != null)
            {
                var hadHidden = slot.HiddenRealEntity != null;
                RemoveSlot(scene, slot);
                if (hadHidden && !repairedLight && TryActor(work.User, out var fxSession, out _))
                    _audio.PlayGlobal("/Audio/Effects/Cargo/ping.ogg", fxSession);
                if (account.State.Attempts.Find(value => value.Id == work.Attempt && value.Status == Wh40kQuestStatus.Active) is { } updated &&
                    updated.Progress.GetValueOrDefault(goal.Id) >= EffectiveCount(updated, goal))
                {
                    foreach (var spare in scene.Slots.Values.Where(s => s.Target == slot.Target).ToArray())
                        RemoveSlot(scene, spare);
                }
            }
            return true;
        });
    }


    private void OnKill(ref KillReportedEvent args)
    {
        if (args.Suicide && !HasComp<Wh40kQuestPrivateCombatComponent>(args.Entity) &&
            !HasComp<Wh40kQuestPatientComponent>(args.Entity))
            return;

        HandleDailyMonsterKillFromReport(ref args);

        var primary = (args.Primary as KillPlayerSource)?.PlayerId;
        var assist = (args.Assist as KillPlayerSource)?.PlayerId;
        if (TryComp<Wh40kQuestSpawnedComponent>(args.Entity, out var owned) &&
            TrySlot(owned.User, owned.Attempt, owned.Slot, out var slot))
        {
            var eligible = !args.Suicide && (primary == owned.User || assist == owned.User);
            _ = RecordSpawnKillAsync(owned.User, owned.Attempt, slot, eligible);
            return;
        }

        if (MetaData(args.Entity).EntityPrototype is not { } prototype)
            return;

        var death = $"{_worldEpoch:N}:{args.Entity}";
        if (primary is { } killer)
            RecordExistingKill(killer, prototype.ID, death);
        if (assist is { } helper && helper != primary)
            RecordExistingKill(helper, prototype.ID, death);
    }

    private void RecordExistingKill(NetUserId user, string prototype, string death)
    {
        _ = RunAsync(user, async account =>
        {
            foreach (var attempt in account.State!.Attempts.ToArray())
            {
                if (!TryStage(attempt, out _, out var stage) ||
                    stage.Objectives.FirstOrDefault(goal => goal.Type == Wh40kQuestObjectiveType.Defeat &&
                        goal.Prototype?.Id == prototype && goal.Target == null) is not { } objective)
                    continue;

                await CreditAsync(user, account, attempt, objective, $"{stage.Id}:{objective.Id}:{death}");
            }
            return true;
        });
    }

    private Task<bool> RecordSpawnKillAsync(NetUserId user, Guid id, QuestSlot slot, bool eligible)
    {
        return RunAsync(user, async account =>
        {
            var attempt = account.State!.Attempts.Find(value => value.Id == id && value.Status == Wh40kQuestStatus.Active);
            if (attempt == null || !TryStage(attempt, out var quest, out var stage) ||
                !_scenes.TryGetValue((user, id), out var scene) || scene.Slots.GetValueOrDefault(slot.Key) != slot)
                return false;

            var goal = stage.Objectives.Find(objective => objective.Type == Wh40kQuestObjectiveType.Defeat &&
                objective.Target == slot.Target);
            if (eligible && goal != null)
            {
                if (!await CreditAsync(user, account, attempt, goal, $"{stage.Id}:{goal.Id}:{slot.Key}"))
                    return false;
                RemoveSlot(scene, slot);
                return true;
            }

            return await ReplaceLostSlotAsync(user, account, attempt, quest, scene, slot);
        });
    }

    private async Task<bool> ReplaceLostSlotAsync(NetUserId user, QuestAccount account, Wh40kQuestAttempt attempt,
        Wh40kQuestPrototype quest, QuestScene scene, QuestSlot slot)
    {
        var failure = quest.FailOn.Find(value => value.Type == Wh40kQuestFailureType.TargetLost && value.Target == slot.Target);
        var replacements = attempt.Replacements.GetValueOrDefault(slot.Target);
        if (failure != null && replacements >= failure.ReplacementLimit)
            return await FailAsync(user, account, attempt, failure, "target-lost");

        if (failure != null && !await WriteAsync(user, account, attempt with
            { Replacements = new Dictionary<string, int>(attempt.Replacements) { [slot.Target] = replacements + 1 } }))
            return false;

        RemoveSlot(scene, slot);
        return true;
    }

    private Task<bool> CreditReachedAreaAsync(NetUserId user, EntityUid actor, QuestAccount account, Guid id,
        string stageId, string objectiveId, string key)
    {
        var attempt = account.State!.Attempts.Find(value => value.Id == id && value.StageId == stageId);
        if (attempt == null || !TryActor(user, out _, out var currentActor) || currentActor != actor ||
            !TryStage(attempt, out _, out var stage) ||
            stage.Objectives.Find(goal => goal.Id == objectiveId) is not { Target: { } target } objective ||
            FindAnchor(target, actor) is not { } anchor ||
            !Within(actor, Transform(anchor).Coordinates, Comp<Wh40kQuestAnchorComponent>(anchor).Radius))
            return Task.FromResult(false);

        return CreditAsync(user, account, attempt, objective, key);
    }

    private EntityUid? FindAnchor(string id, EntityUid actor)
    {
        var query = EntityQueryEnumerator<Wh40kQuestAnchorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var anchor, out var transform))
        {
            if (anchor.Id == id && transform.MapID == Transform(actor).MapID)
                return uid;
        }
        return null;
    }

    private void OnDialogueStarted(DialogueStartedEvent args)
    {
        if (_operations.IsStopping || !_accounts.TryGetValue(args.UserId, out var account) || account.State == null)
            return;

        if (!TryActor(args.UserId, out _, out var actor) || actor != args.Initiator || TerminatingOrDeleted(args.Target))
            return;

        foreach (var attempt in account.State.Attempts.Where(value => value.Status == Wh40kQuestStatus.Active).ToArray())
        {
            if (!TryStage(attempt, out _, out var stage))
                continue;

            var goal = stage.Objectives.FirstOrDefault(objective =>
                objective.Type == Wh40kQuestObjectiveType.TalkTo &&
                !string.IsNullOrWhiteSpace(objective.Target) &&
                attempt.Progress.GetValueOrDefault(objective.Id) < EffectiveCount(attempt, objective) &&
                MatchesNpc(args.Target, objective.Target));
            if (goal == null)
                continue;

            var key = $"{stage.Id}:{goal.Id}:talk";
            var operation = RunAsync(args.UserId, current => CreditTalkObjectiveAsync(args.UserId, args.Initiator, args.Target, current, attempt.Id, stage.Id, goal.Id, key));
            _operations.TrackWork(operation);
        }
    }

    private async Task<bool> CreditTalkObjectiveAsync(NetUserId user, EntityUid actor, EntityUid npc,
        QuestAccount account, Guid id, string stageId, string objectiveId, string key)
    {
        if (TerminatingOrDeleted(npc) || !TryActor(user, out var session, out var currentActor) || currentActor != actor ||
            account.State!.Attempts.Find(value => value.Id == id && value.Status == Wh40kQuestStatus.Active && value.StageId == stageId) is not { } attempt ||
            !TryStage(attempt, out _, out var stage) ||
            stage.Objectives.Find(value => value.Id == objectiveId && value.Type == Wh40kQuestObjectiveType.TalkTo) is not { } objective ||
            string.IsNullOrWhiteSpace(objective.Target) || !MatchesNpc(npc, objective.Target))
            return false;

        if (!await CreditAsync(user, account, attempt, objective, key))
            return false;

        UpdateWorld(user, session, currentActor, account);
        UpdateNpcMarkers(user, session, currentActor, account);
        return true;
    }

    private List<EntityUid> FindGroup(string group, EntityUid actor, bool mapWide = false)
    {
        var matches = new List<EntityUid>();
        var map = Transform(actor).MapID;
        var query = EntityQueryEnumerator<Wh40kQuestAnchorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var anchor, out var transform))
        {
            if (anchor.Group == group && transform.MapID == map && (mapWide || Within(actor, transform.Coordinates, 24f)))
                matches.Add(uid);
        }
        matches.Sort((left, right) => StringComparer.Ordinal.Compare(Comp<Wh40kQuestAnchorComponent>(left).Id,
            Comp<Wh40kQuestAnchorComponent>(right).Id));
        return matches;
    }

    private static bool IsCombatSpawn(Wh40kQuestStage stage, Wh40kQuestSpawn spawn)
        => stage.Objectives.Any(goal => goal.Target == spawn.Target &&
            goal.Type is Wh40kQuestObjectiveType.Defeat or Wh40kQuestObjectiveType.Capture);

    private bool CanUseSpawnAnchor(Wh40kQuestSpawn spawn, EntityUid anchor, bool hostile)
    {
        if (spawn.Visibility == Wh40kQuestVisibility.OwnerOnly && !hostile)
            return true;

        if (spawn.Visibility == Wh40kQuestVisibility.OwnerOnly && spawn.ServerEntity &&
            _prototypes.TryIndex(spawn.Prototype, out var spawnProto) &&
            spawnProto.TryGetComponent<Wh40kQuestPrivateCombatComponent>(out var combat, EntityManager.ComponentFactory) &&
            combat.AllowSafeZone)
            return true;

        var component = Comp<Wh40kQuestAnchorComponent>(anchor);
        var transform = Transform(anchor);
        var point = _transform.ToMapCoordinates(transform.Coordinates);
        return component.System is { } system &&
            (spawn.Visibility == Wh40kQuestVisibility.OwnerOnly || !_scenes.Values.Any(scene =>
                scene.Slots.Values.Any(slot => slot.Anchor == anchor && slot.Visibility == Wh40kQuestVisibility.Shared))) &&
            _safety.TryValidate(new KoronusActivityTarget(system, point.MapId, point.Position, transform.GridUid), out _);
    }

    private bool Within(EntityUid actor, EntityCoordinates coordinates, float radius)
    {
        var origin = _transform.ToMapCoordinates(Transform(actor).Coordinates);
        var target = _transform.ToMapCoordinates(coordinates);
        return radius > 0 && origin.MapId == target.MapId && (origin.Position - target.Position).LengthSquared() <= radius * radius;
    }

    private QuestScene Scene(NetUserId user, Guid id, string stage)
    {
        if (_scenes.TryGetValue((user, id), out var scene) && scene.Stage == stage)
            return scene;
        ClearWorld(user, id, keepAttemptLoans: true);
        if (_scenes.TryGetValue((user, id), out scene))
        {
            scene.Stage = stage;
            return scene;
        }
        _scenes.Add((user, id), scene = new QuestScene(stage));
        return scene;
    }

    private bool TrySlot(NetUserId user, Guid attempt, Guid id, [NotNullWhen(true)] out QuestSlot? slot)
    {
        slot = _scenes.TryGetValue((user, attempt), out var scene) ? scene.Slots.Values.FirstOrDefault(value => value.Id == id) : null;
        return slot != null;
    }

    private static bool SlotDone(Wh40kQuestAttempt attempt, Wh40kQuestStage stage, string target, string key)
        => stage.Objectives.Any(goal => goal.Target == target && attempt.Credits.Contains($"{stage.Id}:{goal.Id}:{key}"));

    private static bool SceneReady(Wh40kQuestAttempt attempt, Wh40kQuestStage stage, QuestScene scene)
        => stage.Spawns.All(spawn =>
            (spawn.SupportSpawn
                ? stage.Objectives.All(goal => attempt.Progress.GetValueOrDefault(goal.Id) >= EffectiveCount(attempt, goal))
                : stage.Objectives.Any(goal => goal.Target == spawn.Target && attempt.Progress.GetValueOrDefault(goal.Id) >= EffectiveCount(attempt, goal))) ||
            Enumerable.Range(0, spawn.Count).All(index =>
                scene.Slots.ContainsKey($"{spawn.Id}:{index}") || SlotDone(attempt, stage, spawn.Target, $"{spawn.Id}:{index}")));

    private EntityUid? FindRealEntityNear(EntityCoordinates coords, string prototypeId, float radius)
    {
        var mapCoords = _transform.ToMapCoordinates(coords);
        if (mapCoords.MapId == MapId.Nullspace)
            return null;

        var query = EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var meta, out var xform))
        {
            if (xform.MapID != mapCoords.MapId || meta.EntityPrototype?.ID != prototypeId)
                continue;
            if (HasComp<Wh40kQuestSpawnedComponent>(uid))
                continue;
            if ((_transform.GetWorldPosition(xform) - mapCoords.Position).LengthSquared() <= radius * radius)
                return uid;
        }
        return null;
    }

    private bool HasReagentInInventory(EntityUid actor, string reagentId, FixedPoint2 requiredAmount)
    {
        var total = FixedPoint2.Zero;
        var visited = new HashSet<EntityUid>();

        void Scan(EntityUid entity)
        {
            if (TerminatingOrDeleted(entity) || !visited.Add(entity))
                return;

            if (TryComp<SolutionContainerManagerComponent>(entity, out var solManager))
            {
                foreach (var (_, solEntity) in _solutions.EnumerateSolutions((entity, solManager)))
                    total += solEntity.Comp.Solution.GetTotalPrototypeQuantity(reagentId);
            }

            if (TryComp<ContainerManagerComponent>(entity, out var containers))
            {
                foreach (var container in containers.Containers.Values)
                {
                    foreach (var child in container.ContainedEntities)
                        Scan(child);
                }
            }
        }

        foreach (var held in _hands.EnumerateHeld(actor))
            Scan(held);

        if (_inventory.TryGetSlotEntity(actor, "pocket1", out var p1))
            Scan(p1.Value);
        if (_inventory.TryGetSlotEntity(actor, "pocket2", out var p2))
            Scan(p2.Value);
        if (_inventory.TryGetSlotEntity(actor, "back", out var back))
            Scan(back.Value);
        if (_inventory.TryGetSlotEntity(actor, "belt", out var belt))
            Scan(belt.Value);

        return total >= requiredAmount;
    }

    private void RemoveSlot(QuestScene scene, QuestSlot slot)
    {
        if (!scene.Slots.Remove(slot.Key))
            return;
        if (slot.HiddenRealEntity is { } hidden && !TerminatingOrDeleted(hidden) &&
            slot.Visibility == Wh40kQuestVisibility.OwnerOnly &&
            slot.OwnerUser is { } ownerUser && _players.TryGetSessionById(ownerUser, out var hSession))
        {
            RaiseNetworkEvent(new Wh40kPrivateSceneHideEntityEvent(GetNetEntity(hidden), false), hSession);
        }
        if (slot.CompanionEntity is { } companion && !TerminatingOrDeleted(companion))
        {
            if (TryComp<Wh40kQuestSpawnedComponent>(companion, out var cOwner) && cOwner.Private &&
                _players.TryGetSessionById(cOwner.User, out var cSession))
                SetPrivateForceSend(companion, cSession, false);
            QueueDel(companion);
        }
        if (slot.Entity is not { } entity || TerminatingOrDeleted(entity))
            return;
        if (slot.Collected)
        {
            scene.CollectedTrash.Add(entity);
            return;
        }
        if (TryComp<Wh40kQuestSpawnedComponent>(entity, out var ownership) && ownership.Slot == slot.Id)
        {
            if (HasComp<Wh40kQuestPrivateCombatComponent>(entity))
                ReleasePrivateCombatTarget(entity);
            if (ownership.Private && _players.TryGetSessionById(ownership.User, out var session))
                SetPrivateForceSend(entity, session, false);
            QueueDel(entity);
        }
    }

    private void ClearWorld(NetUserId? user = null, Guid? attempt = null, ICommonSession? suspendedSession = null,
        bool keepAttemptLoans = false)
    {
        if (user is { } routeOwner)
        {
            if (_accounts.TryGetValue(routeOwner, out var account) && (attempt == null || account.Route?.Attempt == attempt))
                Wh40kQuestRouteSystem.Reset(ref account.Route);
        }
        else
        {
            foreach (var account in _accounts.Values)
                Wh40kQuestRouteSystem.Reset(ref account.Route);
        }

        foreach (var (key, scene) in _scenes.ToArray())
        {
            if (user != null && key.User != user || attempt != null && key.Attempt != attempt)
                continue;
            foreach (var slot in scene.Slots.Values.ToArray())
            {
                if (suspendedSession != null && !slot.Collected && slot.Visibility == Wh40kQuestVisibility.OwnerOnly &&
                    slot.Entity is { } entity && !HasComp<Wh40kQuestPrivateCombatComponent>(entity))
                {
                    SetPrivateForceSend(entity, suspendedSession, false);
                    continue;
                }

                RemoveSlot(scene, slot);
            }
            foreach (var trash in scene.CollectedTrash)
            {
                if (_players.TryGetSessionById(key.User, out var trashSession) && !TerminatingOrDeleted(trash))
                    SetPrivateForceSend(trash, trashSession, false);
                QueueDel(trash);
            }
            scene.CollectedTrash.Clear();
            foreach (var (id, loan) in scene.Loans.ToArray())
            {
                if (keepAttemptLoans && TryComp<Wh40kQuestLoanComponent>(loan, out var component) && component.AttemptWide)
                    continue;

                if (suspendedSession != null && !TerminatingOrDeleted(loan))
                    SetPrivateForceSend(loan, suspendedSession, false);
                else if (_players.TryGetSessionById(key.User, out var loanSession) && !TerminatingOrDeleted(loan))
                    SetPrivateForceSend(loan, loanSession, false);

                if (suspendedSession != null && TryComp<Wh40kQuestLoanComponent>(loan, out var loanComp) && loanComp.Definition.OneShot)
                    scene.IssuedOneShotLoans.Remove(loanComp.Definition.Id);

                scene.Loans.Remove(id);
                QueueDel(loan);
            }
            if (suspendedSession == null)
            {
                var utilities = AllEntityQuery<Wh40kQuestUtilityItemComponent>();
                while (utilities.MoveNext(out var utilUid, out var util))
                {
                    if (util.User != key.User || util.Attempt != key.Attempt)
                        continue;
                    if (_players.TryGetSessionById(key.User, out var utilSession) && !TerminatingOrDeleted(utilUid))
                        SetPrivateForceSend(utilUid, utilSession, false);
                    QueueDel(utilUid);
                }
            }
            if (scene.Slots.Count == 0 && scene.Loans.Count == 0)
                _scenes.Remove(key);
        }
        foreach (var (key, work) in _work.ToArray())
        {
            if ((user == null || work.User == user) && (attempt == null || work.Attempt == attempt))
                _work.Remove(key);
        }
        if (user == null)
        {
            _worldEpoch = Guid.NewGuid();
            _dungeonBattles.Clear();
        }
    }

    private sealed class QuestScene(string stage)
    {
        public string Stage = stage;
        public readonly Dictionary<string, QuestSlot> Slots = new(StringComparer.Ordinal);
        public readonly Dictionary<string, EntityUid> Loans = new(StringComparer.Ordinal);
        public readonly HashSet<string> IssuedOneShotLoans = new(StringComparer.Ordinal);
        public readonly HashSet<EntityUid> CollectedTrash = new();
    }

    private sealed record QuestSlot(Guid Id, string Key, string Target, EntityUid Anchor, string Prototype,
        Wh40kQuestVisibility Visibility, Wh40kQuestOutline Outline)
    {
        public EntityUid? Entity;
        public EntityUid? CompanionEntity;
        public EntityUid? HiddenRealEntity;
        public NetUserId? OwnerUser;
        public string? PendingObjective;
        public TileRef? Floor;
        public bool Collected;
    }

    private sealed record QuestWork(NetUserId User, EntityUid Actor, Guid Attempt, string Stage, string Objective,
        string Credit, Guid? Slot, EntityUid? Target);
}
