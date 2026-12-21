using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Layout;
using ProxyPlayer.Models;

namespace ProxyPlayer.Windows.Native.Layout;

/// <summary>
///     Renders the player in a compact layout.
/// </summary>
public sealed class CompactPlayerNode : LayoutResNode
{
    private VerticalListNode metadataColumn = null!;

    public CompactPlayerNode(IMediaSource mediaSource, Vector2 contentSize) : base(mediaSource)
    {
        Size = contentSize;

        CoverArtNode.Size = new Vector2(85f, 85f);
        InitializeLayout();
    }

    /// <inheritdoc />
    public override Vector2 PreferredWindowSize => Constants.NativeCompactWindowSize;

    /// <inheritdoc />
    protected override void OnLayoutChanged()
    {
        metadataColumn.UpdateLayout();
        base.OnLayoutChanged();
    }

    /// <inheritdoc />
    protected override LayoutNode BuildLayout()
    {
        const float coverArtSpacing = 6f;
        var metadataOffset = CoverArtNode.Width + coverArtSpacing;
        var metadataWidth = Width - metadataOffset;
        var sessionRow = BuildSessionRow(metadataWidth, false);

        // Metadata: Session, Title -> Album
        metadataColumn = new VerticalListNode
        {
            Width = metadataWidth,
            LayoutFill = LayoutFill.Disabled,
            StretchWidth = true,
            ItemSpacing = 2f,
            InitialNodes = [sessionRow, TitleNode, ArtistNode, AlbumNode]
        };

        // Preserve the metadata offset when a session has no cover art.
        var coverArtSlot = new ResNode { Size = CoverArtNode.Size };
        CoverArtNode.AttachNode(coverArtSlot);

        var headerRow = new HorizontalListNode
        {
            Height = 85f,
            LayoutFill = LayoutFill.Disabled,
            ItemSpacing = coverArtSpacing,
            InitialNodes = [coverArtSlot, metadataColumn]
        };

        return new VerticalListNode
        {
            Width = Size.X,
            StretchWidth = true,
            ItemSpacing = 6f,
            InitialNodes = [headerRow, ProgressBarNode, TimeRow, ControlsRow]
        };
    }
}
