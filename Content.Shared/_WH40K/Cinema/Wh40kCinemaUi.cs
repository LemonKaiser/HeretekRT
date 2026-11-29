using Robust.Shared.Serialization;

namespace Content.Shared._WH40K.Cinema;

[Serializable, NetSerializable]
public enum Wh40kCinemaUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public enum Wh40kCinemaAction : byte
{
    Queue,
    PlayNow,
    TogglePause,
    Restart,
    Skip,
    Stop,
    Remove
}

[Serializable, NetSerializable]
public sealed class Wh40kCinemaUiState(
    string? videoId,
    bool paused,
    string[] queue,
    uint revision,
    Wh40kCinemaPlaybackError? lastError) : BoundUserInterfaceState
{
    public string? VideoId { get; } = videoId;
    public bool Paused { get; } = paused;
    public string[] Queue { get; } = queue;
    public uint Revision { get; } = revision;
    public Wh40kCinemaPlaybackError? LastError { get; } = lastError;
}

[Serializable, NetSerializable]
public sealed class Wh40kCinemaControlMessage(
    Wh40kCinemaAction action,
    uint revision,
    string? url = null,
    int queueIndex = -1) : BoundUserInterfaceMessage
{
    public Wh40kCinemaAction Action { get; } = action;
    public uint Revision { get; } = revision;
    public string? Url { get; } = url;
    public int QueueIndex { get; } = queueIndex;
}

[Serializable, NetSerializable]
public sealed class Wh40kCinemaControlResult(string? error, string? submittedUrl) : BoundUserInterfaceMessage
{
    public string? Error { get; } = error;
    public string? SubmittedUrl { get; } = submittedUrl;
}
