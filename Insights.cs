using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
partial class Probe {
    partial class Studio {
        static string MB(double mib){return Num(mib*1048576/1000000," MB");}
        static double Score(AppUsage a,int id){
            switch(id){
                case 33:return a.Cpu;
                case 34:return a.Gpu;
                case 35:return a.Ram;
                case 36:return a.Vram;
                default:return a.Cpu+(double.IsNaN(a.Gpu)?0:a.Gpu);
            }
        }
        void DrawRanking(LiveTile tile){
            int id=tile.Id;
            bool small=tile.Size==0,big=tile.Size==2,detail=tile.Detail;
            double w=tile.Host.Width-26;
            string tint=id==37?"#FFBB63":id==35?"#CBA4FF":id==33?"#77CBFF":"#71E1BD";
            var rows=reading.Apps.Where(a=>!double.IsNaN(Score(a,id))).OrderByDescending(a=>Score(a,id)).ToArray();
            string title=new[]{"CPU","GPU","内存","显存","能耗估算"}[id-33];
            string note=id==37?"CPU + GPU 占用估算，不是瓦数。未提供 GPU 数据时仅计 CPU。":
                id==36?"进程专用显存合计，可能含共享资源的重复计算":id==35?"进程工作集，按同名进程合计":"按同名进程汇总，GPU 取最高引擎占用";
            var body=Col(small?(FrameworkElement)T(title,14,tint,true):Ends(T(title,14,tint,true),
                T(id==37?"相对负载":id==36?"专用显存":id==35?"工作集":"当前占用",11,Muted)));
            if(rows.Length==0)body.Children.Add(M(T(reading.Apps.Count==0?"采集中…":"无数据",13,Muted),0,12));
            foreach(var a in rows.Take(detail?10:big?6:small?1:2)){
                double n=Score(a,id);
                string value=id==35||id==36?MB(n):Num(n,id==37?" 分":"%",1);
                if(small){
                    body.Children.Add(M(Size(T(a.Name,14,White,true),w,21),0,7));
                    body.Children.Add(T(value,14));
                }else body.Children.Add(M(Ends(Size(T(a.Name,detail?14:12),w-84,18),T(value,12,White,true)),0,detail?10:6));
                var track=Size(Box(null,"#18FFFFFF",3),w,4);
                var fill=Size(Box(null,tint,3),w*n/Math.Max(1,Score(rows[0],id)),4);
                fill.HorizontalAlignment=HorizontalAlignment.Left;track.Child=fill;body.Children.Add(M(track,0,3));
            }
            if(detail){
                var info=M(T(note,12,Muted),0,12);info.TextWrapping=TextWrapping.Wrap;body.Children.Add(info);
            }
            tile.Host.ToolTip=note;
            tile.Host.Child=M(body,12,10,12,2);
        }
        void DrawCores(LiveTile tile){
            int count=reading.Cores.Length;
            bool small=tile.Size==0,detail=tile.Detail;
            int seconds=detail?60:30;
            double w=tile.Host.Width-22,h=tile.Host.Height-(detail?68:39);
            var title=Ends(T(small?"各核心":"CPU · 逻辑处理器",small?12:14,"#70CFFF",true),
                T(small?count.ToString():count+" 条 · "+seconds+" 秒",11,Muted));
            var grid=Size(new Canvas{ClipToBounds=true},w,h);
            var samples=history.Where(s=>s.Cores.Length==count&&(reading.At-s.At).TotalSeconds<=seconds).ToList();
            int columns=Math.Max(1,(int)Math.Ceiling(Math.Sqrt(count*w/h*.64)));
            if(count==24)columns=small||tile.Size==2?6:8;
            int lines=Math.Max(1,(count+columns-1)/columns);
            double dx=w/columns,dy=h/lines;
            if(count==0)At(grid,T("采集中…",12,Muted),0,8);
            for(int i=0;i<count;i++){
                int k=i;
                double cw=Math.Max(1,dx-2),ch=Math.Max(1,dy-2);
                var cell=Size(new Canvas{ClipToBounds=true,Background=B("#15A6D5FF")},cw,ch);
                cell.ToolTip="CPU "+k+" · "+Num(reading.Cores[k],"%");
                At(grid,cell,(i%columns)*dx,(i/columns)*dy);
                var path=new StreamGeometry();
                using(var ctx=path.Open()){
                    DateTime last=DateTime.MinValue;
                    foreach(var s in samples){
                        double v=s.Cores[k];if(double.IsNaN(v))continue;
                        var pt=new Point((cw-1)*(1+(s.At-reading.At).TotalSeconds/seconds),1+Math.Max(0,ch-2)*(1-Bound(v/100,0,1)));
                        if((s.At-last).TotalSeconds>3)ctx.BeginFigure(pt,false,false);else ctx.LineTo(pt,true,false);
                        last=s.At;
                    }
                }
                path.Freeze();
                cell.Children.Add(new Path{Data=path,Stroke=B("#63CCFF"),StrokeThickness=small?.9:1.25});
                if(tile.Size==2)At(cell,T(k.ToString(),9,"#AAF1F7FF"),2,0);
            }
            var body=Col(title,M(grid,0,5));
            if(detail)body.Children.Add(M(T("每格一条历史曲线 · 悬停查看当前占用",11,Muted),0,8));
            tile.Host.Child=M(body,10,8,10,1);
        }
    }
}