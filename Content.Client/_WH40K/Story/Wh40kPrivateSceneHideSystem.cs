using Content.Shared._WH40K.Phantoms;
using Content.Shared.GameTicking;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Client._WH40K.Story;

/// <summary>
/// Reconcile originals with the replacements actually present in this frame. Two simultaneous
/// replacements for the same furniture keep the original hidden until the last copy leaves.
/// </summary>
public sealed partial class Wh40kPrivateSceneHideSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedPointLightSystem _pointLight = default!;

    private readonly HashSet<EntityUid> _replaced = new();
    private readonly Dictionary<EntityUid, bool> _sprites = new();
    private readonly Dictionary<EntityUid, bool> _lights = new();
    private readonly List<EntityUid> _restore = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<RoundRestartCleanupEvent>(_ => Clear());
    }

    public override void Shutdown()
    {
        Clear();
        base.Shutdown();
    }

    private void Clear()
    {
        _replaced.Clear();
        _sprites.Clear();
        _lights.Clear();
        _restore.Clear();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        _replaced.Clear();
        var query = EntityQueryEnumerator<Wh40kPhantomReplacementComponent, TransformComponent>();
        while (query.MoveNext(out _, out var replacement, out var transform))
        {
            if (transform.MapID == MapId.Nullspace ||
                !TryGetEntity(replacement.Original, out var uid) ||
                !TryComp(uid, out TransformComponent? original) || original.MapID != transform.MapID ||
                !_replaced.Add(uid.Value))
                continue;

            if (TryComp<SpriteComponent>(uid, out var sprite))
            {
                _sprites.TryAdd(uid.Value, sprite.Visible);
                if (sprite.Visible)
                    _sprite.SetVisible((uid.Value, sprite), false);
            }

            if (TryComp<PointLightComponent>(uid, out var light))
            {
                _lights.TryAdd(uid.Value, light.Enabled);
                if (light.Enabled)
                    _pointLight.SetEnabled(uid.Value, false, light);
            }
        }

        _restore.Clear();
        foreach (var uid in _sprites.Keys)
        {
            if (!_replaced.Contains(uid))
                _restore.Add(uid);
        }

        foreach (var uid in _restore)
        {
            var visible = _sprites[uid];
            _sprites.Remove(uid);
            if (TryComp<SpriteComponent>(uid, out var sprite))
                _sprite.SetVisible((uid, sprite), visible);
        }

        _restore.Clear();
        foreach (var uid in _lights.Keys)
        {
            if (!_replaced.Contains(uid))
                _restore.Add(uid);
        }

        foreach (var uid in _restore)
        {
            var enabled = _lights[uid];
            _lights.Remove(uid);
            if (TryComp<PointLightComponent>(uid, out var light))
                _pointLight.SetEnabled(uid, enabled, light);
        }
    }
}
