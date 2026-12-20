using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.BaseTypes;
using KamiToolKit.Enums;
using KamiToolKit.Nodes;
using ProxyPlayer.Models;

namespace ProxyPlayer.Windows.Native.Layout;

/// <summary>
///     Renders the player in a portrait layout.
/// </summary>
public sealed class PortraitPlayerNode : LayoutResNode
{
    public PortraitPlayerNode(IMediaSource mediaSource, Vector2 contentSize) : base(mediaSource)
    {
        Size = contentSize;
        CoverArtNode.Size = new Vector2(180f, 180f);

        TitleNode.AlignmentType = AlignmentType.Center;
        ArtistNode.AlignmentType = AlignmentType.Center;
        AlbumNode.AlignmentType = AlignmentType.Center;

        InitializeLayout();
    }

    /// <inheritdoc />
    public override Vector2 PreferredWindowSize =>
        Constants.NativePortraitWindowSize + new Vector2(0f, VolumeExtraHeight);

    /// <inheritdoc />
    protected override NodeBase BuildLayout()
    {
        var topRow = BuildSessionRow(Width, true);

        // Cover Art
        var coverRow = new HorizontalFlexNode
        {
            Width = Size.X,
            Height = 180f,
            AlignmentFlags = FlexFlags.CenterHorizontally | FlexFlags.CenterVertically,
            InitialNodes = [CoverArtNode]
        };

        TimeRow.Width = Size.X;
        ControlsRow.Width = Size.X;
        TitleNode.Width = Size.X;
        ArtistNode.Width = Size.X;
        AlbumNode.Width = Size.X;
        ProgressBarNode.Width = Size.X;
        VolumeSliderNode.Width = Size.X;

        return new VerticalListNode
        {
            Width = Size.X,
            ItemSpacing = 5f,
            InitialNodes =
            [
                topRow,
                coverRow,
                TitleNode,
                ArtistNode,
                AlbumNode,
                ProgressBarNode,
                TimeRow,
                ControlsRow,
                VolumeSliderNode
            ]
        };
    }
}
