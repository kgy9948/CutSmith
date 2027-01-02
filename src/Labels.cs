using System;
using System.Linq;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed partial class Ed
    {
        public Marker LabelAt(long at) => P.Markers.FirstOrDefault(m => Math.Abs(m.T - at) < P.Frame / 2);
        public void Label(long at, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            at = P.Snap(Math.Max(0, at));
            var marker = LabelAt(at);
            name = name.Trim();
            if (marker?.Name == name) return;
            Do("라벨", () =>
            {
                if (marker == null)
                {
                    marker = new Marker { T = at };
                    P.Markers.Add(marker);
                    P.Markers.Sort((a, b) => a.T.CompareTo(b.T));
                }
                marker.Name = name;
            });
        }

        public bool AlignLabel(Clip c, Marker marker, bool end)
        {
            var track = TrackOf(c);
            if (track == null || track.Lock || IsBlank(c)) return false;
            long dest = P.Snap(marker.T) - (end ? c.Dur : 0);
            if (dest < 0) return false;
            if (IsLinked(c))
            {
                var main = SoundPair(c).FirstOrDefault(P.Main.Clips.Contains);
                if (main != null && P.Main.Clips.TakeWhile(x => x != main).Any(x => !IsBlank(x) && x.End > dest)) return false;
                MoveLinked(c, dest);
            }
            else if (track == P.Main)
            {
                if (track.Clips.TakeWhile(x => x != c).Any(x => !IsBlank(x) && x.End > dest)) return false;
                PlaceMain(c, dest);
            }
            else
            {
                if (track.Over(dest, dest+c.Dur).Any(x => x != c)) return false;
                Do("라벨에 맞추기", () => { c.Start = dest; track.Sort(); });
            }
            if (c.Start != dest) return false;
            Seek(marker.T);
            return true;
        }
    }

    public sealed partial class MainForm
    {
        public void NameLabel(long at)
        {
            E.Pause();
            long t = E.P.Snap(at);
            string s = Dialogs.Input(this, I18n.T("라벨 이름"), E.LabelAt(t)?.Name ?? "");
            E.Label(t, s);
        }

        void PickLabel(Clip c, bool end)
        {
            E.Pause();
            var labels = E.P.Markers.OrderBy(x => x.T).ToList();
            if (labels.Count == 0) return;
            var names = labels.Select(x => TimeSpan.FromSeconds(x.T / (double)En.TPS).ToString(@"hh\:mm\:ss\.fff") + "   " + x.Name).ToList();
            int ix = Dialogs.Pick(this, I18n.T("맞출 라벨을 선택하세요."), names, 0, end ? "클립 끝을 라벨에 맞추기" : "클립 시작을 라벨에 맞추기");
            if (ix >= 0 && !E.AlignLabel(c, labels[ix], end))
                Note(I18n.T("잠금, 겹침 또는 시작 위치를 확인하세요."));
        }
    }
}
