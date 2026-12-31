using Content.Shared.GameTicking;
using Content.Shared._WH40K.Quests;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._WH40K.Quests;

public sealed partial class Wh40kQuestClientSystem : EntitySystem
{
    private const string JournalIconPath = "/Textures/_WH40K/Interface/PDA/Applications/quest.png";

    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IResourceCache _resources = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;

    private Wh40kQuestClientView _view = new();
    private Wh40kQuestJournalWindow? _window;
    private Texture? _journalIcon;
    private Dictionary<Wh40kQuestCategory, OwnedTexture>? _glyphs;
    private Wh40kQuestOverlay? _overlay;
    private Wh40kQuestNpcMarkersEvent? _npcMarkers;

    internal List<Wh40kQuestTargetView> Personal { get; private set; } = new();
    internal IReadOnlyList<Wh40kQuestGuidanceView> Guidances => _view.Guidances;
    internal event Action? JournalChanged;
    internal (int Active, int Ready) JournalCounts => _view.Counts;
    internal Texture JournalIcon => _journalIcon ??= _resources.GetResource<TextureResource>(JournalIconPath).Texture;

    public override void Initialize()
    {
        SubscribeNetworkEvent<Wh40kQuestJournalEvent>(OnJournal);
        SubscribeNetworkEvent<Wh40kQuestTargetViewEvent>(OnTargets);
        SubscribeNetworkEvent<Wh40kQuestNpcMarkersEvent>(args => _npcMarkers = args);
        SubscribeNetworkEvent<RoundRestartCleanupEvent>(_ => ClearView());
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(_ => ClearView());
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(_ => RequestView());
        _overlay = new Wh40kQuestOverlay(this);
        _overlays.AddOverlay(_overlay);
        CommandBinds.Builder.Bind(EngineKeyFunctions.Use, new PointerInputCmdHandler(OnUse, outsidePrediction: true))
            .Register<Wh40kQuestClientSystem>();
    }

    public override void Shutdown()
    {
        CommandBinds.Unregister<Wh40kQuestClientSystem>();
        if (_overlay != null)
        {
            _overlays.RemoveOverlay(_overlay);
            _overlay.Dispose();
        }
        _window?.Close();
        _journalIcon = null;
        if (_glyphs != null)
        {
            foreach (var texture in _glyphs.Values)
                texture.Dispose();
            _glyphs = null;
        }
        base.Shutdown();
    }

    private void ClearView()
    {
        _window?.Close();
        _window = null;
        _view = new();
        JournalChanged?.Invoke();
        Personal = [];
        _npcMarkers = null;
    }

    public void OpenJournal()
    {
        if (_window == null)
        {
            _glyphs ??= Wh40kQuestGlyph.CreateAll(_clyde);
            _window = new Wh40kQuestJournalWindow(_view, _glyphs);
            _window.TrackPressed += ToggleTracking;
            _window.AbandonPressed += attempt => RaiseNetworkEvent(new Wh40kQuestAbandonEvent(attempt));
        }

        if (_window.IsOpen)
            _window.MoveToFront();
        else
        {
            _window.Refresh();
            _window.OpenCentered();
        }
        RequestView();
    }

    private void OnJournal(Wh40kQuestJournalEvent args)
    {
        _view.ApplyJournal(args, _timing.RealTime);
        JournalChanged?.Invoke();
        if (_window is { IsOpen: true })
            _window.Refresh();
    }

    private void OnTargets(Wh40kQuestTargetViewEvent args)
    {
        Personal = args.Personal;
        _view.ApplyTargets(args);
    }

    private void RequestView() => RaiseNetworkEvent(new Wh40kQuestViewRequestEvent(null));

    internal IReadOnlyList<Wh40kQuestNpcMarker> GetNpcMarkers(EntityUid actor) =>
        _npcMarkers is { } view && view.Actor == GetNetEntity(actor) ? view.Markers : [];

    internal bool TryMapPosition(NetCoordinates coordinates, out MapCoordinates position)
    {
        position = default;
        if (!TryGetEntity(coordinates.NetEntity, out var parent) || parent == null || TerminatingOrDeleted(parent.Value))
            return false;
        position = _transform.ToMapCoordinates(new EntityCoordinates(parent.Value, coordinates.Position));
        return position.MapId != MapId.Nullspace;
    }

    internal bool TryGuidancePosition(Wh40kQuestGuidanceView guidance, out MapCoordinates position)
    {
        if (TryMapPosition(guidance.Coordinates, out position))
            return true;

        if (guidance.MapPosition is { } fallback)
        {
            position = fallback;
            return true;
        }

        position = default;
        return false;
    }

    private bool OnUse(in PointerInputCmdHandler.PointerInputCmdArgs input)
    {
        if (!input.Coordinates.IsValid(EntityManager) ||
            TargetUnderCursor(_transform.ToMapCoordinates(input.Coordinates)) is not { } id)
            return false;

        RaiseNetworkEvent(new Wh40kQuestTargetClickEvent(id));
        return true;
    }

    internal Guid? TargetUnderCursor(MapCoordinates cursor)
    {
        if (Personal.Count == 0 || _player.LocalEntity is not { } body ||
            TryComp(body, out MobStateComponent? state) && state.CurrentState != MobState.Alive ||
            !TryComp(body, out TransformComponent? transform) || cursor.MapId != transform.MapID)
            return null;

        var actor = _transform.GetWorldPosition(body);
        Guid? hovered = null;
        var closest = 0.25f;
        foreach (var target in Personal)
        {
            if (!TryMapPosition(target.Coordinates, out var point) || point.MapId != cursor.MapId ||
                (point.Position - actor).LengthSquared() > 4f)
                continue;

            var distance = (point.Position - cursor.Position).LengthSquared();
            if (distance > closest)
                continue;

            closest = distance;
            hovered = target.Id;
        }
        return hovered;
    }

    internal void ToggleTracking(Guid attempt)
    {
        _view.ToggleTracking(attempt);
        RaiseNetworkEvent(new Wh40kQuestViewRequestEvent(_view.Tracked, setTracked: true));
        _window?.Refresh();
    }
}
