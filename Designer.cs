using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Probe {
    partial class Studio {
        Designer designer;
        int PreferredSize(int id){
            Recipe r;
            return recipes.TryGetValue(id,out r)&&r.Board!=null?r.Board.Size:DefaultSize(id);
        }
        static bool IsCodeSearch(string text){return new[]{"代码","写代码","code","xml"}.Contains(text.Trim().ToLowerInvariant());}
        void SearchAuthor(string text){if(IsCodeSearch(text))OpenCode(0);else OpenAuthor(0);}
        void OpenAuthor(int id){
            if(authorLayer!=null||dragging)return;
            if(id!=0&&recipes[id].Board==null){OpenCode(id);return;}
            authorId=id;discard=false;
            var design=id==0?new Design{Size=Math.Max(0,librarySize)}:recipes[id].Board.Copy();
            original=design.Source();
            designer=new Designer(this,design);
            authorBox=designer.Build();
            double k=Math.Min(1,Math.Min((width-34)/1140,(height-34)/746));
            authorBox.LayoutTransform=new ScaleTransform(k,k);
            var layer=Size(new Grid(),width,height);
            authorBox.HorizontalAlignment=HorizontalAlignment.Center;authorBox.VerticalAlignment=VerticalAlignment.Center;
            layer.Children.Add(authorBox);authorLayer=Box(layer,"#BE050811",0);
            toolbar.IsEnabled=tray.IsEnabled=board.IsEnabled=rim.IsEnabled=false;
            Panel.SetZIndex(authorLayer,5000);At(desk,authorLayer,0,0);
            authorLayer.Focusable=true;authorLayer.Focus();Reveal(authorBox,13);
        }

        sealed partial class Designer {
            const string Teal="#76E7C5",Dim="#A2AEC3",Pad="#191F2B",DarkInk="#0C141F";
            readonly Studio host,examples=new Studio(104);
            Design doc;
            Datum field=DataFields["cpu"];
            List<Part> picked=new List<Part>();
            readonly List<Design> undo=new List<Design>(),redo=new List<Design>();
            readonly StackPanel sources=Col(),props=Col(),layers=Col(),templates=Row(),sizes=Row();
            readonly Grid stage=Size(new Grid(),530,406);
            readonly Canvas surface=new Canvas{Background=Brushes.Transparent,ClipToBounds=false};
            readonly Art art=new Art{Editing=true};
            readonly TextBlock heading=T("",13,Teal,true),counter=T("",12,Dim);
            readonly TextBox name=Input("",24,194);
            readonly Border card=Box(null,DarkInk,30);
            readonly Border previewToggle,undoButton,redoButton;
            bool clean,syncing;
            string fold="",editKey="";
            readonly HashSet<string> closed=new HashSet<string>();
            ScrollViewer layerScroll,propScroll;
            public Designer(Studio s,Design d){
                host=s;doc=d;art.Source=examples;
                if(d.Items.Count>0){
                    var p=d.Items.Last();picked.Add(p);
                    if(p.Data!=null)field=p.Data;
                }
                foreach(var g in DataFields.Values.Select(x=>x.Group).Distinct())
                    if(g!=field.Group&&g!="处理器  CPU"&&g!="显卡  GPU"&&g!="ChatGPT / Codex")closed.Add(g);
                undoButton=Tool(0xe7a7,"撤销",()=>History(false));
                redoButton=Tool(0xe7a6,"重做",()=>History(true));
                previewToggle=Tool(0xe890,"预览 / 继续设计",TogglePreview);
            }
            static Border Tool(int glyph,string tip,Action run){
                return Button(Icon(glyph,15),run,33,31,"#24FFFFFF",9,tip);
            }
            static TextBox Input(string value,int max,double width){
                return Size(new TextBox{Text=value,MaxLength=max,FontSize=14,FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI"),
                    Foreground=B(White),CaretBrush=Brushes.White,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(9,1,6,1),
                    Background=B(DarkInk),BorderThickness=new Thickness(0),SelectionBrush=B("#387B9B")},width,30);
            }
            static Border LabelButton(string text,Action run,double width,bool on=false,string tip=null){
                return Button(T(text,12,on?Teal:White,true),run,width,28,on?"#27514E":"#26303F",8,tip);
            }
            public sealed class SideTrack:Track {
                public SideTrack(){
                    IsDirectionReversed=true;
                    Orientation=Orientation.Vertical;
                    var skin=new FrameworkElementFactory(typeof(Border));
                    skin.SetValue(Border.BackgroundProperty,B("#485768"));
                    skin.SetValue(Border.CornerRadiusProperty,new CornerRadius(3));
                    Thumb=new Thumb{Template=new ControlTemplate(typeof(Thumb)){VisualTree=skin}};
                }
            }
            static ScrollViewer Scroller(UIElement child,double w,double h){
                var view=Size(Scroll(child),w,h);
                view.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
                var track=new FrameworkElementFactory(typeof(SideTrack),"PART_Track");
                var style=new Style(typeof(ScrollBar));
                style.Setters.Add(new Setter(FrameworkElement.WidthProperty,6.0));
                style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(ScrollBar)){VisualTree=track}));
                view.Resources.Add(typeof(ScrollBar),style);
                return view;
            }
            public Border Build(){
                host.feedback=Size(T("",12,Dim),750,29);
                host.saveButton=Button(T("保存到组件库",14,DarkInk,true),host.CommitAuthor,137,36,Teal,11);
                var title=Row(Box(Icon(0xe790,19,Teal),"#203F40",11,9),M(T("设计小组件",20,White,true),11),
                    M(T("名称",12,Dim),27,0,8),Box(name,DarkInk,9,2,Line));
                var tools=Row(undoButton,M(redoButton,6),M(previewToggle,6),M(Size(Box(null,Line,0),1,22),14,0,14),sizes);
                if(host.authorId==0)tools.Children.Add(M(LabelButton("代码",ToCode,56,false,"切换到独立 XML 编辑器"),12));
                var header=Size(Ends(title,tools),1090,43);
                name.TextChanged+=(o,e)=>{if(!syncing){Remember("name");doc.Name=name.Text;Changed();}};
                name.LostKeyboardFocus+=(o,e)=>editKey="";
                var left=Size(Col(Ends(T("数据源",15,White,true),T("示例值",11,Dim)),M(T("点击选用 · 拖入图层绑定",12,Dim),0,4),
                    M(Scroller(sources,218,500),0,12)),218,554);
                var center=Col(stage,M(Ends(heading,T("单击添加  /  拖到画布",11,Dim)),8,16,8),M(templates,4,10));
                layerScroll=Scroller(layers,246,126);propScroll=Scroller(props,246,337);
                var right=Size(Col(T("外观与数据",15,White,true),M(propScroll,0,9),M(Size(Box(null,Line,0),240,1),0,13),
                    M(Ends(T("图层",14,White,true),counter),0,10),M(layerScroll,0,7)),246,554);
                var content=Row(Box(left,Pad,16,14),M(Size(center,530,552),15,0,15),Box(right,Pad,16,14));
                var footer=Size(Ends(host.feedback,Row(LabelButton("取消",host.CancelAuthor,67),M(host.saveButton,13))),1090,42);
                var frame=Box(Col(header,M(content,0,16,0,14),footer),"#101520",23,21,"#36FFFFFF");
                stage.Background=B("#0C111B");stage.Clip=Clip(530,406,17);
                var dots=new DrawingBrush(new GeometryDrawing(B("#28AFBEDA"),null,new EllipseGeometry(new Point(1,1),1,1))){
                    TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,18,18),Stretch=Stretch.None};
                stage.Children.Add(new Border{Background=dots});stage.Children.Add(card);stage.Children.Add(surface);
                surface.MouseLeftButtonDown+=StartTransform;
                frame.PreviewMouseMove+=Move;frame.PreviewMouseLeftButtonUp+=Finish;
                frame.LostMouseCapture+=(o,e)=>{if(gesture!=null&&!frame.IsMouseCaptured)Abort();};
                Refresh();return frame;
            }
            void ToCode(){
                if(doc.Source()!=host.original&&!host.discard){Warn("切换到代码会放弃当前草稿，再点一次继续");host.discard=true;return;}
                host.EndAuthor();host.OpenCode(0);
            }
            void TogglePreview(){clean=!clean;Refresh();}
            void Warn(string text){host.feedback.Text=text;host.feedback.Foreground=B("#FFBE91");}
            void Changed(){
                host.discard=false;host.feedback.Foreground=B(Dim);
                host.feedback.Text=clean?"预览中 · 硬件和额度为示例值，点击眼睛返回设计":
                    "拖动边角缩放 · 用图层旁的 ＋ 多选 · 保存后从「我的组件」拖到边缘区域";
                host.saveButton.IsEnabled=doc.Items.Count!=0&&!string.IsNullOrWhiteSpace(doc.Name);
                host.saveButton.Opacity=host.saveButton.IsEnabled?1:.42;
                undoButton.Opacity=undo.Count==0?.32:1;redoButton.Opacity=redo.Count==0?.32:1;
                art.InvalidateVisual();
            }
            public void Tick(){if(doc.Items.Any(p=>p.Data!=null&&p.Data.Label!=null))art.InvalidateVisual();}
            public bool Prepare(){
                try{
                    host.draft=Recipe.Parse(doc.Source());host.authorSize=doc.Size;return true;
                }catch(Exception error){Warn(error.Message);return false;}
            }
            public void Cancel(){
                if(gesture!=null){Abort();return;}
                if(clean){TogglePreview();return;}
                if(doc.Source()!=host.original&&!host.discard){
                    Warn("尚未保存，再点取消或按 Esc 放弃修改");host.discard=true;return;
                }
                host.EndAuthor();
            }
            public bool KeyDown(KeyEventArgs e){
                if(e.Key==Key.Escape){Cancel();return true;}
                if(gesture!=null)return true;
                if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S){host.CommitAuthor();return true;}
                if(Keyboard.FocusedElement is TextBox)return false;
                if(Keyboard.Modifiers==ModifierKeys.Control&&(e.Key==Key.Z||e.Key==Key.Y)){History(e.Key==Key.Y);return true;}
                if(e.Key==Key.Delete&&picked.Count>0&&!clean){Delete();return true;}
                return false;
            }
            void Remember(string coalesce=""){
                if(coalesce!=""&&coalesce==editKey)return;
                editKey=coalesce;
                undo.Add(doc.Copy());if(undo.Count>60)undo.RemoveAt(0);redo.Clear();
            }
            void History(bool forward){
                var a=forward?redo:undo;var b=forward?undo:redo;
                if(a.Count==0)return;
                editKey="";b.Add(doc);doc=a.Last();a.RemoveAt(a.Count-1);picked.Clear();clean=false;Refresh();
            }
            void Refresh(){
                syncing=true;name.Text=doc.Name;syncing=false;
                sizes.Children.Clear();
                for(int i=0;i<3;i++){
                    int f=i;
                    sizes.Children.Add(M(LabelButton(new[]{"1 × 1","2 × 1","2 × 2"}[i],()=>Resize(f),60,i==doc.Size),4));
                }
                double k=Math.Min(486/doc.W,366/doc.H);
                Size(surface,k*doc.W,k*doc.H);Size(card,surface.Width,surface.Height);
                card.Background=B(doc.Paper);card.CornerRadius=new CornerRadius(k*16);
                card.BorderThickness=new Thickness(1);card.BorderBrush=B("#46566C");
                art.Model=doc;art.Editing=!clean&&picked.Count==1;art.Selected=picked.Count==1?picked[0]:null;Size(art,surface.Width,surface.Height);art.Clip=Clip(surface.Width,surface.Height,k*16);
                previewToggle.Background=B(clean?"#31655D":"#24FFFFFF");
                SourceList();TemplateList();Repaint();Inspector();LayerList();Changed();
            }
            void Resize(int index){if(index==doc.Size)return;Remember();doc.Size=index;Refresh();}
            void SourceList(){
                sources.Children.Clear();
                foreach(var group in DataFields.Values.GroupBy(d=>d.Group)){
                    string g=group.Key;bool collapsed=closed.Contains(g);
                    var head=Size(Box(Ends(T(g,12,field.Group==g?Teal:White,true),Icon(collapsed?0xe70d:0xe70e,10,Dim)),"#212938",8,7),195,31);
                    Tap(head,()=>{if(!closed.Remove(g))closed.Add(g);SourceList();});sources.Children.Add(M(head,0,5));
                    if(collapsed)continue;
                    foreach(var d in group.Take(g=="逻辑处理器"?Environment.ProcessorCount:256)){
                        var data=d;
                        string sample=data.Show(examples);
                        var line=Ends(Size(T(data.Name,12,field==data?Teal:"#E2E7EF"),105,22),Size(T(sample,11,field==data?Teal:Dim),68,22));
                        ((TextBlock)line.Children[1]).TextAlignment=TextAlignment.Right;
                        var item=Size(Box(line,field==data?"#20403F":"Transparent",7,7),195,31);
                        item.ToolTip=data.Name+"  ·  "+sample+(data.Key=="latency"?"  ·  需在网络详情手动启用测量":"");
                        Wire(item,data,null);sources.Children.Add(item);
                    }
                }
            }
            void TemplateList(){
                heading.Text=field.Name+"  ·  可用样式";templates.Children.Clear();
                for(int i=0;i<Shapes.Length;i++){
                    string kind=Shapes[i];
                    if(!Supports(kind,field))continue;
                    var p=Create(kind,field);p.Area=new Rect(40,50,920,900);
                    p.Font=kind=="number"?40:38;p.Weight=kind=="line"?5:14;
                    if(kind=="text")p.Text="Aa";
                    var model=new Design{Size=1,Items=new List<Part>{p}};
                    var mini=Size(new Art{Model=model,Source=examples,IsHitTestVisible=false},48,30);
                    var label=T(ShapeNames[i],11,"#D2DBE7");label.TextAlignment=TextAlignment.Center;
                    var tile=Size(Box(Col(mini,M(label,0,6)),"#202938",10,2,Line),54,68);
                    tile.Child.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
                    tile.ToolTip="拖入或点击添加"+ShapeNames[i];
                    Wire(tile,null,kind);templates.Children.Add(M(tile,0,0,4));
                }
            }
            void Wire(Border b,Datum d,string kind){
                var bg=b.Background;b.Cursor=Cursors.Hand;
                b.MouseEnter+=(o,e)=>b.Background=B("#344358");b.MouseLeave+=(o,e)=>b.Background=bg;
                b.MouseLeftButtonDown+=(o,e)=>{
                    if(gesture!=null)return;e.Handled=true;
                    Begin(new Gesture{Data=d,Kind=kind},e);
                };
            }

            static Part Create(string kind,Datum d){
                var p=new Part{Kind=kind,Data=d};
                if(kind=="text"){p.Text=d.Key=="cpu"?"CPU":d.Key=="gpu"?"GPU":d.Name;p.Font=13;p.Data=null;p.Color=Palette[6];}
                if(kind=="number")p.Color=Palette[6];
                if(kind=="half"){p.Angle=180;p.Start=180;}
                if(kind=="ticks"){p.Start=135;p.Angle=270;p.Count=24;}
                if(kind=="dots")p.Count=50;
                if(kind=="line")p.Weight=2;
                return p;
            }
            Rect Position(Part p,Point at){
                double a=doc.W/doc.H;
                double w=p.IsText?(p.Kind=="text"?840:620):p.Arc?760:790;
                double h=p.IsText?240:p.Arc?p.Kind=="half"?420:760:p.Kind=="line"||p.Kind=="dots"?420:145;
                if(doc.Size==1)w/=a;
                if(doc.Size==2){w*=.74;h*=.74;}
                return new Rect(Math.Round(Bound(at.X-w/2,0,1000-w)),Math.Round(Bound(at.Y-h/2,0,1000-h)),Math.Round(w),Math.Round(h));
            }
            Part Hit(Point at,Datum data){
                // A ring has a hollow centre. Let the pointer reach an inner layer through it.
                Part fallback=null;
                for(int i=doc.Items.Count-1;i>=0;i--){
                    var p=doc.Items[i];
                    if(!p.Area.Contains(at)||data!=null&&!Supports(p.Kind,data))continue;
                    if(!p.Arc)return p;
                    var b=Display(p.Area);
                    double dx=at.X*surface.Width/1000-b.X-b.Width/2;
                    double dy=at.Y*surface.Height/1000-b.Y-b.Height/2;
                    if(fallback==null)fallback=p;
                    double scale=surface.Width/doc.W;
                    if(p.Angle==180&&p.Start==180)return p;
                    double r=Math.Min(b.Width,b.Height)/2;
                    double dist=Math.Sqrt(dx*dx+dy*dy);
                    if(dist<=r+4&&dist>=r-Math.Min(r*.64,p.Weight*scale)-5)return p;
                }
                return fallback;
            }
            void Insert(string kind,Point at){
                if(doc.Items.Count>=24){Warn("每张卡片最多 24 个图层");return;}
                Remember();var p=Create(kind,field);p.Area=Position(p,at);
                doc.Items.Add(p);picked.Clear();picked.Add(p);clean=false;Refresh();layerScroll.ScrollToTop();
            }
            void Bind(Datum data,Part target){
                if(!Supports(target.Kind,data)){Warn("请选择数值或文字，或换用百分比数据");return;}
                Remember();target.Data=data;field=data;picked.Clear();picked.Add(target);clean=false;Refresh();
            }
            void Select(Part p,bool toggle=false,bool single=false){
                if(!toggle)picked.Clear();
                if(p!=null){
                    bool remove=picked.Contains(p);
                    foreach(var other in doc.Items.Where(q=>q==p||!single&&p.Group!=""&&q.Parent==p.Parent)){
                        if(remove)picked.Remove(other);else if(!picked.Contains(other))picked.Add(other);
                    }
                    if(p.Data!=null)field=p.Data;
                }
                editKey="";clean=false;Refresh();
            }
            Rect Selection(){
                Rect r=Rect.Empty;foreach(var p in picked)r.Union(p.Area);return r;
            }
            Rect Display(Rect r){return new Rect(r.X*surface.Width/1000,r.Y*surface.Height/1000,r.Width*surface.Width/1000,r.Height*surface.Height/1000);}
            void Outline(Rect r,string color,double thickness){
                var rect=Display(r);var b=Size(Box(null,"Transparent",4,0,color),rect.Width,rect.Height);
                b.BorderThickness=new Thickness(thickness);b.IsHitTestVisible=false;At(surface,b,rect.X,rect.Y);
            }
            void Repaint(){
                surface.Children.Clear();At(surface,art,0,0);art.InvalidateVisual();
                if(clean)return;
                if(doc.Items.Count==0){
                    var info=Col(Icon(0xe710,25,Teal),M(T("拖入图形或数据",16,White,true),0,9),M(T("也可点击下方样式",12,Dim),0,4));
                    foreach(FrameworkElement el in info.Children)el.HorizontalAlignment=HorizontalAlignment.Center;
                    info.IsHitTestVisible=false;At(surface,Size(info,166,90),(surface.Width-166)/2,surface.Height/2-41);
                }
                surface.Cursor=picked.Count==0?Cursors.Arrow:Cursors.SizeAll;
                if(picked.Count==0)return;
                if(picked.Count>1)foreach(var p in picked)Outline(p.Area,"#9078C5F2",1);
                Rect r=Selection();Outline(r,Teal,1.4);var b=Display(r);
                for(int i=0;i<9;i++){
                    if(i==4)continue;
                    double x=b.X+(i%3)*b.Width/2,y=b.Y+(i/3)*b.Height/2;
                    var grip=Size(Box(Size(Box(null,White,3,0,"#246C64"),10,10),"Transparent",1),16,16);
                    grip.Tag=i;grip.Cursor=i==0||i==8?Cursors.SizeNWSE:i==2||i==6?Cursors.SizeNESW:i%3==1?Cursors.SizeNS:Cursors.SizeWE;
                    At(surface,grip,x-8,y-8);
                }

            }
            sealed class Gesture {
                public Datum Data;
                public string Kind;
                public int Handle=-1;
                public Rect Box;
                public Point Start,Pointer;
                public Rect[] Before;
                public bool Moved;
            }
            Gesture gesture;
            Point LocalPoint(MouseEventArgs e){
                Point pos=e.GetPosition(surface);return new Point(pos.X*1000/surface.Width,pos.Y*1000/surface.Height);
            }
            void Begin(Gesture g,MouseButtonEventArgs e){
                g.Start=LocalPoint(e);g.Pointer=e.GetPosition(host.authorBox);
                host.authorLayer.Focus();
                if(host.authorBox.CaptureMouse())gesture=g;
            }
            void StartTransform(object sender,MouseButtonEventArgs e){
                e.Handled=true;
                if(clean){TogglePreview();return;}
                if(gesture!=null)return;
                int handle=-1;
                for(DependencyObject hit=e.OriginalSource as DependencyObject;hit!=null&&hit!=surface;hit=VisualTreeHelper.GetParent(hit)){
                    FrameworkElement el=hit as FrameworkElement;if(el!=null&&el.Tag is int){handle=(int)el.Tag;break;}
                }
                if(handle<0){
                    Part p=Hit(LocalPoint(e),null);
                    if(p==null){Select(null);return;}
                    if(Keyboard.Modifiers==ModifierKeys.Control){Select(p,true);return;}
                    if(!picked.Contains(p)||e.ClickCount>1||p.Group!=""&&picked.Count==1)Select(p,false,e.ClickCount>1);
                }
                if(picked.Count>0)Begin(new Gesture{Handle=handle,Box=Selection(),Before=picked.Select(p=>p.Area).ToArray()},e);
            }
            static Rect TransformBox(Gesture g,Point at){
                Rect r=g.Box;
                double dx=Math.Round(at.X-g.Start.X),dy=Math.Round(at.Y-g.Start.Y);
                if(g.Handle<0){
                    double x=Bound(r.X+dx,0,1000-r.Width),y=Bound(r.Y+dy,0,1000-r.Height);
                    if(Math.Abs(x+r.Width/2-500)<9)x=(1000-r.Width)/2;
                    if(Math.Abs(y+r.Height/2-500)<9)y=(1000-r.Height)/2;
                    return new Rect(x,y,r.Width,r.Height);
                }
                double minW=Math.Min(r.Width,Math.Max(56,r.Width*22/g.Before.Min(v=>v.Width)));
                double minH=Math.Min(r.Height,Math.Max(56,r.Height*22/g.Before.Min(v=>v.Height)));
                double l=r.Left,t=r.Top,b=r.Bottom,right=r.Right;
                if(g.Handle%3==0)l=Bound(l+dx,0,right-minW);
                if(g.Handle%3==2)right=Bound(right+dx,l+minW,1000);
                if(g.Handle/3==0)t=Bound(t+dy,0,b-minH);
                if(g.Handle/3==2)b=Bound(b+dy,t+minH,1000);
                return new Rect(new Point(l,t),new Point(right,b));
            }
            void Apply(Gesture g,Point at){
                Rect next=TransformBox(g,at);
                for(int i=0;i<g.Before.Length;i++){
                    Rect r=g.Before[i];
                    Func<double,double> x=n=>Math.Round(next.X+(n-g.Box.X)*next.Width/g.Box.Width);
                    Func<double,double> y=n=>Math.Round(next.Y+(n-g.Box.Y)*next.Height/g.Box.Height);
                    picked[i].Area=new Rect(new Point(x(r.Left),y(r.Top)),new Point(x(r.Right),y(r.Bottom)));
                }
                Repaint();
            }
            void Move(object sender,MouseEventArgs e){
                var g=gesture;if(g==null)return;
                if(e.LeftButton!=MouseButtonState.Pressed){Abort();return;}
                if(!g.Moved&&(e.GetPosition(host.authorBox)-g.Pointer).Length<4)return;
                g.Moved=true;Point at=LocalPoint(e);
                if(g.Before!=null){Apply(g,at);return;}
                if(g.Data!=null){art.Editing=true;art.Selected=null;}
                Repaint();host.authorBox.Cursor=Cursors.Cross;
                if(!new Rect(0,0,1000,1000).Contains(at))return;
                var p=g.Data==null?null:Hit(at,g.Data);
                if(p!=null){Outline(p.Area,"#FFCB72",3);host.feedback.Text="松开绑定  ·  "+g.Data.Name+" → "+p.Title;}
                else if(g.Data!=null&&Hit(at,null)!=null){host.feedback.Text="此数据不适配该图形，请拖到留白处或文字上";}
                else{
                    var item=Create(g.Kind??"number",g.Data??field);
                    item.Area=Position(item,at);
                    var a=Size(new Art{Model=new Design{Size=doc.Size,Items=new List<Part>{item}},Source=examples,Editing=true,Opacity=.68},surface.Width,surface.Height);
                    a.IsHitTestVisible=false;At(surface,a,0,0);Outline(item.Area,Teal,1.5);
                    host.feedback.Text="松开添加  ·  "+item.Title;
                }
            }
            void Release(){
                gesture=null;host.authorBox.Cursor=null;
                art.Editing=!clean&&picked.Count==1;art.Selected=picked.Count==1?picked[0]:null;art.InvalidateVisual();
                if(host.authorBox.IsMouseCaptured)host.authorBox.ReleaseMouseCapture();
            }
            void Restore(Gesture g){for(int i=0;i<g.Before.Length;i++)picked[i].Area=g.Before[i];}
            void Abort(){
                var g=gesture;Release();if(g.Before!=null)Restore(g);Repaint();Changed();
            }
            void Finish(object sender,MouseButtonEventArgs e){
                var g=gesture;if(g==null)return;
                e.Handled=true;Point at=LocalPoint(e);Release();
                Complete(g,at);
            }
            void Complete(Gesture g,Point at){
                if(g.Before!=null){
                    if(g.Moved){Restore(g);Remember();Apply(g,at);Changed();}
                    return;
                }
                if(!g.Moved){
                    if(g.Data!=null){field=g.Data;SourceList();TemplateList();Inspector();Changed();host.feedback.Text="已选 "+field.Name+" · 拖入下方样式，或将数据直接拖到图层";}
                    else Insert(g.Kind,new Point(500,500));
                    return;
                }
                if(!new Rect(0,0,1000,1000).Contains(at)){Repaint();Changed();return;}
                if(g.Data!=null){
                    var p=Hit(at,g.Data);
                    if(p!=null){Bind(g.Data,p);return;}
                    if(Hit(at,null)!=null){Repaint();Warn("该图形不支持此数据，请拖到留白处或文字上");return;}
                    field=g.Data;
                }
                Insert(g.Kind??"number",at);
            }
            void Delete(){
                Remember();doc.Items.RemoveAll(p=>picked.Contains(p));picked.Clear();Refresh();
            }
            void Group(){
                if(picked.Count<2)return;
                if(picked.Any(p=>p.Group.Split('.').Length>=8)){Warn("最多嵌套 8 层组合");return;}
                var used=new HashSet<string>(doc.Items.SelectMany(p=>p.Group.Split('.')));
                string id=Enumerable.Range(1,1000).Select(i=>i.ToString()).First(i=>!used.Contains(i));
                Remember();
                foreach(var p in picked)p.Group=id+(p.Group==""?"":"."+p.Group);
                Refresh();
            }
            void Ungroup(){
                Remember();
                var ids=picked.Select(p=>p.Parent).Where(g=>g!="").ToArray();
                foreach(var p in doc.Items.Where(p=>ids.Contains(p.Parent)))p.Group=p.Group.Contains(".")?p.Group.Substring(p.Group.IndexOf('.')+1):"";
                Refresh();
            }
            void Raise(bool front){
                Remember();var all=doc.Items.Where(p=>picked.Contains(p)).ToList();doc.Items.RemoveAll(p=>picked.Contains(p));
                doc.Items.InsertRange(front?doc.Items.Count:0,all);Refresh();
            }
            void Duplicate(){
                if(picked.Count+doc.Items.Count>24){Warn("图层过多");return;}
                Remember();var copies=doc.Items.Where(p=>picked.Contains(p)).Select(p=>p.Copy()).ToList();
                picked.Clear();
                foreach(var p in copies){var r=p.Area;r.Offset(Math.Min(48,1000-r.Right),Math.Min(48,1000-r.Bottom));p.Area=r;p.Group="";
                    doc.Items.Add(p);picked.Add(p);}
                Refresh();
            }
            void LayerList(){
                layers.Children.Clear();counter.Text=doc.Items.Count+" / 24";
                foreach(var part in doc.Items.AsEnumerable().Reverse()){
                    var p=part;bool on=picked.Contains(p);
                    string text=(p.Group==""?"":"◇ ")+p.Title+"  ·  "+(p.Data==null?p.Text:p.Data.Name);
                    var item=Size(Box(Size(T(text,12,on?Teal:Dim,on),178,22),on?"#20403F":"#222B38",7,5),191,29);
                    Tap(item,()=>Select(p,false,true));item.ToolTip="单独编辑 "+text;
                    layers.Children.Add(M(Row(item,M(LabelButton(on?"−":"＋",()=>Select(p,true,true),29,on,"多选图层"),4)),0,0,0,3));
                }
                if(doc.Items.Count==0)layers.Children.Add(T("添加样式后，可在这里调整层级",12,Dim));
            }

            StackPanel Swatches(string[] colors,string actual,Action<string> apply){
                var row=Row();
                foreach(string c in colors){
                    string color=c;
                    var btn=Size(Box(actual==c?Icon(0xe73e,11,colors==Palette?DarkInk:White):null,c,12,0,"#55FFFFFF"),23,23);
                    btn.ToolTip=c;Tap(btn,()=>{Remember();apply(color);Refresh();});row.Children.Add(M(btn,0,0,5));
                }
                return row;
            }
            FrameworkElement Dial(string title,int min,int max,int initial,Action<int> apply){
                var number=Size(T(initial.ToString(),12,Teal,true),30,22);
                var line=Size(new Canvas{Background=Brushes.Transparent,Cursor=Cursors.Hand},130,23);
                At(line,Size(Box(null,"#374152",2),125,4),2,10);
                var filled=Size(Box(null,Teal,2),0,4);At(line,filled,2,10);
                var handle=Size(Box(null,White,6),12,12);At(line,handle,0,6);
                Action<int> display=v=>{number.Text=v.ToString();filled.Width=125.0*(v-min)/(max-min);Canvas.SetLeft(handle,filled.Width-4);};
                display(initial);
                Action<MouseEventArgs> update=e=>{
                    int v=min+(int)Math.Round(Bound((e.GetPosition(line).X-2)/125,0,1)*(max-min));
                    display(v);apply(v);Changed();
                };
                line.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;Remember();line.CaptureMouse();update(e);};
                line.MouseMove+=(o,e)=>{if(line.IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed)update(e);};
                line.MouseLeftButtonUp+=(o,e)=>{if(line.IsMouseCaptured){e.Handled=true;update(e);line.ReleaseMouseCapture();}};
                return Row(Size(T(title,12,Dim),50,24),line,M(number,10));
            }
            void Inspector(){
                props.Children.Clear();
                Action<FrameworkElement> add=el=>props.Children.Add(M(el,0,0,0,8));
                if(picked.Count==0){
                    propScroll.ScrollToTop();
                    add(T("画布颜色",12,Dim));add(Swatches(Papers,doc.Paper,c=>{doc.Paper=c;card.Background=B(c);}));
                    add(M(T("快速开始",13,White,true),0,9));
                    add(LabelButton("双环  ·  CPU + GPU",()=>Preset(0),220));
                    add(LabelButton("分段弧  ·  5 小时额度",()=>Preset(1),220));
                    add(LabelButton("趋势  ·  内存占用",()=>Preset(2),220));
                    add(T(doc.Items.Count>0?"示例会替换画布，可以撤销":"或从左侧拖入任意数据",11,Dim));
                    return;
                }
                var bar=Row(Tool(0xe74d,"删除",Delete),M(Tool(0xe8c8,"复制",Duplicate),6),M(Tool(0xe74a,"置顶",()=>Raise(true)),6),
                    M(Tool(0xe74b,"置底",()=>Raise(false)),6),M(LabelButton("画布",()=>Select(null),62),6));
                add(bar);
                if(picked.Count>1){
                    add(T("已选择 "+picked.Count+" 个图层",13,Teal,true));
                    add(Row(LabelButton("组合",Group,104),M(LabelButton("取消组合",Ungroup,110),6)));
                    add(T("拖动画布上的边框可一起缩放",12,Dim));
                    add(Swatches(Palette,"",c=>picked.ForEach(item=>item.Color=c)));
                    return;
                }
                Part p=picked[0];
                string key=p.Data==null?"拖入数据":p.Data.Name;
                var link=Size(Box(T(p.Title+"  /  "+key,12,Teal,true),"#17353B",7,6),137,30);
                link.ToolTip="将左侧数据拖到画布上的图形，或选数据再点绑定";
                var bind=LabelButton("绑定",()=>Bind(field,p),49,Supports(p.Kind,field),"绑定 "+field.Name);
                add(Row(link,M(bind,4),M(LabelButton("×",()=>{if(p.Kind=="text"){Remember();p.Data=null;Refresh();}else Warn("图形需要数据源，可直接拖入替换");},27,false,"移除文字后的数值"),4)));
                if(p.Kind=="text"){
                    var input=Input(p.Text,60,219);
                    input.ToolTip="自定义文字 · 数据会接在文字后面";
                    input.TextChanged+=(o,e)=>{Remember("text");p.Text=input.Text;Changed();LayerList();};
                    input.LostKeyboardFocus+=(o,e)=>editKey="";
                    add(input);
                }
                add(Swatches(Palette,p.Color,c=>p.Color=c));
                if(p.IsText){
                    var fonts=LabelButton(Faces[p.Face],()=>{fold=fold=="font"?"":"font";Inspector();},144,true,"选择字体");
                    add(Row(fonts,M(LabelButton("B",()=>{Remember();p.Bold=!p.Bold;Refresh();},33,p.Bold,"粗体"),5),
                        M(LabelButton("I",()=>{Remember();p.Italic=!p.Italic;Refresh();},33,p.Italic,"斜体"),5)));
                    if(fold=="font"){
                        for(int i=0;i<Faces.Length;i+=2){
                            Func<int,Border> choice=n=>{
                                var t=T(Faces[n],11);t.FontFamily=new FontFamily(Faces[n]);
                                return Button(t,()=>{Remember();p.Face=n;fold="";Refresh();},107,25,"#344158",7);
                            };
                            add(Row(choice(i),M(choice(i+1),5)));
                        }
                    }
                    add(Dial("字号",6,96,p.Font,v=>p.Font=v));
                    add(T("文字会自动缩小以适应边框",11,Dim));
                }else{
                    if(p.Arc){
                        add(Dial("弧度",15,360,p.Angle,v=>p.Angle=v));
                        add(Dial("起点",-180,180,p.Start,v=>p.Start=v));
                    }
                    if(p.Kind!="dots")add(Dial("粗细",1,32,p.Weight,v=>p.Weight=v));
                    if(p.Kind=="ticks"||p.Kind=="blocks"||p.Kind=="dots")add(Dial("分段",2,60,p.Count,v=>p.Count=v));
                    if(p.Kind=="line")add(T("显示最近 30 秒 · 缺失采样断开",11,Dim));
                }
                if(p.Data!=null&&p.Data.Key=="latency")add(T("需在网络卡详情手动开启延迟测量",11,Dim));
                if(p.Group!="")add(LabelButton("取消组合",Ungroup,216));
            }
            void Preset(int template){
                Remember();doc.Items.Clear();picked.Clear();clean=false;
                Action<string,string,string,int,int,int,int,int> make=(kind,key,ink,x,y,w,h,size)=>{
                    var part=Create(kind,DataFields[key]);part.Area=new Rect(x,y,w,h);part.Color=ink;
                    if(part.IsText)part.Font=size;else part.Weight=size;
                    doc.Items.Add(part);
                };
                if(template==0){
                    make("ring","cpu",Palette[0],70,70,860,860,7);
                    make("ring","gpu",Palette[1],170,170,660,660,6);
                    make("text","cpu",Palette[0],290,348,420,135,11);doc.Items.Last().Data=DataFields["cpu"];
                    make("text","gpu",Palette[1],290,510,420,135,11);doc.Items.Last().Data=DataFields["gpu"];
                }else if(template==1){
                    make("ticks","five",Palette[2],65,54,870,870,9);
                    make("number","five",White,208,346,584,256,25);
                    make("text","five",Palette[2],175,780,650,130,11);
                }else{
                    make("text","memory",Palette[0],80,94,840,136,12);
                    make("number","memory",White,100,246,800,271,27);
                    make("line","memory",Palette[0],105,547,790,336,2);
                }
                if(doc.Size==1&&template==0){
                    foreach(var p in doc.Items){
                        if(p.Arc)p.Area=new Rect(12+p.Area.Left*.47,p.Area.Top,p.Area.Width*.47,p.Area.Height);
                        else {p.Area=new Rect(500,p.Area.Top,430,p.Area.Height);p.Font=15;}
                    }
                }
                if(doc.Size==1&&template==1){
                    doc.Items[0].Area=new Rect(10,75,420,880);
                    doc.Items[1].Area=new Rect(50,330,340,300);
                    doc.Items[2].Area=new Rect(465,245,490,180);
                    make("number","fiveWait",Palette[6],445,470,530,230,18);
                }
                field=doc.Items[0].Data??DataFields["memory"];picked.Add(doc.Items[0]);
                var names=new[]{"处理器双环","额度仪表","内存趋势"};
                if(doc.Name=="我的小组件"||names.Contains(doc.Name))doc.Name=names[template];
                Refresh();
            }
        }
    }
}
