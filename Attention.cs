using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
partial class Probe {
    partial class Studio {
        static string Since(DateTime stamp){
            if(stamp==default(DateTime))return "—";
            var d=DateTime.UtcNow-stamp;
            return d.TotalHours>=1?(int)d.TotalHours+" 小时前":d.TotalMinutes>=1?(int)d.TotalMinutes+" 分钟前":"刚刚";
        }
        static string Countdown(ChatSource.Quota q){
            if(q==null||!q.Reset.HasValue||q.Expired)return "—";
            var d=q.Reset.Value-DateTime.UtcNow;
            return d.TotalDays>=1?d.Days+"天 "+d.Hours+"时":d.Hours+"时 "+d.Minutes+"分";
        }
        static bool Matches(ChatSource.Work t,int id){
            switch(id){
                case 25:return t.ApprovalAt!=default(DateTime);
                case 26:return t.InputAt!=default(DateTime);
                case 27:case 29:return t.State=="运行中";
                case 28:return t.State=="已完成";
                case 31:return t.State=="出现错误"||t.State=="已停止";
                default:return t.Waiting;
            }
        }
        void CodexTile(LiveTile tile){
            int id=tile.Id==25||tile.Id==26?32:tile.Id;
            bool small=tile.Size==0,big=tile.Size==2;
            string title=Names[id].Substring(6);
            string tint=id==25||id==32?"#FFBB64":id==26?"#8DC4FF":id==31?"#FF817C":"#82E1BE";
            var head=Row(ChatIcon(16),M(T(small?title:"Codex  ·  "+title,small?12:14,White,true),6));
            var body=Col(head);
            if(id==30){
                foreach(var q in chat.Windows.Take(2)){
                    body.Children.Add(M(small?(FrameworkElement)T(Countdown(q),13,tint,true):
                        Ends(T(q.Label,13),T(Countdown(q),15,tint,true)),0,9));
                    if(big)body.Children.Add(M(T(ResetLabel(q)+"    ·    剩余 "+(q.Expired?"—":q.Left+"%"),12,Muted),0,6));
                }
                if(chat.Windows.Count==0)body.Children.Add(M(T("暂无额度",12,Muted),0,12));
                if(big)body.Children.Add(M(T("可重置次数    "+(chat.Credits.HasValue?chat.Credits.ToString():"—"),13),0,21));
            }else{
                var tasks=chat.Tasks.Where(t=>Matches(t,id)).OrderByDescending(t=>t.Last).ToList();
                var top=tasks.FirstOrDefault();
                string label=!chat.Listed?"未获取":id==29?(top==null?"空闲":Elapsed(top.Start)):tasks.Count+" 项";
                body.Children.Add(M(T(label,id==29&&small?13:small?21:20,tint,true),0,6));
                if(top==null)body.Children.Add(M(T(chat.Listed?"暂无任务":"等待刷新",11,Muted),0,6));
                else foreach(var task in tasks.Take(big?5:1)){
                    string text=task.ApprovalAt!=default(DateTime)&&task.InputAt!=default(DateTime)?"批准和输入":task.State;
                    var name=T("任务 "+task.Number+(small?"":"   "+text),11,"#DDE3EB");
                    body.Children.Add(M(small?(FrameworkElement)name:Ends(name,T(id==29?Elapsed(task.Start):Since(task.Last),11,Muted)),0,6));
                }
                if(big)body.Children.Add(M(T("最近本机会话   ·   双击打开 Codex",11,Muted),0,10));
            }
            tile.Host.Child=M(body,12,10,12,1);
        }

