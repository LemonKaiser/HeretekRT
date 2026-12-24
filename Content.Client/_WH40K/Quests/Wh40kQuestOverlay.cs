using System.Linq;
using System.Numerics;
using Content.Shared._WH40K.Quests;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client._WH40K.Quests;

internal sealed partial class Wh40kQuestOverlay : Overlay
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IResourceCache _resources = default!;
    private readonly Wh40kQuestClientSystem _quests;
    private readonly SpriteSystem _sprites;
    private readonly SharedTransformSystem _transform;
    private readonly OccluderSystem _occluders;
    private readonly Texture _questAvailable;
    private readonly Texture _questTurnIn;

    private const float NpcMarkerScale = 1.5f;
    private const float NpcMarkerClearance = 8f;
    private const float TargetTipGap = 7f;

    private static readonly ProtoId<ShaderPrototype> Silhouette = "Wh40kQuestSilhouette";
    private static readonly Color OutlineColor = Color.FromHex("#DDD2AD").WithAlpha(0.82f);
    private static readonly Color ArrowColor = Color.FromHex("#E7D2A3");
    private static readonly Color ArrowDetailColor = ArrowColor.WithAlpha(0.56f);
    private static readonly Vector2 ArrowTip = new(37, 12);
    private static readonly (Vector2 From, Vector2 To)[] Stroke =
    [
        (new(12, 12), new(37, 12)),
        (new(26, 5), new(37, 12)),
        (new(37, 12), new(26, 19)),
        (new(24, 9), new(28, 12)),
        (new(28, 12), new(24, 15)),
    ];
    private static readonly (Vector2 From, Vector2 To)[] Details =
    [
        (new(8, 10), new(8, 14)),
        (new(5, 11), new(5, 13)),
        (new(16, 9), new(22, 9)),
        (new(16, 15), new(22, 15)),
    ];

    public override OverlaySpace Space => OverlaySpace.ScreenSpace | OverlaySpace.WorldSpaceBelowEntities;

    public Wh40kQuestOverlay(Wh40kQuestClientSystem quests)
    {
        _quests = quests;
        IoCManager.InjectDependencies(this);
        _sprites = _entities.System<SpriteSystem>();
        _transform = _entities.System<SharedTransformSystem>();
        _occluders = _entities.System<OccluderSystem>();
        _questAvailable = _resources.GetResource<TextureResource>("/Textures/_WH40K/Interface/QuestMarkers/available.png").Texture;
        _questTurnIn = _resources.GetResource<TextureResource>("/Textures/_WH40K/Interface/QuestMarkers/turn-in.png").Texture;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_player.LocalEntity is not { } actor || !_entities.TryGetComponent(actor, out EyeComponent? eye) ||
            eye.Eye != args.Viewport.Eye)
            return;

        if (_entities.TryGetComponent(actor, out MobStateComponent? state) && state.CurrentState != MobState.Alive)
            return;

        if (args.Space == OverlaySpace.WorldSpaceBelowEntities)
        {
            if (_quests.Personal.Count > 0)
                DrawPersonal(args);
            return;
        }

        if (args.ViewportControl != _eye.MainViewport)
            return;

        var markers = _quests.GetNpcMarkers(actor);
        DrawNpcMarkers(args, markers);
        DrawGuidance(args, actor, markers);
    }

    private void DrawPersonal(in OverlayDrawArgs args)
    {
        Guid? hovered = null;
        if (_ui.CurrentlyHovered is IViewportControl viewport && viewport == _eye.MainViewport &&
            _input.MouseScreenPosition.IsValid)
        {
            hovered = _quests.TargetUnderCursor(viewport.PixelToMap(_input.MouseScreenPosition.Position));
        }

        var pixel = 0.8f / Vector2.TransformNormal(Vector2.UnitX, args.Viewport.GetWorldToLocalMatrix()).Length();
        var handle = args.WorldHandle;
        foreach (var view in _quests.Personal)
        {
            if (!_quests.TryMapPosition(view.Coordinates, out var point) || point.MapId != args.MapId ||
                !args.WorldAABB.Contains(point.Position) || PersonalTexture(view) is not { } texture)
                continue;

            var size = (Vector2) texture.Size / EyeManager.PixelsPerMeter;
            var origin = point.Position - size / 2;
            if (view.Outline == Wh40kQuestOutline.Always || view.Outline == Wh40kQuestOutline.Hover && hovered == view.Id)
            {
                handle.UseShader(_prototypes.Index(Silhouette).Instance());
                handle.DrawTextureRect(texture, Box2.FromDimensions(origin + new Vector2(pixel, 0), size), OutlineColor);
                handle.DrawTextureRect(texture, Box2.FromDimensions(origin - new Vector2(pixel, 0), size), OutlineColor);
                handle.DrawTextureRect(texture, Box2.FromDimensions(origin + new Vector2(0, pixel), size), OutlineColor);
                handle.DrawTextureRect(texture, Box2.FromDimensions(origin - new Vector2(0, pixel), size), OutlineColor);
                handle.UseShader(null);
            }
            handle.DrawTextureRect(texture, Box2.FromDimensions(origin, size));
        }
    }

    private void DrawNpcMarkers(in OverlayDrawArgs args, IReadOnlyList<Wh40kQuestNpcMarker> markers)
    {
        foreach (var marker in markers)
        {
            if (!TryGetVisibleTip(args, new Wh40kQuestGuidanceMarker(marker.Npc, null), out var target, out var tip))
                continue;

            var texture = marker.Kind == Wh40kQuestNpcMarkerKind.TurnIn ? _questTurnIn : _questAvailable;
            var size = new Vector2(
                MathF.Round(texture.Width * NpcMarkerScale, MidpointRounding.AwayFromZero),
                MathF.Round(texture.Height * NpcMarkerScale, MidpointRounding.AwayFromZero));
            var axisX = _eye.WorldToScreen(target.Position).X;
            var origin = new Vector2(
                MathF.Round(axisX - size.X / 2f, MidpointRounding.AwayFromZero),
                MathF.Round(tip.Y - NpcMarkerClearance - size.Y));
            if (args.ViewportBounds.Contains((Vector2i) origin) && args.ViewportBounds.Contains((Vector2i) (origin + size)))
                args.ScreenHandle.DrawTextureRect(texture, UIBox2.FromDimensions(origin, size));
        }
    }

    private void DrawGuidance(in OverlayDrawArgs args, EntityUid actor, IReadOnlyList<Wh40kQuestNpcMarker> npcMarkers)
    {
        var guidances = _quests.Guidances;
        if (guidances.Count == 0)
            return;

        var actorPosition = _transform.GetWorldPosition(actor);
        var centre = _eye.WorldToScreen(actorPosition);
        foreach (var guidance in guidances)
        {
            var followingRoute = _quests.TryRoutePosition(actor, guidance, out var target);
            if (!followingRoute && FindVisibleTip(args, guidance, actorPosition, npcMarkers) is { } tip)
            {
                DrawArrow(args.ScreenHandle, tip, Vector2.UnitY);
                continue;
            }

            if ((!followingRoute && !_quests.TryGuidancePosition(guidance, out target)) || target.MapId != args.MapId)
                continue;

            var direction = _eye.WorldToScreen(target.Position) - centre;
            if (direction.LengthSquared() >= 4f)
            {
                direction = Vector2.Normalize(direction);
                DrawArrow(args.ScreenHandle, centre + direction * (22f + ArrowTip.X), direction);
            }
        }
    }

    private Vector2? FindVisibleTip(in OverlayDrawArgs args, Wh40kQuestGuidanceView guidance, Vector2 actorPosition,
        IReadOnlyList<Wh40kQuestNpcMarker> npcMarkers)
    {
        var nearest = float.PositiveInfinity;
        Vector2? tip = null;
        foreach (var marker in guidance.Markers)
        {
            if (!TryGetVisibleTip(args, marker, out var target, out var point))
                continue;

            var distance = (target.Position - actorPosition).LengthSquared();
            if (distance >= nearest)
                continue;

            if (marker.Entity is { } npc)
            {
                var matched = npcMarkers.FirstOrDefault(view => view.Npc == npc);
                if (matched.Npc == npc)
                {
                    var markerHeight = matched.Kind == Wh40kQuestNpcMarkerKind.TurnIn
                        ? _questTurnIn.Height
                        : _questAvailable.Height;
                    point.X = _eye.WorldToScreen(target.Position).X;
                    point.Y -= NpcMarkerClearance + markerHeight * NpcMarkerScale + 4f;
                }
            }
            if (!args.ViewportBounds.Contains((Vector2i) point) || point.Y - ArrowTip.X < args.ViewportBounds.Top)
                continue;

            nearest = distance;
            tip = point;
        }

        return tip;
    }

    private bool TryGetVisibleTip(in OverlayDrawArgs args, Wh40kQuestGuidanceMarker marker, out MapCoordinates target,
        out Vector2 tip)
    {
        target = default;
        tip = default;
        if (args.Viewport.Eye is not { } eye ||
            !TryGetMarkerBounds(marker, eye.Rotation, out target, out var bounds, out var entity) ||
            target.MapId != args.MapId || !args.WorldBounds.Contains(target.Position) ||
            !_occluders.InRangeUnoccluded(eye.Position, target, 0f, entity,
                static (occluder, targetEntity) => occluder.Owner == targetEntity))
            return false;

        var top = MathF.Min(
            MathF.Min(_eye.WorldToScreen(bounds.TopLeft).Y, _eye.WorldToScreen(bounds.TopRight).Y),
            MathF.Min(_eye.WorldToScreen(bounds.BottomLeft).Y, _eye.WorldToScreen(bounds.BottomRight).Y));
        tip = new Vector2(_eye.WorldToScreen(bounds.Center).X, top - TargetTipGap);
        return true;
    }

    private bool TryGetMarkerBounds(Wh40kQuestGuidanceMarker marker, Angle eyeRotation,
        out MapCoordinates target, out Box2Rotated bounds, out EntityUid? entity)
    {
        target = default;
        bounds = default;
        entity = null;
        if (marker.Entity is { } netEntity && _entities.TryGetEntity(netEntity, out var clientEntity) &&
            clientEntity is { } uid && _entities.TryGetComponent(uid, out TransformComponent? xform) &&
            _entities.TryGetComponent(uid, out SpriteComponent? sprite) && sprite.Visible && !sprite.ContainerOccluded &&
            sprite.Color.A > 0.01f)
        {
            var (position, rotation) = _transform.GetWorldPositionRotation(xform);
            target = new MapCoordinates(position, xform.MapID);
            bounds = _sprites.CalculateBounds((uid, sprite), position, rotation, eyeRotation);
            entity = uid;
            return bounds.Box.Width > 0f && bounds.Box.Height > 0f;
        }

        if (marker.PersonalSlot is not { } slot || _quests.Personal.Find(view => view.Id == slot) is not { } personal ||
            !_quests.TryMapPosition(personal.Coordinates, out target) || PersonalTexture(personal) is not { } texture)
            return false;

        var size = (Vector2) texture.Size / EyeManager.PixelsPerMeter;
        bounds = new Box2Rotated(Box2.FromDimensions(target.Position - size / 2f, size), Angle.Zero, target.Position);
        return true;
    }

    private Texture? PersonalTexture(Wh40kQuestTargetView view) =>
        view.Prototype is { } id && _prototypes.TryIndex<EntityPrototype>(id, out var prototype)
            ? _sprites.GetPrototypeIcon(prototype).Default
            : null;

    private static void DrawArrow(DrawingHandleScreen handle, Vector2 tip, Vector2 direction)
    {
        var normal = new Vector2(-direction.Y, direction.X);
        Vector2 Rotate(Vector2 point) => tip + direction * (point.X - ArrowTip.X) + normal * (point.Y - ArrowTip.Y);
        foreach (var (from, to) in Stroke)
            handle.DrawLine(Rotate(from), Rotate(to), ArrowColor);
        foreach (var (from, to) in Details)
            handle.DrawLine(Rotate(from), Rotate(to), ArrowDetailColor);
    }
}
