using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Globalization;
using System.Text.RegularExpressions;
partial class Probe {
    // Incremental rollup of local token-count envelopes. Do not deserialize messages.
    sealed class TokenStats {
        public long Input,Output,Cache,Reason,Total,Latest,Context;
        public int Calls;
        public void Add(TokenStats s){
            Input+=s.Input;Output+=s.Output;Cache+=s.Cache;Reason+=s.Reason;Total+=s.Total;Calls+=s.Calls;
        }
    }
    sealed class Usage {
        public TokenStats Day=new TokenStats(),Week=new TokenStats(),Month=new TokenStats(),Last=new TokenStats();
        public long[] Bars=new long[31];
        public int Files;
        public bool Partial;
        public DateTime Stamp;
        static readonly Regex Time=new Regex(@"^\{""timestamp"":""([0-9TZ:.+-]+)"",(?:""ordinal"":\d+,)?""type"":""event_msg"",""payload"":\{""type"":""token_count""");
        static long Field(string line,string key){
            string find="\""+key+"\":";
            int i=line.IndexOf(find,StringComparison.Ordinal);
            if(i<0)return 0;
            i+=find.Length;long value=0;
            while(i<line.Length&&line[i]>='0'&&line[i]<='9'&&value<100000000000000)
                value=value*10+line[i++]-'0';
            return value;
        }
        sealed class Cursor {
            public long Offset,Total;
            public Dictionary<DateTime,TokenStats> Daily=new Dictionary<DateTime,TokenStats>();
            public DateTime At;
            public TokenStats Last;
            public void Read(string line){
                var stamp=Time.Match(line);DateTime when;
                if(!stamp.Success||!DateTime.TryParse(stamp.Groups[1].Value,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out when))return;
                int a=line.IndexOf("\"total_token_usage\":{",StringComparison.Ordinal);
                int b=line.IndexOf("\"last_token_usage\":{",StringComparison.Ordinal);
                if(a<0||b<a)return;
                long sum=Field(line.Substring(a,b-a),"total_tokens");
                if(sum==0||sum==Total)return;
                Total=sum;
                string part=line.Substring(b);
                var delta=new TokenStats{Input=Field(part,"input_tokens"),Output=Field(part,"output_tokens"),
                    Cache=Field(part,"cached_input_tokens"),Reason=Field(part,"reasoning_output_tokens"),
                    Total=Field(part,"total_tokens"),Context=Field(line,"model_context_window"),Latest=sum,Calls=1};
                if(delta.Total==0)return;
                At=when.ToLocalTime();Last=delta;
                TokenStats bucket;
                if(!Daily.TryGetValue(At.Date,out bucket))Daily[At.Date]=bucket=new TokenStats();
                bucket.Add(delta);
            }
            public void Scan(string path,byte[] chunk,byte[] start){
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    long end=file.Length;
                    if(end<Offset){Offset=0;Total=0;At=default(DateTime);Last=null;Daily.Clear();}
                    if(end==Offset)return;
                    file.Position=Offset;
                    int used=0,n;
                    while(file.Position<end&&(n=file.Read(chunk,0,(int)Math.Min(chunk.Length,end-file.Position)))>0){
                        int i=0;
                        while(i<n){
                            int stop=Array.IndexOf<byte>(chunk,10,i,n-i);
                            int take=Math.Min(start.Length-used,(stop<0?n:stop)-i);
                            if(take>0){Buffer.BlockCopy(chunk,i,start,used,take);used+=take;}
                            if(stop<0)break;
                            if(used>110&&Time.IsMatch(Encoding.ASCII.GetString(start,0,Math.Min(used,170))))
                                Read(Encoding.ASCII.GetString(start,0,used));
                            Offset=file.Position-n+stop+1;i=stop+1;used=0;
                        }
                    }
                }
            }
        }
        static readonly Dictionary<string,Cursor> Index=new Dictionary<string,Cursor>();
        static DateTime discover;
        static string[] paths=new string[0];
        public static Usage Read(){
            var data=new Usage();var now=DateTime.Now;
            try{
                if(now>=discover){
                    var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".codex\sessions");
                    paths=new DirectoryInfo(root).EnumerateFiles("rollout-*.jsonl",SearchOption.AllDirectories)
                        .Where(f=>f.LastWriteTime>=now.Date.AddDays(-30)&&!f.Attributes.HasFlag(FileAttributes.ReparsePoint))
                        .Select(f=>f.FullName).ToArray();
                    discover=now.AddSeconds(30);
                }
                byte[] chunk=new byte[131072],head=new byte[1536];
                foreach(string path in paths){
                    Cursor file;
                    if(!Index.TryGetValue(path,out file))Index[path]=file=new Cursor();
                    try{file.Scan(path,chunk,head);}catch(IOException){data.Partial=true;continue;}
                    if(file.Last==null)continue;
                    data.Files++;
                    if(file.At>data.Stamp){data.Stamp=file.At;data.Last=file.Last;}
                    foreach(var day in file.Daily){
                        int age=(now.Date-day.Key).Days;
                        if(age<0||age>=31)continue;
                        data.Bars[30-age]+=day.Value.Total;
                        data.Month.Add(day.Value);
                        if(age<7)data.Week.Add(day.Value);
                        if(age==0)data.Day.Add(day.Value);
                    }
                }
            }catch(Exception){data.Partial=true;}
            return data;
        }
        public static void Check(){
            var c=new Cursor();
            string row=@"{""timestamp"":""2026-12-26T18:00:00Z"",""type"":""event_msg"",""payload"":{""type"":""token_count"",""info"":{""total_token_usage"":{""total_tokens"":900},""last_token_usage"":{""total_tokens"":120,""input_tokens"":100,""cached_input_tokens"":80,""output_tokens"":20,""reasoning_output_tokens"":6},""model_context_window"":200}}}";
            c.Read(row);c.Read(row);c.Read(row.Replace(":900",":1020"));
            var d=c.Daily.Values.Single();
            Require(d.Total==240&&d.Cache==160&&d.Input==200&&d.Output==40&&d.Reason==12&&c.Last.Context==200,"usage dedup");
        }
    }
}