using System.Linq;
using Content.Shared._WH40K.Story;
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;

namespace Content.Client._WH40K.Story;

/// <summary>
/// Tracks entities whose sprites and lights are temporarily hidden on this client for private story scenes.
/// Re-applies hide state when hidden entities re-enter PVS.
/// </summary>
public sealed partial class Wh40kPrivateSceneHideSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedPointLightSystem _pointLight = default!;

    private readonly HashSet<NetEntity> _hiddenNetIds = new();
    private readonly HashSet<EntityUid> _hidden = new();
    private readonly Dictionary<EntityUid, bool> _hiddenLightPrevEnabled = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<Wh40kPrivateSceneHideEntityEvent>(OnHideEntity);
        SubscribeLocalEvent<EntityTerminatingEvent>(OnEntityTerminating);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnLocalPlayerDetached);
    }

    private void ApplyHide(EntityUid uid)
    {
        if (TryComp<SpriteComponent>(uid, out var sprite))
        {
            _hidden.Add(uid);
            _sprite.SetVisible((uid, sprite), false);
        }

        if (TryComp<PointLightComponent>(uid, out var light))
        {
            _hiddenLightPrevEnabled.TryAdd(uid, light.Enabled);
            if (light.Enabled)
                _pointLight.SetEnabled(uid, false, light);
        }
    }

    private void RestoreHide(EntityUid uid)
    {
        if (_hidden.Remove(uid) && TryComp<SpriteComponent>(uid, out var sprite))
            _sprite.SetVisible((uid, sprite), true);

        if (_hiddenLightPrevEnabled.Remove(uid, out var wasEnabled) && TryComp<PointLightComponent>(uid, out var light))
            _pointLight.SetEnabled(uid, wasEnabled, light);
    }

    private void OnHideEntity(Wh40kPrivateSceneHideEntityEvent ev)
    {
        if (ev.Hidden)
        {
            _hiddenNetIds.Add(ev.Entity);
            if (TryGetEntity(ev.Entity, out var uid))
                ApplyHide(uid.Value);
            return;
        }

        _hiddenNetIds.Remove(ev.Entity);
        if (TryGetEntity(ev.Entity, out var restoreUid))
            RestoreHide(restoreUid.Value);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        if (_hiddenNetIds.Count == 0)
            return;

        foreach (var netId in _hiddenNetIds)
        {
            if (!TryGetEntity(netId, out var uid))
                continue;

            var needsHide = !_hidden.Contains(uid.Value) ||
                            (TryComp<SpriteComponent>(uid.Value, out var sprite) && sprite.Visible) ||
                            (TryComp<PointLightComponent>(uid.Value, out var light) && light.Enabled);
            if (needsHide)
                ApplyHide(uid.Value);
        }
    }

    private void OnEntityTerminating(ref EntityTerminatingEvent ev)
    {
        // Keep _hiddenNetIds entry so PVS re-entry re-applies hide automatically.
        _hidden.Remove(ev.Entity);
        _hiddenLightPrevEnabled.Remove(ev.Entity);
    }

    private void OnLocalPlayerDetached(LocalPlayerDetachedEvent ev)
    {
        foreach (var uid in _hidden.ToArray())
            RestoreHide(uid);

        foreach (var (uid, wasEnabled) in _hiddenLightPrevEnabled.ToArray())
        {
            if (TryComp<PointLightComponent>(uid, out var light))
                _pointLight.SetEnabled(uid, wasEnabled, light);
        }

        _hiddenNetIds.Clear();
        _hidden.Clear();
        _hiddenLightPrevEnabled.Clear();
    }
}