        void CheckAttention(){
            Require(TargetApp(10).EndsWith("Taskmgr.exe")&&TargetApp(26)==TargetApp(6)&&TargetApp(6).EndsWith("!App"),"app targets");
            CardPress(26,1);Require(testLaunch<0,"single never launches");
            singleClick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};singleClick.Start();
            CardPress(26,2);Require(testLaunch==26&&!singleClick.IsEnabled,"double cancels detail");
            var original=chat;
            var z=model.All.First(q=>q.Items.Contains(6));
            bool enabled=z.Enabled;z.Enabled=true;
            chat=specimens.chat;
            var request=chat.Tasks.First(t=>Matches(t,25));
            request.Approval=new ChatSource.Request{Subject="dotnet test",Reason="运行项目测试，验证组件的尺寸和拖放位置。",Folder="Widget Studio"};
            UpdateNotice();
            Require(notice!=null&&notice.IsVisible&&!notice.ShowActivated&&notice.Topmost,"automatic attention");
            notice.UpdateLayout();ExportView(notice,"Widget-Notice.png");
            review=new ChatSource.Review{Form=request.Approval,State="模拟测试 · 不发送"};
            ShowRequests();notice.UpdateLayout();ExportView(notice,"Widget-Approval.png");
            noticePage=1;
            var question=chat.Tasks.First(t=>Matches(t,26));
            question.Input=new ChatSource.Request();
            question.Input.Questions.Add(new ChatSource.Question{Text="选择要预览的布局",Options=new[]{"紧凑","标准"},Notes=new[]{"",""},Free=true});
            review=new ChatSource.Review{Form=question.Input,State="模拟测试 · 不发送"};
            ShowRequests();notice.UpdateLayout();ExportView(notice,"Widget-Question.png");
            var draft=drafts[DraftKey(question)];
            Require(!draft.Complete&&draft.ForClipboard()==null,"no implicit answer");
            draft.Answers[0]="标准";review=null;ShowRequests();notice.UpdateLayout();
            Require(drafts[DraftKey(question)].ForClipboard()=="标准","offline draft retained");
            ExportView(notice,"Widget-Reply.png");
            Require(AppendVoice("我的回答"," 你好 ")=="我的回答 你好","dictation draft");
            notice.Hide();UpdateNotice();Require(!notice.IsVisible,"deduplication");
            chat=original;UpdateNotice();z.Enabled=enabled;
            Require(drafts.Count==0&&noticeKey==""&&!notice.IsVisible,"request resolved");
            Require(MB(1024)=="1074 MB"&&Score(new AppUsage{Cpu=16,Gpu=11},37)==27,"MB and load score");
            Report("CHECK reply draft, no implicit send, offline option retention, voice append, expiry OK");
            Report("CHECK approval and input auto notice, dedup, clear, activation targets and memory units OK");
        }
        Window notice;
        string noticeKey="";
        void UpdateNotice(){
            var pending=chat.Tasks.Where(t=>t.Waiting).OrderByDescending(t=>t.InputAt>t.ApprovalAt?t.InputAt:t.ApprovalAt).ToArray();
            var keep=pending.Where(t=>t.InputAt!=default(DateTime)).Select(DraftKey).ToList();
            foreach(var k in drafts.Keys.Where(k=>!keep.Contains(k)).ToArray())drafts.Remove(k);
            if(pending.Length==0||!model.All.Any(z=>z.Enabled&&z.Items.Any(i=>IsChat(Kind(i))))){
                EndVoice();if(notice!=null)notice.Hide();if(review!=null){review.Dispose();review=null;}noticeKey="";return;
            }
            string key=string.Join("|",pending.Select(t=>t.FileName+"-"+t.ApprovalAt.Ticks+"-"+t.InputAt.Ticks));
            if(key==noticeKey)return;
            if(review!=null){review.Dispose();review=null;}
            noticeKey=key;noticePage=0;ShowRequests();
        }
        int noticePage;
        void ShowRequests(){
            if(closing)return;
            var pending=chat.Tasks.Where(t=>t.Waiting).OrderByDescending(t=>t.InputAt>t.ApprovalAt?t.InputAt:t.ApprovalAt).ToArray();
            if(pending.Length==0)return;
            var list=pending.SelectMany(t=>new[]{true,false}.Where(a=>a?Matches(t,25):Matches(t,26)).Select(a=>new{Job=t,Approval=a})).ToArray();
            if(list.Length==0)return;
            noticePage%=list.Length;
            EndVoice();var selected=list[noticePage];
            var job=selected.Job;
            if(notice==null){
                notice=Glass("Codex · 待处理",true);notice.Width=338;notice.Height=115;
                notice.PreviewKeyDown+=(o,e)=>{
                    if(e.Key==Key.Escape){e.Handled=true;if(speechDone!=null)EndVoice();else notice.Hide();}
                };
                notice.IsVisibleChanged+=(o,e)=>{if(!notice.IsVisible)EndVoice();};
                notice.Closing+=(o,e)=>{if(!closing){e.Cancel=true;notice.Hide();}};
            }
            var close=Circle(0xe711,()=>notice.Hide(),"隐藏提醒",23);
            var tools=Row();
            if(list.Length>1){
                tools.Children.Add(M(Circle(0xe76b,()=>{if(review!=null){review.Dispose();review=null;}noticePage=(noticePage+list.Length-1)%list.Length;ShowRequests();},"上一项",23),0,0,6));
                tools.Children.Add(M(T((noticePage+1)+" / "+list.Length,11,Muted),0,0,7));
                tools.Children.Add(M(Circle(0xe76c,()=>{if(review!=null){review.Dispose();review=null;}noticePage=(noticePage+1)%list.Length;ShowRequests();},"下一项",23),0,0,8));
            }
            tools.Children.Add(close);
            var title=Row(ChatIcon(20),M(T("Codex",15,White,true),7),M(T("任务 "+job.Number,12,Muted),9));
            bool approval=selected.Approval;
            var main=Col(Ends(title,tools));
            var form=approval?job.Approval:job.Input;
            if(review!=null&&review.Form!=null){form=review.Form;approval=!form.IsInput;}
            main.Children.Add(M(T(approval?"请求批准":"需要输入",15,approval?Amber:Cyan,true),0,10));
            if(form!=null)main.Children.Add(form.IsInput?ReplyBody(form,review,DraftKey(job)):RequestBody(form,review));
            else main.Children.Add(M(Paragraph("原会话未提供完整内容。",13,Muted),0,9));
            var footer=Row();
            if(review==null&&form!=null&&ChatSource.Review.Available){
                footer.Children.Add(M(Button(T("连接原会话",12),()=>{
                    if(testing)return;
                    review=new ChatSource.Review{Expected=form};
                    var active=review;
                    active.Changed=()=>{if(!closing&&review==active&&notice.IsVisible)ShowRequests();};
                    ShowRequests();active.Connect(job.FileName);
                },103,28,"#23577A",14,"仅连接已加载的会话，以接收原始请求"),0,0,9));
            }
            if(review!=null||approval&&!ChatSource.Review.Available)
                main.Children.Add(M(Paragraph(review==null?"只读预览 · 当前会话未共享回复通道":review.State,11,Muted),0,10));
            footer.Children.Add(Button(T("打开 Codex",12),()=>{notice.Hide();LaunchChat();},109,28,"#32FFFFFF",14));
            main.Children.Add(M(footer,0,10));
            notice.Width=354;
            main.Measure(new Size(320,double.PositiveInfinity));
            notice.Height=Math.Min(SystemParameters.WorkArea.Height-48,Math.Ceiling(main.DesiredSize.Height)+38);
            var content=Box(Scroll(main),"#FA191B20",22,15,"#58FFFFFF");
            FinishCard(content,32);
            title.Cursor=Cursors.Hand;
            title.MouseLeftButtonDown+=(o,e)=>{if(e.ClickCount==2){e.Handled=true;notice.Hide();LaunchChat();}};
            var area=SystemParameters.WorkArea;
            notice.Top=area.Top+15;notice.Left=area.Right-notice.Width-16;
            if(panel.IsVisible&&panel.Top<notice.Top+notice.Height&&panel.Left+panel.Width>notice.Left)
                notice.Left=Math.Max(area.Left+10,panel.Left-notice.Width-8);
            var move=new TranslateTransform();content.RenderTransform=move;
            notice.Content=new Grid{ClipToBounds=true,Children={content}};
            notice.Show();
            if(!testing&&review==null)move.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(354,0,TimeSpan.FromMilliseconds(250)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        }

        [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
        static string TargetApp(int id){
            if(IsChat(id))return @"shell:AppsFolder\"+ChatSource.Family+"!App";
            if(id==53)return TargetApp(3);
            if(id>=10)return System.IO.Path.Combine(Environment.SystemDirectory,"Taskmgr.exe");
            if(id==0)return "ms-settings:notifications";
            if(id==1)return "ms-settings:batterysaver";
            if(id==2)return @"shell:AppsFolder\Microsoft.BingWeather_8wekyb3d8bbwe!App";
            if(id==4)return @"shell:AppsFolder\Microsoft.OutlookForWindows_8wekyb3d8bbwe!Microsoft.OutlookforWindows";
            return @"shell:AppsFolder\Microsoft.WindowsAlarms_8wekyb3d8bbwe!App";
        }
        void ActivateApp(int id){
            if(testing)return;
            try{
                bool raised=false;
                string process=IsChat(id)?"ChatGPT":id>=10?"Taskmgr":null;
                if(process!=null){
                    string path=IsChat(id)?System.IO.Path.Combine(ChatSource.Install(),@"app\ChatGPT.exe"):TargetApp(id);
                    foreach(var p in Process.GetProcessesByName(process))using(p){
                        try{
                            var handle=p.MainWindowHandle;
                            if(raised||handle==IntPtr.Zero||!string.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase))continue;
                            if(IsIconic(handle))ShowWindowAsync(handle,9);
                            raised=SetForegroundWindow(handle);
                        }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
                    }
                }
                if(!raised)Process.Start(new ProcessStartInfo(TargetApp(id)){UseShellExecute=true});
                if(panel.IsVisible)HidePanel();
            }catch(Exception){Report("Application activation unavailable for widget "+id);Status("未能打开关联应用");}
        }
        DispatcherTimer singleClick;
        int testLaunch=-1;
        void CardPress(int id,int clicks){
            if(singleClick!=null)singleClick.Stop();
            if(clicks!=2)return;
            if(testing)testLaunch=id;else ActivateApp(id);
        }
        FrameworkElement WithActivation(FrameworkElement tile,int id){
            if(Custom(id)){tile.ToolTip=Label(id);return tile;}
            bool detail=id==0||id==2||id>=6;
            var cover=Box(tile,"Transparent",0);Hover(cover);
            if(detail)tile.IsHitTestVisible=false;
            cover.ToolTip=Names[id]+(detail?" · 单击详情":"")+" · 双击打开"+(IsChat(id)?" ChatGPT / Codex":id>=10?"任务管理器":"应用");
            if(detail)cover.Cursor=Cursors.Hand;
            bool pressed=false;Point origin=new Point();
            cover.MouseLeave+=(o,e)=>pressed=false;
            cover.PreviewMouseLeftButtonDown+=(o,e)=>{
                pressed=false;
                CardPress(id,e.ClickCount);
                if(e.ClickCount==2)e.Handled=true;
                else if(detail&&e.ClickCount==1){pressed=true;origin=e.GetPosition(cover);}
            };
            cover.MouseLeftButtonUp+=(o,e)=>{
                if(!pressed||e.Handled)return;
                pressed=false;e.Handled=true;
                if((origin-e.GetPosition(cover)).Length>5)return;
                int ticket=generation;
                singleClick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(System.Windows.Forms.SystemInformation.DoubleClickTime)};
                singleClick.Tick+=(s,t)=>{
                    ((DispatcherTimer)s).Stop();
                    if(ticket==generation&&cover.IsVisible&&panel.IsVisible&&!inMotion){
                        if((id==32||id==25||id==26||id==6||id==52)&&chat.Tasks.Any(wait=>wait.Waiting)&&notice!=null){ShowRequests();return;}
                        detailId=id;BuildPanel();
                    }
                };
                singleClick.Start();
            };
            return cover;
        }
    }
}