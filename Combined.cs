using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
partial class Probe {
    partial class Studio {
        const string Cyan="#78CEFF",Mint="#68E5BA",Amber="#FFC076",Lavender="#C3AEFF";
        static string Short(double n){
            if(double.IsNaN(n))return "—";
            return n>=1e9?(n/1e9).ToString("0.#")+"B":n>=1e6?(n/1e6).ToString("0.#")+"M":
                n>=1000?(n/1000).ToString("0.#")+"K":n.ToString("0");
        }
        static string Used(double gib){return Num(gib*1073.741824);}
        static string Pace(ChatSource.Quota q){
            if(q==null||!q.Reset.HasValue||q.Expired)return "—";
            double elapsed=q.Minutes-(q.Reset.Value-DateTime.UtcNow).TotalMinutes;
            if(elapsed<1||q.Left>=100)return "待观察";
            double ahead=100-q.Left-elapsed*100/q.Minutes;
            return Math.Abs(ahead)<3?"平稳":(ahead>0?"偏快 ":"节余 ")+Math.Abs(ahead).ToString("0")+"%";
        }
        static string Forecast(ChatSource.Quota q){
            if(q==null||!q.Reset.HasValue||q.Expired||q.Left>=100)return "—";
            double left=(q.Reset.Value-DateTime.UtcNow).TotalMinutes;
            if(q.Minutes-left<1)return "待观察";
            var span=TimeSpan.FromMinutes((q.Minutes-left)*q.Left/(100-q.Left));
            return span.TotalMinutes>=left?"预计够用":span.TotalHours>=24?span.Days+"天 "+span.Hours+"时":(int)span.TotalHours+"时 "+span.Minutes+"分";
        }
        static FrameworkElement MiniBar(double width,double fraction,string color,double height=4){
            var bg=Size(Box(null,"#22FFFFFF",height),width,height);
            if(!double.IsNaN(fraction)&&fraction>0){
                var value=Size(Box(null,color,height),width*Math.Min(1,fraction),height);
                value.HorizontalAlignment=HorizontalAlignment.Left;bg.Child=value;
            }
            return bg;
        }
        static FrameworkElement Trend(long[] points,double width,double height){
            var g=Size(new Canvas(),width,height);
            double max=Math.Max(1,points.Max());
            for(int i=0;i<points.Length;i++){
                double h=Math.Max(2,height*points[i]/max);
                At(g,Size(Box(null,i==points.Length-1?Mint:points[i]==0?"#35FFFFFF":"#A979BEE9",2),Math.Max(1,width/points.Length-1.5),h),i*width/points.Length,height-h);
            }
            return g;
        }
        void Composite(LiveTile tile){
            int id=tile.Id;
            bool sm=tile.Size==0,big=tile.Size==2;
            double w=tile.Host.Width-22;
            var body=Col();
            var s=reading;
            Action<string,string,string> line=(name,value,color)=>{
                double h=sm?18:big?26:18;
                var key=T(name,sm?11:12,color,true);
                var right=T(value,sm?11.5:12,White,true);right.TextAlignment=TextAlignment.Right;
                var g=Ends(key,right);
                key.Measure(new Size(300,h));right.MaxWidth=Math.Max(1,w-key.DesiredSize.Width-4);
                body.Children.Add(Size(g,w,h));
            };
            Action<string,string,string> hero=(name,value,color)=>{
                body.Children.Add(T(name,sm?11:13,color,true));
                body.Children.Add(T(value,sm?21:24,White,true));
            };
            if(id==43){
                if(!sm)body.Children.Add(Ends(T("系统速览",13,White,true),T("GPU  "+Num(s.Power," W"),12,Amber,true)));
                if(sm){
                    line("CPU",Num(s.Cpu,"%"),Cyan);line("GPU",Num(s.Gpu,"%"),Mint);
                    line("内存",Used(s.Ram)+" MB",Lavender);line("显存",Used(s.Vram)+" MB",Mint);line("功耗",Num(s.Power," W"),Amber);
                }else{
                    line("CPU",Num(s.Clock," GHz",2)+"     "+Num(s.Cpu,"%"),Cyan);
                    line("GPU",Num(s.Temp," °C")+"     "+Num(s.Gpu,"%"),Mint);
                    line("内存",MB(s.Ram*1024)+"     "+Num(s.Value(12),"%"),Lavender);
                    line("显存",MB(s.Vram*1024)+"     "+Num(s.Value(13),"%"),Mint);
                    if(big){body.Children.Add(Chart(10,w,36,30));body.Children.Add(M(Chart(11,w,36,30),0,6));}
                }
                if(tile.Detail){line("系统盘可用",Num(s.Free," GiB"),Cyan);line("下载",Speed(s.Down),Mint);line("上传",Speed(s.Up),Lavender);}
            }else if(id==44){
                hero("GPU   "+Num(s.Temp,"°"),Num(s.Gpu,"%"),Mint);
                body.Children.Add(M(MiniBar(w,s.Gpu/100,Mint),0,2,0,4));
                line("显存",sm?Used(s.Vram)+" MB":MB(s.Vram*1024),Lavender);line("功耗",Num(s.Power," W"),Amber);
                if(big){line("频率",Num(s.GHz," GHz",2),Cyan);line("风扇",Num(s.Fan,"%"),Mint);body.Children.Add(Chart(11,w,49,30));}
            }else if(id==45){
                line("网络",sm?"MB/s":"实时速率 · MB/s",White);
                line("↓",Num(s.Down,"",2),Cyan);line("↑",Num(s.Up,"",2),Mint);
                line("读取",Num(s.Read,"",1),Lavender);line("写入",Num(s.Write,"",1),Amber);
                if(big){body.Children.Add(Chart(15,w,36,30));body.Children.Add(M(Chart(14,w,36,30),0,6));}
            }else if(id==46){
                int k=0;
                foreach(int mode in new[]{33,34,35,36,37}){
                    var first=s.Apps.Where(a=>!double.IsNaN(Score(a,mode))).OrderByDescending(a=>Score(a,mode)).FirstOrDefault();
                    string value=first==null?"—":first.Name;
                    if(first!=null&&!sm)value+="   "+(mode==35||mode==36?MB(Score(first,mode)):Num(Score(first,mode),mode==37?" 分":"%",1));
                    line(new[]{"CPU","GPU","内存","显存","负载"}[k],value,new[]{Cyan,Mint,Lavender,Mint,Amber}[k++]);
                }
                if(big){body.Children.Add(M(T("按应用合并 · 当前最高",12,Muted),0,12));body.Children.Add(M(T("负载估算采用 CPU 与 GPU 占用之和",11,Muted),0,6));}
            }else if(id==53){
                var n=DateTime.Now;
                hero(n.ToString("M 月 d 日   ddd",new System.Globalization.CultureInfo("zh-CN")),n.ToString("HH:mm"),"#FF9788");
                line("专注",(remaining/60).ToString("00")+":"+(remaining%60).ToString("00"),Amber);
                line("状态",timerEnd!=0?"计时中":"未运行",Mint);
                if(big)body.Children.Add(Fit(Size(Month(),160,160),w,115));
            }else if(id==54){
                hero(s.AppFrames?"应用帧率":"桌面帧率",Num(s.Fps," FPS"),"#FFA1BD");
                line("间隔",Num(s.Value(24)," ms",1),Lavender);
                body.Children.Add(Chart(16,w,big?82:27,30));
                if(big)line("GPU",Num(s.Gpu,"%")+"   "+Num(s.Power," W"),Mint);
            }else{
                var u=chat.Usage;var d=u.Day;bool valid=u.Files>0;
                Func<long,string> num=n=>valid?Short(n):"—";
                if(id==47){
                    hero("今日 Token",num(d.Total),Mint);
                    body.Children.Add(M(Trend(u.Bars.Skip(sm?24:0).ToArray(),w,big?43:20),0,4,0,3));
                    line(sm?"7 天":"近 7 天",num(u.Week.Total),Cyan);
                    if(big){line("31 天",num(u.Month.Total),Lavender);line("最近一次",num(u.Last.Total),Mint);line("今日请求",num(d.Calls),Amber);}
                }else if(id==48){
                    foreach(var q in chat.Windows.Take(2)){
                        line(q.Label,Pace(q),q.Minutes==300?Mint:Cyan);
                        line("余量",Forecast(q),Muted);
                        if(big)line("重置",Countdown(q),Lavender);
                    }
                    if(chat.Windows.Count==0)body.Children.Add(T("等待额度",13,Muted));
                    if(big)body.Children.Add(M(T("按窗口内平均消耗推算",11,Muted),0,10));
                }else if(id==49){
                    line("输入",num(d.Input),Cyan);line("缓存",num(d.Cache),Mint);line("输出",num(d.Output),Lavender);
                    line("推理",num(d.Reason),Amber);line("命中",d.Input>0?Num(d.Cache*100.0/d.Input,"%"):"—",Mint);
                    if(big){body.Children.Add(M(Trend(u.Bars,w,42),0,10));body.Children.Add(M(T("近 31 天 · Token",11,Muted),0,7));}
                }else if(id==50){
                    double pct=u.Last.Context>0?100.0*u.Last.Total/u.Last.Context:double.NaN;
                    hero("最近上下文",Num(pct,"%"),Cyan);body.Children.Add(M(MiniBar(w,pct/100,Cyan),0,3,0,4));
                    line("最近",num(u.Last.Total),Mint);line("窗口",num(u.Last.Context),Lavender);
                    if(big){line("本会话累计",num(u.Last.Latest),Amber);line("最近输入",num(u.Last.Input),Cyan);line("最近输出",num(u.Last.Output),Mint);}
                }else if(id==51){
                    foreach(var q in chat.Windows.Take(2)){
                        line(q.Label,q.Expired?"—":q.Left+"%",Mint);
                        body.Children.Add(M(MiniBar(w,q.Expired?0:q.Left*.01,Mint),0,1,0,2));
                        line("重置",Countdown(q),Muted);
                    }
                    if(chat.Windows.Count==0)body.Children.Add(T("等待额度",13,Muted));
                    if(big){line("可重置次数",chat.Credits.HasValue?chat.Credits.ToString():"—",Amber);line("套餐",chat.Plan.ToUpperInvariant(),Cyan);}
                }else{
                    line("运行",chat.Tasks.Count(t=>Matches(t,27)).ToString(),Mint);
                    line("待办",chat.Tasks.Count(t=>t.Waiting).ToString(),Amber);
                    line("完成",chat.Tasks.Count(t=>Matches(t,28)).ToString(),Cyan);
                    line("异常",chat.Tasks.Count(t=>Matches(t,31)).ToString(),Lavender);
                    line("今日",num(d.Total),White);
                    if(big)foreach(var t in chat.Tasks.Take(3))line("任务 "+t.Number,t.State,Muted);
                }
                if(tile.Detail){
                    body.Children.Add(M(Size(Box(null,Line,0),w,1),0,12,0,12));
                    line("本地统计",u.Files+" 个会话",Muted);
                    line("最近更新",u.Stamp==default(DateTime)?"—":u.Stamp.ToString("HH:mm:ss"),Mint);
                    line("累计 Token · 31 天",num(u.Month.Total),Cyan);
                    if(u.Partial)body.Children.Add(T("部分会话无法读取",11,Amber));
                }
            }
            tile.Host.Child=M(body,10,9,10,1);
        }
    }
}