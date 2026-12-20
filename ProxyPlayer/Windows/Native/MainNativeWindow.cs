using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.BaseTypes;
using KamiToolKit.Nodes;
using ProxyPlayer.Models;
using ProxyPlayer.Shared;
using ProxyPlayer.Windows.Native.Layout;
using ProxyPlayer.Windows.Native.Nodes;

namespace ProxyPlayer.Windows.Native;

public sealed class MainNativeWindow : NativeAddon
{
    private readonly IMediaSource mediaSource;

    // Media Control Nodes
    private readonly Dictionary<DisplayLayout, LayoutResNode> playerLayouts = [];
    private readonly Plugin plugin;
    private readonly SessionNativeModal sessionListModal;
    private ResNode contentRoot = null!;
    private byte[]? coverArtBytes;
    private int coverArtGeneration;

    // Nodes
    private DisconnectedViewNode disconnectedNode = null!;
    private EmptySessionViewNode emptySessionNode = null!;
    private bool nodesReady;

    /// <summary>
    ///     True if the game hid (and thereby closed) the window, e.g. for a cutscene or zone change, as opposed to the
    ///     user closing it.
    /// </summary>
    public bool ReopenPending { get; set; }

    [SetsRequiredMembers]
    public MainNativeWindow(Plugin plugin, IMediaSource mediaSource)
    {
        Title = "ProxyPlayer";
        InternalName = "ProxyPlayerNowPlaying";

        this.plugin = plugin;
        this.mediaSource = mediaSource;
        sessionListModal = new SessionNativeModal(mediaSource)
        {
            OnSelectSessionId = sessionId => _ = mediaSource.SelectSessionAsync(sessionId)
        };
    }

    private LayoutResNode ActiveLayout =>
        playerLayouts.GetValueOrDefault(plugin.Configuration.PlayerDisplayLayout)
        ?? playerLayouts[DisplayLayout.Compact];

    protected override unsafe void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        base.OnSetup(addon, atkValueSpan);

        SetWindowSize(Constants.NativeCompactWindowSize);
        playerLayouts[DisplayLayout.Compact] = new CompactPlayerNode(mediaSource, ContentSize)
        {
            OnRequestSessionList = () => sessionListModal.Open()
        };

        SetWindowSize(Constants.NativePortraitWindowSize);
        playerLayouts[DisplayLayout.Portrait] = new PortraitPlayerNode(mediaSource, ContentSize)
        {
            OnRequestSessionList = () => sessionListModal.Open()
        };

        SetWindowSize(ActiveLayout.PreferredWindowSize);
        disconnectedNode = new DisconnectedViewNode(ContentSize);
        emptySessionNode = new EmptySessionViewNode(ContentSize)
        {
            OnSelectSession = () =>
                sessionListModal.Open()
        };

        contentRoot = new ResNode
        {
            Position = ContentStartPosition,
            Size = ContentSize
        };
        contentRoot.AttachNode(this);

        disconnectedNode.AttachNode(contentRoot);
        emptySessionNode.AttachNode(contentRoot);
        playerLayouts[DisplayLayout.Portrait].AttachNode(contentRoot);
        playerLayouts[DisplayLayout.Compact].AttachNode(contentRoot);

        nodesReady = true;
        plugin.Configuration.OnDisplayLayoutChanged += HandleDisplayLayoutChanged;
        plugin.Configuration.OnNativeWindowOpacityChanged += ApplyWindowOpacity;
        mediaSource.OnStateUpdated += HandleStateUpdated;

