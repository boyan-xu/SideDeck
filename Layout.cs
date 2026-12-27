using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

partial class Probe {
    sealed class Cell {
        public int X,Y,Size;
        public int W {get{return Size==0?1:2;}}
        public int H {get{return Size==2?2:1;}}
        public Cell(int x,int y,int size){X=x;Y=y;Size=size;}
        public bool Touches(Cell q){return X<q.X+q.W && Y<q.Y+q.H && q.X<X+W && q.Y<Y+H;}
    }
    // Positions are percentages of the full screen, measured down or to the right.
    class Zone {
        public int Id,Side,Start,Length,Depth=22,Delay=180,Across,Down;
        public bool Enabled=true;
        public List<int> Items=new List<int>();
        public Dictionary<int,Cell> Cells=new Dictionary<int,Cell>();
        public Cell Slot(int id,int x,int y,int size,int cols,int rows){
            Cell best=null;double score=double.MaxValue;
            for(int j=0;j<rows;j++)for(int i=0;i<cols;i++){
                var c=new Cell(i,j,size);
                if(i+c.W>cols || j+c.H>rows || Cells.Any(p=>p.Key!=id && c.Touches(p.Value)))continue;
                double d=(i-x)*(i-x)+(j-y)*(j-y);
                if(d<score){best=c;score=d;}
            }
            return best;
        }
        public void Arrange(int cols,int rows){
            var saved=Cells;Cells=new Dictionary<int,Cell>();
            foreach(int id in Items.OrderBy(k=>saved.ContainsKey(k)?0:1)){
                Cell c;
                if(!saved.TryGetValue(id,out c)){
                    int x=0,y=0;
                    if(saved.Count>0){
                        x=saved.Values.Min(q=>q.X);y=saved.Values.Max(q=>q.Y+q.H);
                    }
                    c=new Cell(x,y,DefaultSize(Kind(id)));
                }
                for(int size=c.Size;size>=0;size--){
                    var slot=Slot(id,c.X,c.Y,size,cols,rows);
                    if(slot!=null){Cells[id]=slot;break;}
                }
            }
            if(Cells.Count!=Items.Count){
                if(Items.Count>cols*rows)throw new InvalidDataException();
                Cells.Clear();
                foreach(int id in Items)Cells[id]=Slot(id,0,0,0,cols,rows);
            }
        }
        public int End {get{return Start+Length;}}
        public string Title {get{return (Enabled?Sides[Side]:"备用")+" "+Id;}}
    }
    static readonly string[] Sides={"左侧","顶部","右侧","底部"};
    static readonly string[] Names={"通知中心","电池","天气","时钟","日历","专注计时","ChatGPT 总览","ChatGPT 五小时","ChatGPT 每周","ChatGPT 任务","CPU","GPU","内存 RAM","显存 VRAM","SSD 系统盘","网络","桌面帧率","进程","CPU 各核心","GPU 温度","GPU 功耗","GPU 风扇","CPU 频率","GPU 频率","帧间隔",
            "Codex 待处理","Codex 待处理","Codex 运行中","Codex 已完成","Codex 任务计时","Codex 重置倒计时","Codex 异常","Codex 待处理",
            "CPU","GPU","内存","显存","能耗估算","磁盘空间","下载速度","上传速度","磁盘读取","磁盘写入",
            "系统速览","显卡速览","网络与磁盘","应用速览","Codex 用量","Codex 消耗速度","Codex 缓存","Codex 上下文","Codex 双额度","Codex 工作台","日期与专注","帧率与间隔"};
    static int Limit(int n,int lo,int hi){return Math.Max(lo,Math.Min(hi,n));}

