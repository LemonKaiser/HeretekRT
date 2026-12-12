using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using Content.Client.Administration.Managers;
using Content.Shared._WH40K.Cinema;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.WebView;
using Robust.Shared;
using Robust.Shared.Asynchronous;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Enums;
using Robust.Shared.Graphics;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._WH40K.Cinema;

public sealed partial class Wh40kCinemaSystem : EntitySystem
{
    [Dependency] private IClientAdminManager _admins = default!;
    [Dependency] private IDependencyCollection _dependencies = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private ITaskManager _tasks = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const string PlayerUrl = "https://cinema.heretek.invalid/";
    private const string ReportUrl = PlayerUrl + "report/";
    private const int RequestAudioActivation = -5;
    private const int PlayerApiRecovered = -6;
    private static readonly Keyboard.Key[] ActivationKeys = [Keyboard.Key.F15, Keyboard.Key.F14, Keyboard.Key.F13];
    private static readonly Vector2i PlayerSize = new(480, 270);
    private static readonly ProtoId<ShaderPrototype> UnshadedShader = "unshaded";
    private static readonly TimeSpan SyncInterval = TimeSpan.FromSeconds(0.5);

    private EntityUid? _screen;
    private WebViewControl? _player;
    private EntityUid? _previewScreen;
    private string? _playbackError;
    private IRenderTexture? _target;
    private TimeSpan _nextSync;
    private uint? _playbackId;
    private bool _available;
    private bool _frameReady;
    private bool _activationRequested;

    public override void Initialize()
    {
        _available = _dependencies.TryResolveType<IWebViewManager>(out _);
        _overlays.AddOverlay(new CinemaOverlay(this, _prototypes.Index(UnshadedShader).Instance()));
        SubscribeLocalEvent<Wh40kCinemaComponent, ComponentShutdown>(OnScreenShutdown);
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<CinemaOverlay>();
        StopPlayer();
    }

    public override void FrameUpdate(float frameTime)
    {
        if (!_available || _players.LocalEntity is not { } viewer)
        {
            StopPlayer();
            return;
        }

        var viewerPosition = _transform.GetMapCoordinates(viewer);
        var maxDistanceSquared = Wh40kCinemaComponent.AudienceRange * Wh40kCinemaComponent.AudienceRange;
        var distanceSquared = maxDistanceSquared;
        EntityUid? nearest = null;
        Wh40kCinemaComponent? playback = null;
        var screens = EntityQueryEnumerator<Wh40kCinemaComponent, TransformComponent>();
        while (screens.MoveNext(out var uid, out var screen, out var xform))
        {
            if (screen.VideoId == null || xform.MapID != viewerPosition.MapId)
                continue;

            var distance = Vector2.DistanceSquared(viewerPosition.Position, _transform.GetWorldPosition(xform) + screen.VideoOffset);
            if (uid == _previewScreen && distance < maxDistanceSquared)
            {
                (nearest, playback, distanceSquared) = (uid, screen, distance);
                break;
            }

            if (distance < distanceSquared)
                (nearest, playback, distanceSquared) = (uid, screen, distance);
        }

        if (_screen != nearest)
        {
            StopPlayer();
            if (nearest is { } screen)
                StartPlayer(screen);
        }

        // A new screening should reach the browser immediately, including an identical video queued twice.
        var serverTime = _timing.ServerTime;
        if (_player == null || playback?.VideoId == null || serverTime == TimeSpan.Zero ||
            !Wh40kCinemaComponent.IsValidVideoId(playback.VideoId))
            return;

        var changed = _playbackId != playback.PlaybackId;
        if (changed)
        {
            _playbackError = null;
            _activationRequested = false;
            _playbackId = playback.PlaybackId;
        }

        var seconds = Math.Max(0, ((playback.PausedAt ?? serverTime) - playback.StartedAt).TotalSeconds);
        var paused = playback.PausedAt.HasValue;

        if (_activationRequested && !paused && !_player.IsLoading)
            ActivateBrowserAudio(_player);

        if (!changed && _timing.RealTime < _nextSync)
            return;

        _nextSync = _timing.RealTime + SyncInterval;
        var timestamp = seconds.ToString("F3", CultureInfo.InvariantCulture);
        var gain = 1 - MathF.Sqrt(distanceSquared) / Wh40kCinemaComponent.AudienceRange;
        var volume = _config.GetCVar(CVars.AudioMuteUnfocused) && !_clyde.IsFocused
            ? 0
            : (int) (100 * Math.Clamp(_config.GetCVar(CVars.AudioMasterVolume), 0f, 1f) * gain);
        _player.ExecuteJavaScript($"window.syncCinema?.('{playback.VideoId}', {playback.PlaybackId}, {timestamp}, {(paused ? "true" : "false")}, {volume})");
    }

