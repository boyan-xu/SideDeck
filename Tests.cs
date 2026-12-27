using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Globalization;

partial class Probe {
    static Process a,b,guard;
    static StreamWriter log;
    static long epoch;
    static void Log(string line) {
        string s=Ms(Now-epoch).ToString("F1").PadLeft(9)+" ms  "+line;
        Console.WriteLine(s);log.WriteLine(s);
    }
    static string F(long ticks) {return Ms(ticks).ToString("F1");}
    static void CheckHit(Point point,K k) {
        IntPtr h=WindowFromPoint(point);
        int pid;GetWindowThreadProcessId(h,out pid);
        Require(h!=IntPtr.Zero && h==H(k) && pid==(k==K.A?a.Id:k==K.B?b.Id:Read(K.Joined)),
            "Hit expected "+k+" got "+Role(h)+" focus="+Focus());
    }
    // A directed Win32 test only, never generate global input. Verify owner before each message.
    static void Click(K k,Point where) {
        foreach(uint m in new uint[]{0x201,0x202}) {
            CheckHit(where,k);
            IntPtr h=H(k),result;
            Point local=where;
            Require(ScreenToClient(h,ref local),"coordinate conversion");
            Require(SendMessageTimeout(h,m,new IntPtr(m==0x201?1:0),new IntPtr((local.Y<<16)|local.X),2,500,out result)!=IntPtr.Zero,"click timeout");
        }
    }
    static void Open(bool full) {
        Until(()=>Read(K.Ready)>0,"display ready");
        var before=Focus();
        CheckHit(edge,K.A);
        if(full) {
            Write(K.Pointer,2);Thread.Sleep(270);
            Require(Read(K.State)==0 && Read(K.Entered)==0,"outside zone");
            Write(K.Pointer,1);Until(()=>Read(K.Entered)>0,"enter");Thread.Sleep(55);
            Write(K.Pointer,0);Until(()=>Read(K.Entered)==0,"leave");
            Require(Read(K.State)==0,"early trigger");
            Log("off-zone and short dwell cancelled");
        }
        Write(K.Pointer,1);
        Until(()=>Read(K.State)==1,"strip");
        Require(Ms(Read(K.Elapsed))>=Read(K.Dwell) && Read(K.Painted)==1,"dwell/strip paint");
        CheckHit(inside,K.A);CheckHit(edge,K.P);
        Thread.Sleep(65);Require(Read(K.State)==1 && Focus()==before,"hover activation");
        long down=Read(K.ADown), hits=Read(K.PHits), strips=Read(K.StripHits);
        Click(K.P,edge);Write(K.Pointer,0);
        Until(()=>Read(K.State)==2,"expand");Thread.Sleep(60);
        Require((GetWindowLong(H(K.P),-20)&8)!=0 && Read(K.Painted)==2 && Read(K.StripHits)==strips+1,"pin and paint");
        CheckHit(new Point(right-5,mid),K.A);
        CheckHit(new Point(right-Inset-WidthP+1,mid-HeightP/2+1),K.A);
        Click(K.P,inside);
        Require(Read(K.PHits)==hits+1 && Read(K.ADown)==down && before==Focus(),"click routing/focus");
        Log("dwell="+Read(K.Dwell)+" actual="+F(Read(K.Elapsed))+" ms deadline="+F(Read(K.Wake))+" show="+F(Read(K.Reveal))+" ms strip->panel topmost click=1 leak=0 focus="+before+"->"+Focus()+" displayPID="+Read(K.Joined));
    }
    static void Recover(K k,long t,IntPtr old,bool allow) {
        Until(()=>!IsWindow(old) && WindowFromPoint(inside)==H(k),"old area freed");
        long released=Now;
        long prev=Read(k==K.A?K.AHits:K.BHits);
        Click(k,inside);
        long click=Now;
        Require(Read(k==K.A?K.AHits:K.BHits)==prev+1,"underlying app missed click");
        Log("old point "+k+" hit="+F(released-t)+" ms click="+F(click-t)+" ms focus="+Focus());
        if(allow) {
            Until(()=>Read(K.Exit)>t,"confirmed exit");
            Write(K.Unblocked,Now);Write(K.Gate,1);
        }
    }
    static void Retried(long t) {
        Until(()=>Read(K.Ready)>t && Read(K.Retry)>t,"replacement ready");
        Require(Read(K.Start)==2 && Read(K.Retry)>=Read(K.Unblocked) && Read(K.Unblocked)>t,"retry order");
        Log("retry after receipt="+F(Read(K.Retry)-t)+" ms ready="+F(Read(K.Ready)-t)+" ms");
    }
    static void ExitNormally() {
        Click(K.P,new Point(right-42,mid+63));
        Require(Read(K.Stop)==1,"exit button");
    }
    static void Auto(string name) {
        bool normal=name=="close";
        Open(normal);
        if(normal) {
            long count=Read(K.ADown);
            Click(K.P,new Point(right-230,mid+63));
            Require(Read(K.State)==0 && Read(K.ADown)==count,"collapse leak");
            CheckHit(inside,K.A);
                // The display must sample the pointer outside the edge before re-entry.
                Until(()=>Read(K.EdgeRearmed)>0,"edge leave after collapse");
                Write(K.Dwell,320);Open(false);
            Write(K.Fault,3);
            Until(()=>Read(K.BusyDone)>0,"brief stall");
            Until(()=>Read(K.Beat)>Read(K.BusyDone),"brief stall recovered");
            Require(Read(K.HangDetected)==0 && Read(K.Start)==1,"short stall false alarm");
            Log("collapse leak=0; 220 ms busy without kill");
            var old=H(K.P);long start=Now;ExitNormally();Recover(K.A,start,old,false);
        } else if(name=="guard-loss") {
            var old=H(K.P);long start=Now;
            guard.Kill();Recover(K.A,start,old,false);
        } else {
            bool fail=name=="failed-start",hang=name=="hang",cancel=name=="cancel",deny=name=="no-confirm";
            if(fail)Write(K.FailStart,1);
            var old=H(K.P); Write(K.Fault,hang?2:1);
            Until(()=>Read(K.Stamp)>0,"fault marker");
            long start=Read(K.Stamp);
            Recover(K.A,start,old,!deny && !cancel);
            if(cancel){Until(()=>Read(K.Exit)>start,"pending");Write(K.Stop,1);Write(K.Unblocked,Now);Write(K.Gate,1);}
            if(hang) {
                Require(Read(K.HangDetected)>start,"hang detection");
                Log("UI heartbeat timeout="+F(Read(K.HangDetected)-start)+" ms");
            }
            if(fail) {
                Until(()=>Read(K.FailAck)>start,"replacement startup failure");
                Require(Read(K.Ready)==0 && Read(K.Retry)>=Read(K.Unblocked),"failed boot");
                Log("replacement failed before UI +"+F(Read(K.FailAck)-start)+" ms");
            } else if(!deny && !cancel) {
                Retried(start);Open(false);
                old=H(K.P);
                if(hang){start=Now;ExitNormally();}
                else {Write(K.Fault,1); Until(()=>Read(K.Stamp)>start,"second failure");start=Read(K.Stamp);}
                Recover(K.A,start,old,false);
            }
        }
        End(name=="double-exit" || name=="failed-start" || name=="hang"?2:1,name=="guard-loss");
    }
    static void End(int expected,bool guardKilled) {
        Require(guard.WaitForExit(4000) && (guardKilled || guard.ExitCode==0),"guard error");
        Require(!IsWindow(H(K.P)) && !a.HasExited && (b==null || !b.HasExited),"window or app leak");
        Require(Read(K.Start)==expected && (Read(K.Retry)!=0)==(expected==2),"launch count");
        CheckHit(inside,b==null?K.A:K.B);
        Log("PASS starts="+Read(K.Start)+" retries="+(Read(K.Start)-1)+" guard exited, underlying app alive");
    }
    static void Live() {
        Until(()=>Read(K.Ready)>0,"panel ready");
        Log("live edge ready; focus="+Focus());
        Until(()=>Read(K.State)==1,"real hover",80000);
        Log("strip shown "+F(Read(K.Elapsed))+" ms deadline="+F(Read(K.Wake))+" show="+F(Read(K.Reveal))+" ms focus="+Focus());
        Until(()=>Read(K.State)==2,"strip click",80000);
        CheckHit(inside,K.P);
        Log("expanded, foreground/focus="+Focus()+" hits A/B="+Read(K.AHits)+"/"+Read(K.BHits));
        Until(()=>GetForegroundWindow()==H(K.B),"switch to B",80000);
        Thread.Sleep(150);
        CheckHit(inside,K.P);
        Require((GetWindowLong(H(K.P),-20)&8)!=0,"topmost");
        long n=Read(K.BDown),m=Read(K.ADown),p=Read(K.PHits);
        Log("switch foreground/focus="+Focus()+" hit=P topmost");
        Until(()=>Read(K.PHits)>p,"panel click",80000);
        Require(Read(K.ADown)==m && Read(K.BDown)==n,"leak");
        Log("panel received click, leak=0 foreground/focus="+Focus()+" panel activations="+Read(K.PFocus));
        Thread.Sleep(1800);
        IntPtr old=H(K.P);Write(K.Fault,2);
        Until(()=>Read(K.Stamp)>0,"hang marker");long t=Read(K.Stamp);
        Recover(K.B,t,old,true);
        Retried(t);
        long prior=Read(K.BHits);
        Log("await click on freed centre of B");
        Until(()=>Read(K.BHits)>prior,"live click on B",80000);
        Log("live B click after hang; focus="+Focus()+"; hits="+Read(K.BHits));
        Write(K.Stop,1);End(2,false);
    }
    static void Stop(Process p) {
        if(p==null)return;
        if(!p.WaitForExit(1500)){Log("cleanup fallback PID="+p.Id);p.Kill();Require(p.WaitForExit(1200),"cleanup");}
        p.Dispose();
    }
    static void Case(string name,bool live) {
        key="PMC_Test_"+Guid.NewGuid().ToString("N");
        a=b=guard=null;
        using(page=MemoryMappedFile.CreateNew(key,4096))
        using(data=page.CreateViewAccessor()){
            Log("BEGIN "+name);Write(K.Live,live?1:0);Write(K.Dwell,180);
            Write(K.GuardBeat,Now);
            using(var lease=new System.Threading.Timer(x=>Write(K.GuardBeat,Now),null,100,300)){
                try {
                    if(live){b=Spawn("B");Until(()=>Read(K.B)!=0,"B");}
                    a=Spawn("A");Until(()=>Read(K.A)!=0,"A");
                    guard=Spawn("guard");Log("guard="+guard.Id+" A="+a.Id+(live?" B="+b.Id:""));
                    if(live)Live();else if(name=="timing")Measure();else Auto(name);
                } finally {
                    Write(K.Finish,1);Stop(guard);Stop(a);Stop(b);
                    Require(!IsWindow(H(K.A)) && !IsWindow(H(K.B)) && !IsWindow(H(K.P)),"window cleanup");
                    Log("own windows gone");
                }
            }
        }
    }
    static void Measure() {
        Until(()=>Read(K.Ready)!=0,"panel ready");
        var foreground=GetForegroundWindow();
        CheckHit(edge,K.A);
        for(int n=0;n<24;n++) {
            int dwell=n<20?180:320;
            Write(K.Dwell,dwell);
            Write(K.Pointer,1);
            Until(()=>Read(K.State)==1,"strip timing");
            double elapsed=Ms(Read(K.Elapsed));
            CheckHit(edge,K.P);CheckHit(inside,K.A);
            Require(elapsed>=dwell && foreground==GetForegroundWindow(),"early/activated");
            Log("sample="+n+" dwell="+dwell+" elapsed="+F(Read(K.Elapsed))+" deadline="+F(Read(K.Wake))+" show="+F(Read(K.Reveal)));
            Write(K.Pointer,0);
            Until(()=>Read(K.State)==0 && Read(K.Entered)==0,"strip hidden");
            CheckHit(edge,K.A);
        }
        Write(K.Stop,1);End(1,false);
    }
    static int Timing() {
        Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        epoch=Now;
        using(log=new StreamWriter("timing.log",false)) {
            log.AutoFlush=true;
            try {Case("timing",false);Log("SUITE PASS");return 0;}
            catch(Exception e){Log("FAIL "+e);return 1;}
        }
    }
    static int Suite(bool live) {
        Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        epoch=Now;
        using(log=new StreamWriter((live?"live":"auto")+".log",false)) {
            log.AutoFlush=true;
            try {
                Log(DateTimeOffset.Now.ToString("o")+" area="+area+" foreground/focus");
                if(live)Case("live",true);
                else foreach(string name in new[]{"close","double-exit","failed-start","hang","guard-loss","cancel","no-confirm"})Case(name,false);
                Log("SUITE PASS");return 0;
            } catch(Exception e) {Log("FAIL "+e);return 1;}
        }
    }
}
