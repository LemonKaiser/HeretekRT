using System.Numerics;

namespace Content.Shared._WH40K.Quests;

/// <summary>Follows a grid-local polyline without resetting progress when the player steps backwards.</summary>
public struct Wh40kQuestRouteProgress
{
    public const float LookAhead = 2.5f;
    private const float CornerRadius = 0.28f;
    private const float CorridorRadius = 1.65f;
    private int _next;

    /// <summary>Returns false when the player has left the route. At the endpoint the aim is that endpoint.</summary>
    public bool TryGetAim(Vector2[] points, Vector2 position, out Vector2 aim)
    {
        aim = default;
        if (points.Length == 0)
            return false;
        if (points.Length == 1)
        {
            aim = points[0];
            return Vector2.DistanceSquared(position, aim) <= CorridorRadius * CorridorRadius;
        }

        _next = Math.Max(1, _next);
        while (_next < points.Length - 1)
        {
            var corner = points[_next];
            var passed = Project(position, corner, points[_next + 1], out var along);
            if (Vector2.DistanceSquared(position, corner) > CornerRadius * CornerRadius &&
                (along < 0.06f || Vector2.DistanceSquared(position, passed) > CornerRadius * CornerRadius))
                break;

            _next++;
        }

        var previous = points[_next - 1];
        var next = points[_next];
        var closest = Project(position, previous, next, out var progress);
        var distance = Vector2.DistanceSquared(position, closest);

        // If the player backed around the last corner, lead them to it again without
        // undoing progress or pointing diagonally across the corner of the room.
        if (_next > 1 && progress < 0.06f)
        {
            var behind = Project(position, points[_next - 2], previous, out _);
            var behindDistance = Vector2.DistanceSquared(position, behind);
            if (behindDistance + 0.04f < distance && Vector2.DistanceSquared(position, previous) <= CorridorRadius * CorridorRadius)
            {
                aim = previous;
                return true;
            }
        }

        if (distance > CorridorRadius * CorridorRadius)
            return false;

        var remaining = next - closest;
        var length = remaining.Length();
        aim = length > LookAhead ? closest + remaining * (LookAhead / length) : next;
        return true;
    }

    private static Vector2 Project(Vector2 point, Vector2 start, Vector2 end, out float along)
    {
        var segment = end - start;
        var lengthSquared = segment.LengthSquared();
        along = lengthSquared > 0f ? Vector2.Dot(point - start, segment) / lengthSquared : 0f;
        return start + segment * Math.Clamp(along, 0f, 1f);
    }
}
