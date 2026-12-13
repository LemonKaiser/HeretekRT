using Content.Server.Administration.Managers;
using Content.Shared._WH40K.Cinema;
using Content.Shared.ActionBlocker;
using Content.Shared.Interaction;
using Robust.Server.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Server._WH40K.Cinema;

public sealed partial class Wh40kCinemaSystem : EntitySystem
{
    [Dependency] private IAdminManager _admins = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const int QueueLimit = 10;
    private const float InteractionRange = 3f;
    private const int MinViewerAdvanceDuration = 5;
    private static readonly TimeSpan RequestInterval = TimeSpan.FromSeconds(0.5);
    private readonly Dictionary<EntityUid, Screening> _screenings = new();

    private sealed class Screening
    {
        public readonly List<string> Queue = new();
        public readonly HashSet<NetUserId> EndReporters = new();
        public uint EndReportPlaybackId;
        public uint Revision;
        public TimeSpan NextRequest;
    }

    public override void Initialize()
    {
        SubscribeLocalEvent<Wh40kCinemaComponent, ComponentShutdown>(OnScreenShutdown);
        SubscribeLocalEvent<Wh40kCinemaComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<Wh40kCinemaComponent, Wh40kCinemaControlMessage>(OnControl);
        SubscribeNetworkEvent<Wh40kCinemaPlaybackReportEvent>(OnPlaybackReport);
    }

    private void OnScreenShutdown(Entity<Wh40kCinemaComponent> screen, ref ComponentShutdown args)
        => _screenings.Remove(screen);

