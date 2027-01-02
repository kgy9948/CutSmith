using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed class CreatorPane : Panel
    {
        static readonly int[] Colors = {
            0x000000,0x20232c,0x555963,0x808080,0xd0d3d9,0xffffff,0xff0000,0x00ff00,0x0000ff,0x00ffff,0xff00ff,0xffff00,
            0xff655f,0xffa738,0xffdf91,0x79e3af,0x2bbfbb,0x5276fa,0x7548cc,0xd97bea,0xff87aa,0x8f233e,0x112649,0xf7efdf };
        static readonly int[] Pal = {
            0x16134a,0xef7399, 0x124551,0x9beac2, 0x21356c,0x72cffa, 0x411366,0xffaa46,
            0x23232e,0x8e95a9, 0xe9405f,0xffc58c, 0x014650,0x51b9e0, 0x440055,0x8a90ff,
            0x01264a,0x28c097, 0x35224d,0xfcd5b1, 0x3a0d1d,0xf04e64, 0x13181e,0x3e475e,
            0x64398d,0xedaedf, 0x0a3061,0xefd494, 0x214131,0xd9e174, 0x000000,0xffffff };
        static readonly string[] Art = { "노을 산맥","민트 숲","푸른 도시","황혼 파도","달빛 산맥","살구 숲","바닷가 도시","보랏빛 파도","새벽 산맥","가을 숲","저녁 도시","밤바다" };
        static readonly string[] Cards = { "색 막대 100%","색 막대 75%","회색 11단계","회색 연속","안전 영역 90·80%","정사각 격자","원과 십자선","검정 단계","흰색 단계","체커보드","가로선 1px","세로선 1px" };
        static readonly string[] Groups = { "단색", "그라데이션", "일러스트", "화면 교정" };
        static Color C(int rgb) => Color.FromArgb(unchecked((int)0xff000000) | rgb);
        public static int Category(Media m) => m.Kind == "image" ?
            (Path.GetFileName(m.Path).StartsWith("CutSmith-Sample-",StringComparison.OrdinalIgnoreCase) ? 4 : 3) : m.Video ? 1 : 2;
        public static int Count(int kind) => new[]{Colors.Length,Pal.Length/2,Art.Length,Cards.Length}[kind];
        public static string Display(Media m)
        {
            if (Category(m) == 4)
            {
                string[] fields = Path.GetFileNameWithoutExtension(m.Path).Split('-');
                if (fields.Length == 5 && int.TryParse(fields[2],out int k) && k>=0 && k<4 &&
                    int.TryParse(fields[3],out int i) && i>0 && i<=Count(k))
                    return NameOf(k,i-1);
            }
            return m.Name;
        }
        static string NameOf(int k,int i) => k==0 ? "#"+Colors[i].ToString("X6") :
            k==1 ? I18n.T(Groups[k])+" "+(i+1).ToString("00") : I18n.T(k==2 ? Art[i] : Cards[i]);

        public static Bitmap Render(int kind,int n,int w,int h)
        {
            var image = new Bitmap(w,h,PixelFormat.Format24bppRgb);
            using(var g = Graphics.FromImage(image))
            {
                if(kind==0) { g.Clear(C(Colors[n])); return image; }
                if(kind==3) { Chart(g,n,w,h); return image; }
                var a=C(Pal[n*2]); var b=C(Pal[n*2+1]);
                using(var brush=new LinearGradientBrush(new Rectangle(0,0,w,h),a,b,kind==2?90f:45f*(n%4)))
                    g.FillRectangle(brush,0,0,w,h);
                if(kind==1)return image;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                float d=Math.Min(w,h)*.27f;
                using(var sun=new SolidBrush(Color.FromArgb(215,255,244,204)))
                    g.FillEllipse(sun,w*(n%3==0?.22f:.7f)-d/2,h*.37f-d/2,d,d);
                var rnd=new Random(140+n);
                for(int layer=0;layer<3;layer++)
                using(var fill=new SolidBrush(Kit.Mix(a,b,.48-layer*.19)))
                {
                    int y=(int)(h*(.59+layer*.14));
                    var points=new System.Collections.Generic.List<PointF>{new PointF(0,h)};
                    for(int i=0;i<=80;i++){
                        float x=i*w/80f;
                        double dy=n%4==3 ? .05*Math.Sin(i*.19+layer*1.9) : .075*Math.Cos(i*.13+n+layer*2)+.04*Math.Sin(i*.32+layer);
                        points.Add(new PointF(x,y+(float)(dy*h)));
                    }
                    points.Add(new PointF(w,h)); g.FillPolygon(fill,points.ToArray());
                    if(n%4==1) for(int i=0;i<28;i++){
                        float x=rnd.Next(w), height=(float)(.07+rnd.NextDouble()*.23)*h;
                        g.FillPolygon(fill,new[]{new PointF(x,y-height),new PointF(x-height*.25f,y+h*.12f),new PointF(x+height*.25f,y+h*.12f)});
                    }
                    if(n%4==2) for(int i=0;i<22;i++){
                        int x=i*w/22, top=y-rnd.Next(Math.Max(1,h/4));
                        g.FillRectangle(fill,x,top,w/22+1,h-top);
                        for(int j=0;j<3;j++)g.FillRectangle(Brushes.Wheat,x+w/100,top+h/35*(j+1),Math.Max(1,w/100),Math.Max(1,h/80));
                    }
                }
            }
            return image;
        }
        static void Chart(Graphics g,int n,int w,int h)
        {
            g.Clear(C(0x16191f));
            int unit=Math.Max(1,Math.Min(w,h)/360);
            using(var pen=new Pen(Color.White,unit))
            using(var brush=new SolidBrush(Color.Black))
            {
                if(n<=3 || n==7 || n==8){
                    int count=n<=1?8:n==3?256:11;
                    for(int i=0;i<count;i++){
                        int v=n==7?i*2:n==8?235+i*2:(int)Math.Round(255.0*i/(count-1));
                        int bars=n==0?255:191;
                        brush.Color=n<=1 ? Color.FromArgb((i&2)==0?bars:0,(i&4)==0?bars:0,(i&1)==0?bars:0) : Color.FromArgb(v,v,v);
                        g.FillRectangle(brush,i*w/count,0,(i+1)*w/count-i*w/count,h);
                    }
                } else if(n==4){
                    foreach(int pct in new[]{5,10}){
                        pen.Color=pct==5?Color.White:Color.Gold;
                        g.DrawRectangle(pen,w*pct/100,h*pct/100,w*(100-2*pct)/100,h*(100-2*pct)/100);
                    }
                } else if(n==5 || n==9){
                    int s=Math.Max(2,Math.Min(w,h)/10);
                    for(int x=0;x<w;x+=s)for(int y=0;y<h;y+=s)
                        if(n==5)g.DrawRectangle(pen,x,y,s,s);
                        else if((x/s+y/s)%2==0)g.FillRectangle(Brushes.White,x,y,s,s);
                } else if(n==6){
                    int r=Math.Min(w,h)*4/10;
                    g.DrawLine(pen,0,h/2,w,h/2);g.DrawLine(pen,w/2,0,w/2,h);
                    g.DrawEllipse(pen,w/2-r,h/2-r,r*2,r*2);
                } else {
                    g.Clear(Color.Black);
                    if(n==10)for(int i=0;i<h;i+=2)g.FillRectangle(Brushes.White,0,i,w,1);
                    else for(int i=0;i<w;i+=2)g.FillRectangle(Brushes.White,i,0,1,h);
                }
            }
        }
        readonly Ed ed;
        readonly Action showMedia;
        readonly FlowLayoutPanel grid=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true};
        readonly TCombo category=new TCombo(180,Groups.Select(s=>I18n.T(s)).ToArray());
        readonly TCombo target=new TCombo(180,new[]{"미디어에 추가","현재 위치에 3초","현재 위치에 5초","현재 위치에 10초","표시한 구간 채우기","본편 끝에 5초 추가"}.Select(s=>I18n.T(s)).ToArray());
        public CreatorPane(Ed owner,Action done)
        {
            ed=owner; showMedia=done; Dock=DockStyle.Fill; BackColor=T.Cur.Window;
            var head=new Panel{Dock=DockStyle.Top,Height=T.Fh(34)+category.Height+target.Height+T.Dpi(18)};
            var label=new Label{Text=I18n.T("미디어 크리에이터"),Font=T.Cur.CardTitle,ForeColor=T.Cur.Text,AutoSize=true,Location=new Point(T.Dpi(10),T.Dpi(8))};
            head.Controls.AddRange(new Control[]{label,category,target});
            head.Resize+=(s,e)=>{
                int w=Math.Max(50,head.Width-T.Dpi(20));
                category.SetBounds(T.Dpi(10),T.Fh(34),w,category.Height);
                target.SetBounds(T.Dpi(10),category.Bottom+T.Dpi(6),w,target.Height);
            };
            Controls.Add(grid); Controls.Add(head);
            category.SelectedIndexChanged+=(s,e)=>FillGrid();
            FillGrid();
        }
        void FillGrid()
        {
            int k=category.SelectedIndex;
            grid.SuspendLayout();
            while(grid.Controls.Count>0)grid.Controls[0].Dispose();
            grid.AutoScrollPosition=Point.Empty;
            for(int i=0;i<Count(k);i++){
                int index=i;
                var tile=new Button{Text=NameOf(k,i),Width=T.Dpi(100),Height=T.Dpi(90),Margin=new Padding(T.Dpi(4)),
                    Image=Render(k,i,T.Dpi(88),T.Dpi(48)),TextImageRelation=TextImageRelation.ImageAboveText,
                    Font=T.Cur.Small,ForeColor=T.Cur.Text,BackColor=T.Cur.Surface,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
                tile.FlatAppearance.BorderSize=0;
                tile.Disposed+=(s,e)=>tile.Image?.Dispose();
                tile.Click+=(s,e)=>Insert(k,index);
                grid.Controls.Add(tile);
            }
            grid.ResumeLayout();
        }
        void Insert(int k,int i)
        {
            int mode=target.SelectedIndex;
            long at=ed.Now, duration=En.TPS*(mode==1?3:mode==3?10:5);
            if(mode==5 && ed.P.Main.Lock){ed.Say(I18n.T("본편이 잠겨 있습니다. 트랙 머리의 자물쇠를 눌러 풀어 주세요."));return;}
            if(mode==4){
                if(!ed.Range(out long a,out long b)){ed.Say(I18n.T("시작 · 끝 표시로 구간을 먼저 정하세요."));return;}
                at=a; duration=b-a;
            }
            try {
                string dir=Path.Combine(Kit.DataDir,"Creator");
                Directory.CreateDirectory(dir);
                int w=ed.P.W,h=ed.P.H;
                string path=Path.Combine(dir,"CutSmith-Sample-"+k+"-"+(i+1).ToString("00")+"-"+w+"x"+h+".png");
                if(!File.Exists(path)){
                    using(var image=Render(k,i,w,h))
                    using(var data=new MemoryStream())
                    {
                        image.Save(data,ImageFormat.Png);
                        data.Position=0;
                        using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write)) data.CopyTo(output);
                    }
                }
                var m=ed.Import(path,out string error);
                if(m==null){ed.Say(error);return;}
                Clip clip=null;
                ed.Do("생성 샘플 추가",()=>{
                    if(mode==0)return;
                    clip=ed.NewClip(m); clip.Name=NameOf(k,i);
                    clip.Dur=Math.Max(ed.P.Frame,ed.P.Snap(duration));
                    if(mode==5){clip.Start=ed.P.Main.End;ed.P.Main.Clips.Add(clip);}
                    else ed.PutFree(clip,at);
                });
                if(clip!=null)ed.Select(clip.Id);else showMedia();
            }catch(Exception ex){ed.Say(I18n.T("샘플을 만들 수 없습니다.")+" "+ex.Message);}
        }
    }
}
