using System;
using Dalamud.Configuration;
using ProxyPlayer.Models;

namespace ProxyPlayer;

[Serializable]
public class Configuration : IPluginConfiguration
{
    private DisplayLayout playerDisplayLayout = DisplayLayout.Compact;

    private bool useNative;
    private float nativeWindowOpacity = 100f;

    public DisplayLayout PlayerDisplayLayout
    {
        get => playerDisplayLayout;
        set
        {
            if (playerDisplayLayout == value) return;
            playerDisplayLayout = value;
            OnDisplayLayoutChanged?.Invoke(value);
        }
    }

    public bool UseNative
    {
        get => useNative;
        set
        {
            if (useNative == value) return;
            useNative = value;
            OnUseNativeChanged?.Invoke(value);
        }
    }

    public int Version { get; set; } = 1;

    /// <summary>
    ///     Whether the player window closes when pressing Escape (the default behaviour of both ImGui windows
    ///     in Dalamud and native addons).
    /// </summary>
    public bool CloseOnEscape { get; set; } = true;

    /// <summary>
    ///     The native player window gets closed whenever the game hides its UI (cutscenes, zone changes, loading
    ///     screens). When enabled, it is reopened once the game shows the UI again.
    /// </summary>
    public bool ReopenAfterHide { get; set; } = true;

    public float NativeWindowOpacity
    {
        get => nativeWindowOpacity;
        set
        {
            var opacity = float.IsFinite(value) ? Math.Clamp(value, 20f, 100f) : 100f;
            if (nativeWindowOpacity == opacity) return;
            nativeWindowOpacity = opacity;
            OnNativeWindowOpacityChanged?.Invoke(opacity);
        }
    }

    [field: NonSerialized]
    public event Action<float>? OnNativeWindowOpacityChanged;

    [field: NonSerialized]
    public event Action<DisplayLayout>? OnDisplayLayoutChanged;

    [field: NonSerialized]
    public event Action<bool>? OnUseNativeChanged;

    public void Save()
    {
        Plugin.PluginInterface.SavePluginConfig(this);
    }
}
