using System;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
partial class Probe {
    sealed partial class ChatSource {
        // Only an outstanding server request on the very same transport can be
        // answered. Local activity records are for display, never response IDs.
        public sealed class Review:IDisposable {
            public Request Form,Expected;
            public object Id;
            public string Thread;
            public string State="正在核对原会话…";
            public bool Submitted,Closed;
            public Action Changed;
            Process client;
            public static bool Available {get{return File.Exists(Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.UserProfile),@".codex\app-server-control\app-server-control.sock"));}}
            static readonly string[] Methods={"item/commandExecution/requestApproval","item/tool/requestUserInput"};
            public bool AcceptMessage(D message){
                var p=Obj(message,"params");string method=Get(message,"method") as string;
                if(p==null||Get(p,"threadId") as string!=Thread)return false;
                if(method=="serverRequest/resolved"&&Id!=null&&object.Equals(Get(p,"requestId"),Id)){
                    Form=null;State="原会话已处理或撤回请求";Closed=true;return true;
                }
                if(method=="turn/completed"&&Form!=null&&Get(Obj(p,"turn"),"id") as string==Form.TurnId){
                    Form=null;Closed=true;State="本轮已结束";return true;
                }
                if(Closed||Form!=null||!Methods.Contains(method)||Get(message,"id")==null)return false;
                bool input=method==Methods[1];
                var request=Request.From(p,input);
                if(request==null||request.TurnId==""||request.ItemId=="")return false;
                if(Expected!=null&&(Expected.IsInput!=input||Expected.TurnId!=""&&Expected.TurnId!=request.TurnId||
                    Expected.ItemId!=""&&Expected.ItemId!=request.ItemId||
                    input&&!Expected.SameQuestions(request)||!input&&Expected.Subject!=request.Subject))return false;
                if(!input){
                    if(string.IsNullOrWhiteSpace(request.Subject)||Get(p,"additionalPermissions")!=null||
                        Get(p,"networkApprovalContext")!=null||Get(p,"grantRoot")!=null)return false;
                    var choices=Get(p,"availableDecisions") as System.Collections.IEnumerable;
                    if(choices!=null&&(!choices.Cast<object>().Contains("accept")||!choices.Cast<object>().Contains("decline")))return false;
                }else if(request.Questions.Any(q=>string.IsNullOrEmpty(q.Id))||
                        request.Questions.Select(q=>q.Id).Distinct().Count()!=request.Questions.Count)return false;
                Form=request;Id=Get(message,"id");State="已连接原请求";return true;
            }
            public string Response(Request shown,bool accept,string[] values){
                if(Closed||Submitted||shown==null||Form!=shown||Id==null||Thread!=shown.ThreadId)return null;
                object result;
                if(shown.IsInput){
                    if(values==null||values.Length!=shown.Questions.Count)return null;
                    var answers=new D();
                    for(int i=0;i<values.Length;i++){
                        var q=shown.Questions[i];
                        if(string.IsNullOrWhiteSpace(values[i])||!q.Free&&!q.Options.Contains(values[i]))return null;
                        answers.Add(q.Id,new{answers=new[]{values[i]}});
                    }
                    result=new{answers=answers};
                }else result=new{decision=accept?"accept":"decline"};
                return new JavaScriptSerializer().Serialize(new{id=Id,result=result});
            }
            static string WireText(string json){
                var sb=new StringBuilder();
                foreach(char c in json)if(c>127)sb.Append("\\u").Append(((int)c).ToString("x4"));else sb.Append(c);
                return sb.ToString();
            }
            public void Submit(Request shown,bool accept,string[] values){
                string payload=Response(shown,accept,values);
                if(payload==null||client==null){State="无法提交，原请求不可用";Changed();return;}
                Submitted=true;
                try{
                    // StandardInput on .NET Framework can use a local ANSI code page.
                    client.StandardInput.WriteLine(WireText(payload));client.StandardInput.Flush();
                    State="已写入回复通道，等待原会话处理";
                }
                catch(Exception){State="连接中断，结果未知，请在原应用核对";Closed=true;}
                Changed();
            }
            public async void Connect(string file){
                try{
                    string name=Path.GetFileNameWithoutExtension(file);
                    Guid guid;
                    if(name.Length<36||!Guid.TryParse(name.Substring(name.Length-36),out guid)||!Available)throw new IOException();
                    Thread=guid.ToString();
                    var root=Install();
                    var cfg=new ProcessStartInfo(Path.Combine(root,@"app\resources\codex.exe"),"app-server proxy"){
                        UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                        RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=new UTF8Encoding(false)};
                    client=Process.Start(cfg);
                    var proc=client;proc.ErrorDataReceived+=(o,e)=>{};proc.BeginErrorReadLine();
                    var json=new JavaScriptSerializer{MaxJsonLength=8388608};
                    var found=await Task.Run(()=>{
                        if(Ask(proc,json,1,"initialize",new{capabilities=new{experimentalApi=true},clientInfo=new{name="pmc_review",title="PMC",version="1.0"}})==null)return false;
                        proc.StandardInput.WriteLine("{\"method\":\"initialized\",\"params\":{}}");
                        var loaded=Get(Ask(proc,json,2,"thread/loaded/list",new{limit=100}),"data") as System.Collections.IEnumerable;
                        return loaded!=null&&loaded.Cast<object>().Contains(Thread);
                    });
                    if(Closed)return;
                    if(!found)throw new IOException();
                    // Attach only after the user chooses this already loaded thread.
                    // No new turns, permission overrides or approval-policy changes.
                    proc.StandardInput.WriteLine(json.Serialize(new{method="thread/resume",id=3,@params=new{threadId=Thread,excludeTurns=true}}));
                    State="已连接，等待可回复的原请求";Changed();
                    while(!Closed){
                        var next=proc.StandardOutput.ReadLineAsync();
                        if((Form==null||Submitted)&&await Task.WhenAny(next,Task.Delay(9000))!=next)throw new TimeoutException();
                        var line=await next;
                        if(Closed)return;
                        if(line==null)throw new IOException();
                        var msg=json.Deserialize<D>(line);
                        if(Get(msg,"error")!=null)throw new IOException();
                        if(AcceptMessage(msg))Changed();
                    }
                }catch(Exception){
                    if(!Closed){Closed=true;Form=null;State=Submitted?"通道已断开，提交结果未知，请在原会话核对":"未收到可回复的原请求，尚未发送";Changed();}
                }finally{Dispose();}
            }
            public void Dispose(){
                Closed=true;
                var p=client;client=null;
                if(p!=null){
                    try{p.StandardInput.Close();}catch(Exception){}
                    Task.Run(()=>{using(p)try{if(!p.WaitForExit(1200))p.Kill();}catch(Exception){}});
                }
            }
            public static void Verify(){
                var r=new Review{Thread="a"};
                var json=new JavaScriptSerializer();
                D cmd=json.Deserialize<D>(@"{""method"":""item/commandExecution/requestApproval"",""id"":4,""params"":{""threadId"":""a"",""turnId"":""1"",""itemId"":""tool"",""command"":""dotnet test""}}");
                Require(r.AcceptMessage(cmd)&&r.Response(r.Form,true,null).Contains("\"accept\"")&&r.Response(r.Form,false,null).Contains("\"decline\""),"single decision");
                var old=r.Form;
                r.AcceptMessage(json.Deserialize<D>(@"{""method"":""serverRequest/resolved"",""params"":{""threadId"":""a"",""requestId"":4}}"));
                Require(r.Response(old,true,null)==null,"expired decision");
                var q=json.Deserialize<D>(@"{""method"":""item/tool/requestUserInput"",""id"":""ask"",""params"":{""threadId"":""b"",""turnId"":""2"",""itemId"":""1"",""questions"":[{""id"":""scope"",""question"":""选择"",""options"":[{""label"":""全部""}]}]}}");
                r=new Review{Thread="a"};Require(!r.AcceptMessage(q),"other thread");
                r.Thread="b";Require(r.AcceptMessage(q)&&r.Response(r.Form,false,new[]{"其他"})==null&&
                    r.Response(r.Form,false,new[]{"全部"}).Contains("\"answers\":[\"全部\"]"),"structured answer");
                var chinese=json.Serialize(new{answer="这是中文，继续。"});
                Require(WireText(chinese).All(c=>c<128)&&Get(json.Deserialize<D>(WireText(chinese)),"answer") as string=="这是中文，继续。","UTF-8 reply transport");
                var wrong=new Request();wrong.Questions.Add(new Question{Text="另外的问题",Options=new string[0]});
                Require(!new Review{Thread="b",Expected=wrong}.AcceptMessage(q),"different question");
                r.Submitted=true;Require(r.Response(r.Form,true,new[]{"全部"})==null,"double submit");
            }
        }
    }
    partial class Studio {
        ChatSource.Review review;
        static TextBlock Paragraph(string text,double size,string color){
            var label=T(text,size,color);label.TextWrapping=TextWrapping.Wrap;label.TextTrimming=TextTrimming.None;
            return label;
        }
        static Border Decision(TextBlock text,Action handler,double w,double h,string color,double radius){
            text.HorizontalAlignment=HorizontalAlignment.Center;
            var button=Size(Box(text,color,radius),w,h);
            PickOnClick(button,handler);
            button.MouseEnter+=(o,e)=>button.Opacity=.86;
            button.MouseLeave+=(o,e)=>button.Opacity=1;
            return button;
        }
        FrameworkElement RequestBody(ChatSource.Request form,ChatSource.Review channel){
            var body=Col();
            bool enabled=channel!=null&&channel.Form==form&&!channel.Closed&&!channel.Submitted;
            if(!form.IsInput){
                if(form.Reason!="")body.Children.Add(M(Paragraph(form.Reason,13,White),0,4));
                if(form.Subject!=""){
                    var cmd=Paragraph(form.Subject,13,"#D0E5FF");cmd.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");
                    body.Children.Add(M(Box(cmd,"#68000000",10,10),0,8));
                }
                if(form.Folder!="")body.Children.Add(M(Paragraph(form.Folder,12,Muted),0,6));
            }
            if(enabled){
                var yes=Decision(T("仅批准这一次",13,White,true),()=>channel.Submit(form,true,null),138,32,"#116DDD",16);
                var no=Decision(T("拒绝",13),()=>channel.Submit(form,false,null),92,32,"#744143",16);
                body.Children.Add(M(Ends(no,yes),0,12));
            }
            return body;
        }
    }
}