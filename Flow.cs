using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;

partial class Probe {
    // Keep the destination fixed. Slide single-cell runs into the next gap.
    // For mixed sizes relocate only colliding tiles, largest first.
    static Dictionary<int,Cell> Flow(Dictionary<int,Cell> original,int id,Cell goal,int w,int h){
        if(goal.X<0||goal.Y<0||goal.X+goal.W>w||goal.Y+goal.H>h)return null;
        var result=new Dictionary<int,Cell>(original);
        Cell old;result.TryGetValue(id,out old);result.Remove(id);
        var displaced=result.Where(k=>k.Value.Touches(goal)).OrderByDescending(k=>k.Value.Size).ThenBy(k=>k.Value.Y*w+k.Value.X).ToList();
        if(goal.Size==0&&displaced.Count==1&&displaced[0].Value.Size==0){
            int start=goal.Y*w+goal.X,sign=old!=null&&old.Y*w+old.X<start?-1:1;
            foreach(int step in new[]{sign,-sign}){
                var chain=new List<int>();
                for(int j=start;j>=0&&j<w*h;j+=step){
                    var pos=new Cell(j%w,j/w,0);
                    var occ=result.FirstOrDefault(q=>q.Value.Touches(pos));
                    if(occ.Value==null){
                        for(int i=0;i<chain.Count;i++){
                            int n=start+(i+1)*step;
                            result[chain[i]]=new Cell(n%w,n/w,0);
                        }
                        result[id]=goal;return result;
                    }
                    if(occ.Value.Size!=0)break;
                    chain.Add(occ.Key);
                }
            }
        }
        foreach(var d in displaced)result.Remove(d.Key);
        result[id]=goal;
        foreach(var d in displaced){
            Cell free=NearestFree(result,d.Value,w,h);
            if(free==null)return Pack(original.Where(q=>q.Key!=id),w,h,id,goal);
            result[d.Key]=free;
        }
        return result;
    }
    static Cell NearestFree(Dictionary<int,Cell> used,Cell wanted,int w,int h,bool rowFirst=false){
        Cell best=null;int min=int.MaxValue;
        for(int j=0;j<=h-wanted.H;j++)for(int i=0;i<=w-wanted.W;i++){
            int dx=i-wanted.X,dy=j-wanted.Y,dist=dx*dx+dy*dy;
            if(dist>=min)continue;
            var c=new Cell(i,j,wanted.Size);
            if(used.Values.Any(c.Touches))continue;
            best=c;min=dist;
            if(rowFirst||min==0)return best;
        }
        return best;
    }
    static Dictionary<int,Cell> Pack(IEnumerable<KeyValuePair<int,Cell>> cells,int w,int h,int pin=-1,Cell fixedCell=null){
        var result=new Dictionary<int,Cell>();
        if(pin>=0)result[pin]=fixedCell;
        foreach(var pair in cells.OrderByDescending(q=>q.Value.Size).ThenBy(q=>q.Value.Y).ThenBy(q=>q.Value.X)){
            Cell c=NearestFree(result,new Cell(0,0,pair.Value.Size),w,h,true);
            if(c==null)return null;
            result.Add(pair.Key,c);
        }
        return result;
    }
    partial class Studio {
        int gridW,gridH;
        Dictionary<int,Cell> baseline,proposal;
        Border landing;
        Canvas guides;
        double grabX,grabY;
        int previewX,previewY,previewId;
        Zone previewZone;
        static Dictionary<int,Cell> Local(Zone z){
            int x=z.Across>0||z.Cells.Count==0?0:z.Cells.Values.Min(c=>c.X);
            int y=z.Down>0||z.Cells.Count==0?0:z.Cells.Values.Min(c=>c.Y);
            return z.Cells.ToDictionary(k=>k.Key,k=>new Cell(k.Value.X-x,k.Value.Y-y,k.Value.Size));
        }
        static int SpanX(Zone z,Dictionary<int,Cell> data){return Math.Max(Math.Max(z.Across,1),data.Values.Select(c=>c.X+c.W).DefaultIfEmpty().Max());}
        static int SpanY(Zone z,Dictionary<int,Cell> data){return Math.Max(Math.Max(z.Down,1),data.Values.Select(c=>c.Y+c.H).DefaultIfEmpty().Max());}
        void Preset(int w,int h){
            if(w==0){RememberLayout(current);current.Across=current.Down=0;current.Cells=Local(current);Changed();return;}
            var plan=Pack(current.Cells,w,h);
            if(plan==null){Status("现有组件放不下，请选更大的网格");return;}
            RememberLayout(current);current.Across=w;current.Down=h;current.Cells=plan;
            UpdateCapacity();Changed();
        }
        void ShowPresets(){
            if(presetMenu!=null&&desk.Children.Contains(presetMenu)){desk.Children.Remove(presetMenu);return;}
            var hint=T("选择列 × 行，自动排列现有组件",12,White,true);
            var choices=Size(new System.Windows.Controls.Primitives.UniformGrid{Columns=10,Rows=8},270,216);
            for(int r=1;r<=8;r++)for(int n=1;n<=10;n++){
                int w=n,h=r;
                var tile=M(Box(null,"#2AFFFFFF",5),2,2,2,2);
                tile.Cursor=Cursors.Hand;
                tile.MouseEnter+=(o,e)=>{
                    bool fits=Pack(current.Cells,w,h)!=null;
                    hint.Text=w+" 列 × "+h+" 行"+(fits?"   ·   点按应用":"   ·   现有组件放不下");
                    int i=0;
                    foreach(Border cell in choices.Children){
                        cell.Background=B(i%10<w&&i/10<h?(fits?"#1685F6":"#955654"):"#2AFFFFFF");i++;
                    }
                };
                Tap(tile,()=>Preset(w,h));choices.Children.Add(tile);
            }
            var menu=GlassBar(Col(M(hint,3,0,0,9),choices,M(Button(T("自动贴合内容",13),()=>Preset(0,0),268,29),0,9)),13,21);
            menu.LayoutTransform=new ScaleTransform(zoom,zoom);
            CenterTop(desk,menu,current.Side==1?height-420*zoom:95*zoom);
            menu.MouseLeftButtonDown+=(o,e)=>e.Handled=true;
            presetMenu=menu;
        }
        // The larger working surface exists only during a drag. It does not
        // move the contents or reserve any empty cells in an automatic layout.
        void ExpandForDrag(){
            if(current.Across>0)return;
            int l=Math.Min(5,Math.Max(0,(int)((ox-10)/unit)));
            int t=Math.Min(4,Math.Max(0,(int)((oy-10)/unit)));
            int r=Math.Min(5,Math.Max(0,(int)((width-dock.Right-10)/unit)));
            int b=Math.Min(4,Math.Max(0,(int)((height-dock.Bottom-10)/unit)));
            if(current.Side%2==0){
                if(current.Side==0)l=0;else r=0;
                int limit=Math.Max(0,(int)((width*.46-dock.Width-42)/unit));
                l=Math.Min(l,limit);r=Math.Min(r,limit);
            }else{
                if(current.Side==1)t=0;else b=0;
                int limit=Math.Max(0,(int)((height*.46-dock.Height-42)/unit));
                t=Math.Min(t,limit);b=Math.Min(b,limit);
            }
            if(gridW==1&&l+r==0){if(current.Side==2)l++;else r++;}
            if(gridH==1&&t+b==0){if(current.Side==3)t++;else b++;}
            foreach(var c in baseline.Values){c.X+=l;c.Y+=t;}
            ox-=unit*l;oy-=unit*t;gridW+=l+r;gridH+=t+b;
            dock=new Rect(ox,oy,gridW*unit-Gap*tileScale,gridH*unit-Gap*tileScale);
            Size(outline,dock.Width+28,dock.Height+28);outline.Child=null;
            Canvas.SetLeft(outline,ox-14);Canvas.SetTop(outline,oy-14);
            DrawGuides();
        }
        Border presetMenu;
        void DrawGuides(){
            if(guides!=null)desk.Children.Remove(guides);
            guides=new Canvas{IsHitTestVisible=false};
            for(int y=0;y<gridH;y++)for(int x=0;x<gridW;x++){
                var cell=Size(Box(null,"#0CFFFFFF",16*tileScale,0,"#32BEE1FF"),unit-Gap*tileScale,unit-Gap*tileScale);
                At(guides,cell,ox+x*unit,oy+y*unit);
            }
            desk.Children.Insert(desk.Children.IndexOf(board),guides);
        }
        void StartLift(){
            int kind=Kind(sourceKey);
            Cell c=fromTray?new Cell(0,0,LibrarySize(kind)):baseline[sourceKey];
            double w=c.W*unit-Gap*tileScale,h=c.H*unit-Gap*tileScale;
            grabX=fromTray?.5:Bound((origin.X-ox-c.X*unit)/w,0,1);
            grabY=fromTray?.5:Bound((origin.Y-oy-c.Y*unit)/h,0,1);
            ImageSource image;
            if(fromTray)image=Picture(kind,c.Size);
            else{
                var item=(Canvas)board.Children[current.Items.IndexOf(sourceKey)];
                var card=(FrameworkElement)((Border)item.Children[0]).Child;
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)card.Width,(int)card.Height,96,96,PixelFormats.Pbgra32);
                bitmap.Render(card);bitmap.Freeze();image=bitmap;
            }
            ghost=Size(Box(new Image{Source=image},"Transparent",0),w,h);
            ghost.IsHitTestVisible=false;ghost.Opacity=.96;Shadow(ghost,26);
            var scaleUp=new ScaleTransform();
            ghost.RenderTransformOrigin=new Point(grabX,grabY);ghost.RenderTransform=scaleUp;
            foreach(var dp in new[]{ScaleTransform.ScaleXProperty,ScaleTransform.ScaleYProperty})
                scaleUp.BeginAnimation(dp,new DoubleAnimation(.96,1.055,TimeSpan.FromMilliseconds(135)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
            Panel.SetZIndex(ghost,100);desk.Children.Add(ghost);
            landing=Box(null,"#453C9FFF",17,0,"#D592D2FF");landing.IsHitTestVisible=false;
            Panel.SetZIndex(landing,50);desk.Children.Add(landing);
            previewZone=null;ExpandForDrag();
        }
        static void Glide(FrameworkElement item,double x,double y){
            var t=item.RenderTransform as TranslateTransform;
            double dx=Canvas.GetLeft(item)-x+(t==null?0:t.X),dy=Canvas.GetTop(item)-y+(t==null?0:t.Y);
            Canvas.SetLeft(item,x);Canvas.SetTop(item,y);
            if(Math.Abs(dx)+Math.Abs(dy)<.01)return;
            t=new TranslateTransform();item.RenderTransform=t;
            Func<double,DoubleAnimation> ease=d=>new DoubleAnimation(d,0,TimeSpan.FromMilliseconds(165)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
            t.BeginAnimation(TranslateTransform.XProperty,ease(dx));t.BeginAnimation(TranslateTransform.YProperty,ease(dy));
        }
        void ShowPlan(){
            for(int i=0;i<current.Items.Count;i++){
                int id=current.Items[i];
                var item=(FrameworkElement)board.Children[i];
                item.Opacity=id==widgetId&&(!fromTray||target!=null)?0:1;
                var c=(proposal??baseline)[id];
                Glide(item,ox+c.X*unit,oy+c.Y*unit);
            }
            landing.Visibility=target==null?Visibility.Hidden:Visibility.Visible;
            if(target!=null){
                Size(landing,target.W*unit-Gap*tileScale,target.H*unit-Gap*tileScale);
                Canvas.SetLeft(landing,ox+target.X*unit);Canvas.SetTop(landing,oy+target.Y*unit);
            }
        }
        void PreviewDrop(Point p){
            if(ghost==null||!desk.Children.Contains(ghost))StartLift();
            Canvas.SetLeft(ghost,p.X-ghost.Width*grabX);Canvas.SetTop(ghost,p.Y-ghost.Height*grabY);
            var hit=EdgeAt(p);
            if(hit!=null&&hit!=current){
                model.Selected=hit;DrawCards();DrawBar();DrawRim();previewZone=null;ExpandForDrag();
            }
            moveAcross=prior!=current&&!fromTray;
            int kind=Kind(sourceKey);
            widgetId=(moveAcross||fromTray)&&kind>=6?FreeId(current,kind):sourceKey;
            bool allowed=(hit!=null||InsideDock(p))&&!(moveAcross&&current.Items.Contains(widgetId))&&
                (current.Items.Contains(widgetId)||current.Items.Count<256);
            int format=fromTray?LibrarySize(kind):prior.Cells[sourceKey].Size;
            var goal=new Cell(0,0,format);
            double gx=(p.X-ox-grabX*(goal.W*unit-Gap*tileScale))/unit;
            double gy=(p.Y-oy-grabY*(goal.H*unit-Gap*tileScale))/unit;
            int x=Limit((int)Math.Round(gx),0,gridW-goal.W),y=Limit((int)Math.Round(gy),0,gridH-goal.H);
            if(previewZone==current&&previewId==widgetId&&allowed&&target!=null){
                if(Math.Abs(gx-previewX)<.59)x=previewX;
                if(Math.Abs(gy-previewY)<.59)y=previewY;
                if(x==previewX&&y==previewY)return;
            }
            previewZone=current;previewId=widgetId;previewX=x;previewY=y;
            goal.X=x;goal.Y=y;proposal=null;
            // Try the occupied rectangle before the temporary margin. A short
            // reorder should not wrap the last icon into a distant empty column.
            if(allowed&&current.Across==0&&baseline.Count>0){
                int left=baseline.Values.Min(c=>c.X),top=baseline.Values.Min(c=>c.Y);
                int w=baseline.Values.Max(c=>c.X+c.W)-left,h=baseline.Values.Max(c=>c.Y+c.H)-top;
                if(x>=left&&y>=top&&x+goal.W<=left+w&&y+goal.H<=top+h){
                    proposal=Flow(Local(current),widgetId,new Cell(x-left,y-top,format),w,h);
                    if(proposal!=null)foreach(var cell in proposal.Values){cell.X+=left;cell.Y+=top;}
                }
            }
            if(allowed&&proposal==null)proposal=Flow(baseline,widgetId,goal,gridW,gridH);

            target=proposal==null?null:goal;
            ShowPlan();
            outline.BorderBrush=B(target==null?"#7399D3FF":"#BD62B8FF");
            edgeInfo.Text=target==null?(allowed?"空间不足，请选择更大的网格":"拖到边缘网格   ·   松开取消"):
                Sides[current.Side]+" "+current.Id+"   ·   第 "+(x+1)+" 列，第 "+(y+1)+" 行   ·   Esc 取消";
        }
        void CommitDrop(){
            if(target==null||proposal==null){model.Selected=prior;BuildEditor();Status("未放置，已保留原布局");return;}
            var positions=new Dictionary<int,Point>();
            for(int i=0;i<current.Items.Count;i++){
                var item=(FrameworkElement)board.Children[i];
                var shift=item.RenderTransform as TranslateTransform;
                positions[current.Items[i]]=new Point(Canvas.GetLeft(item)+(shift==null?0:shift.X),Canvas.GetTop(item)+(shift==null?0:shift.Y));
            }
            positions[widgetId]=new Point(Canvas.GetLeft(ghost),Canvas.GetTop(ghost));
            RememberLayout(prior,current);
            if(moveAcross){prior.Items.Remove(sourceKey);prior.Cells.Remove(sourceKey);}
            if(!current.Items.Contains(widgetId))current.Items.Add(widgetId);
            current.Cells=proposal;if(current.Across==0)current.Cells=Local(current);
            UpdateCapacity();Changed();Status("已放置 "+Label(Kind(widgetId))+"  ·  Ctrl + Z 撤销");
            for(int i=0;i<current.Items.Count;i++){
                var item=(FrameworkElement)board.Children[i];
                Point start=positions[current.Items[i]];
                double x=Canvas.GetLeft(item),y=Canvas.GetTop(item);
                Canvas.SetLeft(item,start.X);Canvas.SetTop(item,start.Y);Glide(item,x,y);
            }
        }
    }
}