using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.NPC.Pathfinding;
using Content.Shared._WH40K.Quests;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.NPC;
using Robust.Shared.Map;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Quests;

public sealed partial class Wh40kQuestRouteSystem : EntitySystem
{
    [Dependency] private PathfindingSystem _paths = default!;
    [Dependency] private SharedDoorSystem _doors = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private RayCastSystem _rays = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan MinimumReplanInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan FailedSearchRetry = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DepartureGrace = TimeSpan.FromSeconds(0.55);
    private const float GoalMoveDistanceSquared = 1.25f * 1.25f;
    private const float ApproachRadius = 1f;
    private const int SearchesPerTick = 4;
    private GameTick _searchTick;
    private int _searchesThisTick;

    internal Wh40kQuestRouteView? Update(EntityUid actor, Guid attempt, EntityCoordinates destination, ref RouteState? state,
        EntityUid? targetEntity = null)
    {
        var transform = Transform(actor);
        var target = _transform.ToMapCoordinates(destination);
        if (transform.GridUid is not { } grid || _transform.GetGrid(destination) != grid ||
            target.MapId != transform.MapID)
        {
            Reset(ref state);
            return null;
        }

        var gridTransform = Transform(grid);
        var inverse = _transform.GetInvWorldMatrix(gridTransform);
        var position = Vector2.Transform(_transform.GetWorldPosition(transform), inverse);
        var goal = Vector2.Transform(target.Position, inverse);

        // GridUid can still be set while the player is over a hole in the grid.
        var underfoot = _paths.GetPolyOnGrid(grid, position);
        if (underfoot == null || (underfoot.Data.Flags & PathfindingBreadcrumbFlag.Space) != 0)
        {
            Reset(ref state);
            return null;
        }

        if (state == null || state.Attempt != attempt || state.Grid != grid || state.Actor != actor || state.Target != targetEntity)
        {
            Reset(ref state);
            state = new RouteState(actor, grid, attempt, targetEntity);
        }

        var now = _timing.CurTime;
        if (state.Search != null && state.Search.IsCompleted)
        {
            // This branch only reads the result of an already finished search.
#pragma warning disable RA0004
            if (state.Search.IsCompletedSuccessfully && state.Search.Result is { Result: PathResult.Path } result &&
#pragma warning restore RA0004
                Vector2.DistanceSquared(state.SearchGoal, goal) <= GoalMoveDistanceSquared)
            {
                state.View = BuildView(grid, state.SearchStart, result.Path);
                state.Progress = default;
            }
            else if (state.Search.Exception is { } error)
            {
                Log.Error($"Quest route search failed: {error}");
            }

            state.Search = null;
            state.Cancellation?.Dispose();
            state.Cancellation = null;
            state.RetryAt = now + (state.View != null ? MinimumReplanInterval : FailedSearchRetry);
        }

        if (state.View is { } view)
        {
            if (Vector2.DistanceSquared(state.SearchGoal, goal) > GoalMoveDistanceSquared)
            {
                state.View = null;
            }
            else if (state.Progress.TryGetAim(view.Points, position, out var aim) && SegmentIsWalkable(actor, grid, position, aim))
            {
                state.LeftRouteAt = null;
                return view;
            }
            else
            {
                state.LeftRouteAt ??= now;
                if (now - state.LeftRouteAt < DepartureGrace)
                    return null;
                state.View = null;
            }

            state.RetryAt = now;
            state.LeftRouteAt = null;
        }

        var movedSinceSearch = Vector2.DistanceSquared(state.SearchStart, position) > 2.25f ||
            Vector2.DistanceSquared(state.SearchGoal, goal) > GoalMoveDistanceSquared;
        if (state.Search == null && now >= state.NextSearchAt && (now >= state.RetryAt || movedSinceSearch) && CanStartSearch())
            StartSearch(state, position, goal, now);

        return null;
    }

    private bool CanStartSearch()
    {
        // Bound the main-thread work of collecting doors and approach points as well
        // as the pathfinder's own worker budget when several players start together.
        if (_searchTick != _timing.CurTick)
        {
            _searchTick = _timing.CurTick;
            _searchesThisTick = 0;
        }

        if (_searchesThisTick >= SearchesPerTick)
            return false;
        _searchesThisTick++;
        return true;
    }

