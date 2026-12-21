using System;
using System.Numerics;
using System.Text;
using Dalamud.Game.Config;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiSeStringRenderer;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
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
    protected readonly ImGuiIconButtonNode RepeatButton;
    protected readonly TextNode SessionNameNode;
    protected readonly ImGuiIconButtonNode ShuffleButton;
    protected readonly ImGuiIconButtonNode SourcesButton;
    protected readonly ImGuiIconButtonNode StopButton;
    protected readonly HorizontalFlexNode TimeRow;
    protected readonly TextNode TitleNode;
    private readonly ImGuiIconButtonNode pauseButton;
    private LayoutNode rootLayout = null!;
    private long displayedPositionSeconds = -1;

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
            OnChecked = value => Plugin.GameConfig.Set(SystemConfigOption.IsSndBgm, !value)
        };
        SourcesButton = CreateMediaButton(FontAwesomeIcon.List, "Sources", () => OnRequestSessionList?.Invoke());

        PlayButton = CreateMediaButton(FontAwesomeIcon.Play, "Play", () => _ = MediaSource.PlayPauseAsync());
        pauseButton = CreateMediaButton(FontAwesomeIcon.Pause, "Pause", () => _ = MediaSource.PlayPauseAsync());
        pauseButton.IsVisible = false;

        var playPauseSlot = new ResNode { Size = new Vector2(32f, 32f) };
        PlayButton.AttachNode(playPauseSlot);
        pauseButton.AttachNode(playPauseSlot);

        StopButton = CreateMediaButton(FontAwesomeIcon.Stop, "Stop", () => _ = MediaSource.StopAsync());
        ShuffleButton =
            CreateMediaButton(FontAwesomeIcon.Random, "Shuffle", () => _ = MediaSource.ToggleShuffleAsync());
        RepeatButton = CreateMediaButton(FontAwesomeIcon.Repeat, "Repeat", () => _ = MediaSource.ToggleRepeatAsync());
        PrevButton = CreateMediaButton(FontAwesomeIcon.Backward, "Previous", () => _ = MediaSource.PreviousAsync());
        NextButton = CreateMediaButton(FontAwesomeIcon.Forward, "Next", () => _ = MediaSource.NextAsync());

        // The vertical list sets the row widths. The button list measures its own width.
        TimeRow = new HorizontalFlexNode
        {
            Height = 16f,
            LayoutFill = LayoutFill.Disabled,
            AlignmentFlags = FlexFlags.FitWidth | FlexFlags.CenterVertically,
            InitialNodes = [PositionTimeNode, DurationTimeNode]
        };
        ControlsRow = new HorizontalFlexNode
        {
            Height = 34f,
            LayoutFill = LayoutFill.Disabled,
            AlignmentFlags = FlexFlags.CenterHorizontally | FlexFlags.CenterVertically,
            InitialNodes =
            [
                new HorizontalListNode
                {
                    Height = 32f,
                    LayoutFill = LayoutFill.Disabled,
                    ItemSpacing = 4f,
                    FitToContentWidth = true,
                    InitialNodes = [ShuffleButton, PrevButton, playPauseSlot, StopButton, NextButton, RepeatButton]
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
    ///     Updates the metadata and player abilities on song/player change.
    /// </summary>
    public MediaState State
    {
        set
        {
            var isPlaying = value.PlaybackStatus == "Playing";
            var hasAlbum = !value.Album.IsNullOrEmpty();
            var hasDuration = double.IsFinite(value.DurationSeconds) && value.DurationSeconds > 0;
            var playbackButtonChanged = pauseButton.IsVisible != isPlaying;
            var wasTitleVisible = TitleNode.IsVisible;
            var wasArtistVisible = ArtistNode.IsVisible;
            var wasAlbumVisible = AlbumNode.IsVisible;

            SessionNameNode.String = TrackMetadata.GetFriendlyAppName(value);
            TitleNode.String = value.Title.IsNullOrEmpty() ? "Unknown Title" : value.Title;
            ArtistNode.String = value.Artist.IsNullOrEmpty() ? "Unknown Artist" : value.Artist;
            AlbumNode.IsVisible = hasAlbum;
            if (hasAlbum) AlbumNode.String = value.Album;
            DurationTimeNode.String = FormatTime(value.DurationSeconds);

            var layoutChanged = wasTitleVisible != TitleNode.IsVisible
                                || wasArtistVisible != ArtistNode.IsVisible
                                || wasAlbumVisible != AlbumNode.IsVisible
                                || ShuffleButton.IsVisible != value.SupportsShuffling
                                || RepeatButton.IsVisible != value.SupportsRepeat;

            if (playbackButtonChanged)
            {
                PlayButton.IsVisible = !isPlaying;
                pauseButton.IsVisible = isPlaying;
            }

            TimeRow.IsVisible = hasDuration;
            ProgressBarNode.IsVisible = hasDuration;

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
            if (layoutChanged) OnLayoutChanged();
        }
    }

    /// <summary>
    ///     Called when child visibility changes require re-running layout.
    /// </summary>
    protected virtual void OnLayoutChanged()
    {
        rootLayout.UpdateLayout();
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

            if (wasVisible != CoverArtNode.IsVisible) rootLayout.UpdateLayout();
        }
    }

    /// <summary>
    ///     Called by the derived class ctor after customizing node sizes.
    /// </summary>
    protected void InitializeLayout()
    {
        rootLayout = BuildLayout();
        rootLayout.AttachNode(this);
    }

    /// <summary>
    ///     Builds the UI for the ResNode from a derived class.
    /// </summary>
    /// <returns></returns>
    protected abstract LayoutNode BuildLayout();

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

    private static void SetMediaIcon(ImGuiIconButtonNode button, FontAwesomeIcon icon)
    {
        var iconTex = RenderMediaIcon(icon);
        button.LoadTexture(iconTex);
        button.ImageNode.TextureSize = iconTex.Size;
        button.ImageNode.MarkDirty();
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
