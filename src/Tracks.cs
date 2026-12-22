// 여러 트랙 (Edits 부터): 트랙 머리와 자유 배치
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed partial class TimelineView
    {
        void PaintHeads(Graphics g) { }
        void HeadClick(Row r, Point p) { }
    }
    public sealed partial class Ed
    {
        public void ToMain(Clip c, int at) { Do("본편으로", () => { TrackOf(c)?.Clips.Remove(c); InsertMain(new System.Collections.Generic.List<Clip> { c }, at); DropEmpty(); }); }
        public void MoveFree(Clip c, long at, Track to) { var from = TrackOf(c); Do("옮기기", () => { if (from == P.Main) RemoveMain(c); else from.Clips.Remove(c); PutFree(c, at, to, from.Role); DropEmpty(); }); Select(c.Id); }
    }
    /// <summary>소리 효과 체인 (Acts)</summary>
    public static class AudioFx { public static string Chain(System.Collections.Generic.List<FxI> l) => ""; }
}
