using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._WH40K.Cinema;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class Wh40kCinemaComponent : Component
{
    public const float AudienceRange = 8f;
    public const int MaximumLinkLength = 256;

    /// <summary>
    /// The interior of the screen's bezel in world units.
    /// </summary>
    [DataField]
    public Vector2 VideoSize = new(1.3125f, 0.75f);

    [DataField]
    public Vector2 VideoOffset;

    [AutoNetworkedField]
    public string? VideoId;

    [AutoNetworkedField]
    public TimeSpan StartedAt;

    [AutoNetworkedField]
    public TimeSpan? PausedAt;

    [AutoNetworkedField]
    public uint PlaybackId;

    public static bool IsValidVideoId(string videoId)
    {
        if (videoId.Length != 11)
            return false;

        foreach (var character in videoId)
        {
            if (character is not (>= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '_'))
                return false;
        }

        return true;
    }
}

[Serializable, NetSerializable]
public sealed class Wh40kCinemaPlaybackReportEvent(NetEntity screen, uint playbackId, int result) : EntityEventArgs
{
    public NetEntity Screen { get; } = screen;
    public uint PlaybackId { get; } = playbackId;
    public int Result { get; } = result;
}

// Negative values are reported by the cinema page. YouTube codes are encoded as -1000 minus the code.
[Serializable, NetSerializable]
public enum Wh40kCinemaPlaybackError
{
    AutoplayBlocked = -1,
    Unavailable = -2,
    ApiUnavailable = -3,
    InvalidRequest = -1002,
    Html5Error = -1005,
    VideoNotFound = -1100,
    EmbeddingDisabled = -1101,
    EmbeddingDisabledAlternate = -1150,
    ClientNotIdentified = -1153
}

public static class Wh40kCinemaPlaybackErrors
{
    public static string GetLocKey(this Wh40kCinemaPlaybackError error) => error switch
    {
        Wh40kCinemaPlaybackError.AutoplayBlocked => "wh40k-cinema-autoplay-blocked",
        Wh40kCinemaPlaybackError.ApiUnavailable => "wh40k-cinema-api-unavailable",
        Wh40kCinemaPlaybackError.InvalidRequest => "wh40k-cinema-invalid-video-request",
        Wh40kCinemaPlaybackError.Html5Error => "wh40k-cinema-html5-error",
        Wh40kCinemaPlaybackError.VideoNotFound => "wh40k-cinema-video-not-found",
        Wh40kCinemaPlaybackError.EmbeddingDisabled or Wh40kCinemaPlaybackError.EmbeddingDisabledAlternate =>
            "wh40k-cinema-embedding-disabled",
        Wh40kCinemaPlaybackError.ClientNotIdentified => "wh40k-cinema-client-not-identified",
        _ => "wh40k-cinema-unavailable"
    };
}
