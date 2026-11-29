using System.Numerics;
using System.Runtime.InteropServices;
using Robust.Client.Graphics;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;

namespace Content.Client._WH40K.Visuals.WorldEffects;

/// <summary>Clips the renderer's hard field of view to the shadows actually cast by occluder polygons.</summary>
public sealed partial class WallOcclusionOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> MaskShader = "StencilMask";
    private static readonly ProtoId<ShaderPrototype> ClearShader = "StencilClear";
    private static readonly ProtoId<ShaderPrototype> FovShader = "Wh40kWallOcclusion";
    private static readonly ProtoId<ShaderPrototype> EqualShader = "StencilEqualDraw";

    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private ILightManager _light = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private readonly OccluderSystem _occluders;
    private readonly SharedMapSystem _maps;
    private readonly SharedTransformSystem _transforms;
    private readonly ShaderInstance _clear;
    private readonly ShaderInstance _mask;
    private readonly ShaderInstance _fov;
    private readonly List<Entity<OccluderComponent, TransformComponent>> _nearby = new();
    private readonly Vector2[] _corners = new Vector2[PhysicsConstants.MaxPolygonVertices];
    private readonly List<Vector2> _triangles = new();
    private IClydeViewport? _viewport;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public WallOcclusionOverlay()
    {
        IoCManager.InjectDependencies(this);
        _occluders = _entities.System<OccluderSystem>();
        _maps = _entities.System<SharedMapSystem>();
        _transforms = _entities.System<SharedTransformSystem>();
        _clear = _prototypes.Index(ClearShader).Instance();
        var mask = _prototypes.Index(MaskShader).Instance();
        _mask = mask.Duplicate();
        _mask.Stencil = mask.Stencil with { Func = StencilFunc.NotEqual };
        _fov = _prototypes.Index(FovShader).InstanceUnique();
        _fov.Stencil = _prototypes.Index(EqualShader).Instance().Stencil;
        ZIndex = int.MaxValue;
    }

    public void RenderViewport(IClydeViewport viewport)
    {
        var eye = viewport.Eye;
        if (!_light.Enabled || !_light.DrawHardFov || eye is not { DrawFov: true, DrawLight: true }
            || !_entities.TryGetComponent(_maps.GetMapOrInvalid(eye.Position.MapId), out MapComponent? map)
            || !map.LightingEnabled)
        {
            viewport.Render();
            return;
        }

        _viewport = viewport;
        _light.DrawHardFov = false;
        try
        {
            viewport.Render();
        }
        finally
        {
            _light.DrawHardFov = true;
            _viewport = null;
        }
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args) => args.Viewport == _viewport;

    protected override void Draw(in OverlayDrawArgs args)
    {
        var eye = args.Viewport.Eye!.Position.Position;
        var bounds = args.WorldAABB;
        var queryBounds = bounds.Union(new Box2(eye, eye));
        var reach = 2f * queryBounds.Size.Length();
        _nearby.Clear();
        _occluders.QueryAabb(_nearby, args.MapId, queryBounds);
        _triangles.Clear();

        var eyeInside = false;
        foreach (var occluder in _nearby)
        {
            var polygon = occluder.Comp1.Polygon;
            if (!occluder.Comp1.Enabled || polygon.Length < 3)
                continue;

            var transform = _transforms.GetWorldMatrix(occluder.Comp2);
            transform.Translation -= eye;
            var corners = _corners.AsSpan(0, polygon.Length);
            for (var i = 0; i < polygon.Length; i++)
                corners[i] = Vector2.Transform(polygon[i], transform);

            if (ProjectShadow(corners, reach, _triangles))
            {
                eyeInside = true;
                break;
            }
        }

        if (_triangles.Count == 0 && !eyeInside)
            return;

        var handle = args.WorldHandle;
        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(_clear);
        handle.DrawRect(bounds, Color.White);
        handle.UseShader(_mask);
        if (eyeInside)
        {
            handle.DrawRect(bounds, Color.White);
        }
        else
        {
            handle.SetTransform(Matrix3x2.CreateTranslation(eye));
            var triangles = CollectionsMarshal.AsSpan(_triangles);
            const int batchSize = 3 * 2048;
            for (var i = 0; i < triangles.Length; i += batchSize)
                handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, triangles.Slice(i, Math.Min(batchSize, triangles.Length - i)), Color.White);
            handle.SetTransform(Matrix3x2.Identity);
        }

        _fov.SetParameter("depthMap", args.Viewport.FovRenderTarget.Texture);
        _fov.SetParameter("offset", bounds.BottomLeft - eye);
        _fov.SetParameter("size", bounds.Size);
        var color = Color.TryParse(_config.GetCVar(CVars.RenderFOVColor), out var configured) ? configured : Color.Black;
        _fov.SetParameter("occludeColor", color);
        handle.UseShader(_fov);
        handle.DrawRect(bounds, Color.White);
        handle.UseShader(_clear);
        handle.DrawRect(bounds, Color.White);
        handle.UseShader(null);
    }

    /// <summary>Projects each face that the eye can hit first. The vertices are relative to the eye.</summary>
    private static bool ProjectShadow(ReadOnlySpan<Vector2> polygon, float reach, List<Vector2> triangles)
    {
        var winding = Vector2.Cross(polygon[1] - polygon[0], polygon[2] - polygon[1]);
        var start = triangles.Count;
        for (var i = 0; i < polygon.Length; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Length];
            var cross = Vector2.Cross(a, b);
            if (cross * winding >= 0f)
                continue;

            var lengthA = a.Length();
            var lengthB = b.Length();
            var directionA = a / lengthA;
            var directionB = b / lengthB;
            var farA = directionA * MathF.Max(reach, lengthA);
            var farB = directionB * MathF.Max(reach, lengthB);
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(farB);

            // Split wide fans so their far edge stays outside the viewport even beside a wall.
            if (Vector2.Dot(directionA, directionB) < 0f)
            {
                var middleDirection = directionA + directionB;
                if (middleDirection.LengthSquared() < 1e-8f)
                    middleDirection = new Vector2(-directionA.Y, directionA.X) * MathF.Sign(cross);

                var middle = Vector2.Normalize(middleDirection) * reach;
                triangles.Add(a);
                triangles.Add(farB);
                triangles.Add(middle);
                farB = middle;
            }

            triangles.Add(a);
            triangles.Add(farB);
            triangles.Add(farA);
        }

        return triangles.Count == start;
    }

    protected override void DisposeBehavior()
    {
        _fov.Dispose();
        _mask.Dispose();
        base.DisposeBehavior();
    }
}