    private void ActivateBrowserAudio(WebViewControl player)
    {
        if (!_input.Enabled || _ui.KeyboardFocused != null || _ui.ControlFocused != null)
            return;

        _activationRequested = false;
        var key = ActivationKeys.FirstOrDefault(key => !_input.IsKeyDown(key) &&
            !_input.AllBindings.Any(binding => binding.BaseKey == key || binding.Mod1 == key ||
                binding.Mod2 == key || binding.Mod3 == key));
        if (key == Keyboard.Key.Unknown)
            return;

        // Send input only to the cinema WebView. Chromium ignores synthetic DOM events for autoplay.
        player.GrabKeyboardFocus();
        try
        {
            _input.KeyDown(new KeyEventArgs(key, false, false, false, false, false, 0));
            _input.KeyUp(new KeyEventArgs(key, false, false, false, false, false, 0));
        }
        finally
        {
            player.ReleaseKeyboardFocus();
        }
    }

    private void StartPlayer(EntityUid screen)
    {
        var player = new WebViewControl { AlwaysRender = true };
        player.AddResourceRequestHandler(request => OnPlayerRequest(player, request));
        player.AddBeforeBrowseHandler(OnBeforeBrowse);
        player.Url = PlayerUrl;

        // The running browser allocates its texture when the control is resized.
        player.AlwaysActive = true;
        player.SetSize = PlayerSize;
        player.Measure(PlayerSize);
        player.ArrangePixel(UIBox2i.FromDimensions(Vector2i.Zero, PlayerSize));
        _player = player;
        _target = _clyde.CreateRenderTarget(PlayerSize, RenderTargetColorFormat.Rgba8Srgb, new TextureSampleParameters
        {
            Filter = true
        }, nameof(Wh40kCinemaSystem));
        _screen = screen;
    }

    private void StopPlayer()
    {
        if (_player is { } player)
            player.AlwaysActive = false;

        _player = null;
        _screen = null;
        _playbackId = null;
        _playbackError = null;
        _activationRequested = false;
        _target?.Dispose();
        _target = null;
        _frameReady = false;
    }

    private static void OnBeforeBrowse(IBeforeBrowseContext request)
    {
        if (request.Url != PlayerUrl
            && !request.Url.StartsWith("https://www.youtube.com/embed/", StringComparison.Ordinal))
            request.DoCancel();
    }

    private void OnPlayerRequest(WebViewControl player, IRequestHandlerContext request)
    {
        if (!request.Url.StartsWith(PlayerUrl, StringComparison.Ordinal))
            return;

        if (request.Method == "GET")
        {
            if (request.Url == PlayerUrl &&
                _resources.TryContentFileRead("/_WH40K/Cinema/index.html", out var html))
            {
                request.DoRespondStream(html, "text/html");
                return;
            }

            if (request.Url == PlayerUrl + "player.js" &&
                _resources.TryContentFileRead("/_WH40K/Cinema/player.js", out var script))
            {
                request.DoRespondStream(script, "text/javascript");
                return;
            }

            if (request.Url.StartsWith(ReportUrl, StringComparison.Ordinal) &&
                request.RequestInitiator is "https://cinema.heretek.invalid" or PlayerUrl)
            {
                var info = request.Url[ReportUrl.Length..].Split('/');
                if (info.Length == 2 && uint.TryParse(info[0], out var playbackId) && int.TryParse(info[1], out var value))
                {
                    _tasks.RunOnMainThread(() => OnPlayerReport(player, playbackId, value));
                    request.DoRespondStream(new MemoryStream(), "text/plain");
                    return;
                }
            }
        }

        request.DoCancel();
    }