        ApplyWindowOpacity(plugin.Configuration.NativeWindowOpacity);
        ApplyState(mediaSource.CurrentState);
        RefreshCoverArt();
    }

    protected override unsafe void OnUpdate(AtkUnitBase* addon)
    {
        base.OnUpdate(addon);

        if (!nodesReady) return;

        RespectCloseAll = plugin.Configuration.CloseOnEscape;
        ApplyWindowOpacity(plugin.Configuration.NativeWindowOpacity);
        if (ActiveLayout.IsVisible)
            ActiveLayout.UpdateProgress(mediaSource.CurrentState);
    }

    protected override unsafe void OnHide(AtkUnitBase* addon)
    {
        // KamiToolKit closes native addons whenever the game hides them. If that happens because the game hides
        // its UI (and not because we or the user closed it), remember it so the window can be reopened later.
        if (Plugin.IsGameHidingUi())
        {
            ReopenPending = true;
            Plugin.Log.Debug("Native player hidden by the game, will reopen when the UI is back.");
        }

        sessionListModal.Close();
        InvalidateNodes();
        base.OnHide(addon);
    }

    protected override unsafe void OnFinalize(AtkUnitBase* addon)
    {
        InvalidateNodes();
        playerLayouts.Clear();
        base.OnFinalize(addon);
    }

    private void InvalidateNodes()
    {
        mediaSource.OnStateUpdated -= HandleStateUpdated;
        plugin.Configuration.OnDisplayLayoutChanged -= HandleDisplayLayoutChanged;
        plugin.Configuration.OnNativeWindowOpacityChanged -= ApplyWindowOpacity;
        nodesReady = false;
        coverArtGeneration++;
        coverArtBytes = null;
    }

    private unsafe void ApplyWindowOpacity(float opacity)
    {
        var addon = InternalAddon;
        if (addon is null) return;

        var isFocused = RaptureAtkUnitManager.Instance()->FocusedAddon == addon;
        var alpha = isFocused ? byte.MaxValue : (byte)MathF.Round(opacity * byte.MaxValue / 100f);
        if (addon->Alpha != alpha)
            addon->SetAlpha(alpha);
    }

    private void ApplyState(MediaState state)
    {
        var isDisconnected = mediaSource is { IsConnected: false, SourceName: "Windows SMTC" };
        var hasNoSession = !isDisconnected && state.SelectedAppId.IsNullOrEmpty();
        var isPlaying = !isDisconnected && !hasNoSession;
        var activeLayout = ActiveLayout;

        if (Size != activeLayout.PreferredWindowSize)
            SetWindowSize(activeLayout.PreferredWindowSize);
        contentRoot.Position = ContentStartPosition;
        contentRoot.Size = ContentSize;
        if (disconnectedNode.Size != ContentSize)
            disconnectedNode.Size = ContentSize;
        if (emptySessionNode.Size != ContentSize)
            emptySessionNode.Size = ContentSize;

        disconnectedNode.IsVisible = isDisconnected;
        emptySessionNode.IsVisible = hasNoSession;

        foreach (var layoutNode in playerLayouts.Values)
            layoutNode.IsVisible = isPlaying && layoutNode == activeLayout;

        if (isPlaying)
            activeLayout.State = state;
    }

    private void RefreshCoverArt()
    {
        var state = mediaSource.CurrentState;
        var bytes = state.HasThumbnail && mediaSource.TryGetThumbnail(out var thumbnail) && thumbnail.Length > 0
                        ? thumbnail
                        : null;

        if (bytes is null && coverArtBytes is null) return;
        if (bytes is not null && coverArtBytes is not null && bytes.AsSpan().SequenceEqual(coverArtBytes)) return;

        coverArtBytes = (byte[])bytes?.Clone()!;
        var generation = ++coverArtGeneration;

        foreach (var layout in playerLayouts.Values)
        {
            layout.CoverArt = null;
            if (coverArtBytes is not null)
                _ = LoadCoverArtAsync(layout, coverArtBytes, generation);
        }
    }

    private async Task LoadCoverArtAsync(LayoutResNode layout, byte[] bytes, int generation)
    {
        IDalamudTextureWrap? wrap = null;
        try
        {
            // Each image node gets its own wrapper
            wrap = await Plugin.TextureProvider.CreateFromImageAsync(bytes);
            await Plugin.Framework.Run(() =>
            {
                if (!nodesReady || generation != coverArtGeneration) return;

                layout.CoverArt = wrap;
                wrap = null;
            });
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Failed to load native cover art");
        } finally
        {
            wrap?.Dispose();
        }
    }

    private void HandleStateUpdated()
    {
        _ = ApplyStateUpdateAsync();
    }

    private void HandleDisplayLayoutChanged(DisplayLayout newLayout)
    {
        HandleStateUpdated();
    }

    private async Task ApplyStateUpdateAsync()
    {
        try
        {
            await Plugin.Framework.Run(() =>
            {
                if (!nodesReady) return;

                ApplyState(mediaSource.CurrentState);
                RefreshCoverArt();
            });
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Failed to update native player state");
        }
    }

    public void CloseAddon()
    {
        sessionListModal.Close();
        Close();
        ReopenPending = false;
    }

    public override void Dispose()
    {
        base.Dispose();
        sessionListModal.Dispose();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await sessionListModal.DisposeAsync();
    }
}
