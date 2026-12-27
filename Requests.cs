using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class Probe {
    sealed partial class ChatSource {
        public sealed class Question {
            public string Id,Text;
            public string[] Options,Notes;
            public bool Free;
        }
        public sealed class Request {
            public string Subject="",Reason="",Folder="",ThreadId="",TurnId="",ItemId="";
            public List<Question> Questions=new List<Question>();
            public bool IsInput {get{return Questions.Count!=0;}}
            public bool SameQuestions(Request other){
                return other!=null&&Questions.Count==other.Questions.Count&&Questions.Zip(other.Questions,
                    (a,b)=>a.Text==b.Text&&a.Options.SequenceEqual(b.Options)&&a.Free==b.Free).All(equal=>equal);
            }
            public static Request From(D data,bool input){
                if(data==null)return null;
                var r=new Request{ThreadId=Get(data,"threadId") as string??"",TurnId=Get(data,"turnId") as string??"",
                    ItemId=Get(data,"itemId") as string??"",Reason=Get(data,"reason") as string??"",
                    Folder=Get(data,"cwd") as string??""};
                if(input){
                    var questions=Get(data,"questions") as System.Collections.IEnumerable;
                    if(questions==null)return null;
                    foreach(D item in questions){
                        if(object.Equals(Get(item,"isSecret"),true))return null;
                        var q=new Question{Id=Get(item,"id") as string,Text=Get(item,"question") as string??Get(item,"title") as string};
                        if(string.IsNullOrWhiteSpace(q.Text))return null;
                        var labels=new List<string>();var notes=new List<string>();
                        var options=Get(item,"options") as System.Collections.IEnumerable;
                        if(options!=null)foreach(var opt in options){
                            string label=opt as string??Get(opt as D,"label") as string;
                            if(string.IsNullOrEmpty(label))return null;
                            labels.Add(label);notes.Add(Get(opt as D,"description") as string??"");
                        }
                        q.Options=labels.ToArray();q.Notes=notes.ToArray();
                        q.Free=q.Options.Length==0||object.Equals(Get(item,"isOther"),true)||Get(item,"title")!=null;
                        r.Questions.Add(q);
                    }
                    if(!r.IsInput)return null;
                }else{
                    var args=Get(data,"command") as System.Collections.IEnumerable;
                    string cmd=Get(data,"command") as string;
                    if(cmd==null&&args!=null)cmd=new JavaScriptSerializer().Serialize(args);
                    r.Subject=cmd??Get(data,"description") as string??"";
                    if(r.Subject==""&&r.Reason=="")return null;
                }
                return r;
            }
            public static void Check(){
                var json=new JavaScriptSerializer();
                var job=new Work();
                var line=json.Serialize(new{timestamp="2026-12-26T18:00:01Z",type="response_item",payload=new{
                    type="function_call",encrypted_content=new string('x',800),name="request_user_input_async",
                    arguments=json.Serialize(new{questions=new[]{new{title="选择颜色",options=new[]{"蓝色","绿色"}}}})}});
                var text=Encoding.UTF8.GetBytes(line);
                ParseEvent(job,text,text.Length);
                Require(job.Waiting&&job.Input.Questions.Single().Options[1]=="绿色","structured request");
                var secret=json.Deserialize<D>(@"{""questions"":[{""isSecret"":true,""question"":""secret""}]}");
                Require(From(secret,true)==null,"secret handoff");
            }
        }
        static void ParseEvent(Work work,byte[] bytes,int used){
            string prefix=Encoding.ASCII.GetString(bytes,0,Math.Min(used,280));
            if(prefix.Contains("\"type\":\"event_msg\"")){
                Apply(work,prefix);
                if(!prefix.Contains("approval_request")&&!prefix.Contains("request_user_input\""))return;
            }else if(!prefix.Contains("\"type\":\"response_item\"")||
                !prefix.Contains("\"type\":\"function_call\"")&&!prefix.Contains("\"type\":\"message\""))return;
            if(used==65536)return;
            string line=Encoding.UTF8.GetString(bytes,0,used);
            if(!line.Contains("request_user_input")&&!line.Contains("request_permissions")&&!line.Contains("approval_request")&&
                !line.Contains("<send_user_message_question_reply>"))return;
            try{
                var json=new JavaScriptSerializer();
                var record=json.Deserialize<D>(line);var payload=Obj(record,"payload");DateTime at;
                if(!DateTime.TryParse(Get(record,"timestamp") as string,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out at))return;
                var kind=Get(payload,"type") as string;
                if(kind=="message"&&Get(payload,"role") as string=="user"){
                    var parts=Get(payload,"content") as System.Collections.IEnumerable;
                    if(parts==null)return;
                    var first=parts.Cast<object>().FirstOrDefault() as D;
                    if(!(Get(first,"text") as string??"").StartsWith("<send_user_message_question_reply>",StringComparison.Ordinal))return;
                    work.InputAt=default(DateTime);work.Input=null;
                    work.State=work.Waiting?"等待确认":"运行中";work.Last=at;return;
                }
                D data=payload;
                if(kind=="function_call"){
                    kind=Get(payload,"name") as string;
                    if(kind!="request_user_input_async"&&kind!="request_user_input"&&kind!="request_permissions")return;
                    data=json.Deserialize<D>(Get(payload,"arguments") as string??"{}");
                }
                if(kind=="request_user_input"||kind=="request_user_input_async"){
                    work.InputAt=at;work.Input=Request.From(data,true);work.State="等待输入";work.Last=at;
                }else if(kind=="request_permissions"||kind=="exec_approval_request"||kind=="apply_patch_approval_request"||kind=="request_permissions_approval_request"){
                    work.ApprovalAt=at;work.Approval=Request.From(data,false);work.State="等待确认";work.Last=at;
                }
            }catch(Exception){/* Incomplete or unfamiliar request. Never infer a decision. */}
        }
    }
}