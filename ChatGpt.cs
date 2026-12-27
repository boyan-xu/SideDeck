using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class Probe {
    // Only the installed application's CLI is used. Never inspect login files or
    // attach to the interactive app's pipe. No turn is started, resumed or approved.
    sealed partial class ChatSource {
        internal const string Family="OpenAI.Codex_2p2nqsd0c76g0";
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint size,IntPtr buffer);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int GetPackagePathByFullName(string name,ref uint size,StringBuilder path);
        internal static string Install(){
            uint count=0,size=0;
            GetPackagesByPackageFamily(Family,ref count,IntPtr.Zero,ref size,IntPtr.Zero);
            if(count==0||count>128||size>131072)return null;
            var names=Marshal.AllocHGlobal((int)count*IntPtr.Size);
            var chars=Marshal.AllocHGlobal((int)size*2);
            try{
                if(GetPackagesByPackageFamily(Family,ref count,names,ref size,chars)!=0)return null;
                for(int n=0;n<count;n++){
                    var package=Marshal.PtrToStringUni(Marshal.ReadIntPtr(names,n*IntPtr.Size));
                    uint len=1024;var path=new StringBuilder((int)len);
                    if(GetPackagePathByFullName(package,ref len,path)==0 &&
                       File.Exists(Path.Combine(path.ToString(),@"app\resources\codex.exe")))return path.ToString();
                }
            }finally{Marshal.FreeHGlobal(names);Marshal.FreeHGlobal(chars);}
            return null;
        }
        public sealed class Quota {
            public int Minutes,Left;
            public DateTime? Reset;
            public string Label {get{return Minutes==10080?"每周":Minutes%60==0?Minutes/60+" 小时":Minutes+" 分钟";}}
            public bool Expired {get{return Reset.HasValue&&Reset.Value<=DateTime.UtcNow;}}
        }
        public sealed class Work {
            public string FileName,State;
            public DateTime Last,Start,InputAt,ApprovalAt;
            public Request Input,Approval;
            public bool Waiting {get{return InputAt!=default(DateTime)||ApprovalAt!=default(DateTime);}}
            public long Length;
            public int Number;
            public bool Active {get{return State=="运行中" || State=="等待确认" || State=="等待输入";}}
        }
        public sealed class Snapshot {
            public Usage Usage=new Usage();
            public List<Quota> Windows=new List<Quota>();
            public List<Work> Tasks=new List<Work>();
            public string Plan="",Problem="";
            public int? Credits;
            public DateTime ReadAt;
            public bool Listed;
            public bool Shared {get{return Plan=="plus"||Plan=="pro"||Plan=="business";}}
        }
        static object Get(D d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v:null;}
        static D Obj(D d,string k){return Get(d,k) as D;}
        static int? Number(D d,string k){
            var v=Get(d,k);int n;
            return v!=null&&int.TryParse(v.ToString(),out n)?(int?)n:null;
        }
        static void Limits(Snapshot result,D data){
            var bucket=Obj(Obj(data,"rateLimitsByLimitId"),"codex")??Obj(data,"rateLimits");
            if(bucket==null)return;
            result.Plan=Get(bucket,"planType") as string??"";
            result.Credits=Number(Obj(data,"rateLimitResetCredits"),"availableCount");
            foreach(string name in new[]{"primary","secondary"}){
                D w=Obj(bucket,name);
                int? minutes=Number(w,"windowDurationMins"),used=Number(w,"usedPercent");
                if(!minutes.HasValue||minutes.Value<1||!used.HasValue)continue;
                var window=new Quota{Minutes=minutes.Value,Left=100-Limit(used.Value,0,100)};
                long timestamp;
                if(long.TryParse(Convert.ToString(Get(w,"resetsAt")),out timestamp)&&timestamp>0&&timestamp<253402300799L)
                    window.Reset=DateTimeOffset.FromUnixTimeSeconds(timestamp).UtcDateTime;
                result.Windows.Add(window);
            }
            if(result.Windows.Count>0)result.ReadAt=DateTime.UtcNow;
        }
        static D Ask(Process proc,JavaScriptSerializer json,int id,string method,object args){
            proc.StandardInput.WriteLine(json.Serialize(new {method=method,id=id,@params=args}));
            var timer=Stopwatch.StartNew();
            for(int i=0;i<80;i++){
                var task=proc.StandardOutput.ReadLineAsync();
                if(!task.Wait(Math.Max(1,6500-(int)timer.ElapsedMilliseconds)))throw new TimeoutException();
                if(task.Result==null)throw new EndOfStreamException();
                var reply=json.Deserialize<D>(task.Result);
                if(Number(reply,"id")==id && Get(reply,"method")==null)return Obj(reply,"result");
            }
            throw new InvalidDataException();
        }
        static string ValidPath(D thread){
            string path=Get(thread,"path") as string;Guid id;
            if(string.IsNullOrEmpty(path)||!Guid.TryParse(Get(thread,"id") as string,out id))return null;
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".codex\sessions\");
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||
                !Path.GetFullPath(path).StartsWith(root,StringComparison.OrdinalIgnoreCase)||
                !Path.GetFileName(path).StartsWith("rollout-")||
                !path.EndsWith(id+".jsonl",StringComparison.OrdinalIgnoreCase))return null;
            return path;
        }
        // Most events require only a timestamp and a lifecycle tag.
        static readonly Regex Envelope=new Regex(@"^\{""timestamp"":""([0-9TZ:.+-]+)"",(?:""ordinal"":\d+,)?""type"":""event_msg"",""payload"":\{""type"":""([a-z_]+)""",RegexOptions.CultureInvariant);
        // Legacy short envelopes. Newer builds also include an opaque field before the name.
        static readonly Regex Signal=new Regex(@"^\{""timestamp"":""([0-9TZ:.+-]+)"",(?:""ordinal"":\d+,)?""type"":""response_item"",""payload"":\{""type"":""(?:function_call""[^{}]{0,180}""name"":""(request_user_input_async|request_user_input|request_permissions)""|message""[^{}]{0,135}""role"":""user"",""content"":\[\{""type"":""input_text"",""text"":""<(send_user_message_question_reply)>)");
        static void Apply(Work work,string prefix){
            var match=Envelope.Match(prefix);DateTime stamp;
            if(!match.Success)match=Signal.Match(prefix);
            if(!match.Success||!DateTime.TryParse(match.Groups[1].Value,CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,out stamp))return;
            string kind=match.Groups[2].Success?match.Groups[2].Value:match.Groups[3].Value;
            if(kind=="task_started"||kind=="task_complete"||kind=="task_aborted"||kind=="turn_aborted"||kind=="error")
                work.ApprovalAt=work.InputAt=default(DateTime);
            if(kind=="task_started"){work.Start=stamp;work.State="运行中";}
            else if(kind=="task_complete")work.State="已完成";
            else if(kind=="turn_aborted"||kind=="task_aborted")work.State="已停止";
            else if(kind=="error")work.State="出现错误";
            else if(kind=="exec_approval_request"||kind=="apply_patch_approval_request"||kind=="request_permissions"||kind=="request_permissions_approval_request")
                work.ApprovalAt=stamp;
            else if(kind=="request_user_input"||kind=="request_user_input_async")work.InputAt=stamp;
            else if(kind=="send_user_message_question_reply"||kind=="request_user_input_response"){
                if(work.InputAt==default(DateTime))return;
                work.InputAt=default(DateTime);work.State="运行中";
            }else if(kind=="approval_response"||kind=="exec_command_begin"||kind=="patch_apply_begin"||kind=="exec_command_end"||kind=="request_permissions_response"){
                if(work.ApprovalAt==default(DateTime))return;
                work.ApprovalAt=default(DateTime);work.State="运行中";
            }
            else if(kind=="item_completed"||kind=="token_count"||kind=="agent_message"){
                if(work.Start!=default(DateTime)&&(work.Active||work.State=="待确认"))work.State="运行中";
            }else return;
            if(work.InputAt!=default(DateTime))work.State="等待输入";
            else if(work.ApprovalAt!=default(DateTime))work.State="等待确认";
            work.Last=stamp;
        }
        // A separate read-only app-server can also return notLoaded.
        // Only an explicit live status may override the local event envelope.
        static void MergeStatus(Work work,D status){
            if(status==null)return;
            string state=Get(status,"type") as string;
            if(state=="idle"&&work.Waiting){
                work.InputAt=work.ApprovalAt=default(DateTime);work.State="空闲";return;
            }
            var flags=Get(status,"activeFlags") as System.Collections.IEnumerable;
            if(state!="active"||flags==null)return;
            var list=flags.Cast<object>().OfType<string>().ToArray();
            DateTime now=DateTime.UtcNow;
            work.ApprovalAt=list.Contains("waitingOnApproval")?(work.ApprovalAt==default(DateTime)?now:work.ApprovalAt):default(DateTime);
            work.InputAt=list.Contains("waitingOnUserInput")?(work.InputAt==default(DateTime)?now:work.InputAt):default(DateTime);
            work.State=work.InputAt!=default(DateTime)?"等待输入":work.Waiting?"等待确认":"运行中";
            if(work.Waiting)work.Last=now;
        }
        static Work Inspect(Work previous){
            var work=new Work{FileName=previous.FileName,State="待确认"};
            try{
                using(var stream=new FileStream(work.FileName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    long len=stream.Length,start=Math.Max(0,len-8388608);
                    if(previous.Length>0 && previous.Length<=len){
                        start=previous.Length;work.State=previous.State;work.Start=previous.Start;work.Last=previous.Last;work.InputAt=previous.InputAt;work.ApprovalAt=previous.ApprovalAt;work.Input=previous.Input;work.Approval=previous.Approval;
                    }
                    stream.Position=start;
                    byte[] chunk=start<len?new byte[32768]:null,prefix=start<len?new byte[65536]:null;int n,used=0;
                    bool skip=start!=0&&start!=previous.Length;
                    long offset=start;work.Length=start;
                    while(offset<len&&(n=stream.Read(chunk,0,(int)Math.Min(len-offset,chunk.Length)))>0){
                        int index=0;
                        while(index<n){
                            int stop=Array.IndexOf<byte>(chunk,10,index,n-index);
                            int end=stop<0?n:stop;
                            int count=Math.Min(prefix.Length-used,end-index);
                            if(!skip&&count>0){Buffer.BlockCopy(chunk,index,prefix,used,count);used+=count;}
                            if(stop<0)break;
                            if(!skip&&used>64)ParseEvent(work,prefix,used);
                            used=0;skip=false;
                            index=stop+1;work.Length=offset+index;
                        }
                        offset+=n;
                    }
                }
            }catch(IOException){work.State="不可用";}catch(UnauthorizedAccessException){work.State="不可用";}
            if(work.InputAt==default(DateTime))work.Input=null;
            if(work.ApprovalAt==default(DateTime))work.Approval=null;
            if(work.Waiting&&(DateTime.UtcNow-work.Last).TotalHours>24){
                work.ApprovalAt=work.InputAt=default(DateTime);work.State="待确认";
            }
            if(!work.Waiting&&work.Active&&(DateTime.UtcNow-work.Last).TotalMinutes>5)work.State="待确认";
            return work;
        }
        public static void Check(){
            Review.Verify();Request.Check();Usage.Check();var fixture=new Snapshot();
            var json=new JavaScriptSerializer();
            Limits(fixture,json.Deserialize<D>(@"{""rateLimitsByLimitId"":{""codex"":{""planType"":""plus"",""primary"":{""usedPercent"":86,""windowDurationMins"":300,""resetsAt"":1},""secondary"":{""usedPercent"":null,""windowDurationMins"":10080}}}}"));
            Require(fixture.Shared&&fixture.Windows.Count==1&&fixture.Windows[0].Left==14&&fixture.Windows[0].Expired,"quota missing and expiry");
            var job=new Work();
            Action<string> send=kind=>Apply(job,"{\"timestamp\":\"2026-12-26T23:00:00.121Z\",\"ordinal\":5,\"type\":\"event_msg\",\"payload\":{\"type\":\""+kind+"\"}}");
            send("task_started");Require(job.Active,"task start");
            send("request_user_input");Require(job.State=="等待输入","task waiting");
            send("token_count");Require(job.State=="等待输入","pending survives token count");
            send("exec_approval_request");send("item_completed");Require(job.Waiting&&job.ApprovalAt!=default(DateTime),"concurrent approval");
            send("request_user_input_response");Require(job.State=="等待确认","pending approval");
            send("exec_command_begin");Require(!job.Waiting&&job.Active,"approval cleared");
            Apply(job,@"{""timestamp"":""2026-12-26T22:53:27.450Z"",""ordinal"":1585,""type"":""response_item"",""payload"":{""type"":""function_call"",""status"":""completed"",""id"":""fc_0"",""name"":""request_user_input_async"",");
            Require(job.State=="等待输入","async prompt");
            Apply(job,@"{""timestamp"":""2026-12-26T22:53:35.432Z"",""ordinal"":1594,""type"":""response_item"",""payload"":{""type"":""message"",""id"":""msg_0"",""role"":""user"",""content"":[{""type"":""input_text"",""text"":""<send_user_message_question_reply>");
            Require(!job.Waiting&&job.Active,"async reply");
            send("task_complete");Require(!job.Active&&job.State=="已完成","task end");
            MergeStatus(job,new D{{"type","active"},{"activeFlags",new[]{"waitingOnApproval","waitingOnUserInput"}}});
            Require(job.Waiting&&job.InputAt!=default(DateTime)&&job.ApprovalAt!=default(DateTime),"runtime flags");
            MergeStatus(job,new D{{"type","notLoaded"}});Require(job.Waiting,"unloaded is not resolved");
            MergeStatus(job,new D{{"type","idle"}});Require(!job.Waiting,"idle resolved");
            send("task_started");send("turn_aborted");Require(job.State=="已停止","task abort");
        }
        public static int Verify(){
            var log=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"chat-check.log");
            Check();
            var s=Update(new Snapshot(),true);
            var update=Update(s,false);
            int reported=update.Tasks.Count(x=>x.Last!=default(DateTime));
            bool ok=s.Windows.Count>0&&s.Windows.All(w=>w.Reset.HasValue&&!w.Expired)&&s.Listed&&reported>0;
            File.WriteAllText(log,DateTime.Now.ToString("s")+" "+(ok?"PASS":"INCOMPLETE")+
                " windows="+s.Windows.Count+" resets="+s.Windows.Count(w=>w.Reset.HasValue)+
                " pending="+s.Tasks.Count(t=>t.Waiting)+" described="+s.Tasks.Count(t=>t.Waiting&&(t.Input!=null||t.Approval!=null))+" usageFiles="+s.Usage.Files+" eventsToday="+s.Usage.Day.Calls+" partial="+s.Usage.Partial+" listed="+s.Listed+" eventMetadata="+reported+" active="+update.Tasks.Count(w=>w.Active)+
                " "+s.Problem+Environment.NewLine);
            return ok?0:1;
        }
        public static Snapshot Update(Snapshot prior,bool full){
            var fresh=new Snapshot();var runtime=new Dictionary<string,D>();
            if(full){
                try{
                    var root=Install();if(root==null)throw new FileNotFoundException();
                    var cfg=new ProcessStartInfo(Path.Combine(root,@"app\resources\codex.exe"),"app-server --stdio"){
                        WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                        RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=new UTF8Encoding(false)};
                    using(var p=Process.Start(cfg)){
                        try{
                            p.ErrorDataReceived+=(o,e)=>{};p.BeginErrorReadLine();
                            var json=new JavaScriptSerializer{MaxJsonLength=8388608};
                            if(Ask(p,json,1,"initialize",new{clientInfo=new{name="pmc_widgets",title="PMC",version="1.0"}})==null)
                                throw new InvalidDataException();
                            p.StandardInput.WriteLine("{\"method\":\"initialized\",\"params\":{}}");
                            Limits(fresh,Ask(p,json,2,"account/rateLimits/read",new{}));
                            var list=Ask(p,json,3,"thread/list",new{limit=12,archived=false,sortKey="updated_at"});
                            var data=Get(list,"data") as System.Collections.IEnumerable;
                            if(data!=null){
                                fresh.Listed=true;
                                foreach(var obj in data){
                                    string path=ValidPath(obj as D);
                                    if(path!=null)runtime[path]=Obj(obj as D,"status");
                                    if(path!=null)fresh.Tasks.Add(prior.Tasks.FirstOrDefault(t=>t.FileName==path)??new Work{FileName=path});
                                }
                            }
                        }finally{
                            try{p.StandardInput.Close();}catch(IOException){}
                            if(!p.WaitForExit(900))p.Kill();
                        }
                    }
                }catch(FileNotFoundException){fresh.Problem="未找到 ChatGPT";}
                catch(Exception){fresh.Problem="连接未完成";}
                if(fresh.Windows.Count==0&&fresh.Problem=="")fresh.Problem="额度未获取";
            }
            if(!full||fresh.Windows.Count==0){
                fresh.Windows=prior.Windows;fresh.Plan=prior.Plan;fresh.ReadAt=prior.ReadAt;fresh.Credits=prior.Credits;
                if(!full)fresh.Problem=prior.Problem;
            }
            if(!full||!fresh.Listed){fresh.Tasks=prior.Tasks;fresh.Listed=prior.Listed;}
            fresh.Tasks=fresh.Tasks.Select((t,i)=>{
                var value=Inspect(t);D status;
                if(runtime.TryGetValue(t.FileName,out status))MergeStatus(value,status);
                value.Number=full?i+1:t.Number;return value;
            }).OrderByDescending(t=>t.Active).ThenByDescending(t=>t.Last).ToList();
            fresh.Usage=Usage.Read();
            return fresh;
        }
    }
}
