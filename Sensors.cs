using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

partial class Probe {
    // Read-only collectors shared by all visible cards. Missing samples stay NaN.
    sealed class Sample {
        public DateTime At=DateTime.Now;
        public bool AppFrames;
        public double Cpu=double.NaN,Clock=double.NaN,CpuTemp=double.NaN,CpuW=double.NaN;
        public double Gpu=double.NaN,Temp=double.NaN,Power=double.NaN,GHz=double.NaN,Fan=double.NaN;
        public double Ram=double.NaN,RamTotal=double.NaN,Vram=double.NaN,VramTotal=double.NaN;
        public double Read=double.NaN,Write=double.NaN,Free=double.NaN,Total=double.NaN;
        public double Down=double.NaN,Up=double.NaN,Latency=double.NaN,Fps=double.NaN,Low=double.NaN;
        public string GpuName="NVIDIA",CpuName="CPU";
        public double[] Cores=new double[0];
        public List<AppUsage> Apps=new List<AppUsage>();
        public double Value(int id){
            switch(id){
            case 10:case 18:return Cpu;
            case 11:return Gpu;
            case 12:return Ram*100/RamTotal;
            case 13:return Vram*100/VramTotal;
            case 14:return Read+Write;
            case 15:return Down+Up;
            case 16:return Fps;
            case 17:return Apps.Count==0?double.NaN:Apps[0].Cpu;
            case 19:return Temp;
            case 20:return Power;
            case 21:return Fan;
            case 22:return Clock;
            case 23:return GHz;
            case 24:return Fps>0?1000/Fps:double.NaN;
            case 38:return Total-Free;
            case 39:return Down;
            case 40:return Up;
            case 41:return Read;
            case 42:return Write;
            default:return double.NaN;
            }
        }
    }
    sealed class AppUsage {
        public string Name;
        public double Cpu,Ram,Gpu,Vram=double.NaN;
    }
    sealed class Sensors:IDisposable {
        [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx([In,Out]ulong[] data);
        [DllImport("kernel32")] static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
        [DllImport("pdh.dll")] static extern uint PdhOpenQueryW(IntPtr path,IntPtr user,out IntPtr query);
        [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr query,string path,IntPtr user,out IntPtr counter);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
        [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr h,uint format,IntPtr type,out Result value);
        [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterArrayW(IntPtr h,uint format,ref uint size,out uint count,IntPtr data);
        [StructLayout(LayoutKind.Sequential)] struct Result {public uint Status;public double Value;}
        const double GiB=1073741824.0,MiB=1048576.0;
        IntPtr query,read,write,clock,gpuEngines,gpuBytes;
        IntPtr[] cores;
        ulong prevIdle,prevTotal;
        string cpuName;
        readonly DriveInfo drive=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
        readonly Nvidia nv=new Nvidia();
        readonly Frames frames=new Frames();
        readonly DesktopRate desktop=new DesktopRate();
        IntPtr Add(string name){
            IntPtr c;return PdhAddEnglishCounterW(query,name,IntPtr.Zero,out c)==0?c:IntPtr.Zero;
        }
        static double Value(IntPtr counter){
            Result val;
            return counter!=IntPtr.Zero&&PdhGetFormattedCounterValue(counter,0x200,IntPtr.Zero,out val)==0&&val.Status<=1?val.Value:double.NaN;
        }
        public Sensors(){
            cpuName=Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString","CPU")).Trim();
            if(PdhOpenQueryW(IntPtr.Zero,IntPtr.Zero,out query)!=0)return;
            read=Add(@"\LogicalDisk("+drive.Name.Substring(0,2)+@")\Disk Read Bytes/sec");
            write=Add(@"\LogicalDisk("+drive.Name.Substring(0,2)+@")\Disk Write Bytes/sec");
            clock=Add(@"\Processor Information(_Total)\Processor Frequency");
            cores=Enumerable.Range(0,Environment.ProcessorCount).Select(i=>Add(@"\Processor("+i+@")\% Processor Time")).ToArray();
            PdhCollectQueryData(query);
        }
        public Sample Collect(bool wantApps,bool wantFrames,bool ping){
            Sample s=new Sample{CpuName=cpuName};
            ulong idle,k,u;
            if(GetSystemTimes(out idle,out k,out u)){
                ulong total=k+u;
                if(prevTotal!=0&&total>prevTotal)s.Cpu=Math.Max(0,100-100.0*(idle-prevIdle)/(total-prevTotal));
                prevTotal=total;prevIdle=idle;
            }
            ulong[] mem={64,0,0,0,0,0,0,0};
            if(GlobalMemoryStatusEx(mem)){s.RamTotal=mem[1]/GiB;s.Ram=(mem[1]-mem[2])/GiB;}
            if(query!=IntPtr.Zero){
                if(wantApps&&gpuBytes==IntPtr.Zero)gpuBytes=Add(@"\GPU Process Memory(*)\Dedicated Usage");
                if(wantApps&&gpuEngines==IntPtr.Zero)gpuEngines=Add(@"\GPU Engine(*)\Utilization Percentage");
                if(PdhCollectQueryData(query)==0){
                    s.Cores=cores.Select(Value).ToArray();s.Clock=Value(clock)/1000;
                    s.Read=Value(read)/MiB;s.Write=Value(write)/MiB;
                }
            }
            try{s.Free=drive.AvailableFreeSpace/GiB;s.Total=drive.TotalSize/GiB;}catch(IOException){}
            try{Network(s,ping);}catch(Exception){}
            if(wantApps)try{Processes(s);}catch(Exception){}
            nv.Read(s);
            if(wantFrames){
                frames.Read(s);
                if(double.IsNaN(s.Fps))desktop.Read(s);else{desktop.Dispose();s.AppFrames=true;}
            }else desktop.Dispose();
            return s;
        }
        long lastNet,rx,tx;
        string adapter;
        DateTime lastPing;
        double latency=double.NaN;
        void Network(Sample s,bool ping){
            var net=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&
                (n.NetworkInterfaceType==NetworkInterfaceType.Ethernet||n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211))
                .FirstOrDefault(n=>n.GetIPProperties().GatewayAddresses.Count>0);
            if(net==null)return;
            var data=net.GetIPStatistics();long now=Stopwatch.GetTimestamp();
            double sec=(now-lastNet)/(double)Stopwatch.Frequency;
            if(adapter==net.Id&&sec>0&&data.BytesReceived>=rx&&data.BytesSent>=tx){
                s.Down=(data.BytesReceived-rx)/sec/MiB;s.Up=(data.BytesSent-tx)/sec/MiB;
            }else latency=double.NaN;
            rx=data.BytesReceived;tx=data.BytesSent;lastNet=now;adapter=net.Id;
            if(ping&&(s.At-lastPing).TotalSeconds>=5){
                lastPing=s.At;latency=double.NaN;
                var gateway=net.GetIPProperties().GatewayAddresses.Select(a=>a.Address).FirstOrDefault(a=>a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork);
                if(gateway!=null)using(var echo=new Ping()){
                    var response=echo.Send(gateway,250);
                    if(response.Status==IPStatus.Success)latency=response.RoundtripTime;
                }
            }
            if(ping)s.Latency=latency;
        }
        Dictionary<int,double> GpuByProcess(IntPtr counter,bool memory){
            var values=new Dictionary<int,double>();uint len=0,n;
            if(counter==IntPtr.Zero)return values;
            PdhGetFormattedCounterArrayW(counter,0x200,ref len,out n,IntPtr.Zero);
            if(len==0||len>16777216)return values;
            var p=Marshal.AllocHGlobal((int)len);
            try{
                if(PdhGetFormattedCounterArrayW(counter,0x200,ref len,out n,p)!=0)return values;
                for(int i=0;i<n;i++){
                    var q=IntPtr.Add(p,i*24);if(Marshal.ReadInt32(q,8)>1)continue;
                    string name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(q));
                    int pid,j=name.IndexOf('_',4);
                    if(j<5||!int.TryParse(name.Substring(4,j-4),out pid))continue;
                    double percent=BitConverter.Int64BitsToDouble(Marshal.ReadInt64(q,16)),old;
                    if(!values.TryGetValue(pid,out old))old=0;
                    values[pid]=memory?old+percent/MiB:Math.Max(old,percent);
                }
            }finally{Marshal.FreeHGlobal(p);}
            return values;
        }
        long lastProc;
        Dictionary<int,TimeSpan> previous=new Dictionary<int,TimeSpan>();
        void Processes(Sample s){
            var g=GpuByProcess(gpuEngines,false);var vram=GpuByProcess(gpuBytes,true);var times=new Dictionary<int,TimeSpan>();var rows=new List<AppUsage>();
            long now=Stopwatch.GetTimestamp();double elapsed=(now-lastProc)/(double)Stopwatch.Frequency;
            foreach(var proc in Process.GetProcesses())using(proc){
                try{
                    if(proc.Id==0)continue;
                    var time=proc.TotalProcessorTime;TimeSpan prev;double gpu,bytes;
                    times[proc.Id]=time;
                    if(!previous.TryGetValue(proc.Id,out prev)||time<prev||elapsed<=0)continue;
                    rows.Add(new AppUsage{Name=proc.ProcessName,Cpu=(time-prev).TotalSeconds*100/elapsed/Environment.ProcessorCount,
                        Vram=vram.TryGetValue(proc.Id,out bytes)?bytes:double.NaN,Ram=proc.WorkingSet64/MiB,Gpu=g.TryGetValue(proc.Id,out gpu)?gpu:double.NaN});
                }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}catch(NotSupportedException){}
            }
            previous=times;lastProc=now;
            s.Apps=rows.GroupBy(r=>r.Name).Select(a=>new AppUsage{Name=a.Key,Cpu=a.Sum(r=>r.Cpu),
                Vram=a.All(r=>double.IsNaN(r.Vram))?double.NaN:a.Sum(r=>double.IsNaN(r.Vram)?0:r.Vram),
                Gpu=a.Max(r=>r.Gpu),Ram=a.Sum(r=>r.Ram)}).OrderByDescending(r=>r.Cpu).ThenByDescending(r=>r.Ram).ToList();
        }
        public void Dispose(){frames.Dispose();desktop.Dispose();nv.Dispose();if(query!=IntPtr.Zero)PdhCloseQuery(query);}
    }
    sealed class Nvidia:IDisposable {
        const string Lib=@"C:\Windows\System32\nvml.dll";
        [DllImport(Lib)]static extern int nvmlInit_v2();
        [DllImport(Lib)]static extern int nvmlShutdown();
        [DllImport(Lib)]static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr handle);
        [DllImport(Lib)]static extern int nvmlDeviceGetName(IntPtr h,StringBuilder name,uint len);
        [DllImport(Lib)]static extern int nvmlDeviceGetUtilizationRates(IntPtr h,out ulong pair);
        [DllImport(Lib)]static extern int nvmlDeviceGetMemoryInfo(IntPtr h,[Out]ulong[] memory);
        [DllImport(Lib)]static extern int nvmlDeviceGetClockInfo(IntPtr h,uint kind,out uint mhz);
        [DllImport(Lib)]static extern int nvmlDeviceGetTemperature(IntPtr h,uint kind,out uint celsius);
        [DllImport(Lib)]static extern int nvmlDeviceGetPowerUsage(IntPtr h,out uint mw);
        [DllImport(Lib)]static extern int nvmlDeviceGetFanSpeed(IntPtr h,out uint percent);
        bool initialized,unavailable;IntPtr h;
        public void Read(Sample s){
            if(unavailable)return;
            try{
                if(!initialized){
                    if(nvmlInit_v2()!=0){unavailable=true;return;}initialized=true;
                    if(nvmlDeviceGetHandleByIndex_v2(0,out h)!=0){unavailable=true;return;}
                }
                var name=new StringBuilder(128);if(nvmlDeviceGetName(h,name,128)==0)s.GpuName=name.ToString();
                uint v;ulong pair;ulong[] mem=new ulong[3];
                if(nvmlDeviceGetUtilizationRates(h,out pair)==0)s.Gpu=(uint)pair;
                if(nvmlDeviceGetTemperature(h,0,out v)==0)s.Temp=v;
                if(nvmlDeviceGetPowerUsage(h,out v)==0)s.Power=v/1000.0;
                if(nvmlDeviceGetFanSpeed(h,out v)==0)s.Fan=v;
                if(nvmlDeviceGetClockInfo(h,0,out v)==0)s.GHz=v/1000.0;
                if(nvmlDeviceGetMemoryInfo(h,mem)==0){s.VramTotal=mem[0]/1073741824.0;s.Vram=mem[2]/1073741824.0;}
            }catch(Exception){unavailable=true;}
        }
        public void Dispose(){if(initialized)nvmlShutdown();initialized=false;}
    }
    // One private, timed PresentMon session, scoped to a visible foreground app.
    // No elevation, no input tracking, no log file, never stop other sessions.
    sealed class Frames:IDisposable {
        const string Lib=@"C:\Program Files\NVIDIA Corporation\FrameViewSDK\bin\PresentMon_x64.exe";
        readonly object gate=new object();
        readonly Queue<double> intervals=new Queue<double>();
        int column=-1;
        Process capture;
        DateTime latest;
        public static volatile int Requested;
        public static volatile string Message="尚未采集";
        public void Feed(string line){
            if(string.IsNullOrEmpty(line))return;
            string[] fields=line.Split(',');
            if(column<0){column=Array.IndexOf(fields,"MsBetweenPresents");return;}
            double ms;if(fields.Length<=column||!double.TryParse(fields[column],NumberStyles.Float,CultureInfo.InvariantCulture,out ms)||!(ms>0&&ms<5000))return;
            lock(gate){
                latest=DateTime.UtcNow;
                intervals.Enqueue(ms);if(intervals.Count>600)intervals.Dequeue();
            }
        }
        public void Read(Sample sample){
            int pid=Requested;
            if(pid>0&&capture==null){
                Requested=0;
                try{
                    if(!File.Exists(Lib)){Message="未安装 PresentMon";return;}
                    lock(gate){column=-1;intervals.Clear();}
                    var psi=new ProcessStartInfo(Lib,"--session_name PMC_"+Guid.NewGuid().ToString("N")+" --process_id "+pid+
                        " --timed 15 --terminate_after_timed --terminate_on_proc_exit --no_track_input --no_track_gpu --v1_metrics --output_stdout --no_console_stats"){
                        UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
                    capture=Process.Start(psi);
                    capture.OutputDataReceived+=(o,e)=>Feed(e.Data);
                    capture.ErrorDataReceived+=(o,e)=>{};
                    capture.BeginOutputReadLine();capture.BeginErrorReadLine();
                    Message="正在采集前台应用";
                }catch(Exception){Dispose();Message="无法启动 PresentMon";}
            }
            if(capture!=null&&capture.HasExited){
                capture.WaitForExit();
                Message=capture.ExitCode==0?"采集结束":"采集不可用 · 返回 "+capture.ExitCode;
                Dispose();
            }
            lock(gate){
                if(intervals.Count<2||(DateTime.UtcNow-latest).TotalSeconds>3)return;
                sample.Fps=1000.0/intervals.Average();
                if(intervals.Count>=100)sample.Low=1000.0/intervals.OrderByDescending(n=>n).Take((int)Math.Ceiling(intervals.Count*.01)).Average();
            }
        }
        public void Dispose(){if(capture!=null){capture.Dispose();capture=null;}}
    }
    static int CheckSensors(){
        using(var feed=new Frames()){
            feed.Feed("Application,MsBetweenPresents");
            for(int i=0;i<100;i++)feed.Feed(i==0?"Test,20":"Test,10");
            var test=new Sample();feed.Read(test);
            Require(test.Low==50&&test.Fps>98&&test.Fps<100,"frame parser");
        }
        using(var sensors=new Sensors()){
            Sample s=null;
            for(int n=0;n<5;n++){
                if(n!=0)System.Threading.Thread.Sleep(1050);
                s=sensors.Collect(true,true,false);
            }
            string report=string.Format(CultureInfo.InvariantCulture,"CPU={0:F1}% logical={1} GHz={2:F2} temp={3} watts={4} GPU={5} load={6}% temp={7} watts={8} fan={9} VRAM={10:F2}/{11:F2} RAM={12:F2}/{13:F2} IO={14:F2}/{15:F2} free={16:F0} Net={17:F3}/{18:F3} FPS={19} low={20} apps={21} engines={22}",
                s.Cpu,s.Cores.Count(x=>!double.IsNaN(x)),s.Clock,s.CpuTemp,s.CpuW,s.GpuName,s.Gpu,s.Temp,s.Power,s.Fan,
                s.Vram,s.VramTotal,s.Ram,s.RamTotal,s.Read,s.Write,s.Free,s.Down,s.Up,s.Fps,s.Low,s.Apps.Count,s.Apps.Count(a=>!double.IsNaN(a.Gpu)));
            File.WriteAllText("sensors.log",DateTime.Now.ToString("s")+" "+report+" dedicated="+s.Apps.Count(a=>a.Vram>0)+" "+Frames.Message+Environment.NewLine);
            return s.Cpu>=0&&s.Gpu>=0&&s.Temp>0&&s.RamTotal>0&&s.VramTotal>0&&s.Read>=0&&s.Down>=0&&s.Apps.Count>0?0:1;
        }
    }
}
