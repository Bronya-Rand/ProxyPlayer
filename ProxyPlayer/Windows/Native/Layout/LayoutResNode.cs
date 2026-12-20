using System;
using System.Numerics;
using System.Text;
using Dalamud.Game.Config;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiSeStringRenderer;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.BaseTypes;
using KamiToolKit.Enums;
using KamiToolKit.Nodes;
using ProxyPlayer.Models;
using ProxyPlayer.Shared;
using ProxyPlayer.Utility;

namespace ProxyPlayer.Windows.Native.Layout;

public abstract class LayoutResNode : ResNode
{
    protected readonly TextNode AlbumNode;
    protected readonly TextNode ArtistNode;
    protected readonly CheckboxNode BgmToggleCheckbox;
    protected readonly HorizontalFlexNode ControlsRow;

    // ATK Nodes
    protected readonly ImGuiImageNode CoverArtNode;
    protected readonly TextNode DurationTimeNode;
    protected readonly IMediaSource MediaSource;
    protected readonly ImGuiIconButtonNode NextButton;

    protected readonly ImGuiIconButtonNode PlayButton;
    protected readonly TextNode PositionTimeNode;
    protected readonly ImGuiIconButtonNode PrevButton;

    protected readonly ProgressBarNode ProgressBarNode;
    protected readonly SliderNode VolumeSliderNode;
    protected readonly ImGuiIconButtonNode RepeatButton;
    protected readonly TextNode SessionNameNode;
    protected readonly ImGuiIconButtonNode ShuffleButton;
    protected readonly ImGuiIconButtonNode SourcesButton;
    protected readonly ImGuiIconButtonNode StopButton;
    protected readonly HorizontalFlexNode TimeRow;
    protected readonly TextNode TitleNode;
    private readonly ImGuiIconButtonNode pauseButton;
    protected LayoutListNode RootLayout = null!;
    private long displayedPositionSeconds = -1;

    // Volume slider state. The slider raises OnValueChanged for programmatic changes too, so those are suppressed,
    // and state updates are ignored while the user is dragging so the slider doesn't jump back.
    private const int VolumeSendIntervalMs = 50;
    private const int VolumeUserActiveMs = 600;
    private const float VolumeRowHeight = 22f;
    private int? pendingVolumePercent;
    private bool suppressVolumeEvents;
    private long volumeLastSentTick;
    private long volumeUserTick = -VolumeUserActiveMs;