    private void StartSearch(RouteState state, Vector2 start, Vector2 goal, TimeSpan now)
    {
        state.SearchStart = start;
        state.SearchGoal = goal;
        state.NextSearchAt = now + MinimumReplanInterval;
        state.RetryAt = now + FailedSearchRetry;
        var doors = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<DoorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var door, out var transform))
        {
            if (transform.GridUid == state.Grid && _doors.CanNavigateThrough(uid, state.Actor, door))
                doors.Add(uid);
        }

        var candidates = FindApproaches(state, goal, doors);
        if (candidates.Count == 0)
            return;

        state.Cancellation = new CancellationTokenSource();
        state.SearchesStarted++;
        state.Search = _paths.GetGuidancePath(new EntityCoordinates(state.Grid, start), new EntityCoordinates(state.Grid, goal),
            new GuidancePathOptions(state.Grid, candidates, doors), state.Cancellation.Token);
    }

    private HashSet<PathPoly> FindApproaches(RouteState state, Vector2 goal, HashSet<EntityUid> doors)
    {
        var candidates = new HashSet<PathPoly>();
        var tested = new HashSet<PathPoly>();
        var gridTransform = Transform(state.Grid);
        var matrix = _transform.GetWorldMatrix(gridTransform);
        var worldGoal = Vector2.Transform(goal, matrix);
        var filter = new QueryFilter
        {
            LayerBits = PathfindingSystem.PathfindingCollisionLayer,
            MaskBits = PathfindingSystem.PathfindingCollisionMask,
            Flags = QueryFlags.Static,
        };

        // Sample the navmesh near interaction distance. The ray rules out the other
        // side of an opaque wall, a window or a closed door next to the destination.
        for (var x = -4; x <= 4; x++)
        {
            for (var y = -4; y <= 4; y++)
            {
                var target = goal + new Vector2(x, y) * 0.25f;
                if (_paths.GetPolyOnGrid(state.Grid, target) is not { } poly || !tested.Add(poly) || poly.Door.Valid ||
                    !PathfindingSystem.IsGuidancePassable(poly, doors) ||
                    Vector2.DistanceSquared(poly.Box.Center, goal) > ApproachRadius * ApproachRadius)
                    continue;

                var worldStart = Vector2.Transform(poly.Box.Center, matrix);
                var delta = worldGoal - worldStart;
                if (delta.LengthSquared() < 0.001f || !_rays.CastRayClosest(gridTransform.MapID, worldStart, delta * 0.98f, filter).Hit)
                    candidates.Add(poly);
            }
        }

        return candidates;
    }

    private bool SegmentIsWalkable(EntityUid actor, EntityUid grid, Vector2 start, Vector2 end)
    {
        var steps = (int)MathF.Ceiling(Vector2.Distance(start, end) * 8);
        PathPoly? previous = null;
        for (var i = 0; i <= steps; i++)
        {
            var sample = Vector2.Lerp(start, end, steps == 0 ? 0f : (float)i / steps);
            var poly = _paths.GetPolyOnGrid(grid, sample);
            if (poly == null)
                return false;
            if (ReferenceEquals(previous, poly))
                continue;

            var collision = (poly.Data.CollisionLayer & PathfindingSystem.PathfindingCollisionMask) != 0 ||
                (poly.Data.CollisionMask & PathfindingSystem.PathfindingCollisionLayer) != 0;
            if ((poly.Data.Flags & PathfindingBreadcrumbFlag.Space) != 0 || collision && !DoorPassable(poly.Door))
                return false;

            previous = poly;
        }

        return true;

        bool DoorPassable(EntityUid uid) => uid.Valid && TryComp<DoorComponent>(uid, out var door) && _doors.CanNavigateThrough(uid, actor, door);
    }

    private Wh40kQuestRouteView? BuildView(EntityUid grid, Vector2 start, List<PathPoly> path)
    {
        if (path.Count == 0 || !path[0].Box.Contains(start))
            return null;

        var points = new List<Vector2> { start };
        for (var i = 1; i < path.Count; i++)
        {
            var previous = path[i - 1].Box;
            var next = path[i].Box;
            var low = Vector2.Max(previous.BottomLeft, next.BottomLeft);
            var high = Vector2.Min(previous.TopRight, next.TopRight);
            if (low.X > high.X || low.Y > high.Y)
                return null;

            // Connecting the centers of shared edges stays inside the convex polygons.
            AddPoint((low + high) / 2f);
        }

        AddPoint(path[^1].Box.Center);
        return points.Count <= 256 ? new Wh40kQuestRouteView(GetNetEntity(grid), points.ToArray()) : null;

        void AddPoint(Vector2 point)
        {
            if (Vector2.DistanceSquared(points[^1], point) <= 0.0001f)
                return;

            if (points.Count >= 2)
            {
                var first = points[^1] - points[^2];
                var second = point - points[^1];
                if (MathF.Abs(first.X * second.Y - first.Y * second.X) < 0.0001f && Vector2.Dot(first, second) > 0f)
                {
                    points[^1] = point;
                    return;
                }
            }

            points.Add(point);
        }
    }

    internal static void Reset(ref RouteState? state)
    {
        state?.Cancellation?.Cancel();
        state?.Cancellation?.Dispose();
        state = null;
    }

    internal sealed class RouteState(EntityUid actor, EntityUid grid, Guid attempt, EntityUid? target)
    {
        public readonly EntityUid Actor = actor;
        public readonly EntityUid Grid = grid;
        public readonly Guid Attempt = attempt;
        public readonly EntityUid? Target = target;
        public Wh40kQuestRouteView? View;
        public Wh40kQuestRouteProgress Progress;
        public Task<PathResultEvent>? Search;
        public CancellationTokenSource? Cancellation;
        public TimeSpan NextSearchAt;
        public TimeSpan RetryAt;
        public TimeSpan? LeftRouteAt;
        public Vector2 SearchStart;
        public Vector2 SearchGoal;
        public int SearchesStarted;
    }
}
