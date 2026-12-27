using System;
using System.Linq;
using System.Collections.Generic;

partial class Probe {
    partial class Studio {
        // The gallery and the designer use a specimen Studio. Only placed tiles get the live Studio.
        sealed class Datum {
            public string Key,Group,Name,Unit;
            public Func<Sample,double> Read;
            public Func<Studio,string> Label;
            public Func<ChatSource.Snapshot,double> Account;
            public bool Ratio {get{return Unit=="%";}}
            public bool Frames {get{return Group=="帧率";}}
            public bool Apps {get{return Group=="应用";}}
            public bool Chat {get{return Account!=null||Group=="ChatGPT / Codex"||Group=="Token 用量";}}
            public bool Hardware {get{return Read!=null||Apps||Key=="gpuName";}}
            public double Value(Studio s){
                return Read!=null?Read(s.reading):Account!=null?Account(s.chat):double.NaN;
            }
            public string Show(Studio s){
                if(Label!=null)return Label(s);
                double x=Value(s);
                if(Unit=="speed")return Speed(x);
                return Num(x,Unit,Unit==" GHz"?2:Unit==" GiB"||Unit==" ms"?1:0);
            }
        }
        static ChatSource.Quota WindowOf(ChatSource.Snapshot chat,int minutes){
            return chat.Windows.FirstOrDefault(q=>q.Minutes==minutes&&!q.Expired);
        }
        static double Percent(double x,double total){return total>0?x*100/total:double.NaN;}
        static Dictionary<string,Datum> Sources(){
            var map=new Dictionary<string,Datum>();
            string group="处理器  CPU";
            Action<string,string,string,Func<Sample,double>> sensor=(key,name,unit,read)=>
                map.Add(key,new Datum{Key=key,Group=group,Name=name,Read=read,Unit=unit});
            Action<string,string,Func<Studio,string>> label=(key,name,show)=>
                map.Add(key,new Datum{Key=key,Group=group,Name=name,Label=show});
            Action<string,string,string,Func<ChatSource.Snapshot,double>> account=(key,name,unit,read)=>
                map.Add(key,new Datum{Key=key,Group=group,Name=name,Account=read,Unit=unit});
            sensor("cpu","CPU 占用","%",s=>s.Cpu);
            sensor("clock","CPU 频率"," GHz",s=>s.Clock);
            group="显卡  GPU";
            sensor("gpu","GPU 占用","%",s=>s.Gpu);
            sensor("temp","GPU 温度","°C",s=>s.Temp);
            sensor("power","GPU 功耗"," W",s=>s.Power);
            sensor("ghz","GPU 频率"," GHz",s=>s.GHz);
            sensor("fan","风扇转速","%",s=>s.Fan);
            label("gpuName","显卡型号",s=>s.reading.GpuName=="NVIDIA"?"—":s.reading.GpuName);
            group="内存 / 显存";
            sensor("memory","内存占用","%",s=>Percent(s.Ram,s.RamTotal));
            sensor("ram","已用内存"," GiB",s=>s.Ram);
            sensor("ramMax","总内存"," GiB",s=>s.RamTotal);
            sensor("video","显存占用","%",s=>Percent(s.Vram,s.VramTotal));
            sensor("vram","已用显存"," GiB",s=>s.Vram);
            sensor("vramMax","总显存"," GiB",s=>s.VramTotal);
            group="ChatGPT / Codex";
            foreach(int period in new[]{300,10080}){
                int m=period;
                string key=m==300?"five":"week",name=m==300?"5 小时":"每周";
                account(key,name+"剩余","%",c=>{var q=WindowOf(c,m);return q==null?double.NaN:q.Left;});
                account(key+"Used",name+"已用","%",c=>{var q=WindowOf(c,m);return q==null?double.NaN:100-q.Left;});
                label(key+"Reset",name+"重置时间",s=>{var q=WindowOf(s.chat,m);return q==null?"—":ResetLabel(q);});
                label(key+"Wait",name+"倒计时",s=>Countdown(WindowOf(s.chat,m)));
            }
            account("credits","可重置次数","",c=>c.Credits.HasValue?c.Credits.Value:double.NaN);
            label("plan","套餐",s=>string.IsNullOrWhiteSpace(s.chat.Plan)?"—":s.chat.Plan.ToUpperInvariant());
            account("jobs","活动任务","",c=>c.Listed?c.Tasks.Count(t=>t.Active):double.NaN);
            account("waiting","等待操作","",c=>c.Listed?c.Tasks.Count(t=>t.Waiting):double.NaN);
            group="Token 用量";
            account("context","上下文占用","%",c=>Percent(c.Usage.Last.Total,c.Usage.Last.Context));
            Action<string,string,Func<Usage,long>> tokens=(key,name,get)=>
                account(key,name,"",c=>c.Usage.Stamp==default(DateTime)||c.Usage.Files==0?double.NaN:get(c.Usage));
            tokens("today","今日合计",u=>u.Day.Total);
            tokens("inputs","今日输入",u=>u.Day.Input);
            tokens("outputs","今日输出",u=>u.Day.Output);
            tokens("cache","今日缓存",u=>u.Day.Cache);
            tokens("reason","今日推理",u=>u.Day.Reason);
            tokens("calls","今日请求",u=>u.Day.Calls);
            tokens("seven","7 天合计",u=>u.Week.Total);
            tokens("month","31 天合计",u=>u.Month.Total);
            tokens("last","最近一次",u=>u.Last.Total);
            tokens("window","上下文窗口",u=>u.Last.Context);
            group="系统盘";
            sensor("disk","磁盘占用","%",s=>Percent(s.Total-s.Free,s.Total));
            sensor("used","已用空间"," GiB",s=>s.Total-s.Free);
            sensor("free","可用空间"," GiB",s=>s.Free);
            sensor("total","磁盘容量"," GiB",s=>s.Total);
            sensor("read","读取速度","speed",s=>s.Read);
            sensor("write","写入速度","speed",s=>s.Write);
            group="网络";
            sensor("down","下载速度","speed",s=>s.Down);
            sensor("up","上传速度","speed",s=>s.Up);
            sensor("latency","网关延迟"," ms",s=>s.Latency);
            group="帧率";
            sensor("fps","当前帧率"," FPS",s=>s.Fps);
            sensor("low","1% Low"," FPS",s=>s.Low);
            sensor("interval","帧间隔"," ms",s=>s.Fps>0?1000/s.Fps:double.NaN);
            group="应用";
            foreach(string k in new[]{"CPU","GPU","RAM","VRAM"}){
                string key=k;
                Func<AppUsage,double> get=a=>key=="CPU"?a.Cpu:key=="GPU"?a.Gpu:key=="RAM"?a.Ram:a.Vram;
                sensor("top"+key,key+" 最高用量",key.EndsWith("PU")?"%":" MB",s=>s.Apps.Select(get).DefaultIfEmpty(double.NaN).Max());
                label("app"+key,key+" 最高应用",s=>{
                    var a=s.reading.Apps.Where(p=>!double.IsNaN(get(p))).OrderByDescending(get).FirstOrDefault();
                    return a==null?"—":a.Name;
                });
            }
            group="日期 / 时间";
            label("time","时钟",s=>DateTime.Now.ToString("HH:mm"));
            label("seconds","时分秒",s=>DateTime.Now.ToString("HH:mm:ss"));
            label("date","日期",s=>DateTime.Now.ToString("M 月 d 日"));
            label("day","星期",s=>DateTime.Now.ToString("dddd",new System.Globalization.CultureInfo("zh-CN")));
            group="逻辑处理器";
            for(int i=0;i<256;i++){
                int n=i;
                sensor("core"+n,"CPU  "+n,"%",s=>n<s.Cores.Length?s.Cores[n]:double.NaN);
            }
            return map;
        }
        static readonly Dictionary<string,Datum> DataFields=Sources();
        bool UsesChat(int id){return IsChat(id)||HasSource(id,d=>d.Chat);}
        bool HasSource(int id,Func<Datum,bool> test){
            Recipe r;
            return recipes.TryGetValue(id,out r)&&r.Board!=null&&r.Board.Items.Any(p=>p.Data!=null&&test(p.Data));
        }
    }
}
