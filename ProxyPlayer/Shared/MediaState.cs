using System;
using System.Collections.Generic;

namespace ProxyPlayer.Shared;

public enum MediaCommand
{
    PlayPause,
    Next,
    Previous,
    SelectSession,
    Stop,
    ToggleShuffle,
    ToggleRepeat,
    SetVolume
}

/// <summary>
///     The current state of the media session. Shared between the plugin and the server.
/// </summary>
public sealed class MediaState
{
    // Metadata
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public bool HasThumbnail { get; set; }

    // Playback state
    public string PlaybackStatus { get; set; } = "Closed";
    public double PositionSeconds { get; set; }
    public double DurationSeconds { get; set; }
    public DateTimeOffset PositionLastUpdatedUtc { get; set; }

    // Session Info
    public string? SelectedAppId { get; set; }
    public string[] AvailableAppIds { get; set; } = [];
    public Dictionary<string, string> AppFriendlyNames { get; set; } = [];

    // Capabilities
    public bool SupportsShuffling { get; set; }
    public bool SupportsRepeat { get; set; }
    public bool SupportsStop { get; set; }
    public bool SupportsVolume { get; set; }

    // Current Active States
    public bool IsShuffleActive { get; set; }
    public string RepeatMode { get; set; } = "None";

    /// <summary>Volume of the active player/app, 0.0 - 1.0. Only meaningful if <see cref="SupportsVolume" />.</summary>
    public double Volume { get; set; }
}

/// <summary>
///     Data structure for blobs.
/// </summary>
public static class BlobKeys
{
    public const string Thumbnail = "thumbnail";
}

public sealed class MediaCommandMessage
{
    public MediaCommand Command { get; set; }
    public string? TargetAppId { get; set; }

    /// <summary>Command argument, e.g. the volume (0.0 - 1.0) for <see cref="MediaCommand.SetVolume" />.</summary>
    public double? Value { get; set; }
}

public sealed class MessageEnvelope<T>
{
    public required T Payload { get; init; }
    public Dictionary<string, byte[]> Blobs { get; init; } = [];

    public byte[]? GetBlob(string key)
    {
        return Blobs.TryGetValue(key, out var blob) ? blob : null;
    }
}
