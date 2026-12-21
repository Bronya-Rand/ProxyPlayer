using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes.Layout;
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
    public override Vector2 PreferredWindowSize => Constants.NativePortraitWindowSize;

    /// <inheritdoc />
    protected override LayoutNode BuildLayout()
    {
        var topRow = BuildSessionRow(Width, true);

        // Cover Art
        var coverRow = new HorizontalFlexNode
        {
            Height = 180f,
            LayoutFill = LayoutFill.Disabled,
            AlignmentFlags = FlexFlags.CenterHorizontally | FlexFlags.CenterVertically,
            InitialNodes = [CoverArtNode]
        };

        return new VerticalListNode
        {
            Width = Size.X,
            StretchWidth = true,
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
                ControlsRow
            ]
        };
    }
}