    private void OnUiOpened(Entity<Wh40kCinemaComponent> screen, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey.Equals(Wh40kCinemaUiKey.Key))
            Publish(screen, GetScreening(screen));
    }

    private void OnControl(EntityUid uid, Wh40kCinemaComponent component, Wh40kCinemaControlMessage request)
    {
        if (!request.UiKey.Equals(Wh40kCinemaUiKey.Key) ||
            !_admins.IsAdmin(request.Actor) ||
            !CanInteractWithScreen(request.Actor, uid))
            return;

        var screen = new Entity<Wh40kCinemaComponent>(uid, component);
        var screening = GetScreening(uid);
        var editsLink = request.Action is Wh40kCinemaAction.Queue or Wh40kCinemaAction.PlayNow;
        var error = screening.NextRequest > _timing.RealTime
            ? "wh40k-cinema-slow-down"
            : ApplyControl(screen, screening, request);
        _ui.ServerSendUiMessage(uid, Wh40kCinemaUiKey.Key,
            new Wh40kCinemaControlResult(error, editsLink && error == null ? request.Url : null), request.Actor);
    }

    private bool CanInteractWithScreen(EntityUid actor, EntityUid screen)
        => _blocker.CanInteract(actor, screen) && _interaction.InRangeUnobstructed(actor, screen, InteractionRange);

    private string? ApplyControl(Entity<Wh40kCinemaComponent> screen, Screening screening, Wh40kCinemaControlMessage request)
    {
        if (request.Revision != screening.Revision && request.Action != Wh40kCinemaAction.Queue)
            return "wh40k-cinema-screen-changed";

        if (request.Action is Wh40kCinemaAction.Queue or Wh40kCinemaAction.PlayNow)
        {
            var error = AddVideo(screen, screening, request.Url, request.Action == Wh40kCinemaAction.PlayNow);
            if (error == null)
                screening.NextRequest = _timing.RealTime + RequestInterval;

            return error;
        }

        switch (request.Action)
        {
            case Wh40kCinemaAction.TogglePause when screen.Comp.VideoId != null:
                if (screen.Comp.PausedAt is { } pausedAt)
                {
                    screen.Comp.StartedAt += _timing.RealTime - pausedAt;
                    screen.Comp.PausedAt = null;
                }
                else
                {
                    screen.Comp.PausedAt = _timing.RealTime;
                }

                Dirty(screen, screen.Comp);
                break;
            case Wh40kCinemaAction.Restart when screen.Comp.VideoId != null:
                SetVideo(screen, screen.Comp.VideoId);
                break;
            case Wh40kCinemaAction.Skip when screen.Comp.VideoId != null || screening.Queue.Count > 0:
                PlayNext(screen, screening);
                break;
            case Wh40kCinemaAction.Stop:
                screening.Queue.Clear();
                SetVideo(screen, null);
                break;
            case Wh40kCinemaAction.Remove when request.QueueIndex >= 0 && request.QueueIndex < screening.Queue.Count:
                screening.Queue.RemoveAt(request.QueueIndex);
                break;
            default:
                return "wh40k-cinema-screen-changed";
        }

        screening.NextRequest = _timing.RealTime + RequestInterval;
        PublishChange(screen, screening);
        return null;
    }

    private bool IsInAudienceRange(EntityUid user, EntityUid screen)
        => _transform.GetMapCoordinates(user).InRange(_transform.GetMapCoordinates(screen), Wh40kCinemaComponent.AudienceRange + 1);

    private void OnPlaybackReport(Wh40kCinemaPlaybackReportEvent request, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user ||
            !TryGetEntity(request.Screen, out var uid) ||
            !TryComp<Wh40kCinemaComponent>(uid, out var component) ||
            component.VideoId == null || component.PlaybackId != request.PlaybackId ||
            !IsInAudienceRange(user, uid.Value))
            return;

        var isAdmin = _admins.IsAdmin(args.SenderSession);
        var screen = new Entity<Wh40kCinemaComponent>(uid.Value, component);
        if (request.Result <= 0)
        {
            // A browser error describes this viewer's player. The shared screening can still be playing.
            var error = (Wh40kCinemaPlaybackError) request.Result;
            if (isAdmin && Enum.IsDefined(error))
            {
                var elapsed = ((component.PausedAt ?? _timing.RealTime) - component.StartedAt).TotalSeconds;
                Log.Info($"Cinema viewer error: screen={uid.Value}, playback={request.PlaybackId}, elapsed={elapsed:F1}s, error={error}");
            }
            return;
        }

        if (component.PausedAt != null ||
            TimeSpan.FromSeconds(request.Result) > _timing.RealTime - component.StartedAt + TimeSpan.FromSeconds(1))
            return;

        var screening = GetScreening(screen);
        if (!isAdmin)
        {
            if (request.Result < MinViewerAdvanceDuration)
                return;

            if (screening.EndReportPlaybackId != request.PlaybackId)
            {
                screening.EndReportPlaybackId = request.PlaybackId;
                screening.EndReporters.Clear();
            }

            screening.EndReporters.Add(args.SenderSession.UserId);
            // Require either 2 agreeing viewers or a single viewer when no admin is present in the audience.
            if (screening.EndReporters.Count < 2 && HasAdminInAudience(uid.Value))
                return;
        }

        Log.Info($"Cinema playback ended: screen={uid.Value}, playback={request.PlaybackId}, duration={request.Result}s");
        screening.EndReporters.Clear();
        PlayNext(screen, screening);
        PublishChange(screen, screening);
    }

    private bool HasAdminInAudience(EntityUid screen)
    {
        foreach (var admin in _admins.ActiveAdmins)
        {
            if (admin.AttachedEntity is { } entity && !TerminatingOrDeleted(entity) && IsInAudienceRange(entity, screen))
                return true;
        }

        return false;
    }

    private string? AddVideo(Entity<Wh40kCinemaComponent> screen, Screening screening, string? url, bool playNow)
    {
        if (!TryGetVideoId(url, out var videoId))
            return "wh40k-cinema-invalid-link";

        if (playNow || screen.Comp.VideoId == null)
        {
            SetVideo(screen, videoId);
        }
        else
        {
            if (screening.Queue.Count >= QueueLimit)
                return "wh40k-cinema-queue-full";

            screening.Queue.Add(videoId);
        }

        PublishChange(screen, screening);
        return null;
    }

    private Screening GetScreening(EntityUid screen)
    {
        if (!_screenings.TryGetValue(screen, out var screening))
            _screenings.Add(screen, screening = new Screening());

        return screening;
    }

    private void PlayNext(Entity<Wh40kCinemaComponent> screen, Screening screening)
    {
        if (screening.Queue.Count == 0)
        {
            SetVideo(screen, null);
            return;
        }

        var next = screening.Queue[0];
        screening.Queue.RemoveAt(0);
        SetVideo(screen, next);
    }

    private void SetVideo(Entity<Wh40kCinemaComponent> screen, string? videoId)
    {
        screen.Comp.VideoId = videoId;
        // The client's ServerTime is synchronized to the server's RealTime.
        screen.Comp.StartedAt = _timing.RealTime;
        screen.Comp.PausedAt = null;
        screen.Comp.PlaybackId++;
        Dirty(screen, screen.Comp);
    }

    private void PublishChange(Entity<Wh40kCinemaComponent> screen, Screening screening)
    {
        screening.Revision++;
        Publish(screen, screening);
    }

    private void Publish(Entity<Wh40kCinemaComponent> screen, Screening screening)
    {
        if (_ui.HasUi(screen.Owner, Wh40kCinemaUiKey.Key))
            _ui.SetUiState(screen.Owner, Wh40kCinemaUiKey.Key,
                new Wh40kCinemaUiState(
                    screen.Comp.VideoId, screen.Comp.PausedAt != null, screening.Queue.ToArray(), screening.Revision));
    }

    private static bool TryGetVideoId(string? url, out string videoId)
    {
        videoId = string.Empty;
        if (string.IsNullOrWhiteSpace(url) || url.Length > Wh40kCinemaComponent.MaximumLinkLength ||
            !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0)
            return false;

        var path = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (uri.Host == "youtu.be" && path.Length == 1)
            videoId = path[0];
        else if (uri.Host is "youtube.com" or "www.youtube.com" or "m.youtube.com")
        {
            if (path.Length == 2 && path[0] is "shorts" or "embed" or "live")
                videoId = path[1];
            else if (uri.AbsolutePath == "/watch")
            {
                foreach (var parameter in uri.Query.TrimStart('?').Split('&'))
                {
                    if (!parameter.StartsWith("v=", StringComparison.Ordinal))
                        continue;

                    videoId = parameter[2..];
                    break;
                }
            }
        }

        return Wh40kCinemaComponent.IsValidVideoId(videoId);
    }
}
