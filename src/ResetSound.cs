using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed partial class Ed
    {
        [Flags] public enum SoundPart { Level=1, Pan=2, Fades=4, Mute=8, All=15 }
        public enum SoundScope { Selected, Marked, Timeline }
        public bool ResetSound(SoundScope scope, SoundPart part)
        {
            long a = 0, b = P.Dur;
            if (scope == SoundScope.Marked && !Range(out a, out b))
            {
                Say(I18n.T("시작 · 끝 표시로 구간을 먼저 정하세요."));
                return false;
            }
            bool Has(SoundPart flag) => (part & flag) != 0;
            bool ChangedSound(Clip c) =>
                Has(SoundPart.Level) && (c.Vol.Animated || c.Vol.V != 1) ||
                Has(SoundPart.Pan) && (c.Pan.Animated || c.Pan.V != 0) ||
                Has(SoundPart.Fades) && (c.AIn != 0 || c.AOut != 0) ||
                Has(SoundPart.Mute) && c.Mute;
            var targets = P.Tracks.Where(t => !t.Lock).SelectMany(t => t.Clips
                .Where(c => P.HasAudio(c) && ChangedSound(c) &&
                    (scope != SoundScope.Selected || Sel.Contains(c.Id)) &&
                    (scope != SoundScope.Marked || c.Start < b && c.End > a))
                .Select(c => new { track=t, clip=c })).ToList();
            if (targets.Count == 0) { Say(I18n.T("초기화할 소리가 없습니다.")); return false; }
            return Do("소리 초기화", () =>
            {
                foreach (var item in targets)
                {
                    var c = item.clip;
                    if (scope == SoundScope.Marked)
                    {
                        if (b < c.End) SplitAt(item.track,b);
                        if (a > c.Start) c = SplitAt(item.track,a);
                    }
                    if (Has(SoundPart.Level)) c.Vol = new P(1);
                    if (Has(SoundPart.Pan)) c.Pan = new P(0);
                    if (Has(SoundPart.Fades)) c.AIn = c.AOut = 0;
                    if (Has(SoundPart.Mute)) c.Mute = false;
                }
            });
        }
    }

    public sealed partial class Inspector
    {
        void ResetMenu(Control anchor)
        {
            var menu = new ContextMenuStrip { Renderer=new TMenuRenderer(), Font=T.Cur.Font };
            void Add(string title, Ed.SoundPart part)
            {
                var group = new ToolStripMenuItem(I18n.T(title));
                void Scope(string name, Ed.SoundScope scope, bool enabled)
                {
                    var action = new ToolStripMenuItem(I18n.T(name)) { Enabled=enabled };
                    action.Click += (s,e) => { if (E.ResetSound(scope,part)) { _key = null; Up(); } };
                    group.DropDownItems.Add(action);
                }
                Scope("선택한 클립",Ed.SoundScope.Selected,E.Sel.Count>0);
                Scope("표시한 구간만 (경계 나누기)",Ed.SoundScope.Marked,E.Range(out _,out _));
                Scope("현재 타임라인 전체",Ed.SoundScope.Timeline,true);
                menu.Items.Add(group);
            }
            Add("모든 소리 조절값",Ed.SoundPart.All);
            menu.Items.Add(new ToolStripSeparator());
            Add("음량",Ed.SoundPart.Level); Add("좌우",Ed.SoundPart.Pan);
            Add("페이드",Ed.SoundPart.Fades); Add("음소거 해제",Ed.SoundPart.Mute);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem(I18n.T("잠긴 트랙 제외 · 키프레임 포함")) { Enabled=false });
            menu.Closed += (s,e) => { if (IsHandleCreated) BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(anchor,new Point(0,anchor.Height));
        }
    }
}
