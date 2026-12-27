using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
partial class Probe {
    partial class Studio {
        FrameworkElement DashTile(int id,int size,bool detail=false,bool preview=false){
            int kind=Kind(id);
            if(kind<6){
                var old=TileCard(kind,size,preview);
                return Fit(old,size==0?112:236,size==2?236:112);
            }
            double w=detail?340:size==0?112:236,h=detail?425:size==2?236:112;
            var box=Size(Box(null,"#F3181B1D",detail?23:18,0,"#38FFFFFF"),w,h);
            FinishCard(box,kind);
            var binding=new LiveTile{Host=box,Size=size,Id=kind,Detail=detail};
            if(!preview)liveTiles.Add(binding);
            if(IsChat(kind))DrawQuota(binding);else DrawMetric(binding);
            return box;
        }
        void DrawQuota(LiveTile tile){
            int id=tile.Id;
            if(id>=47){Composite(tile);return;}
            if(id>=25){CodexTile(tile);return;}
            bool big=tile.Size==2,small=tile.Size==0;
            double w=tile.Host.Width-26;
            var title=Row(ChatIcon(18),M(T("ChatGPT",13,White,true),6));
            var body=Col(small?(FrameworkElement)title:Ends(title,T(id==9?"本机任务":chat.Shared?"共享剩余":"剩余额度",11,"#8EDAC6")));
            if(id==9){
                body.Children.Add(M(T(Activity(),small?13:17,"#8DE4CC",true),0,9));
                foreach(var job in chat.Tasks.Take(small?1:big?6:2)){
                    string label=job.Active?Elapsed(job.Start):job.State;
                    body.Children.Add(M(small?(FrameworkElement)T(label,11,Muted):Ends(T("任务 "+job.Number+"   "+job.State,11),T(job.Active?label:job.Last==default(DateTime)?"—":job.Last.ToLocalTime().ToString("HH:mm"),11,Muted)),0,5));
                }
            }else{
                var windows=chat.Windows.Where(q=>id==6||id==7&&q.Minutes==300||id==8&&q.Minutes==10080).ToArray();
                if(windows.Length==0){
                    body.Children.Add(M(T(id==7?"5 小时":id==8?"每周":"额度与任务",12,Muted),0,9));
                    body.Children.Add(T(testing?"离线预览":chat.Problem!=""?"未获取":chat.ReadAt==default(DateTime)?"读取中":"未提供",12));
                }
                foreach(var q in windows){
                    string label=q.Expired?"—":q.Left+"%";
                    string tint=q.Expired?Muted:q.Left<=10?"#FF8981":q.Left<=20?"#FFD178":"#76E2BF";
                    var row=Ends(T(q.Label,12,"#D9DDE3"),T(label,id==6?13:small?17:22,tint,true));
                    if(!small&&id==6){
                        var t=T(ResetLabel(q),10.5,Muted);t.HorizontalAlignment=HorizontalAlignment.Center;row.Children.Add(t);
                    }
                    body.Children.Add(M(row,0,big?11:6));
                    var bar=Size(Box(null,"#27FFFFFF",3),w,4);
                    if(!q.Expired&&q.Left>0){
                        var fill=Size(Box(null,tint,3),w*q.Left/100,4);fill.HorizontalAlignment=HorizontalAlignment.Left;bar.Child=fill;
                    }
                    body.Children.Add(M(bar,0,3));
                    if(id!=6)body.Children.Add(M(T(ResetLabel(q),small?10:12,Muted),0,6));
                }
                if(big){
                    body.Children.Add(M(Size(Box(null,Line,0),w,1),0,11,0,7));
                    body.Children.Add(Ends(T("本机任务",12),T(Activity(),11,"#9FDECF")));
                    foreach(var j in chat.Tasks.Take(3))body.Children.Add(M(Ends(T("任务 "+j.Number+"   "+j.State,11),T(j.Active?Elapsed(j.Start):j.Last==default(DateTime)?"—":j.Last.ToLocalTime().ToString("HH:mm"),11,Muted)),0,4));
                }
            }
            if(big)body.Children.Add(M(T(chat.Problem!=""?"缓存 · "+chat.Problem:chat.ReadAt==default(DateTime)?"":chat.ReadAt.ToLocalTime().ToString("HH:mm")+" 更新    ·    查看详情 ›",10,Muted),0,8));
            else if(chat.Problem!=""&&chat.Windows.Count>0)body.Children.Insert(0,T("缓存",9,"#FFBC69"));
            tile.Host.Child=M(body,12,10,12,1);
        }
        void UpdateDash(){foreach(var tile in liveTiles.Where(t=>IsChat(t.Id)))DrawQuota(tile);}
    }
}
