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
            double k=Math.Min(1,Math.Min((width-34)/1140,(height-34)/746));
            designer=new Designer(this,design,k);
            authorBox=designer.Build();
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
            readonly Grid stage=Size(new Grid(),726,448);
            readonly Grid side=new Grid();
            readonly StackPanel actions=Row();
            readonly TextBox search=Input("",48,250);
            readonly TextBlock choiceTitle=T("",16,White,true);
            ScrollViewer sourceScroll;
            FrameworkElement inspectorView,chooser;
            bool choosing,replacing;
            readonly StackPanel insertMode=Row();
            readonly TextBlock templateHint=T("",12,Dim);
            Border placeButton;
            Part binding;
            readonly Canvas surface=new Canvas{Background=Brushes.Transparent,ClipToBounds=false};
            readonly Art art=new Art();
            readonly TextBlock measurement=T("",12,Dim,true);
            readonly StackPanel magnifier=Row();
            readonly Grid paper=new Grid{UseLayoutRounding=false};
            readonly double dialogScale;
            bool enlarged,space;
            string pendingAction="";
            readonly TextBlock counter=T("",12,Dim);
            readonly TextBox name=Input("",24,194);
            readonly Border card=Box(null,DarkInk,30);
            readonly Border previewToggle,undoButton,redoButton;
            bool clean,syncing;
            string fold="",editKey="";
            readonly HashSet<string> closed=new HashSet<string>();
            ScrollViewer layerScroll,propScroll;
            public Designer(Studio s,Design d,double scale){
                dialogScale=scale;
                host=s;doc=d;art.Source=examples;
                if(d.Items.Count>0){
                    var p=d.Items.Last();picked.Add(p);
                    if(p.Data!=null)field=p.Data;
                }
                foreach(var g in DataFields.Values.Select(x=>x.Group).Distinct())
                    if(g!=field.Group&&g!="处理器  CPU"&&g!="显卡  GPU"&&g!="ChatGPT / Codex")closed.Add(g);
                undoButton=Tool(0xe7a7,"撤销",()=>History(false));
                redoButton=Tool(0xe7a6,"重做",()=>History(true));
                previewToggle=LabelButton("预览",TogglePreview,64,false,"预览 / 继续设计");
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
                host.feedback=Size(T("",12,Dim),640,29);
                host.saveButton=Button(T("保存到组件库",14,DarkInk,true),host.CommitAuthor,137,36,Teal,11);
                var title=Row(Box(Icon(0xe790,19,Teal),"#203F40",11,9),M(T("设计小组件",20,White,true),11),
                    M(T("名称",12,Dim),27,0,8),Box(name,DarkInk,9,2,Line));
                var tools=Row(undoButton,M(redoButton,6),M(previewToggle,6),M(Size(Box(null,Line,0),1,22),14,0,14),sizes);
                if(host.authorId==0)tools.Children.Add(M(LabelButton("代码",ToCode,56,false,"切换到独立 XML 编辑器"),12));
                var header=Size(Ends(title,tools),1090,43);
                name.TextChanged+=(o,e)=>{if(!syncing){Remember("name");doc.Name=name.Text;Changed();}};
                name.LostKeyboardFocus+=(o,e)=>editKey="";
                var toolsRow=Size(Ends(insertMode,templateHint),708,28);
                var center=Col(stage,M(toolsRow,8,12),M(templates,4,8));
                layerScroll=Scroller(layers,292,141);propScroll=Scroller(props,292,332);
                var back=LabelButton("画布",()=>Select(null),58,false,"调整背景和模板");
                inspectorView=Col(Ends(choiceTitle,back),M(propScroll,0,9),M(Size(Box(null,Line,0),290,1),0,10),
                    M(Ends(T("图层",14,White,true),counter),0,10),M(layerScroll,0,8));
                sourceScroll=Scroller(sources,300,430);
                search.ToolTip="可搜索名称，也可以直接点击下方分类";
                search.TextChanged+=(o,e)=>{SourceList();sourceScroll.ScrollToTop();};
                var searchBox=Box(Row(M(Icon(0xe721,14,Dim),10),search),DarkInk,10,2,Line);
                chooser=Col(Ends(T("选择数据",16,White,true),LabelButton("返回",CloseChoices,58)),
                    M(T("示例值  ·  点击填入，或拖到指定图层",12,Dim),0,9),M(searchBox,0,11),M(sourceScroll,0,9));
                side.Children.Add(inspectorView);side.Children.Add(chooser);
                var content=Row(Size(center,726,580),M(Box(Size(side,308,550),Pad,18,15),20));
                var buttons=Row(LabelButton("取消",host.CancelAuthor,67),M(host.saveButton,10));
                if(host.authorId==0){
                    placeButton=Button(T("保存并添加到面板",13,White,true),()=>host.SaveDesign(true),156,36,"#26548F",11,
                        "按当前设计尺寸放入所选区域，完成布局前可以撤销放置");
                    buttons.Children.Add(M(placeButton,10));
                }
                var footer=Size(Ends(host.feedback,buttons),1090,42);
                var frame=Box(Col(header,M(content,0,16,0,14),footer),"#101520",23,21,"#36FFFFFF");
                stage.Background=Gradient("#172337","#0A101A",60);stage.Clip=Clip(726,448,17);
                var dots=new DrawingBrush(new GeometryDrawing(B("#28AFBEDA"),null,new EllipseGeometry(new Point(1,1),1,1))){
                    TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,18,18),Stretch=Stretch.None};
                stage.UseLayoutRounding=false;
                stage.Children.Add(new Border{Background=dots});
                var bar=M(Ends(measurement,magnifier),14,8,12);
                bar.VerticalAlignment=VerticalAlignment.Top;bar.Height=28;stage.Children.Add(bar);
                paper.Children.Add(card);paper.Children.Add(surface);
                var viewport=new ScrollViewer{Content=paper,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,42,0,48)};
                stage.Children.Add(viewport);
                actions.VerticalAlignment=VerticalAlignment.Bottom;actions.HorizontalAlignment=HorizontalAlignment.Center;
                stage.Children.Add(M(actions,0,0,0,12));
                paper.Background=Brushes.Transparent;
                paper.MouseLeftButtonDown+=(o,e)=>{if(!clean&&picked.Count>0){e.Handled=true;Select(null);}};
                stage.PreviewMouseWheel+=(o,e)=>{
                    if(Keyboard.Modifiers==ModifierKeys.Control&&gesture==null){e.Handled=true;SetZoom(e.Delta>0);}
                };
                surface.MouseLeftButtonDown+=StartTransform;
                surface.MouseRightButtonUp+=LayerMenu;
                frame.PreviewMouseMove+=Move;frame.PreviewMouseLeftButtonUp+=Finish;
                frame.LostMouseCapture+=(o,e)=>{if(gesture!=null&&!frame.IsMouseCaptured)Abort();};
                Refresh();return frame;
            }
            void ToCode(){
                if(doc.Source()!=host.original&&pendingAction!="code"){Warn("切换到代码会放弃当前草稿，再点一次继续");pendingAction="code";return;}
                host.EndAuthor();host.OpenCode(0);
            }
            void TogglePreview(){clean=!clean;if(clean)enlarged=false;Refresh();}
            void SetZoom(bool large){
                if(enlarged==large)return;
                enlarged=large;if(large)clean=false;Refresh();
            }
            void SizeCanvas(){
                double factor=host.DesignScale(doc.Size,out space);
                double kx=enlarged?Math.Min(476/doc.W,322/doc.H):host.PixelScale(doc.W,factor)/dialogScale;
                double ky=enlarged?kx:host.PixelScale(doc.H,factor)/dialogScale;
                measurement.Text=(enlarged?"放大编辑":clean?"实尺寸预览":"面板实尺寸")+"  ·  "+
                    Math.Round(doc.W*factor*host.scale)+" × "+Math.Round(doc.H*factor*host.scale)+" px"+
                    (!space?"  ·  当前区域已满":factor<host.BlockScale?"  ·  已适配":"");
                measurement.ToolTip="按当前区域点击添加时的大小计算。拖到其他区域或改变网格后，面板可能重新适配。";
                magnifier.Children.Clear();
                magnifier.Children.Add(LabelButton("1 : 1",()=>SetZoom(false),52,!enlarged,"面板实尺寸 · Ctrl + 0"));
                magnifier.Children.Add(M(LabelButton("放大编辑",()=>SetZoom(true),72,enlarged,"Ctrl + 滚轮"),5));
                Size(card,doc.W,doc.H);card.LayoutTransform=new ScaleTransform(kx,ky);
                art.Model=doc;art.Editing=false;art.Selected=picked.Count==1?picked[0]:null;
                VisualCard(card,art);
                double inner=Math.Min((doc.W-2)/doc.W,(doc.H-2)/doc.H);
                Size(surface,doc.W*inner*kx,doc.H*inner*ky);
                paper.MinWidth=doc.W*kx+28;paper.MinHeight=doc.H*ky+28;
            }
            void Warn(string text){host.feedback.Text=text;host.feedback.Foreground=B("#FFBE91");}
            void Changed(){
                pendingAction="";host.discard=false;host.feedback.Foreground=B(Dim);
                host.feedback.Text=clean?"预览中 · 数据为示例值，放置后显示实际读数":
                    choosing?"点击右侧数据填入卡片，也可以把数据拖到想换的图层上":
                    picked.Count==0?"从下方选一个元素，或用右侧的模板开始":
                    "拖动位置或白点，出现橙色虚线时松开即可对齐。点击右侧数值可更换数据。";
                host.saveButton.IsEnabled=doc.Items.Count!=0&&!string.IsNullOrWhiteSpace(doc.Name);
                host.saveButton.Opacity=host.saveButton.IsEnabled?1:.42;
                if(placeButton!=null){
                    placeButton.IsEnabled=host.saveButton.IsEnabled&&space;
                    placeButton.Opacity=placeButton.IsEnabled?1:.42;
                }
                undoButton.IsEnabled=undo.Count>0;redoButton.IsEnabled=redo.Count>0;
                undoButton.Opacity=undo.Count==0?.32:1;redoButton.Opacity=redo.Count==0?.32:1;
                side.IsEnabled=templates.IsEnabled=insertMode.IsEnabled=!clean;
                side.Opacity=templates.Opacity=insertMode.Opacity=clean?.48:1;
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
                if(choosing||replacing){CloseChoices();return;}
                if(clean){TogglePreview();return;}
                if(doc.Source()!=host.original&&pendingAction!="cancel"){
                    Warn("尚未保存，再点取消或按 Esc 放弃修改");pendingAction="cancel";return;
                }
                host.EndAuthor();
            }
            public bool KeyDown(KeyEventArgs e){
                if(e.Key==Key.Escape){Cancel();return true;}
                if(gesture!=null)return true;
                if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S){host.CommitAuthor();return true;}
                if(Keyboard.FocusedElement is TextBox)return false;
                if(Keyboard.Modifiers==ModifierKeys.Control&&(e.Key==Key.Z||e.Key==Key.Y)){History(e.Key==Key.Y);return true;}
                if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.D0){SetZoom(false);return true;}
                if(e.Key==Key.Space){TogglePreview();return true;}
                if(picked.Count==0||clean)return false;
                if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.D){Duplicate();return true;}
                if(e.Key==Key.Delete){Delete();return true;}
                int dx=e.Key==Key.Left?-1:e.Key==Key.Right?1:0,dy=e.Key==Key.Up?-1:e.Key==Key.Down?1:0;
                if(dx!=0||dy!=0){Nudge(dx,dy,Keyboard.Modifiers==ModifierKeys.Shift?10:1);return true;}
                return false;
            }
            void Nudge(int dx,int dy,int step){
                var r=Selection();
                double x=Bound(Math.Round(dx*step*1000/doc.W),-r.Left,1000-r.Right);
                double y=Bound(Math.Round(dy*step*1000/doc.H),-r.Top,1000-r.Bottom);
                if(x==0&&y==0)return;
                Remember();
                foreach(var p in picked){var a=p.Area;a.Offset(x,y);p.Area=a;}
                Repaint();Changed();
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
                choosing=false;binding=null;replacing=false;
                chooser.Visibility=Visibility.Collapsed;inspectorView.Visibility=Visibility.Visible;
                SizeCanvas();
                ((TextBlock)previewToggle.Child).Text=clean?"继续":"预览";
                previewToggle.Background=B(clean?"#31655D":"#24FFFFFF");
                TemplateList();Repaint();Inspector();LayerList();Changed();ContextActions();
            }
            void Resize(int index){if(index==doc.Size)return;Remember();doc.Size=index;Refresh();}
            void ContextActions(){
                actions.Children.Clear();
                if(clean){actions.Children.Add(LabelButton("继续编辑",TogglePreview,102,true));return;}
                if(choosing){actions.Children.Add(LabelButton("返回编辑",CloseChoices,102));return;}
                var selected=picked.Count==1?picked[0]:null;
                if(selected==null){
                    if(picked.Count>1)actions.Children.Add(LabelButton("组合所选图层",Group,132,true));
                    else actions.Children.Add(LabelButton("＋  填入数据",()=>Choose(null),126,true));
                    return;
                }
                actions.Children.Add(LabelButton(selected.Data==null?"＋  填入数据":"更换数据",()=>Choose(selected),105,true));
                if(selected.Arc)actions.Children.Add(M(LabelButton(selected.CenterValue?"隐藏数字":"显示数字",()=>CenterValue(selected),95),6));
                actions.Children.Add(M(LabelButton("居中",()=>Align(true,true),62),6));
                actions.Children.Add(M(LabelButton("复制",Duplicate,62),6));
                actions.Children.Add(M(LabelButton("删除",Delete,62),6));
            }
            void Align(bool horizontal,bool vertical){
                if(picked.Count==0)return;
                Rect r=Selection();Remember();
                foreach(var p in picked){
                    var box=p.Area;
                    box.Offset(horizontal?Math.Round((1000-r.Width)/2)-r.X:0,vertical?Math.Round((1000-r.Height)/2)-r.Y:0);
                    p.Area=box;
                }
                Refresh();
            }
            void CenterValue(Part p){Remember();p.CenterValue=!p.CenterValue;Refresh();}
            void Choose(Part part){
                choosing=true;replacing=false;binding=part;search.Clear();TemplateList();
                if(part!=null&&part.Data!=null)closed.Remove(part.Data.Group);
                inspectorView.Visibility=Visibility.Collapsed;chooser.Visibility=Visibility.Visible;
                SourceList();sourceScroll.ScrollToTop();ContextActions();Changed();
            }
            void CloseChoices(){host.authorLayer.Focus();Refresh();}
            void Fill(Datum data){
                if(binding!=null){Bind(data,binding);return;}
                field=data;Insert("number",new Point(500,500),true);
            }
            void SourceList(){
                sources.Children.Clear();
                string query=search.Text.Trim();
                foreach(var group in DataFields.Values.GroupBy(d=>d.Group)){
                    var entries=group.Take(group.Key=="逻辑处理器"?Environment.ProcessorCount:256)
                        .Where(d=>(binding==null||Supports(binding.Kind,d))&&
                            (group.Key+" "+d.Name+" "+d.Key).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToList();
                    if(entries.Count==0)continue;
                    string g=group.Key;bool collapsed=query==""&&closed.Contains(g);
                    var head=Size(Box(Ends(T(g,13,field.Group==g?Teal:White,true),Icon(collapsed?0xe70d:0xe70e,11,Dim)),"#293443",9,9),280,34);
                    Tap(head,()=>{if(!closed.Remove(g))closed.Add(g);SourceList();});sources.Children.Add(M(head,0,5));
                    if(collapsed)continue;
                    foreach(var d in entries){
                        var data=d;
                        string sample=data.Show(examples);
                        bool active=binding!=null&&binding.Data==data;
                        var line=Ends(Size(T((active?"✓  ":"")+data.Name,13,active?Teal:"#E2E7EF"),139,23),Size(T(sample,12,active?Teal:Dim),116,23));
                        ((TextBlock)line.Children[1]).TextAlignment=TextAlignment.Right;
                        var item=Size(Box(line,active?"#20403F":"Transparent",8,9),280,34);
                        item.ToolTip=data.Name+"  ·  "+sample+(data.Key=="latency"?"  ·  需在网络详情手动启用测量":"");
                        Wire(item,data,null);sources.Children.Add(item);
                    }
                }
                if(sources.Children.Count==0)sources.Children.Add(M(T("没有匹配的数据，试试其他名称",13,Dim),8,16));
            }
            Datum ForShape(string kind){return Supports(kind,field)?field:DataFields["cpu"];}
            void TemplateList(){
                templates.Children.Clear();insertMode.Children.Clear();
                insertMode.Children.Add(LabelButton("＋ 添加元素",()=>{replacing=false;TemplateList();},102,!replacing));
                if(picked.Count==1&&!choosing&&picked[0].Data!=null&&picked[0].Kind!="text"){
                    insertMode.Children.Add(M(LabelButton("更换样式",()=>{replacing=true;TemplateList();},92,replacing),6));
                }
                templateHint.Text=replacing?"保留读数和位置，点击换样式":"点击添加，或直接拖到卡片上";
                foreach(string kind in new[]{"number","text","ring","half","ticks","bar","blocks","dots","line"}){
                    if(replacing&&(kind=="text"||!Supports(kind,picked[0].Data)))continue;
                    var p=Create(kind,replacing?picked[0].Data:ForShape(kind));p.Area=new Rect(40,50,920,900);
                    p.Font=kind=="number"?48:42;p.Weight=kind=="line"?5:14;
                    if(kind=="text")p.Text="Aa";
                    var model=new Design{Size=1,Items=new List<Part>{p}};
                    var mini=Size(new Art{Model=model,Source=examples,IsHitTestVisible=false},62,34);
                    var label=T(p.Title,12,"#E0E7F4");label.TextAlignment=TextAlignment.Center;
                    var tile=Size(Box(Col(mini,M(label,0,5)),"#202B3B",12,2,Line),73,79);
                    tile.Child.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
                    tile.ToolTip=(replacing?"改为":"拖入或点击添加")+p.Title;
                    if(replacing){
                        tile.Tag=kind;
                        if(picked[0].Kind==kind)tile.BorderBrush=B(Teal);
                        Tap(tile,()=>ChangeStyle(kind));
                    }else Wire(tile,null,kind);
                    templates.Children.Add(M(tile,0,0,7));
                }
            }
            void ChangeStyle(string kind){
                var old=picked.Single();
                if(kind==old.Kind||!Supports(kind,old.Data))return;
                Remember();
                var p=Create(kind,old.Data);p.Color=old.Color;p.Group=old.Group;
                p.CenterValue=p.Arc&&(!old.Arc||old.CenterValue);
                var r=old.Area;
                p.Area=p.Arc==old.Arc?r:Position(p,new Point(r.X+r.Width/2,r.Y+r.Height/2));
                doc.Items[doc.Items.IndexOf(old)]=p;picked[0]=p;Refresh();
            }
            void LayerMenu(object sender,MouseButtonEventArgs e){
                if(clean||gesture!=null)return;
                e.Handled=true;
                Point at=LocalPoint(e);
                Part p=Hit(at,null);
                if(!picked.Contains(p))Select(p,false,true);
                var menu=new ContextMenu{Background=B(Pad),Foreground=Brushes.White,FontSize=13};
                Action<string,Action> add=(label,action)=>{
                    var item=new MenuItem{Header=label,Padding=new Thickness(12,6,16,6)};
                    item.Click+=(o,args)=>action();menu.Items.Add(item);
                };
                if(p!=null){
                    if(picked.Count==1)add("更换数据",()=>Choose(p));
                    add("复制图层",Duplicate);add("居中",()=>Align(true,true));
                    add("置顶",()=>Raise(true));add("置底",()=>Raise(false));add("删除",Delete);
                }else{
                    add("在这里添加数值",()=>Insert("number",at));
                    add("在这里添加圆环",()=>Insert("ring",at));
                    add("在这里添加文字",()=>Insert("text",at));
                }
                menu.PlacementTarget=surface;menu.Placement=PlacementMode.MousePoint;menu.IsOpen=true;
            }
            void Wire(Border b,Datum d,string kind){
                var bg=b.Background;b.Cursor=Cursors.Hand;b.Tag=d==null?kind:d.Key;
                if(d!=null){
                    b.MouseEnter+=(o,e)=>{
                        if(!choosing||binding==null||gesture!=null)return;
                        var draft=doc.Copy();int index=doc.Items.IndexOf(binding);
                        if(index<0)return;
                        draft.Items[index].Data=d;art.Model=draft;art.InvalidateVisual();
                        host.feedback.Text="试看  ·  "+d.Name+"    "+d.Show(examples)+"     点击使用，移开还原";
                    };
                    b.MouseLeave+=(o,e)=>{if(art.Model!=doc){art.Model=doc;art.InvalidateVisual();if(gesture==null)Changed();}};
                }
                b.MouseEnter+=(o,e)=>b.Background=B("#344358");b.MouseLeave+=(o,e)=>b.Background=bg;
                b.MouseLeftButtonDown+=(o,e)=>{
                    if(gesture!=null)return;e.Handled=true;if(e.ClickCount>1)return;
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
                    if(!p.Arc||p.CenterValue&&Math.Abs(at.X-p.Area.X-p.Area.Width/2)<p.Area.Width*.25&&Math.Abs(at.Y-p.Area.Y-p.Area.Height/2)<p.Area.Height*.2)return p;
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
            // A toolbar click should not hide the preceding reading. Dragging always
            // uses the exact drop position so intentional overlaps stay possible.
            Rect FreeSpot(Rect initial){
                if(doc.Items.Count==0)return initial;
                double best=double.PositiveInfinity;var result=initial;
                for(int row=0;row<=10;row++)for(int col=0;col<=10;col++){
                    var box=initial;
                    box.X=Bound(col*100-box.Width/2,15,985-box.Width);
                    box.Y=Bound(row*100-box.Height/2,15,985-box.Height);
                    box.X=Math.Round(box.X);box.Y=Math.Round(box.Y);
                    double cost=Math.Abs(initial.X-box.X)+Math.Abs(initial.Y-box.Y);
                    foreach(var other in doc.Items){
                        var overlap=Rect.Intersect(box,other.Area);
                        if(!overlap.IsEmpty)cost+=overlap.Width*overlap.Height;
                    }
                    if(cost<best){best=cost;result=box;}
                }
                return result;
            }
            void Insert(string kind,Point at,bool auto=false,Gesture drop=null){
                if(doc.Items.Count>=24){Repaint();Warn("每张卡片最多 24 个图层");return;}
                Remember();var p=Create(kind,ForShape(kind));p.CenterValue=p.Arc;p.Area=Position(p,at);
                if(drop!=null)p.Area=SnapBox(drop,p.Area,true);
                if(auto)p.Area=FreeSpot(p.Area);
                if(p.Data!=null)field=p.Data;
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
                propScroll.ScrollToTop();editKey="";clean=false;host.authorLayer.Focus();Refresh();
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
                surface.Children.Clear();art.InvalidateVisual();
                if(clean)return;
                if(doc.Items.Count==0){
                    var info=Icon(0xe710,Math.Min(24,surface.Height*.34),Teal);
                    info.IsHitTestVisible=false;At(surface,Size(info,30,30),(surface.Width-30)/2,(surface.Height-30)/2);
                    info.TextAlignment=TextAlignment.Center;
                }
                surface.Cursor=doc.Items.Count==0?Cursors.Hand:picked.Count==0?Cursors.Arrow:Cursors.SizeAll;
                if(picked.Count==0)return;
                if(picked.Count>1)foreach(var p in picked)Outline(p.Area,"#9078C5F2",1);
                Rect r=Selection();Outline(r,Teal,1.4);var b=Display(r);
                for(int i=0;i<9;i++){
                    if(i==4)continue;
                    double x=b.X+(i%3)*b.Width/2+(i%3-1)*7,y=b.Y+(i/3)*b.Height/2+(i/3-1)*7;
                    var grip=Size(Box(Size(Box(null,White,3,0,"#246C64"),8,8),"Transparent",1),14,14);
                    grip.Tag=i;grip.Cursor=i==0||i==8?Cursors.SizeNWSE:i==2||i==6?Cursors.SizeNESW:i%3==1?Cursors.SizeNS:Cursors.SizeWE;
                    At(surface,grip,x-7,y-7);
                }

            }
            sealed class Gesture {
                public Datum Data;
                public string Kind;
                public int Handle=-1;
                public Rect Box;
                public Point Start,Pointer;
                public Rect[] Before;
                public double GuideX=double.NaN,GuideY=double.NaN;
                public bool Moved;
            }
            Gesture gesture;
            Point LocalPoint(MouseEventArgs e){
                Point pos=e.GetPosition(surface);return new Point(pos.X*1000/surface.Width,pos.Y*1000/surface.Height);
            }
            void Begin(Gesture g,MouseButtonEventArgs e){
                art.Model=doc;art.InvalidateVisual();g.Start=LocalPoint(e);g.Pointer=e.GetPosition(host.authorBox);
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
                if(choosing)CloseChoices();
                if(handle<0){
                    Part p=Hit(LocalPoint(e),null);
                    if(p==null){if(doc.Items.Count==0)Choose(null);else Select(null);return;}
                    if(Keyboard.Modifiers==ModifierKeys.Control){Select(p,true);return;}
                    if(!picked.Contains(p)||e.ClickCount>1||p.Group!=""&&picked.Count==1)Select(p,false,e.ClickCount>1);
                }
                if(picked.Count>0)Begin(new Gesture{Handle=handle,Box=Selection(),Before=picked.Select(p=>p.Area).ToArray()},e);
            }
            // Coordinates are thousandths of the card. Keep the catch radius in screen
            // units and exclude the moving selection, but not the last selected layer on insert.
            double Snap(double start,double length,bool horizontal,out double guide,bool adding=false){
                double best=Math.Min(36,4000/(dialogScale*(horizontal?surface.Width:surface.Height)));
                double snapped=start;guide=double.NaN;
                for(int i=doc.Items.Count-1;i>=-1;i--){
                    if(i>=0&&!adding&&picked.Contains(doc.Items[i]))continue;
                    var rect=i<0?new Rect(0,0,1000,1000):doc.Items[i].Area;
                    double x=horizontal?rect.X:rect.Y,w=horizontal?rect.Width:rect.Height;
                    // Centre to centre, matching edges, then adjacent edges.
                    for(int j=0;j<5;j++){
                        double goal=j==0?x+w/2:j==1||j==4?x:x+w;
                        double offset=j==0?length/2:j==2||j==4?length:0;
                        double move=goal-offset,dist=Math.Abs(move-start);
                        if(dist>=best||move<0||move+length>1000)continue;
                        best=dist;snapped=Math.Round(move);guide=goal;
                    }
                }
                return snapped;
            }
            Rect SnapBox(Gesture g,Rect r,bool adding){
                r.X=Snap(r.X,r.Width,true,out g.GuideX,adding);
                r.Y=Snap(r.Y,r.Height,false,out g.GuideY,adding);
                return r;
            }
            double SnapEdge(double point,double low,double high,bool horizontal,out double guide){
                double aligned=Snap(point,0,horizontal,out guide);
                if(aligned>=low&&aligned<=high)return aligned;
                guide=double.NaN;return Bound(point,low,high);
            }
            void ShowAlignment(Gesture g){
                DrawAlignment(g.GuideX,true);
                DrawAlignment(g.GuideY,false);
            }
            void DrawAlignment(double guide,bool vertical){
                if(double.IsNaN(guide))return;
                double x=vertical?surface.Width*guide/1000:-14;
                double y=vertical?-14:surface.Height*guide/1000;
                var line=new System.Windows.Shapes.Line{
                    X2=vertical?0:surface.Width+28,Y2=vertical?surface.Height+28:0,
                    Stroke=B("#FFBD58"),StrokeThickness=1.6/dialogScale,
                    StrokeDashArray=new DoubleCollection{3,2},IsHitTestVisible=false
                };
                At(surface,line,x,y);
            }
            Rect TransformBox(Gesture g,Point at){
                Rect r=g.Box;
                double dx=Math.Round(at.X-g.Start.X),dy=Math.Round(at.Y-g.Start.Y);
                if(g.Handle<0){
                    double x=Bound(r.X+dx,0,1000-r.Width),y=Bound(r.Y+dy,0,1000-r.Height);
                    return SnapBox(g,new Rect(x,y,r.Width,r.Height),false);
                }
                double minW=Math.Min(r.Width,Math.Max(56,r.Width*22/g.Before.Min(v=>v.Width)));
                double minH=Math.Min(r.Height,Math.Max(56,r.Height*22/g.Before.Min(v=>v.Height)));
                double l=r.Left,t=r.Top,b=r.Bottom,right=r.Right;
                if(g.Handle%3==0)l=SnapEdge(l+dx,0,right-minW,true,out g.GuideX);
                if(g.Handle%3==2)right=SnapEdge(right+dx,l+minW,1000,true,out g.GuideX);
                if(g.Handle/3==0)t=SnapEdge(t+dy,0,b-minH,false,out g.GuideY);
                if(g.Handle/3==2)b=SnapEdge(b+dy,t+minH,1000,false,out g.GuideY);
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
                PreviewDrag(g,at);
            }
            void PreviewDrag(Gesture g,Point at){
                if(g.Before!=null){
                    Apply(g,at);ShowAlignment(g);
                    var r=Selection();
                    host.feedback.Text="位置 "+Math.Round(r.X*doc.W/1000)+", "+Math.Round(r.Y*doc.H/1000)+"  ·  尺寸 "+
                        Math.Round(r.Width*doc.W/1000)+" × "+Math.Round(r.Height*doc.H/1000)+"  ·  设计单位  ·  Esc 取消";
                    return;
                }
                if(g.Data!=null){art.Editing=true;art.Selected=null;}
                Repaint();host.authorBox.Cursor=Cursors.Cross;
                if(!new Rect(0,0,1000,1000).Contains(at)){host.feedback.Text="拖到卡片上添加或绑定  ·  在外面松开取消";return;}
                var p=g.Data==null?null:Hit(at,g.Data);
                if(p!=null){Outline(p.Area,"#FFCB72",3);host.feedback.Text="松开绑定  ·  "+g.Data.Name+" → "+p.Title;}
                else if(g.Data!=null&&Hit(at,null)!=null){host.feedback.Text="此数据不适配该图形，请拖到留白处或文字上";}
                else{
                    var item=Create(g.Kind??"number",g.Data??ForShape(g.Kind??"number"));item.CenterValue=item.Arc;
                    item.Area=SnapBox(g,Position(item,at),true);
                    var a=Size(new Art{Model=new Design{Size=doc.Size,Items=new List<Part>{item}},Source=examples,Editing=true,Opacity=.68},surface.Width,surface.Height);
                    a.IsHitTestVisible=false;At(surface,a,0,0);Outline(item.Area,Teal,1.5);ShowAlignment(g);
                    host.feedback.Text="松开添加  ·  "+item.Title;
                }
            }
            void Release(){
                gesture=null;art.Model=doc;host.authorBox.Cursor=null;
                art.Editing=false;art.Selected=picked.Count==1?picked[0]:null;art.InvalidateVisual();
                if(host.authorBox.IsMouseCaptured)host.authorBox.ReleaseMouseCapture();
            }
            void Restore(Gesture g){for(int i=0;i<g.Before.Length;i++)picked[i].Area=g.Before[i];}
            void Abort(){
                var g=gesture;Release();if(g.Before!=null)Restore(g);Repaint();Changed();
            }
            void Finish(object sender,MouseButtonEventArgs e){
                var g=gesture;if(g==null)return;
                e.Handled=true;Point at=LocalPoint(e);
                if(!g.Moved&&(e.GetPosition(host.authorBox)-g.Pointer).Length>=4)g.Moved=true;
                Release();
                Complete(g,at);
            }
            void Complete(Gesture g,Point at){
                if(g.Before!=null){
                    if(!g.Moved&&g.Handle<0&&picked.Count==1){
                        var item=picked[0];
                        var r=item.Area;
                        if(item.Kind=="number"||item.Arc&&item.CenterValue&&Math.Abs(at.X-r.X-r.Width/2)<r.Width*.25&&
                            Math.Abs(at.Y-r.Y-r.Height/2)<r.Height*.2)Choose(item);
                    }
                    if(g.Moved){
                        Restore(g);
                        if(TransformBox(g,at)!=g.Box){Remember();Apply(g,at);}else Repaint();
                        Changed();
                    }
                    return;
                }
                if(!g.Moved){
                    if(g.Data!=null)Fill(g.Data);
                    else Insert(g.Kind,new Point(500,500),true);
                    return;
                }
                if(!new Rect(0,0,1000,1000).Contains(at)){Repaint();Changed();return;}
                if(g.Data!=null){
                    var p=Hit(at,g.Data);
                    if(p!=null){Bind(g.Data,p);return;}
                    if(Hit(at,null)!=null){Repaint();Warn("该图形不支持此数据，请拖到留白处或文字上");return;}
                    field=g.Data;
                }
                Insert(g.Kind??"number",at,false,g);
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
            void StepLayer(int step){
                Remember();
                for(int j=0;j<doc.Items.Count;j++){
                    int i=step>0?doc.Items.Count-1-j:j;
                    int next=i+step;
                    if(next<0||next>=doc.Items.Count||!picked.Contains(doc.Items[i])||picked.Contains(doc.Items[next]))continue;
                    var p=doc.Items[i];doc.Items[i]=doc.Items[next];doc.Items[next]=p;
                }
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
                    var item=Size(Box(Row(Size(Box(null,p.Color,5),10,10),M(Size(T(text,12,on?Teal:Dim,on),203,22),8)),on?"#20403F":"#222B38",8,7),237,30);
                    Tap(item,()=>Select(p,Keyboard.Modifiers==ModifierKeys.Control,true));item.ToolTip="单独编辑 "+text;
                    layers.Children.Add(M(Row(item,M(LabelButton(on?"−":"＋",()=>Select(p,true,true),29,on,"多选图层"),4)),0,0,0,3));
                }
                if(doc.Items.Count==0)layers.Children.Add(T("添加样式后，可在这里调整层级",12,Dim));
            }

            StackPanel Swatches(string[] colors,string actual,Action<string> apply){
                var row=Row();
                foreach(string c in colors){
                    string color=c;
                    var btn=Size(Box(actual==c?Icon(0xe73e,11,colors==Palette?DarkInk:White):null,c,12,0,"#55FFFFFF"),28,28);
                    btn.ToolTip=c;Tap(btn,()=>{Remember();apply(color);Refresh();});row.Children.Add(M(btn,0,0,7));
                }
                return row;
            }
            FrameworkElement Dial(string title,int min,int max,int initial,Action<int> apply){
                var number=Size(T(initial.ToString(),12,Teal,true),30,22);
                var line=Size(new Canvas{Background=Brushes.Transparent,Cursor=Cursors.Hand},180,23);
                At(line,Size(Box(null,"#374152",2),175,4),2,10);
                var filled=Size(Box(null,Teal,2),0,4);At(line,filled,2,10);
                var handle=Size(Box(null,White,6),12,12);At(line,handle,0,6);
                Action<int> display=v=>{number.Text=v.ToString();filled.Width=175.0*(v-min)/(max-min);Canvas.SetLeft(handle,filled.Width-4);};
                display(initial);
                Action<MouseEventArgs> update=e=>{
                    int v=min+(int)Math.Round(Bound((e.GetPosition(line).X-2)/175,0,1)*(max-min));
                    display(v);apply(v);Changed();
                };
                line.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;Remember();line.CaptureMouse();update(e);};
                line.MouseMove+=(o,e)=>{if(line.IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed)update(e);};
                line.MouseLeftButtonUp+=(o,e)=>{if(line.IsMouseCaptured){e.Handled=true;update(e);line.ReleaseMouseCapture();}};
                return Row(Size(T(title,12,Dim),50,24),line,M(number,10));
            }
            void Inspector(){
                props.Children.Clear();
                choiceTitle.Text=picked.Count==0?"设计卡片":picked.Count==1?picked[0].Title+"设置":"多选图层";
                Action<FrameworkElement> add=el=>props.Children.Add(M(el,0,0,0,8));
                if(picked.Count==0){
                    propScroll.ScrollToTop();
                    add(T("从模板开始",12,Dim));
                    for(int i=0;i<3;i++){
                        int index=i;
                        var sample=MakePreset(i,doc.Size);
                        var mini=Size(new Art{Source=examples,Model=sample,IsHitTestVisible=false},82,54);
                        var line=Row(mini,M(Col(T(sample.Name,13,White,true),M(T(new[]{"CPU 和 GPU 占用","可用额度和倒计时","用量和历史曲线"}[i],11,Dim),0,4)),12));
                        var btn=Button(line,()=>Preset(index),278,65,"#253141",12,"应用模板 · 可撤销");
                        line.HorizontalAlignment=HorizontalAlignment.Left;line.Margin=new Thickness(8,0,0,0);
                        add(btn);
                    }
                    add(T("背景颜色",12,Dim));add(Swatches(Papers,doc.Paper,c=>{doc.Paper=c;card.Background=B(c);}));
                    if(doc.Items.Count>0)add(T("使用模板会替换当前草稿，可撤销",11,Dim));
                    return;
                }
                var bar=Row(LabelButton("上移一层",()=>StepLayer(1),82),M(LabelButton("下移一层",()=>StepLayer(-1),82),6),
                    M(Tool(0xe74a,"置顶",()=>Raise(true)),6),M(Tool(0xe74b,"置底",()=>Raise(false)),6),
                    M(Tool(0xe74d,"删除",Delete),6));
                if(picked.Count>1){
                    add(bar);add(T("已选择 "+picked.Count+" 个图层",13,Teal,true));
                    add(Row(LabelButton("组合",Group,104),M(LabelButton("取消组合",Ungroup,110),6)));
                    add(T("拖动画布上的边框可一起缩放",12,Dim));
                    add(Swatches(Palette,"",c=>picked.ForEach(item=>item.Color=c)));
                    return;
                }
                Part p=picked[0];
                var readout=Col(T(p.Data==null?"点击填入数据":p.Data.Name,13,Teal,true),
                    M(T(p.Data==null?"也可以只保留文字":"示例   "+p.Data.Show(examples),12,"#CEEAE4"),0,4));
                var link=Button(Ends(readout,Row(T("更换",12,Teal),M(Icon(0xe76c,10,Teal),6))),()=>Choose(p),278,55,"#1C413F",12,"选择要显示的读数");
                ((FrameworkElement)link.Child).Width=248;readout.Width=185;
                add(link);
                if(p.Kind=="text"&&p.Data!=null){
                    add(Row(LabelButton("用数据名称",()=>{Remember();p.Text=p.Data.Name;Refresh();},135),
                        M(LabelButton("移除数值",()=>{Remember();p.Data=null;Refresh();},135),6)));
                }
                if(p.Kind=="text"){
                    var input=Input(p.Text,60,277);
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
                add(Row(LabelButton("水平居中",()=>Align(true,false),135),M(LabelButton("垂直居中",()=>Align(false,true),135),7)));
                add(bar);
                if(p.Group!="")add(LabelButton("取消组合",Ungroup,274));
            }
            static Design MakePreset(int template,int sizeIndex){
                var doc=new Design{Size=sizeIndex};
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
                        if(p.Arc)p.Area=new Rect(Math.Round(12+p.Area.Left*.47),p.Area.Top,Math.Round(p.Area.Width*.47),p.Area.Height);
                        else {p.Area=new Rect(500,p.Area.Top,430,p.Area.Height);p.Font=15;}
                    }
                }
                if(doc.Size==1&&template==1){
                    doc.Items[0].Area=new Rect(10,75,420,880);
                    doc.Items[1].Area=new Rect(50,330,340,300);
                    doc.Items[2].Area=new Rect(465,245,490,180);
                    make("number","fiveWait",Palette[6],445,470,530,230,18);
                }
                doc.Name=new[]{"处理器双环","额度仪表","内存趋势"}[template];
                return doc;
            }
            void Preset(int template){
                Remember();picked.Clear();clean=false;
                var preset=MakePreset(template,doc.Size);
                doc.Items=preset.Items;
                field=doc.Items[0].Data??DataFields["memory"];picked.Add(doc.Items[0]);
                if(new[]{"我的小组件","处理器双环","额度仪表","内存趋势"}.Contains(doc.Name))doc.Name=preset.Name;
                Refresh();
            }
        }
    }
}
