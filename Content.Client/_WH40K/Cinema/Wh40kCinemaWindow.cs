using System.Numerics;
using Content.Client.Administration.Managers;
using Content.Shared._WH40K.Cinema;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client._WH40K.Cinema;

public sealed class Wh40kCinemaWindow : DefaultWindow
{
    private readonly TextureRect _preview;
    private readonly Label _previewStatus;
    private readonly Label _current;
    private readonly LineEdit _link;
    private readonly Label _feedback;
    private readonly Button _playNow;
    private readonly Button _enqueue;
    private readonly Button _pause;
    private readonly Button _restart;
    private readonly Button _skip;
    private readonly Button _stop;
    private readonly TabContainer _tabs;
    private readonly GridContainer _transport;
    private readonly BoxContainer _controls;
    private readonly BoxContainer _queue;

    private readonly EntityUid _screen;
    private readonly IClientAdminManager _admins;
    private readonly Wh40kCinemaSystem _cinema;
    private Wh40kCinemaUiState? _state;
    private string? _lastPreviewStatus;
    private Vector2 _viewportSize;

    public event Action<Wh40kCinemaControlMessage>? OnControl;

    public Wh40kCinemaWindow(EntityUid screen)
    {
        _screen = screen;
        _admins = IoCManager.Resolve<IClientAdminManager>();
        _cinema = IoCManager.Resolve<IEntityManager>().System<Wh40kCinemaSystem>();
        Title = Loc.GetString("wh40k-cinema-menu");
        SetSize = new Vector2(640, 520);
        var playback = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 7,
            HorizontalExpand = true,
        };
        var video = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat { BackgroundColor = Color.Black },
            MinHeight = 140,
            VerticalExpand = true,
        };
        _preview = new TextureRect
        {
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            CanShrink = true,
        };
        _previewStatus = new Label
        {
            Text = Loc.GetString("wh40k-cinema-idle"),
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
        };
        video.AddChild(_preview);
        video.AddChild(_previewStatus);

        _current = new Label { Visible = false };
        _link = new LineEdit
        {
            PlaceHolder = Loc.GetString("wh40k-cinema-link-placeholder"),
            HorizontalExpand = true,
        };
        _feedback = new Label { FontColorOverride = Color.Salmon };
        _link.OnTextEntered += _ => SendLink(Wh40kCinemaAction.Queue);
        _link.OnTextChanged += _ =>
        {
            _feedback.Text = string.Empty;
            UpdateButtons();
        };

        var input = new GridContainer { Columns = 2, HSeparationOverride = 5 };
        _playNow = new Button { Text = Loc.GetString("wh40k-cinema-play-now") };
        _playNow.OnPressed += _ => SendLink(Wh40kCinemaAction.PlayNow);
        _enqueue = new Button { Text = Loc.GetString("wh40k-cinema-add") };
        _enqueue.OnPressed += _ => SendLink(Wh40kCinemaAction.Queue);
        input.AddChild(_playNow);
        input.AddChild(_enqueue);

        _transport = new GridContainer { Columns = 2, HSeparationOverride = 5, VSeparationOverride = 5 };
        _pause = AddControl(_transport, Wh40kCinemaAction.TogglePause, "wh40k-cinema-pause");
        _restart = AddControl(_transport, Wh40kCinemaAction.Restart, "wh40k-cinema-restart");
        _skip = AddControl(_transport, Wh40kCinemaAction.Skip, "wh40k-cinema-skip");
        _stop = AddControl(_transport, Wh40kCinemaAction.Stop, "wh40k-cinema-stop");
        _stop.ToolTip = Loc.GetString("wh40k-cinema-stop-tooltip");

        _controls = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 7,
            Visible = _admins.IsAdmin(),
        };
        _controls.AddChild(_transport);
        _controls.AddChild(_link);
        _controls.AddChild(input);
        _controls.AddChild(_feedback);
        playback.AddChild(_current);
        playback.AddChild(video);
        playback.AddChild(_controls);

        _queue = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
        _tabs = new TabContainer();
        _tabs.AddChild(new ScrollContainer { Children = { playback } });
        _tabs.AddChild(new ScrollContainer { Children = { _queue } });
        _tabs.SetTabTitle(0, Loc.GetString("wh40k-cinema-screening"));
        _tabs.SetTabTitle(1, Loc.GetString("wh40k-cinema-queue", ("count", 0)));
        Contents.AddChild(_tabs);
        UpdateButtons();
    }

    public void OpenForViewport()
    {
        FitToViewport();
        OpenCentered();
    }

    public void UpdateState(Wh40kCinemaUiState state)
    {
        _state = state;
        _current.Visible = state.VideoId != null;
        _current.Text = state.VideoId == null
            ? Loc.GetString("wh40k-cinema-idle")
            : Loc.GetString(state.Paused ? "wh40k-cinema-paused" : "wh40k-cinema-playing", ("video", state.VideoId));
        _pause.Text = Loc.GetString(state.Paused ? "wh40k-cinema-resume" : "wh40k-cinema-pause");
        _tabs.SetTabTitle(1, Loc.GetString("wh40k-cinema-queue", ("count", state.Queue.Length)));
        UpdateQueue(state);
        UpdateButtons();
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();
        _admins.AdminStatusUpdated += RefreshAdminAccess;
        RefreshAdminAccess();
    }

    protected override void ExitedTree()
    {
        _admins.AdminStatusUpdated -= RefreshAdminAccess;
        base.ExitedTree();
    }

    private void RefreshAdminAccess()
    {
        _controls.Visible = _admins.IsAdmin();
        if (_state is { } state)
            UpdateQueue(state);
    }

    private void UpdateQueue(Wh40kCinemaUiState state)
    {
        _queue.RemoveAllChildren();
        var canControl = _admins.IsAdmin();

        for (var index = 0; index < state.Queue.Length; index++)
        {
            var row = new BoxContainer { SeparationOverride = 4 };
            row.AddChild(new Label
            {
                Text = Loc.GetString("wh40k-cinema-queue-entry", ("position", index + 1), ("video", state.Queue[index])),
                HorizontalExpand = true,
            });
            if (canControl)
            {
                var entry = index;
                var remove = new Button { Text = "×", ToolTip = Loc.GetString("wh40k-cinema-remove") };
                remove.OnPressed += _ => SendControl(Wh40kCinemaAction.Remove, queueIndex: entry);
                row.AddChild(remove);
            }
            _queue.AddChild(row);
        }

        if (state.Queue.Length == 0)
            _queue.AddChild(new Label { Text = Loc.GetString("wh40k-cinema-queue-empty") });
    }

    public void ShowResult(Wh40kCinemaControlResult result)
    {
        _feedback.Text = result.Error is { } error ? Loc.GetString(error) : string.Empty;
        if (result.SubmittedUrl == _link.Text.Trim())
            _link.SetText(string.Empty, invokeEvent: true);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        FitToViewport();
        var columns = Size.X >= 555 ? 4 : 2;
        if (_transport.Columns != columns)
            _transport.Columns = columns;

        var status = _state?.LastError?.GetLocKey() ?? "wh40k-cinema-idle";
        Texture? texture = null;
        if (_state?.VideoId != null)
        {
            texture = _cinema.GetPreview(_screen, out var error);
            status = error ?? (texture == null ? "wh40k-cinema-loading" : string.Empty);
        }

        if (_preview.Texture != texture)
            _preview.Texture = texture;
        if (_lastPreviewStatus == status)
            return;

        _lastPreviewStatus = status;
        _previewStatus.Visible = status.Length != 0;
        if (_previewStatus.Visible)
            _previewStatus.Text = Loc.GetString(status);
    }

    private void FitToViewport()
    {
        var window = Window ?? UserInterfaceManager.RootControl.Window;
        var scale = Window == null ? UserInterfaceManager.RootControl.UIScale : UIScale;
        var viewport = window.RenderTarget.Size / scale;
        if (viewport.X <= 0 || viewport.Y <= 0)
            return;

        if (_viewportSize != viewport)
        {
            _viewportSize = viewport;
            MaxSize = Vector2.Max(Vector2.One, viewport - new Vector2(16));
            SetSize = Vector2.Min(SetSize, MaxSize);
        }

        if (IsOpen)
        {
            var position = Vector2.Clamp(Position, Vector2.Zero, Vector2.Max(viewport - Size, Vector2.Zero));
            if (position != Position)
                LayoutContainer.SetPosition(this, position);
        }
    }

    private Button AddControl(Container row, Wh40kCinemaAction action, string label)
    {
        var button = new Button { Text = Loc.GetString(label), HorizontalExpand = true };
        button.OnPressed += _ => SendControl(action);
        row.AddChild(button);
        return button;
    }

    private void UpdateButtons()
    {
        var canSubmit = _state != null && !string.IsNullOrWhiteSpace(_link.Text);
        _playNow.Disabled = _enqueue.Disabled = !canSubmit;
        var hasVideo = _state?.VideoId != null;
        _pause.Disabled = _restart.Disabled = !hasVideo;
        _skip.Disabled = _stop.Disabled = !hasVideo && _state?.Queue.Length is not > 0;
    }

    private void SendLink(Wh40kCinemaAction action)
    {
        var url = _link.Text.Trim();
        if (url.Length == 0 || url.Length > Wh40kCinemaComponent.MaximumLinkLength)
        {
            _feedback.Text = Loc.GetString("wh40k-cinema-invalid-link");
            return;
        }

        SendControl(action, url);
    }

    private void SendControl(Wh40kCinemaAction action, string? url = null, int queueIndex = -1)
    {
        if (_state != null && _admins.IsAdmin())
            OnControl?.Invoke(new Wh40kCinemaControlMessage(action, _state.Revision, url, queueIndex));
    }
}
