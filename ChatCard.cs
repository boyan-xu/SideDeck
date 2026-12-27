using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Threading.Tasks;

partial class Probe {
    partial class Studio {
        ChatSource.Snapshot chat=new ChatSource.Snapshot();
        Border chatHost;
        int chatSize;
        bool chatDetail,querying;
        DateTime nextFull,nextTick;
        ScrollViewer chatScroll;
        static BitmapImage appLogo;
        static FrameworkElement ChatIcon(double size){
            try{
                if(appLogo==null){
                    var path=Path.Combine(ChatSource.Install(),@"assets\Square44x44Logo.targetsize-48_altform-unplated.png");
                    var img=new BitmapImage(new Uri(path));img.Freeze();appLogo=img;
                }
                return Size(new Image{Source=appLogo},size,size);
            }catch(Exception){return Badge(0xe8bd,"#309D81","#185446",size);}
        }
        void LaunchChat(){ActivateApp(6);}
        FileSystemWatcher sessions;
        bool triedWatch;
        void WatchTasks(){
            if(triedWatch)return;
            triedWatch=true;
            try{
                var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".codex\sessions");
                if(!Directory.Exists(root))return;
                sessions=new FileSystemWatcher(root,"rollout-*.jsonl"){IncludeSubdirectories=true,NotifyFilter=NotifyFilters.FileName};
                sessions.Created+=(s,e)=>{
                    if(!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(new Action(()=>{
                        DateTime when=DateTime.UtcNow.AddSeconds(3);
                        if(nextFull>when)nextFull=when;
                    }));
                };
                sessions.EnableRaisingEvents=true;
            }catch(Exception){Report("Task list will refresh on interval");}
        }
        void PollChat(bool force){
            if(testing||closing||querying||!model.All.Any(z=>z.Enabled&&z.Items.Any(k=>UsesChat(Kind(k))))&&
                !(editor.IsVisible&&liveTiles.Any(v=>UsesChat(v.Id))))return;
            WatchTasks();
            var now=DateTime.UtcNow;
            bool full=force||now>=nextFull;
            if(!full&&now<nextTick)return;
            if(full)nextFull=now.AddSeconds(120);
            nextTick=now.AddSeconds(2);
            querying=true;
            var previous=chat;
            if(force)PaintChat();
            Task.Run(()=>ChatSource.Update(previous,full)).ContinueWith(t=>{
                if(app.Dispatcher.HasShutdownStarted)return;
                app.Dispatcher.BeginInvoke(new Action(()=>{
                    querying=false;
                    if(t.IsFaulted){var error=t.Exception;chat.Problem="读取失败";}
                    else chat=t.Result;
                    if(full)Report("ChatGPT refresh windows="+chat.Windows.Count+" localEvents="+chat.Tasks.Count(x=>x.Last!=default(DateTime))+
                        " status="+(chat.Problem==""?"OK":chat.Problem));
                    if(chatHost!=null)PaintChat();UpdateDash();UpdateNotice();
                }));
            });
        }
        FrameworkElement ChatCard(int size,bool preview,bool detail){
            var outer=Size(Box(null,"#F51A1D20",23,0,"#36FFFFFF"),size==0?160:340,size==2?340:160);
            outer.Background=Gradient("#FA272C30","#F41A1B1E",112);
            if(preview){
                outer.Child=M(Col(ChatIcon(46),M(T("ChatGPT",18,White,true),0,13),M(T("额度与本机任务",12,"#A6CEC5"),0,5)),18,21,18,12);
                return outer;
            }
            chatHost=outer;chatSize=size;chatDetail=detail;chatScroll=null;
            PaintChat();return outer;
        }
        static string ResetLabel(ChatSource.Quota w){
            if(w.Expired)return "等待刷新";
            if(!w.Reset.HasValue)return "重置时间未知";
            DateTime d=w.Reset.Value.ToLocalTime();
            return (d.Date==DateTime.Today?"今天 "+d.ToString("HH:mm"):d.ToString("M/d HH:mm"))+" 重置";
        }
        void PaintChat(){
            if(chatHost==null)return;
            bool compact=chatSize==0,big=chatSize==2;
            var title=Row(ChatIcon(compact?22:28),M(T("ChatGPT",compact?15:17,White,true),8));
            var stamp=chat.ReadAt==default(DateTime)?"连接中":chat.ReadAt.ToLocalTime().ToString("HH:mm");
            if(chat.Problem!="")stamp=chat.Windows.Count>0?"缓存 "+stamp:chat.Problem;
            else if(querying&&chat.Windows.Count==0)stamp="读取中";
            string plan=chat.Plan=="plus"?"Plus  ·  ":chat.Plan=="pro"?"Pro  ·  ":"";
            string label=testing?"离线预览":plan+(chat.Shared?"共享剩余":"Codex 剩余");
            var body=Col(compact?(FrameworkElement)title:Ends(title,T(label,12,"#95E5CE",true)));
            if(chat.Windows.Count==0){
                body.Children.Add(M(T(testing?"演示 · 未读账户":stamp,14,Muted),0,18));
                if(!compact)body.Children.Add(M(T("使用本机 ChatGPT 的登录状态",12,Muted),0,6));
            }else{
                foreach(var w in chat.Windows.Take(2)){
                    string color=w.Expired?Muted:w.Left<=10?"#FF9088":w.Left<=20?"#FFCA76":"#71DFC1";
                    string text=w.Expired?"—":w.Left+"%";
                    var left=T(w.Label,compact?12:13,"#E4E5E8",true);
                    var row=Ends(left,T(text,compact?14:16,color,true));
                    if(!compact){
                        var time=T(ResetLabel(w),12,Muted);time.HorizontalAlignment=HorizontalAlignment.Center;
                        row.Children.Add(time);
                    }
                    body.Children.Add(M(row,0,compact?9:big?13:5));
                    var bar=Size(Box(null,"#25FFFFFF",3),compact?128:304,compact?4:5);
                    if(!w.Expired&&w.Left>0){
                        var fill=Size(Box(null,color,3),bar.Width*w.Left/100,bar.Height);
                        fill.HorizontalAlignment=HorizontalAlignment.Left;bar.Child=fill;
                    }
                    body.Children.Add(M(bar,0,3));
                }
            }
            if(compact){
                body.Children.Add(M(T("剩余 · "+stamp,11,Muted),0,10));
            }else if(!big){
                body.Children.Add(M(Ends(T("剩余额度   "+stamp,11,Muted),T(Activity(),11,"#C7D4DC")),0,7));
            }else{
                var header=Ends(T(chatDetail?"本机任务 · 滚动查看":"最近本机任务",13,White,true),T(Activity(),12,"#90DEC9",true));
                body.Children.Add(M(Size(Box(null,Line,0),double.NaN,1),0,15,0,12));
                body.Children.Add(header);
                var tasks=Col();
                foreach(var task in chat.Tasks.Take(chatDetail?12:3)){
                    string when=task.Last==default(DateTime)?"无时间":task.Last.ToLocalTime().ToString("M/d  HH:mm");
                    if(task.Active&&task.Start!=default(DateTime))when="已用 "+Elapsed(task.Start);
                    var name=Row(Size(Box(null,task.Active?"#67E6BE":"#828892",4),7,7),
                        M(T("任务 "+task.Number.ToString("00"),12,"#D1D4D8"),8),M(T(task.State,12,task.Active?"#95E5CE":"#C9CDD2"),18));
                    tasks.Children.Add(Size(Ends(name,T(when,12,Muted)),double.NaN,23));
                }
                if(tasks.Children.Count==0)tasks.Children.Add(M(T("没有可核实的本机任务状态",12,Muted),0,10));
                double previous=chatScroll==null?0:chatScroll.VerticalOffset;
                chatScroll=Size(Scroll(tasks),double.NaN,72);
                body.Children.Add(M(chatScroll,0,6));
                if(chatDetail)chatScroll.ScrollToVerticalOffset(previous);
                string extra=chat.Credits.HasValue?"  ·  可重置 "+chat.Credits.Value+" 次":"";
                var info=T((testing?"演示":stamp)+extra,11,Muted);
                var bottom=chatDetail?Ends(info,Row(Circle(0xe72c,()=>PollChat(true),"刷新额度与本机任务",28),
                    M(Button(T("打开",12,White,true),LaunchChat,53,28,"#296B5A",14,"打开 ChatGPT"),6))):
                    Ends(info,T("查看详情  ›",12,"#9DDCCF"));
                body.Children.Add(M(bottom,0,9));
            }
            chatHost.Child=M(body,compact?15:17,compact?15:14,compact?15:17,5);
            chatHost.ToolTip="ChatGPT / Codex · 剩余百分比与本地重置时间。任务来自最近 12 条本机会话的事件，未覆盖纯云端对话。";
        }
        string Activity(){
            if(!chat.Listed||chat.Tasks.Count==0)return "未获取";
            int active=chat.Tasks.Count(t=>t.Active);
            if(active>0)return active+" 项进行中";
            return chat.Tasks.Any(t=>t.State=="不可用"||t.State=="待确认")?"部分待确认":"最近 "+chat.Tasks.Count+" 项";
        }
        static string Elapsed(DateTime start){
            int seconds=(int)Math.Max(0,(DateTime.UtcNow-start).TotalSeconds);
            return seconds>=3600?seconds/3600+" 小时 "+seconds%3600/60+" 分":seconds/60+" 分 "+seconds%60+" 秒";
        }
    }
}
