using System;
using ProxyPlayer.Media;
using ProxyPlayer.Shared;

namespace ProxyPlayer.Models;

public interface ILayoutBase
{
    Action? OnRequestSessionListOpen { get; set; }
    void Draw(MediaState state, IMediaSource mediaSource, TextureCache texture);
}
