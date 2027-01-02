using System;
using System.Collections.Generic;
using System.Linq;
using NowKit;

namespace EditNow
{
    public sealed partial class Ed
    {
        public static bool LinkSound
        {
            get => Kit.GetBool("sound.link", false);
            set => Kit.Set("sound.link", value);
        }

        // Also recognize projects made before the link preference existed.
        List<Clip> SoundPair(Clip c)
        {
            if (!LinkSound || c.Media < 0 || (c.Type != "video" && c.Type != "audio")) return null;
            var same = P.Tracks.SelectMany(t => t.Clips).Where(x =>
                x.Media == c.Media && x.Start == c.Start && x.Dur == c.Dur && x.In == c.In &&
                x.Speed == c.Speed && x.Rev == c.Rev && (x.Type == "audio" || (x.Type == "video" && x.Mute))).ToList();
            return same.Contains(c) && same.Count > 1 && same.Count(x => x.Type == "video") == 1 ? same : null;
        }

        public bool IsLinked(Clip c) => SoundPair(c) != null;
        public bool MoveLinked(Clip c, long at)
        {
            var pair = SoundPair(c);
            if (pair == null) return false;
            var main = P.Main.Clips;
            int ix = main.FindIndex(pair.Contains);
            int gap = ix;
            long anchor = 0;
            if (ix >= 0)
            {
                while (gap > 0 && IsBlank(main[gap - 1])) gap--;
                anchor = gap == 0 ? 0 : main[gap - 1].End;
                // Packing the main track shifts later clips and their detached sound too.
                foreach (var later in main.Skip(ix + 1))
                {
                    var linked = SoundPair(later);
                    if (linked != null) pair.AddRange(linked);
                }
            }
            long dest = Math.Max(anchor, P.Snap(at));
            long delta = dest - c.Start;
            if (delta == 0) return true;
            foreach (var x in pair)
            {
                var t = TrackOf(x);
                if (t.Lock || (t != P.Main && t.Over(x.Start + delta, x.End + delta).Any(y => !pair.Contains(y))))
                {
                    Say(I18n.T("잠금이나 겹치는 클립 때문에 함께 이동할 수 없습니다."));
                    return true;
                }
            }
            Do("영상과 소리 함께 이동", () =>
            {
                foreach (var x in pair.Where(x => TrackOf(x) != P.Main)) x.Start += delta;
                if (ix >= 0)
                {
                    main.RemoveRange(gap, ix - gap);
                    if (dest > anchor) main.Insert(gap, Blank(dest - anchor));
                    Pack();
                }
                foreach (var t in Others) t.Sort();
            });
            return true;
        }
    }
}