    protected LayoutResNode(IMediaSource mediaSource)
    {
        MediaSource = mediaSource;

        // Main Nodes
        CoverArtNode = new ImGuiImageNode { FitTexture = true, IsVisible = false };
        SessionNameNode = new TextNode
        {
            FontSize = 12,
            TextColor = new Vector4(0.7f, 0.7f, 0.7f, 1f),
            Height = 16f,
            TextFlags = TextFlags.Ellipsis
        };
        TitleNode = new TextNode
        {
            FontSize = 15,
            Height = 20f,
            TextFlags = TextFlags.Ellipsis
        };
        ArtistNode = new TextNode
        {
            FontSize = 13,
            TextColor = new Vector4(0.7f, 0.7f, 0.7f, 1f),
            Height = 18f,
            TextFlags = TextFlags.Ellipsis
        };
        AlbumNode = new TextNode
        {
            FontSize = 12,
            TextColor = new Vector4(0.7f, 0.7f, 0.7f, 1f),
            Height = 16f,
            TextFlags = TextFlags.Ellipsis
        };

        // Volume (only visible if the player supports it)
        VolumeSliderNode = new SliderNode
        {
            Height = VolumeRowHeight,
            Min = 0,
            Max = 100,
            Step = 1,
            IsVisible = false,
            TextTooltip = "Volume",
            OnValueChanged = HandleVolumeSliderChanged
        };

        // Progress / Duration
        ProgressBarNode = new ProgressBarNode { Height = 8f };
        PositionTimeNode = new TextNode { String = "00:00", AlignmentType = AlignmentType.TopLeft, Height = 16f };
        DurationTimeNode = new TextNode { String = "00:00", AlignmentType = AlignmentType.TopRight, Height = 16f };

        // Media Controls
        Plugin.GameConfig.TryGet(SystemConfigOption.IsSndBgm, out bool isSndBgm);
        BgmToggleCheckbox = new CheckboxNode
        {
            Height = 22f,
            String = "BGM",
            IsChecked = !isSndBgm,
            OnClick = value => Plugin.GameConfig.Set(SystemConfigOption.IsSndBgm, !value)
        };
        SourcesButton = CreateMediaButton(FontAwesomeIcon.List, "Sources", () => OnRequestSessionList?.Invoke());

        PlayButton = CreateMediaButton(FontAwesomeIcon.Play, "Play", () => _ = MediaSource.PlayPauseAsync());
        pauseButton = CreateMediaButton(FontAwesomeIcon.Pause, "Pause", () => _ = MediaSource.PlayPauseAsync());
        pauseButton.IsVisible = false;
        StopButton = CreateMediaButton(FontAwesomeIcon.Stop, "Stop", () => _ = MediaSource.StopAsync());
        ShuffleButton =
            CreateMediaButton(FontAwesomeIcon.Random, "Shuffle", () => _ = MediaSource.ToggleShuffleAsync());
        RepeatButton = CreateMediaButton(FontAwesomeIcon.Repeat, "Repeat", () => _ = MediaSource.ToggleRepeatAsync());
        PrevButton = CreateMediaButton(FontAwesomeIcon.Backward, "Previous", () => _ = MediaSource.PreviousAsync());
        NextButton = CreateMediaButton(FontAwesomeIcon.Forward, "Next", () => _ = MediaSource.NextAsync());

        TimeRow = new HorizontalFlexNode
        {
            Width = 400f,
            Height = 16f,
            AlignmentFlags = FlexFlags.FitWidth | FlexFlags.CenterVertically,
            InitialNodes = [PositionTimeNode, DurationTimeNode]
        };
        ControlsRow = new HorizontalFlexNode
        {
            Height = 34f,
            AlignmentFlags = FlexFlags.CenterHorizontally | FlexFlags.CenterVertically,
            InitialNodes =
            [
                new HorizontalListNode
                {
                    Height = 32f,
                    ItemSpacing = 4f,
                    FitToContentWidth = true,
                    InitialNodes =
                        [ShuffleButton, PrevButton, PlayButton, pauseButton, StopButton, NextButton, RepeatButton]
                }
            ]
        };
    }

    /// <summary>
    ///     Opens the Session modal.
    /// </summary>
    public Action? OnRequestSessionList { get; init; }

    /// <summary>
    ///     Sets the window size of the window.
    /// </summary>
    public abstract Vector2 PreferredWindowSize { get; }

    /// <summary>
    ///     Extra window height needed for the volume row, if it is shown.
    /// </summary>
    protected float VolumeExtraHeight => VolumeSliderNode.IsVisible ? VolumeRowHeight + 6f : 0f;

    private bool IsVolumeUserActive =>
        pendingVolumePercent != null || Environment.TickCount64 - volumeUserTick < VolumeUserActiveMs;

    /// <summary>
    ///     Recalculates the layout and redraws the volume slider's fill.
    /// </summary>
    /// <remarks>
    ///     Resizing a slider resets its fill (progress) width to 0, and the game only redraws it when the value
    ///     changes. So after every layout pass, nudge the value off and back to the same value.
    /// </remarks>
    private void RecalculateLayout()
    {
        RootLayout.RecalculateLayout();
        if (!VolumeSliderNode.IsVisible) return;

        var value = VolumeSliderNode.Value;
        suppressVolumeEvents = true;
        VolumeSliderNode.Value = value >= 100 ? 99 : value + 1;
        VolumeSliderNode.Value = value;
        suppressVolumeEvents = false;
    }

