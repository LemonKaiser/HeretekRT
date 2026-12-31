using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Content.Server.Procedural;
using Content.Server.Carrying;
using Content.Shared.Hands.EntitySystems;
using Content.Server.Shuttles.Components;
using Content.Server._WH40K.Activities.Components;
using Content.Server._WH40K.SectorMap.Components;
using Content.Server._WH40K.SectorMap.Systems;
using Content.Shared._WH40K.Activities;
using Content.Server._WH40K.Localizations;
using Content.Shared._WH40K.Activities.Prototypes;
using Content.Shared.Carrying;
using Content.Shared.Ghost;
using Content.Shared.Hands;
using Content.Shared.Localizations;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Procedural;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.ContentPack;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.EntitySerialization;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._WH40K.Activities;

/// <summary>
/// Materializes authored Koronus locations and independent expeditions from a closed catalogue.
/// Layouts, objectives and guardians are audited before reaching a live sector map. Only
/// approved docking profiles may receive one passive docking port.
/// </summary>
public sealed partial class KoronusActivitySetPieceExecutorSystem : EntitySystem
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(0.5);
    private const int SpawnAttempts = 24;
    private const float ProtectedAreaMargin = 18f;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private MapSystem _maps = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private KoronusSectorRuleSystem _sector = default!;
    [Dependency] private ActivitySafetyGuard _safety = default!;
    [Dependency] private ActivityContentAudit _contentAudit = default!;
    [Dependency] private KoronusActivityDirectorSystem _director = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private LocalizedEntityNameSystem _displayNames = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private DungeonSystem _dungeons = default!;
    [Dependency] private Wh40kPoiAdaptationSystem _poiAdaptation = default!;

    private TimeSpan _nextCheck;
    private readonly Dictionary<KoronusActivityRuntimeInstance, PendingExpedition> _pendingExpeditions = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<KoronusActivityObjectiveComponent, GotEquippedHandEvent>(OnObjectiveEquipped);
        SubscribeLocalEvent<KoronusActivityRecoveryPatientComponent, CarryDoAfterEvent>(OnPatientCarried,
            after: [typeof(CarryingSystem)]);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextCheck)
            return;

        _nextCheck = _timing.CurTime + CheckInterval;
        foreach (var instance in _director.GetActiveInstances())
        {
            if (!_prototypes.TryIndex<KoronusActivityTemplatePrototype>(instance.TemplateId, out var template) ||
                !TryGetProfile(template, instance.ContentSeed, out var profile))
            {
                continue;
            }

            if (instance.State == KoronusActivityState.Engaged)
            {
                MonitorSetPiece(instance, profile);
                continue;
            }

            if (instance.State == KoronusActivityState.Available &&
                TryGetReachedTarget(instance, template, profile, out var context))
            {
                if (KoronusExpeditionCatalog.IsExpedition(template.Execution))
                {
                    QueueExpedition(instance, template.Execution);
                }
                else
                    TryMaterialize(instance, template, profile, context);
            }
        }

        FinishExpeditions();
    }

    private void QueueExpedition(
        KoronusActivityRuntimeInstance instance,
        KoronusActivityExecutionKind execution,
        SetPieceSpawnContext? adminContext = null)
    {
        if (!_pendingExpeditions.ContainsKey(instance))
            _pendingExpeditions.Add(instance, new PendingExpedition(LoadExpeditionLayout(execution, instance.ContentSeed), adminContext));
    }

    /// <summary>
    /// Stock layouts are quarantined on an uninitialized map. Their original spawners, crew,
    /// loot and flight controls never receive map initialization on a live Koronus system.
    /// Procedural sites reuse the Frontier terrain layers with an RT expedition payload.
    /// The caller owns the returned staging map and must delete it after transferring the grid.
    /// </summary>
    public async Task<KoronusExpeditionLayout?> LoadExpeditionLayout(KoronusActivityExecutionKind execution, uint seed)
    {
        if (!KoronusExpeditionCatalog.TryGet(execution, out var expedition))
            return null;

        var stagingMap = _maps.CreateMap(out var mapId, runMapInit: false);
        try
        {
            Entity<MapGridComponent> grid;
            if (expedition.DungeonConfig is { } dungeonId)
            {
                grid = _maps.CreateGridEntity(mapId);
                grid.Comp.CanSplit = false;
                await _dungeons.GenerateDungeonAsync(_prototypes.Index<DungeonConfigPrototype>(dungeonId),
                    dungeonId, grid.Owner, grid.Comp, Vector2i.Zero, unchecked((int) seed));
            }
            else if (expedition.SelectMap(seed) is { } path &&
                     _mapLoader.TryLoadGrid(mapId, new ResPath(path), out var loaded,
                         new DeserializationOptions { InitializeMaps = false }))
            {
                grid = loaded.Value;
            }
            else
            {
                QueueDel(stagingMap);
                return null;
            }

            Wh40kDungeonAdaptationPlan? adaptationPlan = null;
            if (expedition.DungeonTheme != null)
                adaptationPlan = _poiAdaptation.CollectDungeonMarkers(grid.Owner);

            if (!_contentAudit.TrySanitizeLoadedSetPieceGrid(grid, out _) ||
                !_contentAudit.TrySanitizeImportedSetPieceContents(grid, out _))
            {
                QueueDel(stagingMap);
                return null;
            }

            // A temporary site remains one cleanup root even if its hull or terrain is breached.
            grid.Comp.CanSplit = false;

            // StorageFill and similar furniture payloads run at map init. They are curated a
            // second time before the layout is exposed to players or assigned an objective.
            _maps.InitializeMap(stagingMap);
            if (!_contentAudit.TrySanitizeImportedSetPieceContents(grid, out _))
            {
                QueueDel(stagingMap);
                return null;
            }

            return new KoronusExpeditionLayout(stagingMap, grid, adaptationPlan);
        }
        catch
        {
            if (Exists(stagingMap))
                QueueDel(stagingMap);
            throw;
        }
    }

    private void FinishExpeditions()
    {
        if (_pendingExpeditions.Count == 0)
            return;

        var active = _director.GetActiveInstances();
        foreach (var (instance, pending) in _pendingExpeditions.ToArray())
        {
            var task = pending.Task;
            if (!task.IsCompleted)
                continue;

            _pendingExpeditions.Remove(instance);
            var isActive = active.Contains(instance);
            var instanceId = instance.Id;
            if (!task.IsCompletedSuccessfully)
            {
                Log.Error($"Expedition {instanceId} failed to generate: {task.Exception}");
                if (isActive)
                    _director.TryTerminateObjective(instanceId, KoronusActivityTerminalReason.ContentAuditFailed);
                continue;
            }

            if (task.GetAwaiter().GetResult() is not { } layout)
            {
                if (isActive)
                    _director.TryTerminateObjective(instanceId, KoronusActivityTerminalReason.ContentAuditFailed);
                continue;
            }

            if (!isActive)
            {
                QueueDel(layout.StagingMap);
                continue;
            }
            var context = pending.AdminContext.GetValueOrDefault();
            if (instance.State != KoronusActivityState.Available ||
                !_prototypes.TryIndex<KoronusActivityTemplatePrototype>(instance.TemplateId, out var template) ||
                !TryGetProfile(template, instance.ContentSeed, out var profile) ||
                (pending.AdminContext.HasValue
                    ? !IsAdminExpeditionContextValid(instance, profile, context)
                    : !TryGetReachedTarget(instance, template, profile, out context)))
            {
                QueueDel(layout.StagingMap);
                _director.TryTerminateObjective(instanceId, KoronusActivityTerminalReason.TargetUnreachable);
                continue;
            }

            try
            {
                _transform.SetMapCoordinates(layout.Grid, new MapCoordinates(context.Center, context.MapId));
                if (TryPrepareSetPieceGrid(layout.Grid, layout.Grid.Comp, instanceId, profile, context, layout.AdaptationPlan))
                    TryCompleteMaterialization(instance, template, profile, context, layout.Grid, layout.AdaptationPlan);

                if (instance.State == KoronusActivityState.Available)
                    _director.TryTerminateObjective(instanceId, KoronusActivityTerminalReason.ContentAuditFailed);
            }
            catch (Exception ex)
            {
                Log.Error($"Expedition {instanceId} failed to materialize: {ex}");
                QueueDel(layout.Grid);
                _director.TryTerminateObjective(instanceId, KoronusActivityTerminalReason.ContentAuditFailed);
            }
            finally
            {
                QueueDel(layout.StagingMap);
            }
        }
    }

    private void OnObjectiveEquipped(
        EntityUid uid,
        KoronusActivityObjectiveComponent component,
        GotEquippedHandEvent args)
    {
        if (!KoronusActivityRuntimePolicy.IsSetPieceExecution(component.Execution) ||
            !IsLivingAttachedPlayer(args.User))
        {
            return;
        }

        var instance = _director.GetActiveInstances().FirstOrDefault(active => active.Id == component.InstanceId);
        if (instance != null)
            instance.CompletingActor = args.User;
    }

    private void OnPatientCarried(
        EntityUid uid,
        KoronusActivityRecoveryPatientComponent component,
        CarryDoAfterEvent args)
    {
        // CarryingSystem handles this event first. A cancelled attempt, or a synthetic event that
        // did not actually put the patient in the living player's care, cannot resolve a rescue.
        if (args.Cancelled || !args.Handled || component.InstanceId == 0 || !IsLivingAttachedPlayer(args.Args.User))
            return;

        var instance = _director.GetActiveInstances().FirstOrDefault(active => active.Id == component.InstanceId);
        if (instance != null)
            instance.CompletingActor = args.Args.User;
    }

    private void TryMaterialize(
        KoronusActivityRuntimeInstance instance,
        KoronusActivityTemplatePrototype template,
        in SetPieceProfile profile,
        in SetPieceSpawnContext context)
    {
        if (!TryBuildSetPiece(instance, profile, context, out var grid))
        {
            _director.TryTerminateObjective(instance.Id, KoronusActivityTerminalReason.ContentAuditFailed);
            return;
        }

        TryCompleteMaterialization(instance, template, profile, context, grid);
    }

    private void TryCompleteMaterialization(
        KoronusActivityRuntimeInstance instance,
        KoronusActivityTemplatePrototype template,
        in SetPieceProfile profile,
        in SetPieceSpawnContext context,
        EntityUid grid,
        Wh40kDungeonAdaptationPlan? adaptationPlan = null)
    {
        if (!TryComp<MapGridComponent>(grid, out var gridComponent) ||
            !TryValidateSetPiece(grid, instance.SystemId, profile, context, requireSpawnClearance: true) ||
            !TryFindObjectivePosition(grid, gridComponent, out var objectivePosition, adaptationPlan))
        {
            QueueDel(grid);
            _director.TryTerminateObjective(instance.Id, KoronusActivityTerminalReason.SafetyViolation);
            return;
        }

        var objective = SpawnAttachedTo(template.ObjectivePrototype!.Value,
            new EntityCoordinates(grid, objectivePosition));
        if (!_contentAudit.TryValidateSetPieceEntity(objective, out _) ||
            !TryValidateOwnedEntity(objective, instance.SystemId, context.MapId, grid, context.Center,
                profile.LeashRadius))
        {
            QueueDel(grid);
            _director.TryTerminateObjective(instance.Id, KoronusActivityTerminalReason.ContentAuditFailed);
            return;
        }

        AssignOwned(objective, instance.Id, KoronusActivityOwnedKind.Entity);
        var activityObjective = EnsureComp<KoronusActivityObjectiveComponent>(objective);
        activityObjective.InstanceId = instance.Id;
        activityObjective.Execution = template.Execution;
        if (TryComp<KoronusActivityRecoveryPatientComponent>(objective, out var patient))
            patient.InstanceId = instance.Id;

        if (!TrySpawnGuardians(instance, template, grid, gridComponent, context.Participants, adaptationPlan))
        {
            _director.TryTerminateObjective(instance.Id, KoronusActivityTerminalReason.ContentAuditFailed);
            return;
        }
        _displayNames.SetName(grid, template.TitleLocId);
        EnsureComp<FTLBeaconComponent>(grid);

        if (_director.TryBeginObjective(instance.Id, objective, template.Execution, requiresSystemLease: true))
        {
            if (KoronusExpeditionCatalog.TryGet(template.Execution, out var expedition) &&
                expedition.DungeonTheme is { } dungeonTheme &&
                adaptationPlan is { LootPoints.Count: > 0 })
            {
                _poiAdaptation.PopulateDungeonPoiLoot(grid, dungeonTheme, adaptationPlan.LootPoints, instance.ContentSeed);
            }

            return;
        }

        QueueDel(grid);
    }

    private bool TrySpawnGuardians(KoronusActivityRuntimeInstance instance, KoronusActivityTemplatePrototype template,
        EntityUid grid, MapGridComponent gridComponent, int participants,
        Wh40kDungeonAdaptationPlan? adaptationPlan = null)
    {
        if (template.HostilePrototype is not { } prototype)
            return true;
        if (!KoronusActivityRuntimePolicy.IsApprovedSetPieceHostile(template.Execution, prototype.Id))
            return false;
        var positions = new List<Vector2>();
        if (instance.Objective is { } objective)
            positions.Add(Transform(objective).Coordinates.Position);
        var count = Math.Clamp(template.MaximumHostiles, 1, 3);
        Wh40kDungeonPoiTheme? dungeonTheme = null;
        if (KoronusExpeditionCatalog.TryGet(template.Execution, out var expedition))
        {
            dungeonTheme = expedition.DungeonTheme;
            count = Math.Clamp(template.MinimumHostiles + Math.Max(0, participants - 1),
                template.MinimumHostiles, template.MaximumHostiles);
        }

        var authoredPoints = adaptationPlan?.HostilePoints;
        var authoredIdx = 0;
        for (var i = 0; i < count; i++)
        {
            Vector2 position = default;
            var found = false;
            if (authoredPoints != null)
            {
                while (authoredIdx < authoredPoints.Count)
                {
                    var candidate = authoredPoints[authoredIdx++];
                    if (IsFreeExpeditionTile(grid, gridComponent, candidate) &&
                        !positions.Any(existing => Vector2.DistanceSquared(existing, candidate) < 9f))
                    {
                        position = candidate;
                        found = true;
                        break;
                    }
                }
            }

            if (!found && !TryFindFreeFloorPosition(grid, gridComponent, preferEdge: true, out position, positions))
                return false;

            positions.Add(position);
            var mobProto = dungeonTheme != null
                ? _poiAdaptation.SelectDungeonHostile(dungeonTheme.Value, instance.ContentSeed, i)
                : prototype.Id;
            var hostile = SpawnAttachedTo(mobProto, new EntityCoordinates(grid, position));
            AssignOwned(hostile, instance.Id, KoronusActivityOwnedKind.Npc);
            if (!_contentAudit.TryPrepareHostile(hostile, out _))
                return false;
        }
        return true;
    }

    private bool TryBuildSetPiece(
        KoronusActivityRuntimeInstance instance,
        in SetPieceProfile profile,
        in SetPieceSpawnContext context,
        out EntityUid grid)
    {
        grid = EntityUid.Invalid;
        if (!_mapLoader.TryLoadGrid(context.MapId, profile.MapPath, out var loadedGrid, offset: context.Center))
            return false;

        grid = loadedGrid.Value.Owner;
        return TryPrepareSetPieceGrid(grid, loadedGrid.Value.Comp, instance.Id, profile, context);
    }

    private bool TryPrepareSetPieceGrid(
        EntityUid grid,
        MapGridComponent gridComponent,
        long instanceId,
        in SetPieceProfile profile,
        in SetPieceSpawnContext context,
        Wh40kDungeonAdaptationPlan? plan = null)
    {
        if (!TryComp<PhysicsComponent>(grid, out var physics))
        {
            QueueDel(grid);
            return false;
        }

        _physics.SetLinearVelocity(grid, Vector2.Zero, body: physics);
        _physics.SetAngularVelocity(grid, 0f, body: physics);
        _physics.SetBodyType(grid, BodyType.Static, body: physics);
        _physics.SetFixedRotation(grid, true, body: physics);

        if (!_contentAudit.TrySanitizeLoadedSetPieceGrid(grid, out _) ||
            !_contentAudit.TrySanitizeImportedSetPieceContents(grid, out _) ||
            !TryClaimImportedContents(grid, instanceId) ||
            !TryCenterSetPieceGrid(grid, gridComponent, context.Center) ||
            !TryBuildDockingPort(grid, gridComponent, instanceId, profile, plan))
        {
            QueueDel(grid);
            return false;
        }

        AssignOwned(grid, instanceId, KoronusActivityOwnedKind.Grid);
        var setPiece = EnsureComp<KoronusActivitySetPieceComponent>(grid);
        setPiece.InstanceId = instanceId;
        setPiece.SystemId = context.SystemId;
        setPiece.MapId = context.MapId;
        setPiece.SpawnPosition = context.Center;
        setPiece.GridOrigin = _transform.ToMapCoordinates(Transform(grid).Coordinates).Position;
        setPiece.LeashRadius = profile.LeashRadius;
        setPiece.AllowedSurfaceGrid = context.SurfaceTerrainGrid;
        return true;
    }

    private bool TryCenterSetPieceGrid(EntityUid grid, MapGridComponent gridComponent, Vector2 center)
    {
        if (gridComponent.LocalAABB.Size.LengthSquared() <= 0f)
            return false;

        _transform.SetWorldPosition(grid, center - gridComponent.LocalAABB.Center);
        return true;
    }

    private bool TryClaimImportedContents(EntityUid grid, long instanceId)
    {
        var query = EntityQueryEnumerator<TransformComponent>();
        while (query.MoveNext(out var uid, out var transform))
        {
            // Imported maps are always static. A docking profile adds its
            // collar only after this audit and only through the fixed code path below.
            if (transform.GridUid != grid && transform.ParentUid != grid)
                continue;

            if (!TryValidateImportedEntity(uid, allowsDocking: false, out _))
                return false;

            AssignOwned(uid, instanceId, KoronusActivityOwnedKind.Entity);
        }

        return true;
    }

    private bool TryBuildDockingPort(
        EntityUid grid,
        MapGridComponent gridComponent,
        long instanceId,
        in SetPieceProfile profile,
        Wh40kDungeonAdaptationPlan? plan)
    {
        if (!profile.AllowsDocking)
            return true;

        if (!TryOpenBottomDockingTile(grid, gridComponent, out var position, plan))
            return false;

        // This is intentionally a code-selected prototype rather than map-authored content.
        // It is the only exception to the static-map audit, and it is placed only after a floor
        // tile exists below it so normal anchoring and docking rules still apply.
        var portPrototype = plan == null ? "KoronusAivoriusSurveyCutterDockingPort" : "KoronusExpeditionDockingPort";
        var port = SpawnAttachedTo(portPrototype, new EntityCoordinates(grid, position));
        if (!_contentAudit.TryValidateDockableSetPieceEntity(port, out _))
        {
            QueueDel(port);
            return false;
        }

        AssignOwned(port, instanceId, KoronusActivityOwnedKind.Entity);
        return true;
    }

    /// <summary>
    /// Expeditions reserve their boarding tile. Only the survey cutter needs a new opening in its sealed hull.
    /// </summary>
    internal bool TryOpenBottomDockingTile(EntityUid grid, MapGridComponent gridComponent, out Vector2 position,
        Wh40kDungeonAdaptationPlan? plan = null)
    {
        if (plan != null)
        {
            // Authored collars have a clear floor tile. Never cut into a bulkhead or delete machinery here.
            position = plan.Dock;
            var index = _maps.CoordinatesToTile(grid, gridComponent, new EntityCoordinates(grid, position));
            var below = index + new Vector2i(0, -1);
            return IsFreeExpeditionTile(grid, gridComponent, position) &&
                   (!_maps.TryGetTileRef(grid, gridComponent, below, out var tile) || tile.Tile.IsEmpty);
        }

        position = default;
        var candidateIndex = default(Vector2i);
        var bestScore = float.MaxValue;
        var tiles = _maps.GetAllTiles(grid, gridComponent);
        while (tiles.MoveNext(out var tileRef))
        {
            if (tileRef == null || tileRef.Value.Tile.IsEmpty || _turf.IsSpace(tileRef.Value))
                continue;

            var below = tileRef.Value.GridIndices + new Vector2i(0, -1);
            if (_maps.TryGetTileRef(grid, gridComponent, below, out var belowTile) && !belowTile.Tile.IsEmpty)
                continue;

            var candidate = _maps.ToCenterCoordinates(tileRef.Value, gridComponent).Position;
            var score = MathF.Abs(candidate.X - gridComponent.LocalAABB.Center.X);
            if (score >= bestScore)
                continue;

            bestScore = score;
            candidateIndex = tileRef.Value.GridIndices;
            position = candidate;
        }

        if (bestScore == float.MaxValue)
            return false;

        var blockers = new List<EntityUid>();
        var transforms = EntityQueryEnumerator<TransformComponent>();
        while (transforms.MoveNext(out var uid, out var transform))
        {
            if (transform.GridUid == grid &&
                Vector2.DistanceSquared(transform.Coordinates.Position, position) < 0.01f &&
                HasComp<PhysicsComponent>(uid))
            {
                blockers.Add(uid);
            }
        }

        foreach (var blocker in blockers)
            Del(blocker);

        return _maps.TryGetTileRef(grid, gridComponent, candidateIndex, out var candidateTile) &&
               !_turf.IsTileBlocked(candidateTile, CollisionGroup.MobMask);
    }

    internal bool TryFindObjectivePosition(EntityUid grid, MapGridComponent gridComponent, out Vector2 position,
        Wh40kDungeonAdaptationPlan? plan = null)
    {
        if (plan == null)
            return TryFindFreeFloorPosition(grid, gridComponent, preferEdge: false, out position);

        position = plan.Objective;
        return IsFreeExpeditionTile(grid, gridComponent, position);
    }

    internal bool IsFreeExpeditionTile(EntityUid grid, MapGridComponent gridComponent, Vector2 position)
    {
        var index = _maps.CoordinatesToTile(grid, gridComponent, new EntityCoordinates(grid, position));
        return _maps.TryGetTileRef(grid, gridComponent, index, out var tile) &&
               !tile.Tile.IsEmpty && !_turf.IsSpace(tile) && !_turf.IsTileBlocked(tile, CollisionGroup.MobMask);
    }

    /// <summary>
    /// Stock ruins do not share a stable local origin. Objectives therefore select a real
    /// traversable tile nearest the authored layout's centre. The single docking collar uses the
    /// dedicated bottom-hull opening routine above instead.
    /// </summary>
    private bool TryFindFreeFloorPosition(
        EntityUid grid,
        MapGridComponent gridComponent,
        bool preferEdge,
        out Vector2 position,
        IReadOnlyList<Vector2>? occupied = null)
    {
        position = default;
        var bestScore = float.MaxValue;
        var found = false;
        var tiles = _maps.GetAllTiles(grid, gridComponent);
        while (tiles.MoveNext(out var tileRef))
        {
            if (tileRef == null || tileRef.Value.Tile.IsEmpty || _turf.IsSpace(tileRef.Value) ||
                _turf.IsTileBlocked(tileRef.Value, CollisionGroup.MobMask))
            {
                continue;
            }

            var candidate = _maps.ToCenterCoordinates(tileRef.Value, gridComponent).Position;
            if (occupied != null && occupied.Any(existing => Vector2.DistanceSquared(existing, candidate) < 9f))
                continue;
            var score = Vector2.DistanceSquared(candidate, gridComponent.LocalAABB.Center);
            if (preferEdge)
            {
                var bounds = gridComponent.LocalAABB;
                var edgeDistance = MathF.Min(
                    MathF.Min(candidate.X - bounds.Left, bounds.Right - candidate.X),
                    MathF.Min(candidate.Y - bounds.Bottom, bounds.Top - candidate.Y));
                score += edgeDistance * edgeDistance * 256f;
            }

            if (score >= bestScore)
                continue;

            bestScore = score;
            position = candidate;
            found = true;
        }

        if (found)
            return true;

        position = default;
        return false;
    }

    private void MonitorSetPiece(KoronusActivityRuntimeInstance instance, in SetPieceProfile profile)
    {
        if (KoronusExpeditionCatalog.IsExpedition(profile.Execution) && instance.Objective is { } patientObjective &&
            HasComp<KoronusActivityRecoveryPatientComponent>(patientObjective) &&
            TryComp<MobStateComponent>(patientObjective, out var patientState) && patientState.CurrentState == MobState.Dead)
        {
            _director.TryTerminateObjective(instance.Id, KoronusActivityTerminalReason.TargetUnreachable);
            return;
        }

        if (KoronusExpeditionCatalog.IsExpedition(profile.Execution) && instance.Objective is { } carriedObjective)
        {
            foreach (var session in _players.Sessions)
            {
                if (session.AttachedEntity is { } carrier && IsLivingAttachedPlayer(carrier) &&
                    TryComp<CarryingComponent>(carrier, out var carried) && carried.Carried == carriedObjective)
                {
                    instance.CompletingActor = carrier;
                    break;
                }
            }
        }
        if (instance.Objective is { } recoverable && instance.CompletingActor is { } actor &&
            IsLivingAttachedPlayer(actor) && TryGetSetPieceGrid(instance.Id, out var recoveryGrid, out _) &&
            Transform(actor).GridUid != recoveryGrid &&
            (_hands.IsHolding(actor, recoverable, out _) ||
             TryComp<CarryingComponent>(actor, out var carrying) && carrying.Carried == recoverable))
        {
            if (_director.TryCompleteExtractedObjective(instance.Id, recoverable, actor))
            {
                if (TryComp<KoronusActivityRecoveryPatientComponent>(recoverable, out var patient))
                    patient.InstanceId = 0;
                _popup.PopupCursor(EntityManager.System<WH40KPlayerCultureManager>().GetPlayerString(actor,
                    "koronus-activity-objective-completed"), actor, PopupType.Medium);
            }
            return;
        }
        if (!TryGetSetPieceGrid(instance.Id, out var grid, out var component) ||
            !TryValidateSetPiece(grid, instance.SystemId, profile,
                new SetPieceSpawnContext(component.MapId, component.SystemId, component.SpawnPosition,
                    component.AllowedSurfaceGrid)) ||
            (profile.AllowsDocking && !HasExactlyOneApprovedDockingPort(grid)) ||
            instance.Objective is not { } objective ||
            !Exists(objective) ||
            !TryValidateOwnedEntity(objective, instance.SystemId, component.MapId, grid,
                component.SpawnPosition, profile.LeashRadius))
        {
            _director.TryTerminateObjective(instance.Id, KoronusActivityTerminalReason.SafetyViolation);
            return;
        }

        var owned = EntityQueryEnumerator<KoronusActivityOwnedComponent>();
        while (owned.MoveNext(out var uid, out var marker))
        {
            if (marker.InstanceId != instance.Id || marker.Kind == KoronusActivityOwnedKind.Grid)
                continue;

            if (marker.Kind == KoronusActivityOwnedKind.Npc)
            {
                if (!_safety.IsGuardianSafe(uid, instance.SystemId, component.MapId, component.SpawnPosition,
                    profile.LeashRadius, grid, component.AllowedSurfaceGrid))
                    QueueDel(uid);
                continue;
            }

            if (!TryValidateImportedEntity(uid, profile.AllowsDocking, out _) ||
                !TryValidateOwnedEntity(uid, instance.SystemId, component.MapId, grid,
                    component.SpawnPosition, profile.LeashRadius))
            {
                _director.TryTerminateObjective(instance.Id, KoronusActivityTerminalReason.SafetyViolation);
                return;
            }
        }
    }

    private bool TryGetReachedTarget(
        KoronusActivityRuntimeInstance instance,
        KoronusActivityTemplatePrototype template,
        in SetPieceProfile profile,
        out SetPieceSpawnContext context)
    {
        context = default;
        if (!KoronusExpeditionCatalog.IsExpedition(template.Execution) &&
            (!KoronusActivityRuntimePolicy.TryGetSetPieceSystem(template.Execution, out var expectedSystem) ||
             expectedSystem != instance.SystemId))
        {
            return false;
        }

        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is not { Valid: true } player ||
                !IsLivingAttachedPlayer(player) ||
                !TryComp(player, out TransformComponent? transform))
            {
                continue;
            }

            var position = _transform.ToMapCoordinates(transform.Coordinates).Position;
            EntityUid? terrainGrid = null;
            Box2? bounds = null;
            if (profile.SurfaceId == null)
            {
                if (!_sector.TryGetSystemMap(instance.SystemId, out var systemMap) || transform.MapID != systemMap)
                    continue;
            }
            else
            {
                var mapUid = _maps.GetMapOrInvalid(transform.MapID);
                if (!TryComp<KoronusPlanetSurfaceMapComponent>(mapUid, out var surface) ||
                    surface.SystemId != instance.SystemId ||
                    surface.SurfaceId != profile.SurfaceId)
                {
                    continue;
                }

                terrainGrid = surface.TerrainGrid;
                bounds = surface.PlayableBounds;
            }

            var participants = CountLivingParticipants(transform.MapID, position, template.ParticipantRadius);
            if (participants < template.MinimumLivingParticipants ||
                !TryFindSafeSpawn(instance, profile, transform.MapID, position, terrainGrid, bounds, out var center))
            {
                continue;
            }

            context = new SetPieceSpawnContext(transform.MapID, instance.SystemId, center, terrainGrid, participants);
            return true;
        }

        return false;
    }

    private bool TryFindSafeSpawn(
        KoronusActivityRuntimeInstance instance,
        in SetPieceProfile profile,
        MapId mapId,
        Vector2 playerPosition,
        EntityUid? allowedTerrainGrid,
        Box2? bounds,
        out Vector2 center)
    {
        for (var attempt = 0; attempt < SpawnAttempts; attempt++)
        {
            var angle = GetDeterministicUnit(instance.Id, attempt, 0xC0DEu) * MathF.Tau;
            var distance = profile.FirstSpawnDistance + profile.SpawnDistanceStep * attempt +
                           GetDeterministicUnit(instance.Id, attempt, 0x51CEu) * profile.SpawnDistanceStep;
            var candidate = playerPosition + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
            if (!IsSafeSpawn(instance.SystemId, profile, mapId, candidate, allowedTerrainGrid, bounds))
            {
                continue;
            }

            center = candidate;
            return true;
        }

        center = default;
        return false;
    }

    private bool IsSafeSpawn(
        string systemId,
        in SetPieceProfile profile,
        MapId mapId,
        Vector2 center,
        EntityUid? terrainGrid,
        Box2? bounds) =>
        IsInsideBounds(center, profile.ClearanceSize, bounds) &&
        !HasForeignGrid(new MapCoordinates(center, mapId), profile.ClearanceRadius, terrainGrid) &&
        IsProtectedBandClear(systemId, mapId, center);

    private bool TryValidateSetPiece(
        EntityUid grid,
        string systemId,
        in SetPieceProfile profile,
        in SetPieceSpawnContext context,
        bool requireSpawnClearance = false)
    {
        if (!TryComp(grid, out TransformComponent? transform) ||
            transform.MapID != context.MapId ||
            !TryComp<MapGridComponent>(grid, out var gridComponent) ||
            !TryComp<PhysicsComponent>(grid, out var physics) ||
            physics.BodyType != BodyType.Static ||
            !_contentAudit.TryValidateStaticActivityGrid(grid, out _))
        {
            return false;
        }

        var expectedOrigin = Comp<KoronusActivitySetPieceComponent>(grid).GridOrigin;
        var actualOrigin = _transform.ToMapCoordinates(transform.Coordinates).Position;
        return Vector2.DistanceSquared(actualOrigin, expectedOrigin) <= 1f &&
               _safety.TryValidate(new KoronusActivityTarget(systemId, context.MapId, context.Center, grid), out _) &&
               IsProtectedBandClear(systemId, context.MapId, context.Center) &&
               (!requireSpawnClearance ||
                !HasForeignGrid(new MapCoordinates(context.Center, context.MapId), profile.LeashRadius,
                    context.SurfaceTerrainGrid, grid));
    }

    private bool TryValidateOwnedEntity(
        EntityUid uid,
        string systemId,
        MapId mapId,
        EntityUid grid,
        Vector2 center,
        float leashRadius)
    {
        if (!TryComp(uid, out TransformComponent? transform) ||
            transform.MapID != mapId ||
            transform.GridUid != grid)
        {
            return false;
        }

        var position = _transform.ToMapCoordinates(transform.Coordinates).Position;
        return Vector2.DistanceSquared(position, center) <= leashRadius * leashRadius &&
               _safety.TryValidate(new KoronusActivityTarget(systemId, mapId, position, grid), out _);
    }

    private bool TryValidateImportedEntity(
        EntityUid uid,
        bool allowsDocking,
        out KoronusActivityRejectReason reason)
    {
        return allowsDocking
            ? _contentAudit.TryValidateDockableSetPieceEntity(uid, out reason)
            : _contentAudit.TryValidateSetPieceEntity(uid, out reason);
    }

    private bool HasExactlyOneApprovedDockingPort(EntityUid grid)
    {
        var ports = 0;
        var query = EntityQueryEnumerator<TransformComponent>();
        while (query.MoveNext(out var uid, out var transform))
        {
            if ((transform.GridUid != grid && transform.ParentUid != grid) || !HasComp<DockingComponent>(uid))
                continue;

            if (!_contentAudit.TryValidateDockableSetPieceEntity(uid, out _) || ++ports > 1)
                return false;
        }

        return ports == 1;
    }

    private bool TryGetSetPieceGrid(
        long instanceId,
        out EntityUid grid,
        out KoronusActivitySetPieceComponent component)
    {
        var grids = EntityQueryEnumerator<KoronusActivitySetPieceComponent>();
        while (grids.MoveNext(out var uid, out var candidate))
        {
            if (candidate.InstanceId != instanceId)
                continue;

            grid = uid;
            component = candidate;
            return true;
        }

        grid = EntityUid.Invalid;
        component = default!;
        return false;
    }

    private bool HasForeignGrid(
        MapCoordinates coordinates,
        float radius,
        EntityUid? allowedTerrainGrid,
        EntityUid? allowedGrid = null)
    {
        return _lookup.GetEntitiesInRange<MapGridComponent>(coordinates, radius)
            .Any(grid => grid.Owner != allowedTerrainGrid && grid.Owner != allowedGrid);
    }

    private bool IsProtectedBandClear(string systemId, MapId mapId, Vector2 center)
    {
        foreach (var offset in new[]
                 {
                     Vector2.Zero,
                     Vector2.UnitX * ProtectedAreaMargin,
                     -Vector2.UnitX * ProtectedAreaMargin,
                     Vector2.UnitY * ProtectedAreaMargin,
                     -Vector2.UnitY * ProtectedAreaMargin,
                 })
        {
            if (!_safety.TryValidate(new KoronusActivityTarget(systemId, mapId, center + offset), out _))
                return false;
        }

        return true;
    }

    private int CountLivingParticipants(MapId mapId, Vector2 center, float radius)
    {
        var count = 0;
        var radiusSquared = radius * radius;
        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is not { Valid: true } player ||
                !IsLivingAttachedPlayer(player) ||
                !TryComp(player, out TransformComponent? transform) ||
                transform.MapID != mapId)
            {
                continue;
            }

            var position = _transform.ToMapCoordinates(transform.Coordinates).Position;
            if (Vector2.DistanceSquared(position, center) <= radiusSquared)
                count++;
        }

        return count;
    }

    private bool IsLivingAttachedPlayer(EntityUid entity)
    {
        if (HasComp<GhostComponent>(entity) ||
            !TryComp<MobStateComponent>(entity, out var mob) ||
            mob.CurrentState != MobState.Alive)
        {
            return false;
        }

        return _players.Sessions.Any(session => session.AttachedEntity == entity);
    }

    private void AssignOwned(EntityUid uid, long instanceId, KoronusActivityOwnedKind kind)
    {
        var owned = EnsureComp<KoronusActivityOwnedComponent>(uid);
        owned.InstanceId = instanceId;
        owned.Kind = kind;
    }

    private static bool IsInsideBounds(Vector2 center, Vector2i size, Box2? bounds)
    {
        if (bounds == null)
            return true;

        var half = new Vector2(size.X / 2f, size.Y / 2f);
        return bounds.Value.Contains(center - half) && bounds.Value.Contains(center + half);
    }

    private static bool TryGetProfile(KoronusActivityTemplatePrototype template, uint seed, out SetPieceProfile profile)
    {
        profile = default;
        if (!KoronusActivityRuntimePolicy.IsSetPieceExecution(template.Execution) ||
            template.ObjectivePrototype is not { } objective ||
            !KoronusActivityRuntimePolicy.IsApprovedSetPieceObjective(template.Execution, objective.Id) ||
            template.HostilePrototype is { } hostile &&
                !KoronusActivityRuntimePolicy.IsApprovedSetPieceHostile(template.Execution, hostile.Id) ||
            template.MinimumLivingParticipants < 1 ||
            template.ParticipantRadius <= 0f)
        {
            return false;
        }

        if (KoronusExpeditionCatalog.TryGet(template.Execution, out var expedition))
        {
            var maxHostilesCap = expedition.DungeonTheme != null ? 10 : 6;
            if (template.HostilePrototype?.Id != expedition.Guardian ||
                template.MinimumHostiles < 1 || template.MaximumHostiles < template.MinimumHostiles ||
                template.MaximumHostiles > maxHostilesCap)
                return false;

            var radius = expedition.DungeonConfig != null ? 240f : expedition.LayoutRadius;
            profile = new SetPieceProfile(new ResPath(expedition.SelectMap(seed) ?? "/"), null,
                new Vector2i((int) radius * 2, (int) radius * 2), radius + 24f, radius,
                radius + 160f, 24f, AllowsDocking: expedition.AllowsDocking, Execution: template.Execution);
            return true;
        }

        switch (template.Execution)
        {
            case KoronusActivityExecutionKind.AivoriusBlackBoxSetPiece:
                profile = new SetPieceProfile(
                    new ResPath("/Maps/Ruins/chunked_tcomms.yml"),
                    null,
                    new Vector2i(48, 48),
                    50f,
                    46f,
                    120f,
                    12f);
                return true;
            case KoronusActivityExecutionKind.FoulstoneSurveySetPiece:
                profile = new SetPieceProfile(
                    new ResPath("/Maps/Ruins/old_ai_sat.yml"),
                    "FoulstoneSurface",
                    new Vector2i(56, 56),
                    110f,
                    120f,
                    48f,
                    8f);
                return true;
            case KoronusActivityExecutionKind.SottosIceRescueSetPiece:
                profile = new SetPieceProfile(
                    new ResPath("/Maps/Ruins/djstation.yml"),
                    "SottosTombIceSurface",
                    new Vector2i(56, 56),
                    110f,
                    120f,
                    48f,
                    8f);
                return true;
            case KoronusActivityExecutionKind.AivoriusCargoSetPiece:
                profile = new SetPieceProfile(
                    new ResPath("/Maps/Ruins/syndicate_dropship.yml"),
                    null,
                    new Vector2i(56, 56),
                    60f,
                    54f,
                    120f,
                    12f);
                return true;
            case KoronusActivityExecutionKind.FoulstoneMineshaftSetPiece:
                profile = new SetPieceProfile(
                    new ResPath("/Maps/Ruins/old_ai_sat.yml"),
                    "FoulstoneSurface",
                    new Vector2i(64, 64),
                    110f,
                    120f,
                    52f,
                    8f);
                return true;
            case KoronusActivityExecutionKind.SottosColdRelaySetPiece:
                profile = new SetPieceProfile(
                    new ResPath("/Maps/Ruins/old_ai_sat.yml"),
                    "SottosTombIceSurface",
                    new Vector2i(56, 56),
                    110f,
                    120f,
                    52f,
                    8f);
                return true;
            case KoronusActivityExecutionKind.FoulstoneAssayAnnexSetPiece:
                profile = new SetPieceProfile(
                    new ResPath("/Maps/Ruins/old_ai_sat.yml"),
                    "FoulstoneSurface",
                    new Vector2i(64, 64),
                    110f,
                    120f,
                    56f,
                    8f);
                return true;
            case KoronusActivityExecutionKind.SottosCryoArchiveSetPiece:
                profile = new SetPieceProfile(
                    new ResPath("/Maps/Ruins/djstation.yml"),
                    "SottosTombIceSurface",
                    new Vector2i(64, 64),
                    110f,
                    120f,
                    56f,
                    8f);
                return true;
            case KoronusActivityExecutionKind.AivoriusSurveyCutterDockSetPiece:
                profile = new SetPieceProfile(
                    new ResPath("/Maps/Ruins/syndicate_dropship.yml"),
                    null,
                    new Vector2i(56, 56),
                    60f,
                    54f,
                    120f,
                    12f,
                    AllowsDocking: true);
                return true;
            default:
                return false;
        }
    }

    private static float GetDeterministicUnit(long instanceId, int attempt, uint salt)
    {
        unchecked
        {
            uint value = (uint) instanceId;
            value ^= (uint) (instanceId >> 32);
            value ^= (uint) attempt * 0x9E3779B9u;
            value ^= salt;
            value ^= value >> 16;
            value *= 0x7FEB352Du;
            value ^= value >> 15;
            value *= 0x846CA68Bu;
            value ^= value >> 16;
            return value / (float) uint.MaxValue;
        }
    }

    private readonly record struct SetPieceSpawnContext(
        MapId MapId,
        string SystemId,
        Vector2 Center,
        EntityUid? SurfaceTerrainGrid,
        int Participants = 1);

    private sealed record PendingExpedition(Task<KoronusExpeditionLayout?> Task, SetPieceSpawnContext? AdminContext);

    private readonly record struct SetPieceProfile(
        ResPath MapPath,
        string? SurfaceId,
        Vector2i ClearanceSize,
        float ClearanceRadius,
        float LeashRadius,
        float FirstSpawnDistance,
        float SpawnDistanceStep,
        bool AllowsDocking = false,
        KoronusActivityExecutionKind Execution = KoronusActivityExecutionKind.None);
}

public readonly record struct KoronusExpeditionLayout(
    EntityUid StagingMap,
    Entity<MapGridComponent> Grid,
    Wh40kDungeonAdaptationPlan? AdaptationPlan = null);
