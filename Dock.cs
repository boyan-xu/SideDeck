using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

partial class Probe {
    partial class Studio {
        double BlockScale {get{return model.Block/112.0;}}
        double tileScale;
        Rect dock;
        TextBox blockInput;
        Border outline;

        int sourceKey;
        bool moveAcross;
        void UpdateCapacity(){
            var existing=model.All.SelectMany(z=>z.Cells.Values).ToList();
            cols=Math.Max(3,(int)((width-100)/(Pitch*BlockScale)));
            rows=Math.Max(2,(int)((height-130)/(Pitch*BlockScale)));
            // Keep saved positions and let the viewport fit oversize layouts.
            if(existing.Count>0){
                cols=Math.Max(cols,existing.Max(c=>c.X+c.W));
                rows=Math.Max(rows,existing.Max(c=>c.Y+c.H));
            }
            cols=Math.Max(cols,model.All.Max(q=>q.Across));rows=Math.Max(rows,model.All.Max(q=>q.Down));
            rows=Math.Max(rows,(model.All.Max(z=>z.Items.Count)+cols-1)/cols);
        }
        void CommitSize(){
            if(blockInput==null)return;
            int n;
            if(!int.TryParse(blockInput.Text,out n))n=model.Block;
            n=Limit(n,64,160);blockInput.Text=n.ToString();
            if(n==model.Block)return;
            model.Block=n;UpdateCapacity();Dirty();
            DrawCards();
        }
        FrameworkElement SizeSelector(){
            var field=Size(new TextBox{Text=model.Block.ToString(),FontSize=14,Foreground=Brushes.White,CaretBrush=Brushes.White,
                Background=Brushes.Transparent,BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Center,
                VerticalContentAlignment=VerticalAlignment.Center,ToolTip="单格边长 · 64 至 160，按 Enter 应用"},40,30);
            blockInput=field;
            field.LostKeyboardFocus+=(o,e)=>{if(blockInput==field)CommitSize();};
            field.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){CommitSize();field.SelectAll();e.Handled=true;}};
            Action<int> step=d=>{CommitSize();field.Text=(model.Block+d).ToString();CommitSize();};
            return Box(Row(M(T("一格",12,Muted),9,0,6),Circle(0xe738,()=>step(-4),"缩小 4",24),field,
                M(T("px",11,Muted),0,0,5),M(Circle(0xe710,()=>step(4),"放大 4",24),0,0,3)),"#44000000",16);
        }
        struct DockBounds {
            public double Scale,X,Y;
            public Rect Frame;
        }
        static double Bound(double v,double lo,double hi){return Math.Max(lo,Math.Min(hi,v));}
        DockBounds BoundsFor(Zone z,IEnumerable<Cell> positions){
            var values=positions.ToList();
            if(values.Count==0)values.Add(new Cell(0,0,1));
            int x0=values.Min(q=>q.X),y0=values.Min(q=>q.Y);
            double rawW=(values.Max(q=>q.X+q.W)-x0)*Pitch-Gap;
            double rawH=(values.Max(q=>q.Y+q.H)-y0)*Pitch-Gap;
            double inset=Math.Max(38,z.Depth/scale+24);
            double sc=Math.Min(BlockScale,Math.Min((width-inset-40)/rawW,(height-inset-80)/rawH));
            double w=rawW*sc,h=rawH*sc;
            double t=(z.Start+z.Length*.5)/100;
            double x=z.Side==0?inset:z.Side==2?width-inset-w:Bound(screenW*t-w/2,32,width-w-32);
            double y=z.Side==1?inset:z.Side==3?height-inset-h:Bound(screenH*t-h/2,42,height-h-42);
            return new DockBounds{Scale=sc,X=x-x0*Pitch*sc,Y=y-y0*Pitch*sc,Frame=new Rect(x,y,w,h)};
        }
        void LocateDock(){
            baseline=Local(current);gridW=SpanX(current,baseline);gridH=SpanY(current,baseline);
            var b=BoundsFor(current,new[]{new Cell(0,0,0),new Cell(gridW-1,gridH-1,0)});
            tileScale=b.Scale;unit=Pitch*tileScale;ox=b.X;oy=b.Y;dock=b.Frame;
            if(outline!=null)desk.Children.Remove(outline);
            var name=Sides[current.Side]+" "+current.Id+(current.Enabled?"":" · 已停用");
            var label=T(current.Items.Count==0?"＋ 拖入"+name:null,13,"#CEE7FF",true);
            label.TextAlignment=TextAlignment.Center;
            outline=Size(Box(label,"#421C3349",23,0,"#8C99D3FF"),dock.Width+28,dock.Height+28);
            outline.IsHitTestVisible=false;
            Canvas.SetLeft(outline,dock.X-14);Canvas.SetTop(outline,dock.Y-14);
            desk.Children.Insert(desk.Children.IndexOf(board),outline);DrawGuides();
        }
        void MoveBoard(){
            for(int i=0;i<current.Items.Count;i++){
                var c=baseline[current.Items[i]];var item=(FrameworkElement)board.Children[i];
                item.LayoutTransform=new ScaleTransform(tileScale,tileScale);
                Canvas.SetLeft(item,ox+c.X*unit);Canvas.SetTop(item,oy+c.Y*unit);
            }
        }
        bool InsideDock(Point p){
            var targetBox=dock;
            targetBox.Inflate(32,32);
            if(targetBox.Contains(p))return true;
            double along=current.Side%2==0?p.Y:p.X;
            double start=current.Side%2==0?dock.Y:dock.X;
            double end=current.Side%2==0?dock.Bottom:dock.Right;
            return Distance(p,current.Side)<current.Depth/scale+40 && along>=start-24&&along<=end+24;
        }
        void CheckDock(Zone orig,Zone z){
            int count=z.Items.Count;
            var one=new Zone();one.Cells[1]=new Cell(5,2,0);
            Require(SpanX(one,Local(one))==1 && SpanY(one,Local(one))==1,"automatic tight bounds");
            var run=Enumerable.Range(0,4).ToDictionary(i=>i,i=>new Cell(i,0,0));
            var shifted=Flow(run,3,new Cell(0,0,0),4,1);
            Require(shifted[0].X==1&&shifted[2].X==3&&run[0].X==0,"icon shift");
            var mixed=Flow(run,9,new Cell(1,0,2),4,3);
            Require(mixed.Count==5&&mixed[9].X==1&&mixed.All(k=>!mixed.Any(t=>k.Key!=t.Key&&t.Value.Touches(k.Value))),"pin wide tile");
            Require(Flow(run,9,new Cell(1,0,0),4,1)==null,"full stays intact");
            Preset(4,3);Require(gridW==4&&gridH==3,"explicit grid");
            editor.UpdateLayout();
            var from=baseline[10];var to=baseline[11];
            prior=z;sourceKey=10;fromTray=false;ghost=null;
            origin=new Point(ox+(from.X+.42)*unit,oy+(from.Y+.42)*unit);
            PreviewDrop(new Point(ox+(to.X+.58)*unit,oy+(to.Y+.50)*unit));
            var image=(System.Windows.Media.Imaging.BitmapSource)((Image)ghost.Child).Source;
            byte[] pix=new byte[image.PixelWidth*image.PixelHeight*4];image.CopyPixels(pix,image.PixelWidth*4,0);
            Require(target!=null&&pix.Any(v=>v>160)&&proposal[11].X!=to.X,"actual lift and move");
            tray.Visibility=Visibility.Hidden;editor.UpdateLayout();ExportView(editor,"Widget-Drag.png");
            BuildEditor();
            prior=z;sourceKey=10;fromTray=true;librarySize=0;
            PreviewDrop(new Point(ox+3.5*unit,oy+2.5*unit));
            Require(target!=null&&target.X==3&&target.Y==2&&z.Items.Count==count,"direct fourth column");
            Require(Math.Abs(Canvas.GetLeft(ghost)+ghost.Width*.5-ox-3.5*unit)<1,"finger tracking");
            librarySize=-1;Preset(0,0);Require(current.Across==0,"auto reset");
            Report("CHECK auto 1x1, 4x3 direct drop, tracking, reflow, full grid, mixed sizes OK");
            foreach(var n in new[]{64,88,112,160}){
                blockInput.Text=n.ToString();CommitSize();
                Require(model.Block==n&&Math.Abs(unit*112/Pitch-n)<.01,"block size");
            }
            blockInput.Text="88";CommitSize();
            foreach(int side in new[]{0,1,2,3}){
                model.Place(z,side,4,20,false);
                LocateDock();MoveBoard();
                double d=side==0?dock.Left:side==1?dock.Top:side==2?width-dock.Right:height-dock.Bottom;
                Require(d>=0&&d<=90,"dock attached");
                BuildPanel();PlaceSlide(.5);
                Require(Math.Abs(Fraction()-.5)<.01&&Math.Sign((double)slide.GetValue(Offset))==(side<2?-1:1),"four edge motion");
            }
            model.Place(z,0,12,48,false);BuildEditor();
            prior=z;fromTray=true;sourceKey=10;
            PreviewDrop(new Point(width*.5,height*.5));
            Require(target==null&&current==z,"center rejected");
            PreviewDrop(new Point(1,height*.32));
            Require(target!=null&&widgetId==110&&current==z,"side target");
            PreviewDrop(new Point(width-1,height*.5));
            Require(current==orig&&target!=null&&z.Items.Count==count,"cross zone preview");
            model.Selected=z;BuildEditor();
            var fresh=new Zone{Id=3,Side=3,Start=35,Length=30};
            model.All.Add(fresh);
            prior=z;sourceKey=10;fromTray=false;
            PreviewDrop(new Point(width*.5,height-2));CommitDrop();
            Require(current==fresh&&fresh.Items.Contains(10)&&!z.Items.Contains(10),"move to another edge");
            prior=fresh;sourceKey=10;fromTray=false;
            PreviewDrop(new Point(2,height*.30));CommitDrop();
            Require(current==z&&z.Items.Contains(10)&&fresh.Items.Count==0,"move back");
            model.All.Remove(fresh);
            z.Cells[10]=new Cell(2,0,0);
            model.Selected=orig;BuildEditor();
            Report("CHECK block 64-160, persistence, four anchors and slide signs, center rejected, edge preview OK");
        }
    }
}