    /// <summary>
    ///     Keeps the volume slider's fill in sync with its value.
    /// </summary>
    /// <remarks>
    ///     The game only resizes the fill (progress) texture on its own value updates, and resizing the slider resets it
    ///     to 0. Setting it explicitly makes sure it's always drawn. While the user drags, the game handles it.
    /// </remarks>
    public void UpdateVolumeVisual()
    {
        if (!VolumeSliderNode.IsVisible || IsVolumeUserActive) return;

        var track = VolumeSliderNode.SliderBackgroundButtonNode.Width;
        if (track <= 0f) return;

        var knob = VolumeSliderNode.SliderForegroundButtonNode;
        var fill = knob.X > 1f
                       ? knob.X + (knob.Width / 2f)
                       : track * Math.Clamp(VolumeSliderNode.Value, 0, 100) / 100f;
        fill = Math.Clamp(fill, 0f, track);

        var progress = VolumeSliderNode.ProgressTextureNode;
        if (Math.Abs(progress.Width - fill) > 0.5f)
            progress.Width = fill;
    }

    private void HandleVolumeSliderChanged(int percent)
    {
        if (suppressVolumeEvents) return;

        pendingVolumePercent = percent;
        volumeUserTick = Environment.TickCount64;
    }

    /// <summary>
    ///     Sends a pending volume change (throttled), so dragging doesn't flood the player and the final value is sent.
    /// </summary>
    public void FlushVolume()
    {
        if (pendingVolumePercent is not { } percent) return;

        var now = Environment.TickCount64;
        if (now - volumeLastSentTick < VolumeSendIntervalMs) return;

        volumeLastSentTick = now;
        pendingVolumePercent = null;
        _ = MediaSource.SetVolumeAsync(percent / 100.0);
    }

    /// <summary>
    ///     Updates the metadata and player abilities on song/player change.
    /// </summary>
    public MediaState State
    {
        set
        {
            var isPlaying = value.PlaybackStatus == "Playing";
            var playbackButtonChanged = pauseButton.IsVisible != isPlaying;
            var layoutChanged = playbackButtonChanged
                                || AlbumNode.IsVisible != !value.Album.IsNullOrEmpty()
                                || ShuffleButton.IsVisible != value.SupportsShuffling
                                || RepeatButton.IsVisible != value.SupportsRepeat;

            var showVolume = value.SupportsVolume;
            layoutChanged |= VolumeSliderNode.IsVisible != showVolume;
            VolumeSliderNode.IsVisible = showVolume;
            if (showVolume && !IsVolumeUserActive)
            {
                var percent = (int)Math.Round(Math.Clamp(value.Volume, 0.0, 1.0) * 100);
                if (VolumeSliderNode.Value != percent)
                {
                    suppressVolumeEvents = true;
                    VolumeSliderNode.Value = percent;
                    suppressVolumeEvents = false;
                }
            }

            SessionNameNode.String = TrackMetadata.GetFriendlyAppName(value);
            TitleNode.String = value.Title.IsNullOrEmpty() ? "Unknown Title" : value.Title;
            ArtistNode.String = value.Artist.IsNullOrEmpty() ? "Unknown Artist" : value.Artist;
            AlbumNode.IsVisible = !value.Album.IsNullOrEmpty();
            if (AlbumNode.IsVisible) AlbumNode.String = value.Album;
            DurationTimeNode.String = FormatTime(value.DurationSeconds);

            if (playbackButtonChanged)
            {
                PlayButton.IsVisible = !isPlaying;
                pauseButton.IsVisible = isPlaying;
            }

            if (value.DurationSeconds <= 0f)
            {
                TimeRow.IsVisible = false;
                ProgressBarNode.IsVisible = false;
            }

            ShuffleButton.IsEnabled = value.SupportsShuffling;
            RepeatButton.IsEnabled = value.SupportsRepeat;
            StopButton.IsEnabled = value.SupportsStop;
            ShuffleButton.TextTooltip = value.IsShuffleActive ? "Shuffle: On" : "Shuffle: Off";
            RepeatButton.TextTooltip = value.RepeatMode switch
            {
                "Track" => "Repeat: Track",
                "List" => "Repeat: All",
                _ => "Repeat: Off"
            };

            UpdateProgress(value);
            if (layoutChanged) RecalculateLayout();
        }
    }

    /// <summary>
    ///     Handles updating the cover art on song/player switching with ownership.
    /// </summary>
    public IDalamudTextureWrap? CoverArt
    {
        set
        {
            var wasVisible = CoverArtNode.IsVisible;
            if (value != null)
            {
                CoverArtNode.TextureSize = value.Size;
                CoverArtNode.LoadTexture(value);
                CoverArtNode.IsVisible = true;
            }
            else
                CoverArtNode.IsVisible = false;

            if (wasVisible != CoverArtNode.IsVisible) RecalculateLayout();
        }
    }

