using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

partial class Probe {
    // Use one deadline per entry. No changes to the machine-wide clock resolution.
    sealed class DwellAlarm : IDisposable {
        [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
        static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr sa,string name,uint flags,uint access);
        [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long due,int period,IntPtr cb,IntPtr state,bool resume);
        [DllImport("kernel32.dll")] static extern bool CancelWaitableTimer(SafeWaitHandle timer);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
        internal const int Due=0x8000+73;
        readonly EventWaitHandle signal;
        readonly RegisteredWaitHandle registration;
        readonly IntPtr hwnd;
        public DwellAlarm(IntPtr h) {
            hwnd=h;
            SafeWaitHandle timer=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x100002);
            if(timer.IsInvalid) {timer.Dispose();return;} // UI poll remains a fallback
            signal=new EventWaitHandle(false,EventResetMode.AutoReset);
            signal.SafeWaitHandle=timer;
            registration=ThreadPool.RegisterWaitForSingleObject(signal,
                (o,timeout)=>PostMessage(hwnd,Due,IntPtr.Zero,IntPtr.Zero),null,Timeout.Infinite,false);
        }
        public void Set(double remaining) {
            if(signal==null)return;
            long due=-Math.Max(1L,(long)Math.Ceiling(remaining*10000));
            SetWaitableTimer(signal.SafeWaitHandle,ref due,0,IntPtr.Zero,IntPtr.Zero,false);
        }
        public void Cancel() {if(signal!=null)CancelWaitableTimer(signal.SafeWaitHandle);}
        public void Dispose() {
            if(signal==null)return;
            Cancel();registration.Unregister(null);signal.Dispose();
        }
    }
    static class Dark {
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dc,ref Point to,ref Size size,
            IntPtr src,ref Point from,uint key,ref uint blend,uint flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int z,uint flags);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr bitmap);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

        public static void Reveal(IntPtr h) {
            Require(SetWindowPos(h,new IntPtr(-1),0,0,0,0,0x53),"show without activation");
        }
        public static void Hide(IntPtr h) {ShowWindow(h,0);}
        static readonly Rectangle card=new Rectangle(16,54,294,72);
        static readonly Rectangle collapse=new Rectangle(16,144,143,36);
        static readonly Rectangle exit=new Rectangle(167,144,143,36);
        public static int Button(Point p) {
            return card.Contains(p)?1:collapse.Contains(p)?2:exit.Contains(p)?3:0;
        }
        static void Box(Graphics g,float x,float y,float w,float h,float r,Color fill,int border) {
            using(var path=new GraphicsPath())
            using(var b=new SolidBrush(fill))
            using(var pen=new Pen(Color.FromArgb(border,Color.White))) {
                float d=2*r;
                path.AddArc(x,y,d,d,180,90);
                path.AddArc(x+w-d,y,d,d,270,90);
                path.AddArc(x+w-d,y+h-d,d,d,0,90);
                path.AddArc(x,y+h-d,d,d,90,90);
                path.CloseFigure();g.FillPath(b,path);g.DrawPath(pen,path);
            }
        }
        static void Text(Graphics g,string value,int x,int y,int width,int size,int tone=245,
                         StringAlignment align=StringAlignment.Near,string face="Microsoft YaHei UI",bool bold=false) {
            using(var f=new Font(face,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(Color.FromArgb(tone,tone,tone)))
            using(var format=new StringFormat(StringFormatFlags.NoWrap)) {
                format.LineAlignment=StringAlignment.Center;format.Alignment=align;
                g.DrawString(value,f,b,new RectangleF(x,y-20,width,40),format);
            }
        }
        public static Bitmap Draw(bool strip,long count,long dwell,int hot,int down) {
            var b=new Bitmap(strip?Strip:WidthP,strip?StripHeight:HeightP,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(b)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                if(strip) {
                    Box(g,.5f,.5f,34,110,11,Color.FromArgb(228,11,11,12),76);
                    Text(g,"\ue76b",1,56,20,12,246,StringAlignment.Center,"Segoe Fluent Icons");
                } else {
                    Box(g,.5f,.5f,324,194,12,Color.FromArgb(229,7,7,8),69);
                    Text(g,"控制中心",17,27,146,17,250,StringAlignment.Near,"Microsoft YaHei UI",true);
                    Text(g,"\ue718",235,27,22,13,198,StringAlignment.Center,"Segoe Fluent Icons");
                    Text(g,"已置顶",258,27,55,12,198);
                    int index=0;
                    foreach(Rectangle r in new[]{card,collapse,exit}) {
                        index++;
                        int opacity=down==index?16:hot==index?41:23;
                        Box(g,r.X,r.Y,r.Width,r.Height,index==1?7:5,Color.FromArgb(opacity,Color.White),index==1?18:24);
                    }
                    Text(g,"\ue962",28,90,31,22,238,StringAlignment.Center,"Segoe Fluent Icons");
                    Text(g,"点击测试",67,79,130,14);
                    Text(g,"悬停  "+dwell+" ms",67,100,150,12,188);
                    Text(g,count.ToString(),201,89,91,27,250,StringAlignment.Far,"Segoe UI Semibold");
                    Text(g,"收起",16,162,143,14,245,StringAlignment.Center);
                    Text(g,"退出测试",167,162,143,14,245,StringAlignment.Center);
                }
            }
            return b;
        }
        public static void Present(IntPtr h,Bitmap image,bool strip) {
            Point to=new Point(right-image.Width-(strip?0:Inset),mid-image.Height/2), from=Point.Empty;
            Size size=image.Size;
            IntPtr dc=CreateCompatibleDC(IntPtr.Zero);
            IntPtr bitmap=image.GetHbitmap(Color.FromArgb(0));
            IntPtr prev=SelectObject(dc,bitmap);
            uint blend=0x01ff0000; // AC_SRC_ALPHA, full opacity multiplier
            try {
                Require(UpdateLayeredWindow(h,IntPtr.Zero,ref to,ref size,dc,ref from,0,ref blend,2),"layered frame");
            } finally {
                SelectObject(dc,prev);DeleteObject(bitmap);DeleteDC(dc);
            }
        }
    }
}
