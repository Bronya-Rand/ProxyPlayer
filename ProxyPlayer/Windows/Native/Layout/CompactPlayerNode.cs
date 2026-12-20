using System.Numerics;
using KamiToolKit.BaseTypes;
using KamiToolKit.Nodes;
using ProxyPlayer.Models;

namespace ProxyPlayer.Windows.Native.Layout;

/// <summary>
///     Renders the player in a compact layout.
/// </summary>
public sealed class CompactPlayerNode : LayoutResNode
{
    public CompactPlayerNode(IMediaSource mediaSource, Vector2 contentSize) : base(mediaSource)
    {
        Size = contentSize;
        VolumeSliderNode.Width = contentSize.X;

        CoverArtNode.Size = new Vector2(85f, 85f);
        InitializeLayout();
    }

    /// <inheritdoc />
    public override Vector2 PreferredWindowSize =>
        Constants.NativeCompactWindowSize + new Vector2(0f, VolumeExtraHeight);

    /// <inheritdoc />
    protected override NodeBase BuildLayout()
    {
        const float coverArtSpacing = 6f;
        var metadataOffset = CoverArtNode.Width + coverArtSpacing;
        var metadataWidth = Width - metadataOffset;
        var sessionRow = BuildSessionRow(metadataWidth, false);

        // Metadata: Session, Title -> Album
        var metadataColumn = new VerticalListNode
        {
            Width = metadataWidth,
            FitWidth = true,
            ItemSpacing = 2f,
            InitialNodes = [sessionRow, TitleNode, ArtistNode, AlbumNode]
        };

        // Preserve the metadata offset when a session has no cover art.
        var coverArtSlot = new ResNode { Size = CoverArtNode.Size };
        CoverArtNode.AttachNode(coverArtSlot);

        var headerRow = new HorizontalListNode
        {
            Width = Size.X,
            Height = 85f,
            FitHeight = false,
            ItemSpacing = coverArtSpacing,
            InitialNodes = [coverArtSlot, metadataColumn]
        };

        return new VerticalListNode
        {
            Width = Size.X,
            FitWidth = true,
            ItemSpacing = 6f,
            InitialNodes = [headerRow, ProgressBarNode, TimeRow, ControlsRow, VolumeSliderNode]
        };
    }
}
