using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

partial class Probe {
    const int Pitch=124,Gap=12;
    static int Kind(int key){return Custom(key)?key/1000*1000:key%100;}
    static int DefaultSize(int id){return id==2||id==6||id==18?1:0;}
    static bool IsChat(int kind){return kind>=6&&kind<=9||kind>=25&&kind<=32||kind>=47&&kind<=52;}
    static int FreeId(Zone zone,int kind){
        int id=kind;
        while(zone.Items.Contains(id))id+=Custom(kind)?1:100;
        return id;
    }
    partial class Studio {
        [System.Runtime.InteropServices.DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        class LiveTile {
            public Border Host;
            public int Id,Size;
            public bool Detail;
        }
        readonly List<LiveTile> liveTiles=new List<LiveTile>();
        readonly List<Sample> history=new List<Sample>();
        Sample reading=new Sample();
        Sensors hardware;
        bool collecting,measureLatency,rateVerified;
        int chartSeconds=60,appSort;
        static string Num(double value,string suffix="",int digits=0){
            return double.IsNaN(value)||double.IsInfinity(value)?"—":value.ToString("F"+digits)+suffix;
        }
        static string TitleFor(int id){
            if(id>=38)return new[]{"磁盘已用","下载","上传","读取","写入"}[id-38];
            return new[]{"CPU","GPU","内存","显存","系统盘","网络","桌面帧率","进程","逻辑处理器","GPU 温度","GPU 功耗","风扇","CPU 频率","GPU 频率","帧间隔"}[id-10];
        }
        static string Tint(int id){
            return id==10||id==18||id==22?"#64CAFF":id==11||id==13||id==23?"#77E19F":id==12?"#C2A0FF":
                id==19||id==20||id==21?"#FFB261":id==16||id==24?"#FF86AE":"#6BDEDC";
        }
        static string Speed(double mb){return mb<1?Num(mb*1024," KB/s"):Num(mb," MB/s",1);}
        static string MetricValue(int id,double v){
            if(id==15||id==14||id>=39)return Speed(v);
            if(id==38)return Num(v," GiB");
            if(id==22||id==23)return Num(v," GHz",2);
            if(id==16)return Num(v," FPS");
            if(id==24)return Num(v," ms",1);
            return Num(v,id==19?"°C":id==20?" W":"%");
        }
        void PollSensors(){
            if(collecting||testing||closing)return;
            bool active=displayState!=0&&(editor.IsVisible||panel.IsVisible)&&liveTiles.Any(UsesHardware);
            if(!active&&hardware==null)return;
            bool apps=liveTiles.Any(v=>HasSource(v.Id,d=>d.Apps)||v.Id==17||v.Id==46||v.Id>=33&&v.Id<=37);
            bool frames=liveTiles.Any(v=>HasSource(v.Id,d=>d.Frames)||v.Id==16||v.Id==24||v.Id==54);
            bool probe=measureLatency&&liveTiles.Any(v=>v.Id==15&&v.Detail||HasSource(v.Id,d=>d.Key=="latency"));
            collecting=true;
            Task.Run(()=>{
                if(!active){hardware.Dispose();hardware=null;return null;}
                if(hardware==null)hardware=new Sensors();
                return hardware.Collect(apps,frames,probe);
            }).ContinueWith(task=>{
                if(app.Dispatcher.HasShutdownStarted)return;
                app.Dispatcher.BeginInvoke(new Action(()=>{
                    collecting=false;
                    if(task.IsFaulted){var e=task.Exception;reading=new Sample();}
                    else if(task.Result==null)return;
                    else reading=task.Result;
                    if(!rateVerified&&!reading.AppFrames&&reading.Fps>0){
                        rateVerified=true;Report("DXGI desktop frames observed "+reading.Fps.ToString("F1")+" /s");
                    }
                    history.RemoveAll(s=>(reading.At-s.At).TotalSeconds>300);
                    history.Add(reading);
                    if(liveTiles.Any(UsesHardware))foreach(var b in liveTiles.Where(UsesHardware))DrawMetric(b);
                }));
            });
        }
        FrameworkElement Chart(int id,double w,double h,int seconds){
            var canvas=Size(new Canvas{ClipToBounds=true},w,h);
            var data=history.Where(q=>(reading.At-q.At).TotalSeconds<=seconds&&!double.IsNaN(q.Value(id))).ToArray();
            string color=Tint(id);
            for(int k=1;k<4;k++)At(canvas,Size(Box(null,"#14FFFFFF",0),w,1),0,k*h/4);
            if(data.Length==0)return canvas;
            double max=(id<=13||id==18||id==19||id==21)?100:Math.Max(.01,data.Max(q=>q.Value(id))*1.15);
            double last=-1;Polyline curve=null;
            foreach(var s in data){
                double offset=(s.At-reading.At).TotalSeconds;
                if(curve==null||offset-last>3){
                    curve=new Polyline{Stroke=B(color),StrokeThickness=1.8,StrokeLineJoin=System.Windows.Media.PenLineJoin.Round};
                    canvas.Children.Add(curve);
                }
                double x=(w-4)*(1+offset/seconds)+2,y=h-3-(h-6)*Math.Min(1,s.Value(id)/max);
                curve.Points.Add(new Point(x,y));last=offset;
                if(s==data.Last())At(canvas,Size(new Ellipse{Fill=B(color)},5,5),x-2.5,y-2.5);
            }
            return canvas;
        }
        static string[] Facts(int id,Sample s){
            switch(id){
            case 10:case 18:case 22:return new[]{s.CpuName,Num(s.Clock," GHz",2),"逻辑处理器  "+s.Cores.Length,"封装温度  "+Num(s.CpuTemp,"°C"),"功耗  "+Num(s.CpuW," W")};
            case 11:case 19:case 20:case 21:case 23:return new[]{s.GpuName,Num(s.Temp,"°C")+"   "+Num(s.Power," W",1),"核心  "+Num(s.GHz," GHz",2),"风扇  "+Num(s.Fan,"%"),"显存  "+Num(s.Vram," GiB",1)};
            case 12:case 13:
                double used=id==12?s.Ram:s.Vram,total=id==12?s.RamTotal:s.VramTotal;
                return new[]{id==12?"物理内存":s.GpuName,Num(used," / ",1)+Num(total," GiB",1),"可用  "+Num(total-used," GiB",2)};
            case 14:case 38:case 41:case 42:return new[]{"系统卷 "+Environment.SystemDirectory.Substring(0,2),"读取  "+Speed(s.Read),"写入  "+Speed(s.Write),"可用  "+Num(s.Free," GiB"),"总计  "+Num(s.Total," GiB"),"温度  —"};
            case 15:case 39:case 40:return new[]{"当前物理网卡","↓  "+Speed(s.Down),"↑  "+Speed(s.Up),"网关延迟  "+Num(s.Latency," ms")};
            case 16:case 24:return new[]{s.AppFrames?"PresentMon · 前台应用":"DXGI · 桌面更新频率",Num(s.Fps," FPS"),"1% Low  "+Num(s.Low," FPS"),"平均帧间隔  "+MetricValue(24,s.Value(24)),double.IsNaN(s.Fps)?Frames.Message:"按平均 FPS 换算"};
            default:return new[]{"按进程名合计",s.Apps.Count>0?s.Apps.First().Name:"采集中"};
            }
        }
        void DrawMetric(LiveTile b){
            int id=b.Id;var s=reading;bool detail=b.Detail,wide=b.Size>0,big=b.Size==2;
            if(Custom(id)){DrawRecipe(b);return;}
            if(id>=43){Composite(b);return;}
            if(id>=33&&id<=37){DrawRanking(b);return;}
            if(id==18){DrawCores(b);return;}
            double w=b.Host.Width-(detail?34:26);
            string color=Tint(id);
            bool tiny=!wide&&model.Block<92;
            var heading=Ends(T(id==16&&s.AppFrames?"应用帧率":TitleFor(id),detail?18:tiny?15:13,color,true),Icon(0xe9d9,13,color));
            if(tiny)heading.Children[1].Visibility=Visibility.Collapsed;
            var body=Col(heading);
            string[] fields=Facts(id,s);
            string value=MetricValue(id,s.Value(id));
            bool memory=id==12||id==13;
            if(memory){
                value=MB((id==12?s.Ram:s.Vram)*1024);
                fields[1]=Num(s.Value(id),"%")+" · "+Num(id==12?s.RamTotal:s.VramTotal," GiB");
            }
            var large=T(value,detail?(memory?23:30):memory&&!wide?15:value.Length>7?16:value.Length>5?19:tiny?26:24,White,true);
            if(detail){
                body.Children.Add(M(T(fields[0],13,Muted),0,5));
                var periods=Row();
                foreach(int n in new[]{15,60,300}){
                    int k=n;periods.Children.Add(M(Button(T(k==15?"15 秒":k/60+" 分",11),()=>{chartSeconds=k;DrawMetric(b);},44,25,k==chartSeconds?"#475563":"#20FFFFFF",12),4));
                }
                body.Children.Add(M(Ends(large,periods),0,6));
                body.Children.Add(M(Chart(id,w,74,chartSeconds),0,5,0,8));
            }else{
                if(wide)body.Children.Add(M(Ends(large,T(fields[1],12,Muted)),0,2));
                else body.Children.Add(M(large,0,2));
                if(memory&&!wide)body.Children.Add(T(Num(s.Value(id),"%")+" 已用",10,Muted));
                body.Children.Add(M(Chart(id,w,big?46:memory&&!wide?20:31,30),0,3,0,5));
            }
            if(big||detail){
                if(id==17){
                    var row=Row();
                    foreach(int sort in new[]{0,1,2}){
                        int k=sort;row.Children.Add(M(Button(T(new[]{"CPU","GPU","内存"}[k],11),()=>{appSort=k;DrawMetric(b);},55,22,k==appSort?"#466075":"#24FFFFFF",10),0,0,4));
                    }
                    body.Children.Add(row);
                    foreach(var a in s.Apps.OrderByDescending(r=>appSort==0?r.Cpu:appSort==1?r.Gpu:r.Ram).Take(detail?7:3)){
                        var right=T(appSort==0?Num(a.Cpu,"%",1):appSort==1?Num(a.Gpu,"%",1):MB(a.Ram),12);
                        body.Children.Add(Size(Ends(Size(T(a.Name,12),w-85,19),right),double.NaN,20));
                    }
                }else{
                    if(id==10&&detail){
                        var bars=Size(new System.Windows.Controls.Primitives.UniformGrid{Columns=12},w,detail?52:43);
                        foreach(var v in s.Cores){
                            var box=Box(null,"#22FFFFFF",4);
                            if(!double.IsNaN(v))box.Background=B("#"+(35+(int)(Math.Min(100,v)*2.2)).ToString("X2")+"54BFFF");
                            if(detail){var t=T(Num(v),10);t.TextAlignment=TextAlignment.Center;box.Child=t;}
                            bars.Children.Add(M(box,1,1,1,1));
                        }
                        body.Children.Add(bars);
                    }
                    
                        foreach(string f in fields.Skip(detail?1:0).Take(detail?5:4))body.Children.Add(Size(T(f,detail?13:12,"#D1D4DC"),w,detail?23:20));
                    if(detail&&(id==16||id==24))body.Children.Add(M(Button(T("采集前台应用 15 秒",12),()=>{
                        uint pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);
                        if(pid>0&&pid!=System.Diagnostics.Process.GetCurrentProcess().Id){Frames.Requested=(int)pid;Frames.Message="准备采集";}
                        else Frames.Message="请先选中目标应用";
                        DrawMetric(b);
                    },155,28,"#61364C",14),0,4));
                    if(detail&&id==15)body.Children.Add(M(Button(T(measureLatency?"停止网关延迟测试":"测量本地网关延迟",12),
                        ()=>{measureLatency=!measureLatency;DrawMetric(b);},160,28,"#345459",14),0,6));
                }
            }
            if(detail)body.Children.Add(M(T("最近采集   "+(history.Count==0?"—":s.At.ToString("HH:mm:ss"))+"    ·    — 表示无数据",11,Muted),0,8));
            b.Host.Child=M(body,detail?16:12,detail?15:11,detail?16:12,1);
        }
    }
}
