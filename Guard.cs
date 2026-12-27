using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;

partial class Probe {
    [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr sa,string name);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetInformationJobObject(IntPtr h,int type,IntPtr p,int size);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr h,IntPtr process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    static IntPtr NewJob() {
        // x64 JOBOBJECT_EXTENDED_LIMIT_INFORMATION. Non-inherited, guard is sole owner.
        Require(IntPtr.Size==8,"x64 required");
        IntPtr job=CreateJobObject(IntPtr.Zero,null);
        Require(job!=IntPtr.Zero,"job creation");
        byte[] buf=new byte[144];buf[17]=0x20; // LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        var p=Marshal.AllocHGlobal(buf.Length);
        try {
            Marshal.Copy(buf,0,p,buf.Length);
            Require(SetInformationJobObject(job,9,p,buf.Length),"job policy");
            return job;
        } finally {Marshal.FreeHGlobal(p);}
    }
    static bool Stopping() {
        return Read(K.Stop)!=0 || Read(K.Finish)!=0 || Ms(Now-Read(K.GuardBeat))>5000;
    }
    static int Supervise() {
        IntPtr job=NewJob();
        try {
            for(int i=0;i<2 && !Stopping();i++) {
                // New process is gated until joined. Never tie the other two apps to this job.
                foreach(K k in new[]{K.P,K.Beat,K.Ready,K.State,K.Painted,K.Joined,K.Entered,K.Pointer})Write(k,0);
                if(i==1)Write(K.Retry,Now);
                using(var child=Spawn("P")) {
                    Write(K.Start,Read(K.Start)+1);
                    Require(AssignProcessToJobObject(job,child.Handle),"job assignment");
                    Write(K.Joined,child.Id);
                    long launched=Now;
                    int stale=0;
                    while(!child.WaitForExit(24)) {
                        if(Stopping()) {
                            if(!child.WaitForExit(500))child.Kill();
                            break;
                        }
                        long last=Read(K.Beat);
                        if(last==0 && Ms(Now-launched)>3500){child.Kill();break;}
                        if(last==0 || Ms(Now-last)<600)stale=0;
                        else if(++stale>=3) {
                            Write(K.HangDetected,Now);child.Kill();break;
                        }
                    }
                    Require(child.WaitForExit(1500),"child exit");
                    Write(K.Exit,Now);
                    if(Read(K.StudioMode)!=0)return child.ExitCode;
                    if(Stopping() || i==1 || child.ExitCode==0)return 0;
                    // No replay on doubt. Independently confirmed click at the old overlay
                    // location is required in this lab before consuming the sole retry.
                    IntPtr old=H(K.P);long t=Now;
                    while(!Stopping() && Ms(Now-t)<1800) {
                        if(!IsWindow(old) && Read(K.Unblocked)>Read(K.Exit) &&
                           Read(K.Gate)!=0 && (WindowFromPoint(inside)==H(K.A) || WindowFromPoint(inside)==H(K.B)))break;
                        Thread.Sleep(5);
                    }
                    if(Stopping() || IsWindow(old) || Read(K.Gate)==0 || Read(K.Unblocked)<=Read(K.Exit)
                       || (WindowFromPoint(inside)!=H(K.A) && WindowFromPoint(inside)!=H(K.B)))return 0;
                }
            }
            return 0;
        } finally {CloseHandle(job);}
    }
    static int Preview(int mode) {
        key="PMC_Preview_"+Guid.NewGuid().ToString("N");
        using(page=MemoryMappedFile.CreateNew(key,4096))
        using(data=page.CreateViewAccessor()) {
            Write(K.StudioMode,mode);Write(K.Dwell,180);Write(K.Live,1);Write(K.Preview,1);Write(K.GuardBeat,Now);
            using(var lease=new System.Threading.Timer(x=>Write(K.GuardBeat,Now),null,100,300))
                return Supervise();
        }
    }
    [STAThread] static int Main(string[] args) {
        try {
            if(args.Length==2&&(args[0]=="widget-check"||args[0]=="widget-add"))
                return Studio.ImportWidget(args[1],args[0]=="widget-add");
            SetProcessDPIAware();
            area=Screen.PrimaryScreen.WorkingArea;right=area.Right;mid=area.Top+area.Height/2;
            edge=new Point(right-10,mid); inside=new Point(right-108,mid);
            if(args.Length==0 || (args.Length==1 && (args[0]=="preview"||args[0]=="designer"))) {
                using(var exclusive=new Mutex(false,"Local\\PMC_WidgetStudio_1")) {
                    try { if(!exclusive.WaitOne(0))return 0; } catch(AbandonedMutexException) {}
                    try { return Preview(args.Length==1&&args[0]=="designer"?3:1); } finally {exclusive.ReleaseMutex();}
                }
            }
            if(args.Length==1 && args[0]=="speech-test")return Studio.TestSpeech();
            if(args.Length==1 && args[0]=="sensors")return CheckSensors();
            if(args.Length==1 && args[0]=="chat-check")return ChatSource.Verify();
            if(args.Length==1 && args[0]=="studio-test")return Preview(2);
            if(args.Length==1 && args[0]=="classic")return Preview(0);
            if(args.Length==1 && args[0]=="timing")return Timing();
            if(args.Length==1 && (args[0]=="auto" || args[0]=="live"))return Suite(args[0]=="live");
            if(args.Length!=2)return 2;
            key=args[1];
            using(page=MemoryMappedFile.OpenExisting(key))
            using(data=page.CreateViewAccessor()) {
                if(args[0]=="guard") return Supervise();
                K role=(K)Enum.Parse(typeof(K),args[0]);
                if(role==K.P) {
                    int pid=Process.GetCurrentProcess().Id;
                    Until(()=>Read(K.Joined)==pid,"job gate",2500);
                    if(Read(K.FailStart)!=0 && Read(K.Retry)>0){Write(K.FailAck,Now);return 58;}
                }
                if(!Stopping() && role==K.P && Read(K.StudioMode)>0)return Studio.StartStudio(Read(K.StudioMode)==2);
                if(!Stopping())using(var window=new Surface(role))window.Run();
            }
            return 0;
        } catch(Exception ex) {Console.Error.WriteLine(ex.ToString());return 1;}
    }
}