    class Layout {
        public readonly List<Zone> All=new List<Zone>();
        public Zone Selected;
        public int Block=88;
        public static Layout Example(){
            var model=new Layout();
            model.Selected=new Zone{Id=1,Side=2,Start=37,Length=26,Items=new List<int>{0,1,2}};
            model.All.Add(model.Selected);return model;
        }
        public bool Fits(Zone z,int side,int start,int length){
            return side>=0 && side<4 && start>=0 && length>=4 && start+length<=100 &&
                !All.Any(other=>other!=z && other.Enabled && other.Side==side &&
                    other.Start<start+length && other.End>start);
        }
        public bool Place(Zone z,int side,int start,int length,bool snap){
            length=Limit(length,4,100);
            start=Limit(start,0,100-length);
            if(z.Enabled && !Fits(z,side,start,length)){
                if(!snap)return false;
                int desired=start;
                start=Enumerable.Range(0,101-length).Where(i=>Fits(z,side,i,length))
                    .OrderBy(i=>Math.Abs(i-desired)).DefaultIfEmpty(-1).First();
                if(start<0)return false;
            }
            z.Side=side;z.Start=start;z.Length=length;
            return true;
        }
        public Zone Add(){
            var z=new Zone{Id=All.Max(q=>q.Id)+1};
            for(int n=0;n<4;n++){
                int side=(Selected.Side+n)%4;
                for(int length=20;length>=4;length-=4)
                    if(Place(z,side,40,length,true)){All.Add(z);return Selected=z;}
            }
            return null;
        }
        public Zone Hit(int x,int y,int w,int h){
            if(x<0||y<0||x>=w||y>=h)return null;
            Zone found=null;int distance=int.MaxValue;
            foreach(Zone z in All){
                if(!z.Enabled)continue;
                bool vert=z.Side%2==0;
                int dist=z.Side==0?x:z.Side==1?y:z.Side==2?w-1-x:h-1-y;
                double t=vert?100.0*y/h:100.0*x/w;
                if(dist<z.Depth && dist<distance && t>=z.Start && t<z.End){found=z;distance=dist;}
            }
            return found;
        }
        public static void Put(Zone zone,int widget,int slot){
            if(!ValidKey(widget))return;
            int old=zone.Items.IndexOf(widget);
            if(old>=0){zone.Items.RemoveAt(old);if(old<slot)slot--;}
            zone.Items.Insert(Limit(slot,0,zone.Items.Count),widget);
        }
        public void Save(string path){
            var xml=new XElement("layout",new XAttribute("selected",Selected.Id),new XAttribute("block",Block));
            foreach(Zone z in All)xml.Add(new XElement("zone",
                new XAttribute("id",z.Id),new XAttribute("side",z.Side),
                new XAttribute("start",z.Start),new XAttribute("length",z.Length),
                new XAttribute("depth",z.Depth),new XAttribute("delay",z.Delay),
                z.Across>0?new XAttribute("columns",z.Across):null,z.Down>0?new XAttribute("rows",z.Down):null,
                new XAttribute("enabled",z.Enabled),new XAttribute("cells",string.Join(";",z.Cells.Select(p=>
                    string.Join(":",p.Key,p.Value.X,p.Value.Y,p.Value.Size)))),string.Join(",",z.Items)));
            string temp=path+".tmp";
            xml.Save(temp);
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }
        public static Layout Load(string path){
            if(!File.Exists(path))return Example();
            var model=new Layout();
            var xml=XElement.Load(path);
            model.Block=Limit((int?)xml.Attribute("block")??88,64,160);
            foreach(var node in xml.Elements("zone")){
                var z=new Zone{Id=(int)node.Attribute("id"),Side=(int)node.Attribute("side"),
                    Start=(int)node.Attribute("start"),Length=(int)node.Attribute("length"),
                    Depth=(int)node.Attribute("depth"),Delay=(int)node.Attribute("delay"),
                    Enabled=(bool)node.Attribute("enabled"),Across=(int?)node.Attribute("columns")??0,Down=(int?)node.Attribute("rows")??0};
                if(z.Across<0||z.Down<0||z.Across>10||z.Down>8||(z.Across==0)!=(z.Down==0))throw new InvalidDataException();
                if(z.Id<=0||model.All.Any(q=>q.Id==z.Id)||z.Side<0||z.Side>3||z.Start<0||z.Start>96||
                   z.Length<4||z.Length>100||z.End>100||z.Depth<4||z.Depth>64||z.Delay<50||z.Delay>1500||
                   (z.Enabled&&!model.Fits(z,z.Side,z.Start,z.Length)))throw new InvalidDataException();
                foreach(string k in node.Value.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries)){
                    int i=int.Parse(k);
                    if(!ValidKey(i)||z.Items.Contains(i)||z.Items.Count>=256)throw new InvalidDataException();
                    z.Items.Add(i);
                }
                foreach(var tile in ((string)node.Attribute("cells")??"").Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries)){
                    int[] a=tile.Split(':').Select(int.Parse).ToArray();
                    if(a.Length!=4||!z.Items.Contains(a[0])||a[1]<0||a[2]<0||a[1]>512||a[2]>512||
                        a[3]<0||a[3]>2)throw new InvalidDataException();
                    z.Cells.Add(a[0],new Cell(a[1],a[2],a[3]));
                }
                model.All.Add(z);
            }
            model.Selected=model.All.First(z=>z.Id==(int)xml.Attribute("selected"));
            return model;
        }
    }
}