    /// <summary>
    ///     Called by the derived class ctor after customizing node sizes.
    /// </summary>
    protected void InitializeLayout()
    {
        RootLayout = (LayoutListNode)BuildLayout();
        RootLayout.AttachNode(this);
    }

    /// <summary>
    ///     Builds the UI for the ResNode from a derived class.
    /// </summary>
    /// <returns></returns>
    protected abstract NodeBase BuildLayout();

    protected ResNode BuildSessionRow(float width, bool centerSessionName)
    {
        const float rowHeight = 26f;
        const float spacing = 6f;

        SourcesButton.Size = new Vector2(rowHeight, rowHeight);
        SourcesButton.X = width - SourcesButton.Width;
        BgmToggleCheckbox.Position = new Vector2(
            SourcesButton.X - spacing - BgmToggleCheckbox.Width,
            (rowHeight - BgmToggleCheckbox.Height) / 2f);

        var titleRight = BgmToggleCheckbox.X - spacing;
        var titleLeft = centerSessionName ? width - titleRight : 0f;
        SessionNameNode.AlignmentType = centerSessionName ? AlignmentType.Center : AlignmentType.Left;
        SessionNameNode.Size = new Vector2(Math.Max(0f, titleRight - titleLeft), rowHeight);
        SessionNameNode.X = titleLeft;

        var row = new ResNode { Size = new Vector2(width, rowHeight) };
        SessionNameNode.AttachNode(row);
        BgmToggleCheckbox.AttachNode(row);
        SourcesButton.AttachNode(row);
        return row;
    }

    public void UpdateProgress(MediaState state)
    {
        var duration = double.IsFinite(state.DurationSeconds) && state.DurationSeconds > 0
                           ? state.DurationSeconds
                           : 0;
        var currentPos = duration > 0 ? (double)TrackMetadata.GetInterpolatedPosition(state) : 0;
        currentPos = double.IsFinite(currentPos) ? Math.Clamp(currentPos, 0, duration) : 0;
        ProgressBarNode.Progress = duration > 0 ? (float)(currentPos / duration) : 0;

        var seconds = (long)Math.Min(currentPos, TimeSpan.MaxValue.TotalSeconds - 1);
        if (displayedPositionSeconds == seconds) return;
        displayedPositionSeconds = seconds;
        PositionTimeNode.String = FormatTime(seconds);
    }

    public static IDalamudTextureWrap RenderMediaIcon(FontAwesomeIcon icon)
    {
        var drawParams = new SeStringDrawParams
        {
            ScreenOffset = Vector2.Zero,
            Font = UiBuilder.IconFont,
            FontSize = 16f,
            Color = 0xFFFFFFFF,
            Edge = false,
            Shadow = false
        };

        var glyph = Encoding.UTF8.GetBytes(icon.ToIconString());
        return Plugin.TextureProvider.CreateTextureFromSeString(glyph, drawParams, $"ProxyPlayer {icon}");
    }

    private ImGuiIconButtonNode CreateMediaButton(
        FontAwesomeIcon icon, string tooltip, Action onClick)
    {
        var button = new ImGuiIconButtonNode
        {
            Size = new Vector2(32f, 32f),
            TextTooltip = tooltip,
            OnClick = onClick
        };

        SetMediaIcon(button, icon);
        return button;
    }

    private void SetMediaIcon(ImGuiIconButtonNode button, FontAwesomeIcon icon)
    {
        var iconTex = RenderMediaIcon(icon);
        button.ImageNode.TextureSize = iconTex.Size;
        button.LoadTexture(iconTex);
    }

    private static string FormatTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return "00:00";
        var time = TimeSpan.FromSeconds(Math.Min(Math.Floor(seconds), TimeSpan.MaxValue.TotalSeconds - 1));
        return time.TotalHours >= 1
                   ? $"{(long)time.TotalHours}:{time:mm\\:ss}"
                   : $"{time:mm\\:ss}";
    }
}
