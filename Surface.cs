using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Temporary Win32 experiment only. Each manual run owns a fresh shared page.
// The classic window test uses synthetic data only. ChatGPT is a separate WPF widget.
partial class Probe {
    enum K { A,B,P, AHits,BHits,PHits, StripHits, State, Pointer, Dwell, Elapsed,
        Ready, Beat, Stop, Finish, Fault, Start, Exit, Retry, Gate, Joined, Guard,
        Unblocked, FailStart, Live, HangDetected, GuardBeat, AFocus,BFocus, PFocus,
        ADown,BDown,PDown, Entered, FailAck, BusyDone, Stamp, Painted, Wake, Reveal, Preview, StudioMode, EdgeRearmed }
    static MemoryMappedFile page;
    static MemoryMappedViewAccessor data;
    static string key;
    static long Read(K k) { return data.ReadInt64(8*(int)k); }
    static void Write(K k,long n) { data.Write(8*(int)k,n); }
    static long Now {get {return Stopwatch.GetTimestamp();}}
    static double Ms(long delta) {return 1000.0*delta/Stopwatch.Frequency;}
    static void Require(bool ok,string why) {if(!ok) throw new Exception(why);}
    static void Until(Func<bool> done,string why,int limit=4500) {
        long t=Now;
        while(!done()) {
            Require(Ms(Now-t)<limit,"Timeout: "+why);
            Thread.Sleep(4);
        }
    }
    static IntPtr H(K k) {return new IntPtr(Read(k));}
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid,ref Gui gui);
    [StructLayout(LayoutKind.Sequential)] struct Gui {
        public int size,flags;
        public IntPtr active,focus,capture,menu,move,caret;
        public int left,top,right,bottom;
    }
    static Rectangle area;
    static int right, mid;
    static Point edge, inside;
    const int Strip=22, StripHeight=112, WidthP=326, HeightP=196, Inset=10;
    static string Role(IntPtr h) {
        if(h==IntPtr.Zero) return "none";
        foreach(K k in new[]{K.A,K.B,K.P}) if(h==H(k))return k.ToString();
        return "other";
    }
    static string Focus() {
        Gui g=new Gui(); g.size=Marshal.SizeOf(g);
        return Role(GetForegroundWindow())+"/"+(GetGUIThreadInfo(0,ref g)? Role(g.focus):"unknown");
    }
    static Process Spawn(string role) {
        var psi=new ProcessStartInfo(Application.ExecutablePath,role+" "+key);
        psi.UseShellExecute=false; psi.CreateNoWindow=true;
        return Process.Start(psi);
    }
    // One process per application, one real top-level HWND each. Hidden means hidden.
    class Surface:Form {
        readonly K role;
        readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer();
        long entered;
        int state;
        bool pressed;
        int hot,down;
        DwellAlarm alarm;
        Bitmap stripImage;
        bool layered;
        bool suppressUntilLeave;
        Font headline=new Font("Segoe UI",14,FontStyle.Bold);
        Font label=new Font("Segoe UI",10);
        public Surface(K r) {
            role=r; Text="PMC G1 - "+r;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.Manual;
            DoubleBuffered=true; ShowInTaskbar=true;
            BackColor=Color.FromArgb(20,32,49);
            if(r==K.P) {
                TopMost=true; Bounds=new Rectangle(right-Strip,mid-StripHeight/2,Strip,StripHeight);
            } else {
                Bounds=new Rectangle(right-490,mid-(r==K.A?176:104),490,280);
                BackColor=r==K.A?Color.FromArgb(231,241,250):Color.FromArgb(219,245,236);
            }
            tick.Interval=10; tick.Tick+=Tick;
        }
        protected override bool ShowWithoutActivation {get {return role==K.P;}}
        protected override CreateParams CreateParams {get {
            var c=base.CreateParams;
            if(role==K.P)c.ExStyle|=0x08080000; // WS_EX_NOACTIVATE | WS_EX_LAYERED
            return c;
        }}
        protected override void WndProc(ref Message m) {
            if(role==K.P && m.Msg==0x21) {m.Result=new IntPtr(3);return;} // MA_NOACTIVATE
            if(role==K.P && m.Msg==DwellAlarm.Due) {
                // Ignore queued alarms from cancelled or already expanded hovers.
                if(entered!=0 && state==0 && !IsDisposed) PollEdge(true);
                return;
            }
            base.WndProc(ref m);
        }
        protected override void OnActivated(EventArgs e) {
            base.OnActivated(e); K k=role==K.P?K.PFocus:role==K.A?K.AFocus:K.BFocus;
            Write(k,Read(k)+1);
        }
        public void Run() {
            IntPtr h=Handle;
            if(role!=K.P) Show();
            else {
                alarm=new DwellAlarm(h);
                stripImage=Dark.Draw(true,0,0,0,0);
                Dark.Present(h,stripImage,true);
                layered=true;
                if(Read(K.Preview)!=0)Change(2);
            }
            Write(role,h.ToInt64());
            tick.Start();
            if(role==K.P){Write(K.Beat,Now);Write(K.Ready,Now);}
            try {Application.Run();}
            finally {
                tick.Dispose();
                if(alarm!=null)alarm.Dispose();
                if(stripImage!=null)stripImage.Dispose();
                headline.Dispose();label.Dispose();
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(role==K.P && Read(K.Finish)==0)Write(K.Stop,1);
            base.OnFormClosing(e);
        }
        protected override void OnFormClosed(FormClosedEventArgs e) {
            base.OnFormClosed(e); Application.ExitThread();
        }
        void RenderPanel() {
            if(!layered || state!=2 || !IsHandleCreated)return;
            using(var frame=Dark.Draw(false,Read(K.PHits),Read(K.Dwell),hot,down))
                Dark.Present(Handle,frame,false);
            Write(K.Painted,2);
        }
        void Change(int value) {
            long start=Now;
            alarm.Cancel();
            hot=down=0;
            state=value;
            if(value==0) {
                Dark.Hide(Handle);
                Dark.Present(Handle,stripImage,true);
                Write(K.Painted,0);
            } else if(value==1) {
                Dark.Reveal(Handle);
                long shown=Now;
                Write(K.Wake,start-entered);
                Write(K.Reveal,shown-start);
                Write(K.Elapsed,shown-entered);
                Write(K.Painted,1);
            } else {
                RenderPanel();
                Dark.Reveal(Handle);
            }
            if(value!=1){entered=0;Write(K.Entered,0);}
            Write(K.State,value);
        }
        void Tick(object sender,EventArgs e) {
            if(Read(K.Finish)!=0 || (role==K.P && Read(K.Stop)!=0) || Ms(Now-Read(K.GuardBeat))>5000) {
                tick.Stop(); Close(); return;
            }
            if(role!=K.P) return;
            Write(K.Beat,Now);
            long f=Read(K.Fault);
            if(f!=0) {
                Write(K.Fault,0); Write(K.Stamp,Now);
                if(f==1) Environment.Exit(37);
                if(f==2) Thread.Sleep(Timeout.Infinite);
                if(f==3){Thread.Sleep(220);Write(K.BusyDone,Now);return;}
            }
            if(state==2)return;
            PollEdge(false);
        }
        void PollEdge(bool deadline) {
            Point p=Read(K.Live)!=0?Cursor.Position:Read(K.Pointer)==1?edge:
                Read(K.Pointer)==2?new Point(right-2,mid-120):inside;
            bool over=p.X>=right-Strip && p.X<right && p.Y>=mid-StripHeight/2 && p.Y<mid+StripHeight/2;
            if(!over) {
                if(suppressUntilLeave){
                    suppressUntilLeave=false;
                    Write(K.EdgeRearmed,Now);
                }
                if(entered!=0){alarm.Cancel();entered=0;Write(K.Entered,0);}
                if(state==1)Change(0);
            } else if(state==0 && !suppressUntilLeave) {
                bool first=entered==0;
                if(first){entered=Now;Write(K.Entered,entered);}
                double remaining=Read(K.Dwell)-Ms(Now-entered);
                if(remaining<=0) Change(1);
                else if(first || deadline)alarm.Set(remaining);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            if(role==K.P && state==2) {
                int next=Dark.Button(e.Location);
                if(hot!=next){hot=next;RenderPanel();}
            }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) {
            if(role==K.P && hot!=0){hot=0;RenderPanel();}
            base.OnMouseLeave(e);
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left)return;
            pressed=true;
            if(role==K.P && state==2){down=Dark.Button(e.Location);RenderPanel();}
            K k=role==K.P?K.PDown:role==K.A?K.ADown:K.BDown;
            Write(k,Read(k)+1);
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            if(!pressed || e.Button!=MouseButtons.Left)return;
            pressed=false;
            if(role==K.P) {
                if(state==1 && new Rectangle(0,0,Strip,StripHeight).Contains(e.Location)){
                    Write(K.StripHits,Read(K.StripHits)+1);Change(2);return;
                }
                int origin=down;down=0;
                if(state!=2 || origin!=Dark.Button(e.Location)){RenderPanel();return;}
                switch(origin) {
                    case 1:Write(K.PHits,Read(K.PHits)+1);RenderPanel();break;
                    case 2:suppressUntilLeave=true;Change(0);break;
                    case 3:Write(K.Stop,1);Close();break;
                }
                return;
            }
            if(!ClientRectangle.Contains(e.Location))return;
            K k=role==K.A?K.AHits:K.BHits;
            Write(k,Read(k)+1);Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) {
            if(role==K.P)return;
            var g=e.Graphics;
            using(var ink=new SolidBrush(Color.FromArgb(20,32,49))) {
                int y=role==K.A?21:218;
                g.DrawString("PMC    /    Test app "+role,headline,ink,22,y);
                g.DrawString("Background clicks    "+Read(role==K.A?K.AHits:K.BHits),label,ink,24,y+32);
                g.FillRectangle(ink,Width-Strip,mid-Top-StripHeight/2,Strip,StripHeight);
                g.DrawString("Edge    >",label,ink,Width-100,mid-Top-9);
            }
        }
    }
}