    private void OnPlayerReport(WebViewControl player, uint playbackId, int value)
    {
        if (player != _player || _screen is not { } screen ||
            !TryComp<Wh40kCinemaComponent>(screen, out var playback) || playback.PlaybackId != playbackId)
            return;

        if (value == RequestAudioActivation)
        {
            _activationRequested = true;
            return;
        }

        if (value == PlayerApiRecovered)
        {
            if (_playbackError == Wh40kCinemaPlaybackError.ApiUnavailable.GetLocKey())
                _playbackError = null;
            return;
        }

        if (value <= 0)
        {
            var error = (Wh40kCinemaPlaybackError) value;
            if (!Enum.IsDefined(error))
                return;

            _playbackError = error.GetLocKey();
            _activationRequested = false;
        }

        if (_admins.IsAdmin())
            RaiseNetworkEvent(new Wh40kCinemaPlaybackReportEvent(GetNetEntity(screen), playbackId, value));
    }

    public void OpenPreview(EntityUid screen) => _previewScreen = screen;

    public void ClosePreview(EntityUid screen)
    {
        if (_previewScreen == screen)
            _previewScreen = null;
    }

    public Texture? GetPreview(EntityUid screen, out string? error)
    {
        error = !_available ? "wh40k-cinema-preview-unavailable" : _screen == screen ? _playbackError : null;
        return error == null && _screen == screen && _frameReady && _player?.IsLoading == false ? _target?.Texture : null;
    }

    private void OnScreenShutdown(Entity<Wh40kCinemaComponent> screen, ref ComponentShutdown args)
    {
        ClosePreview(screen);
        if (_screen == screen.Owner)
            StopPlayer();
    }

    private sealed class CinemaOverlay(Wh40kCinemaSystem cinema, ShaderInstance unshaded) : Overlay
    {
        public override OverlaySpace Space => OverlaySpace.ScreenSpaceBelowWorld | OverlaySpace.WorldSpaceBelowFOV;

        protected override void Draw(in OverlayDrawArgs args)
        {
            if (cinema._player is not { } player || cinema._target is not { } target)
                return;

            if (args.Space == OverlaySpace.ScreenSpaceBelowWorld)
            {
                // Capture the browser outside the world lighting pass, so the preview and the world share a clean frame.
                var handle = args.RenderHandle;
                handle.RenderInRenderTarget(target, () =>
                {
                    handle.SetScissor(null);
                    handle.DrawingHandleScreen.SetTransform(Matrix3x2.Identity);
                    cinema._ui.RenderControl(handle, player, Vector2i.Zero);
                }, Color.Black);
                cinema._frameReady = true;
                return;
            }

            if (!cinema._frameReady ||
                !cinema.TryComp<TransformComponent>(cinema._screen, out var xform) || xform.MapID != args.MapId ||
                !cinema.TryComp<Wh40kCinemaComponent>(cinema._screen, out var screen))
                return;

            var position = cinema._transform.GetWorldPosition(xform) + screen.VideoOffset;
            var bezel = Box2.CenteredAround(position, screen.VideoSize);
            if (!args.WorldAABB.Intersects(bezel))
                return;

            var aspect = (float) PlayerSize.X / PlayerSize.Y;
            var width = Math.Min(screen.VideoSize.X, screen.VideoSize.Y * aspect);
            var area = Box2.CenteredAround(position, new Vector2(width, width / aspect));
            args.WorldHandle.UseShader(unshaded);
            args.WorldHandle.DrawRect(bezel, Color.Black);
            args.WorldHandle.DrawTextureRect(target.Texture, area);
        }
    }
}
