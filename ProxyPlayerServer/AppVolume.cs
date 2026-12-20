using System.Diagnostics;
using System.Text.RegularExpressions;
using NAudio.CoreAudioApi;

namespace ProxyPlayerServer;

/// <summary>
///     Reads and sets the volume of an app through its Windows audio session (the same
///     per-app volume the Windows volume mixer shows). SMTC itself has no volume control.
/// </summary>
/// <remarks>
///     The app is found by matching its process name against tokens derived from the SMTC
///     <c>SourceAppUserModelId</c> (e.g. <c>TIDAL.exe</c>, <c>SpotifyAB.SpotifyMusic_xyz!Spotify</c>).
/// </remarks>
public static partial class AppVolume
{
    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();

    /// <summary>
    ///     Derives lowercase process-name search tokens from an SMTC app id.
    /// </summary>
    public static string[] TokensFor(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return [];

        return NonAlphanumeric()
               .Split(appId.ToLowerInvariant())
               .Where(t => t.Length >= 4 && t != "exe")
               .Distinct()
               .ToArray();
    }

    /// <summary>
    ///     Gets the volume (0.0 - 1.0) of the first matching audio session, or null if the app has none.
    /// </summary>
    public static float? Get(string[] tokens)
    {
        float? result = null;
        ForEachMatchingSession(tokens, volume => result ??= volume.Volume);
        return result;
    }

    /// <summary>
    ///     Sets the volume (0.0 - 1.0) on every matching audio session of the app.
    /// </summary>
    public static void Set(string[] tokens, float volume)
    {
        volume = Math.Clamp(volume, 0f, 1f);
        ForEachMatchingSession(tokens, session => session.Volume = volume);
    }

    private static void ForEachMatchingSession(string[] tokens, Action<SimpleAudioVolume> action)
    {
        if (tokens.Length == 0) return;

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var sessions = device.AudioSessionManager.Sessions;

            for (var i = 0; i < sessions.Count; i++)
            {
                var session = sessions[i];
                string processName;
                try
                {
                    processName = Process.GetProcessById((int)session.GetProcessID).ProcessName.ToLowerInvariant();
                }
                catch
                {
                    continue; // System sounds session or the process is gone
                }

                if (tokens.Any(processName.Contains))
                    action(session.SimpleAudioVolume);
            }
        }
        catch
        {
            // No audio endpoint, device switched mid-call, etc. This is polled every second,
            // so stay quiet instead of flooding the log.
        }
    }
}
