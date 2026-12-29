using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;
using System.Text.RegularExpressions;

partial class Probe {
    partial class Studio {
        static readonly string[] Shapes={"ring","half","ticks","bar","blocks","dots","line","number","text"};
        static readonly string[] ShapeNames={"圆环","半圆","分段弧","长条","分格条","点阵","折线","数值","文字"};
        static readonly string[] Faces={"Segoe UI","Microsoft YaHei UI","Consolas","Arial","Georgia","SimSun","KaiTi","Segoe UI Variable"};
        static readonly string[] Palette={"#71E6C0","#77C5FF","#A99BFF","#F29AD1","#FFB273","#FFE478","#F5F8FF","#A3B4CE"};
        static readonly string[] Papers={"#121C29","#102929","#201D34","#2B192B","#312020","#20291C","#18191D","#090D14"};
        static bool Supports(string kind,Datum data){
            if(kind=="text")return true;
            if(data==null)return false;
            if(kind=="number")return true;
            if(kind=="line")return data.Read!=null;
            return data.Ratio;
        }
        sealed class Part {
            public string Kind,Text="",Color=Palette[0],Group="";
            public Datum Data;
            public int Face,Font=22,Weight=7,Angle=360,Start=-90,Count=12;
            public bool Bold=true,Italic,CenterValue;
            // Coordinates are thousandths of the design area. Group transforms keep the original rectangles.
            public Rect Area;
            public bool IsText {get{return Kind=="number"||Kind=="text";}}
            public bool Arc {get{return Kind=="ring"||Kind=="half"||Kind=="ticks";}}
            public string Title {get{return ShapeNames[Array.IndexOf(Shapes,Kind)];}}
            public string Parent {get{return Group.Split('.')[0];}}
            public Part Copy(){return (Part)MemberwiseClone();}
            public XElement Save(){
                var e=new XElement("part",new XAttribute("type",Kind),new XAttribute("color",Color));
                Action<string,double> add=(key,v)=>e.SetAttributeValue(key,(int)Math.Round(v));
                add("x",Area.Left);add("y",Area.Top);add("w",Area.Width);add("h",Area.Height);
                if(CenterValue)e.SetAttributeValue("value",1);
                if(Group!="")e.SetAttributeValue("group",Group);
                if(Data!=null)e.SetAttributeValue("field",Data.Key);
                if(IsText){
                    if(Kind=="text")e.SetAttributeValue("text",Text);
                    add("face",Face);add("font",Font);add("bold",Bold?1:0);add("italic",Italic?1:0);
                }else{
                    add("weight",Weight);add("count",Count);
                    if(Arc){add("angle",Angle);add("start",Start);}
                }
                return e;
            }
            public static Part Load(XElement e){
                Recipe.Check(e.Name=="part"&&!e.Nodes().Any(),e,"图层格式错误");
                Recipe.Attributes(e,"type","color","x","y","w","h","group","field","text","face","font","bold","italic","weight","angle","start","count","value");
                var p=new Part{Kind=(string)e.Attribute("type"),Color=(string)e.Attribute("color")??Palette[0],
                    Text=(string)e.Attribute("text")??"",Group=(string)e.Attribute("group")??""};
                Recipe.Check(Shapes.Contains(p.Kind)&&p.Text.Length<=60&&!p.Text.Any(char.IsControl),e,"图形或文字无效");
                Recipe.Check(p.Group==""||Regex.IsMatch(p.Group,@"^[1-9][0-9]{0,3}(\.[1-9][0-9]{0,3}){0,7}\z"),e,"组合无效");
                string key=(string)e.Attribute("field");
                if(key!=null)Recipe.Check(DataFields.TryGetValue(key,out p.Data),e,"未知数据源");
                Recipe.Check(Supports(p.Kind,p.Data),e,"此数据不适合该图形");
                Func<string,int,int,int,int> get=(k,min,max,fallback)=>{
                    int n=fallback;
                    if(e.Attribute(k)!=null)Recipe.Check(int.TryParse((string)e.Attribute(k),out n),e,k+" 应为整数");
                    Recipe.Check(n>=min&&n<=max,e,k+" 超出范围");return n;
                };
                int x=get("x",0,980,-1),y=get("y",0,980,-1);
                p.Area=new Rect(x,y,get("w",20,1000-x,-1),get("h",20,1000-y,-1));
                p.CenterValue=get("value",0,1,0)==1;
                Recipe.Check(!p.CenterValue||p.Arc,e,"中心数值仅适用于仪表");
                p.Face=get("face",0,Faces.Length-1,0);p.Font=get("font",6,96,22);
                p.Bold=get("bold",0,1,1)==1;p.Italic=get("italic",0,1,0)==1;
                p.Weight=get("weight",1,32,7);p.Angle=get("angle",15,360,360);p.Start=get("start",-180,180,-90);
                p.Count=get("count",2,60,12);
                return p;
            }
        }
        sealed class Design {
            public string Name="我的小组件",Paper=Papers[0];
            public int Size;
            public List<Part> Items=new List<Part>();
            public double W {get{return Size==0?112:236;}}
            public double H {get{return Size==2?236:112;}}
            public string Source(){
                return new XElement("widget",new XAttribute("name",Name),new XAttribute("canvas",Size),
                    new XAttribute("background",Paper),Items.Select(p=>p.Save())).ToString(SaveOptions.DisableFormatting);
            }
            public Design Copy(){
                var d=(Design)MemberwiseClone();d.Items=Items.Select(p=>p.Copy()).ToList();return d;
            }
            public static Design Load(Recipe recipe){
                var root=recipe.Root;
                int size;
                Recipe.Check(int.TryParse((string)root.Attribute("canvas"),out size)&&size>=0&&size<=2,root,"画布尺寸错误");
                Recipe.Check(root.Nodes().All(n=>n is XElement)&&root.Elements().Count()>=1&&root.Elements().Count()<=24,root,"需要 1–24 个图层");
                var d=new Design{Name=recipe.Name,Size=size,Paper=recipe.Background,Items=root.Elements().Select(Part.Load).ToList()};
                recipe.Sensors=d.Items.Any(p=>p.Data!=null&&p.Data.Hardware);
                return d;
            }
        }
        // Same renderer in editing, library thumbnails and live tiles.
        sealed class Art : FrameworkElement {
            public Design Model;
            public Studio Source;
            public bool Editing;
            public Part Selected;
            static void Arc(DrawingContext dc,Point c,double r,double from,double span,Pen pen){
                if(span<=0||r<=0)return;
                if(span>=359.999){dc.DrawEllipse(null,pen,c,r,r);return;}
                Func<double,Point> pos=a=>new Point(c.X+r*Math.Cos(a*Math.PI/180),c.Y+r*Math.Sin(a*Math.PI/180));
                var g=new StreamGeometry();
                using(var ctx=g.Open()){
                    ctx.BeginFigure(pos(from),false,false);
                    ctx.ArcTo(pos(from+span),new Size(r,r),0,span>180,SweepDirection.Clockwise,true,false);
                }
                g.Freeze();dc.DrawGeometry(null,pen,g);
            }
            static void Caption(DrawingContext dc,Part p,Rect box,string text,Brush color,double font){
                if(string.IsNullOrEmpty(text))return;
                var face=new Typeface(new FontFamily(Faces[p.Face]+", Microsoft YaHei UI"),p.Italic?FontStyles.Italic:FontStyles.Normal,
                    p.Bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
                var ft=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,face,font,color,1.0);
                double k=Math.Min(1,Math.Min(box.Width/Math.Max(.1,ft.Width),box.Height/Math.Max(.1,ft.Height)));
                dc.PushTransform(new TranslateTransform(box.X+(box.Width-k*ft.Width)/2,box.Y+(box.Height-k*ft.Height)/2));
                dc.PushTransform(new ScaleTransform(k,k));dc.DrawText(ft,new Point());dc.Pop();dc.Pop();
            }
            void Paint(DrawingContext dc,Part p,Rect b){
                double w=b.Width,h=b.Height,min=Math.Min(w,h);
                var ink=B(p.Color);var rail=B("#29DEE9FF");
                double x=b.X,y=b.Y;
                var c=new Point(x+w/2,y+h/2);
                if(p.IsText){
                    string value=p.Data==null?"":p.Data.Show(Source);
                    if(Editing&&(Selected==p||Selected==null)&&p.Kind=="text"&&p.Data==null){
                        var slot=new Rect(x+w*.56,y+h*.12,w*.43,h*.76);
                        dc.DrawRoundedRectangle(B("#2288CFFF"),new Pen(B("#A07AB5ED"),.5),slot,2,2);
                        Caption(dc,p,slot,"+ 数据",B("#A4CDF8"),9);
                        Caption(dc,p,new Rect(x,y,w*.54,h),p.Text,ink,p.Font);
                    }else Caption(dc,p,b,p.Text+(p.Text!=""&&value!=""?"  ":"")+value,ink,p.Font);
                    return;
                }
                if(p.Kind=="line"){
                    Sample now=Source.reading;
                    var series=Source.history.Where(s=>(now.At-s.At).TotalSeconds<=30).ToArray();
                    double peak=p.Data.Ratio?100:Math.Max(.01,series.Select(p.Data.Read).Where(v=>!double.IsNaN(v)&&!double.IsInfinity(v)).DefaultIfEmpty(0).Max()*1.08);
                    double lw=Math.Min(p.Weight,min*.3);
                    var pen=new Pen(ink,lw){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                    Point? last=null;DateTime stamp=default(DateTime);bool seen=false;
                    dc.DrawLine(new Pen(rail,.5),new Point(x,y+h-.5),new Point(x+w,y+h-.5));
                    foreach(var s in series){
                        double v=p.Data.Read(s);
                        if(double.IsNaN(v)||double.IsInfinity(v)){last=null;continue;}
                        Point pt=new Point(x+lw+(w-2*lw)*(1-(now.At-s.At).TotalSeconds/30),y+lw+(h-2*lw)*(1-Bound(v/peak,0,1)));
                        if(last.HasValue&&(s.At-stamp).TotalSeconds<3)dc.DrawLine(pen,last.Value,pt);
                        else dc.DrawEllipse(ink,null,pt,lw/2,lw/2);
                        last=pt;stamp=s.At;seen=true;
                    }
                    if(!seen)Caption(dc,p,b,"—",ink,12);
                    return;
                }
                double valueRaw=p.Data.Value(Source);
                bool missing=double.IsNaN(valueRaw)||double.IsInfinity(valueRaw);
                double f=missing?0:Bound(valueRaw/100,0,1);
                if(p.Arc){
                    bool half=p.Angle==180&&p.Start==180;
                    double dia=half?Math.Min(w,h*1.8):min;
                    double thick=Math.Min(dia*.32,p.Weight),r=(dia-thick)/2;
                    if(half)c.Y+=r/2;
                    int count=p.Kind=="ticks"?p.Count:1;
                    double step=(double)p.Angle/count;
                    double sweep=count==1?step:step*.78;
                    Func<Brush,Pen> stroke=brush=>new Pen(brush,thick){StartLineCap=count==1?PenLineCap.Round:PenLineCap.Flat,EndLineCap=count==1?PenLineCap.Round:PenLineCap.Flat};
                    var off=stroke(rail);var on=stroke(ink);
                    for(int i=0;i<count;i++){
                        Arc(dc,c,r,p.Start+i*step,sweep,off);
                        Arc(dc,c,r,p.Start+i*step,sweep*Bound(f*count-i,0,1),on);
                    }
                }else{
                    int n=p.Kind=="bar"?1:p.Count;
                    int rows=p.Kind=="dots"?Math.Max(1,(int)Math.Round(Math.Sqrt(n*h/w))):1;
                    rows=Math.Min(rows,n);
                    int cols=(n+rows-1)/rows;
                    double dx=w/cols,dy=h/rows;
                    for(int i=0;i<n;i++){
                        bool dot=p.Kind=="dots";
                        double bh=dot?Math.Min(dx,dy)*.74:Math.Min(h,p.Weight),bw=dot?bh:dx*(n==1?1:.8);
                        var cell=new Rect(x+(i%cols+.5)*dx-bw/2,y+(i/cols+.5)*dy-bh/2,bw,bh);
                        double round=dot||n==1?bh/2:Math.Min(bw,bh)*.2;
                        dc.DrawRoundedRectangle(rail,null,cell,round,round);
                        double fill=Bound(f*n-i,0,1);
                        if(fill<=0)continue;
                        dc.PushClip(new RectangleGeometry(new Rect(cell.X,cell.Y,bw*fill,bh)));
                        dc.DrawRoundedRectangle(ink,null,cell,round,round);dc.Pop();
                    }
                }
                if(p.Arc&&p.CenterValue){
                    bool half=p.Angle==180&&p.Start==180;
                    Rect middle=half?new Rect(x+.22*w,y+.36*h,w*.56,h*.53):new Rect(x+w*.21,y+h*.34,w*.58,h*.32);
                    Caption(dc,p,middle,missing?"—":p.Data.Show(Source),B(White),Math.Min(half?h*.42:min*.24,38));
                }else if(missing)Caption(dc,p,b,"—",B(White),12);
            }
            protected override void OnRender(DrawingContext dc){
                var d=Model;
                double w=ActualWidth,h=ActualHeight;
                if(w<=0||h<=0)return;
                double k=Math.Min(w/d.W,h/d.H);
                dc.PushTransform(new TranslateTransform((w-k*d.W)/2,(h-k*d.H)/2));
                dc.PushTransform(new ScaleTransform(k,k));
                foreach(var p in d.Items){
                    Rect a=p.Area;
                    var box=new Rect(a.X*d.W/1000,a.Y*d.H/1000,a.Width*d.W/1000,a.Height*d.H/1000);
                    dc.PushClip(new RectangleGeometry(box));Paint(dc,p,box);dc.Pop();
                }
                dc.Pop();dc.Pop();
            }
        }
    }
}
