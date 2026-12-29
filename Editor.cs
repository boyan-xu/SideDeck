using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Collections.Generic;
using System.IO;
using System.Globalization;

partial class Probe {
    partial class Studio {
        Canvas desk,board,rim;
        Border toolbar,tray;
        TextBlock edgeInfo;
        int cols,rows;
        double width,height,unit,ox,oy,zoom;
        bool dragging,adding,folded,confirm;
        string query="";
        Brush backdrop;
        const string Frost="#EC202124";
        void SetupDesk(){
            Rect area=SystemParameters.WorkArea;
            editor.Left=area.Left;editor.Top=area.Top;
            editor.Width=width=area.Width;editor.Height=height=area.Height;
            zoom=Math.Min(1,Math.Min((width-100)/1050,(height-135)/540));
            UpdateCapacity();
            foreach(var z in model.All)z.Arrange(cols,rows);
            backdrop=Gradient("#17353D","#10202A",45);
            if(!testing){
                try{
                    var path=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "Microsoft","Windows","Themes","TranscodedWallpaper");
                    if(File.Exists(path)){
                        var im=new System.Windows.Media.Imaging.BitmapImage();
                        im.BeginInit();im.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                        im.DecodePixelWidth=(int)Math.Min(3200,width*scale);im.UriSource=new Uri(path);im.EndInit();im.Freeze();
                        backdrop=new ImageBrush(im){Stretch=Stretch.UniformToFill};
                    }
                }catch(Exception){Report("Wallpaper unavailable, using local gradient");}
            }
            editor.PreviewMouseMove+=MoveOnDesk;
            editor.PreviewMouseLeftButtonUp+=ReleaseOnDesk;
            editor.LostMouseCapture+=(o,e)=>{if(dragging && !editor.IsMouseCaptured)CancelDrag();};
        }
        TextBox gallerySearch;
        Action undoLayout;
        void RememberLayout(params Zone[] zones){
            var saved=zones.Distinct().Select(z=>new {Zone=z,Items=z.Items.ToList(),
                Cells=z.Cells.ToDictionary(k=>k.Key,k=>new Cell(k.Value.X,k.Value.Y,k.Value.Size)),z.Across,z.Down}).ToList();
            undoLayout=()=>{
                if(saved.Any(a=>!model.All.Contains(a.Zone))){Status("区域已删除，无法撤销");return;}
                foreach(var a in saved){
                    a.Zone.Items=a.Items;a.Zone.Cells=a.Cells;a.Zone.Across=a.Across;a.Zone.Down=a.Down;
                }
                model.Selected=saved[0].Zone;UpdateCapacity();Changed();Status("已撤销布局操作");
            };
        }
        void RestoreLayout(){
            var restore=undoLayout;undoLayout=null;if(restore!=null)restore();
        }
        void DeskKey(KeyEventArgs e){
            if(authorLayer!=null){AuthorKey(e);return;}
            if(e.Key==Key.Escape){
                e.Handled=true;
                if(!dragging&&!adding&&gallerySearch!=null&&gallerySearch.IsKeyboardFocused&&query!=""){gallerySearch.Clear();return;}
                CloseEditor();return;
            }
            if(dragging||Keyboard.Modifiers!=ModifierKeys.Control)return;
            if(e.Key==Key.F){
                if(folded){folded=false;DrawTray();}
                gallerySearch.Focus();gallerySearch.SelectAll();e.Handled=true;
            }else if(e.Key==Key.Z&&!(Keyboard.FocusedElement is TextBox)&&undoLayout!=null){
                e.Handled=true;RestoreLayout();
            }
        }
        void CloseEditor(){
            if(authorLayer!=null){CancelAuthor();return;}
            if(dragging||adding){CancelDrag();return;}
            if(presetMenu!=null&&desk.Children.Contains(presetMenu)){desk.Children.Remove(presetMenu);return;}
            CommitSize();
            if(!model.All.Any(q=>q.Enabled)){Status("请先启用一个区域，或退出软件");return;}
            if(saver.IsEnabled)Save();
            undoLayout=null;editor.Hide();DropTrigger();blocked=true;
            if(current.Enabled)ShowPanel();else HidePanel();
        }
        static Border GlassBar(FrameworkElement item,double padding=8,double radius=24){
            var frame=Box(item,Frost,radius,padding,"#55FFFFFF");
            frame.Background=Gradient("#F1303234","#EC1A1B1E",100);
            Shadow(frame,22);return frame;
        }
        void BuildEditor(){
            ClearTime();adding=false;confirm=false;
            desk=Size(new Canvas{Background=backdrop},width,height);
            if(!(backdrop is ImageBrush)){
                for(int i=0;i<8;i++){
                    var oval=Size(new Ellipse{Fill=Gradient(i%2==0?"#4B52A295":"#475788B4","#00232D43",95)},width*1.4,height*1.35);
                    oval.RenderTransform=new RotateTransform(-26);At(desk,oval,-.42*width+i*.09*width,height*(.76+i*.066));
                }
                desk.ClipToBounds=true;
            }
            At(desk,Size(Box(null,"#49050910",0),width,height),0,0);
            board=Size(new Canvas(),width,height);At(desk,board,0,0);
            rim=Size(new Canvas(),width,height);At(desk,rim,0,0);
            desk.MouseLeftButtonDown+=(o,e)=>{
                if(authorLayer!=null||toolbar.IsMouseOver||tray.IsMouseOver)return;
                if(presetMenu!=null)desk.Children.Remove(presetMenu);
                Point p=e.GetPosition(desk);int side=Nearest(p);
                if(adding||Distance(p,side)<=38){
                    BeginEdge(null,4,p);e.Handled=true;
                }
            };
            editor.Content=desk;
            DrawCards();DrawBar();DrawTray();DrawRim();
            UpdateTime();
        }
        static void CenterTop(Canvas canvas,FrameworkElement el,double y){
            el.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            At(canvas,el,(canvas.Width-el.DesiredSize.Width)/2,y);
        }
        void DrawBar(){
            if(toolbar!=null)desk.Children.Remove(toolbar);
            var prev=Circle(0xe76b,()=>Step(-1),"上一个区域");
            var next=Circle(0xe76c,()=>Step(1),"下一个区域");
            var label=T(Sides[current.Side]+" "+current.Id,14,White,true);label.TextAlignment=TextAlignment.Center;
            var tabs=Row(prev,Size(label,80,30),next);
            var enabled=Button(T(current.Enabled?"已启用":"已停用",13,current.Enabled?"#71EDA2":Muted,true),()=>{
                if(!current.Enabled&&!model.Fits(current,current.Side,current.Start,current.Length)){
                    Status("与现有区域重叠，请先挪开");return;}
                current.Enabled=!current.Enabled;Changed();
            },74,32,"#24FFFFFF",16);
            var delay=Size(new TextBox{Text=current.Delay.ToString(),Foreground=Brushes.White,Background=Brushes.Transparent,
                BorderThickness=new Thickness(0),FontSize=14,VerticalContentAlignment=VerticalAlignment.Center,
                HorizontalContentAlignment=HorizontalAlignment.Center,CaretBrush=Brushes.White,ToolTip="悬停时间 50–1500 毫秒"},46,28);
            Action commit=()=>{int n;if(int.TryParse(delay.Text,out n)&&n!=current.Delay){
                current.Delay=Limit(n,50,1500);Dirty();}delay.Text=current.Delay.ToString();};
            delay.LostKeyboardFocus+=(o,e)=>commit();delay.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){commit();Keyboard.ClearFocus();}};
            var wait=Box(Row(M(T("悬停",12,Muted),10),delay,M(T("ms",12,Muted),0,0,10)),"#48000000",12);
            var add=Button(Row(Icon(0xe710,13),M(T("画触发区",13,White,true),6)),()=>{
                adding=!adding;DrawRim();
            },105,32,"#29FFFFFF",16);
            var del=Button(confirm?T("确认删除",12,"#FF968F",true):Icon(0xe74d,15),()=>{
                if(model.All.Count==1){Status("至少保留一个区域");return;}
                if(!confirm){confirm=true;DrawBar();return;}
                model.All.Remove(current);model.Selected=model.All[0];Changed();
            },confirm?72:32,32,"#29FFFFFF",16,"删除所选区域及其布局");
            var exit=Button(Icon(0xe7e8,15,"#FF9793"),Quit,32,32,"#26FFFFFF",16,"退出软件");
            var bar=Row(exit,M(tabs,12,0,8),enabled,M(wait,8,0,8),SizeSelector(),M(Button(T(current.Across==0?"网格 · 自动":current.Across+" × "+current.Down,12,White,true),
                    ShowPresets,92,32,"#2BFFFFFF",16,"选择列数和行数"),8),M(add,8),M(del,8),
                M(Button(T("完成",14,White,true),()=>{commit();CloseEditor();},82,34,"#087FF5",17),20));
            toolbar=GlassBar(bar,9,27);
            toolbar.LayoutTransform=new ScaleTransform(zoom,zoom);
            CenterTop(desk,toolbar,current.Side==1?height-90*zoom:32*zoom);
        }
        void Step(int by){
            Select(model.All[(model.All.IndexOf(current)+model.All.Count+by)%model.All.Count],false);
        }
        void DrawCards(){
            LocateDock();
            board.Children.Clear();ClearTime();
            foreach(int id in current.Items){
                int key=id;var c=baseline[id];
                var card=DashTile(id,c.Size);
                card.IsHitTestVisible=false;
                var holder=Box(card,"Transparent",0);
                holder.Cursor=Cursors.SizeAll;holder.ToolTip=Label(Kind(id))+" · 拖动调整位置";
                holder.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;BeginCard(key,false,e.GetPosition(desk));};
                var item=Size(new Canvas(),card.Width,card.Height);
                At(item,holder,0,0);
                if(Custom(Kind(id))&&recipes.ContainsKey(Kind(id))){
                    int definition=Kind(id);
                    var edit=Button(Icon(0xe70f,12),()=>OpenAuthor(definition),25,25,"#FF275E66",13,"编辑设计 · 同步所有实例");
                    At(item,edit,card.Width-20,-5);
                }
                var remove=Button(Icon(0xe738,12,"#232426"),()=>Remove(key),23,23,"#E5D2D2D3",12,"移除"+Label(Kind(id)));
                remove.MouseLeftButtonDown+=(o,e)=>e.Handled=true;
                At(item,remove,-6,-5);
                var grow=Button(Icon(0xe740,12),()=>ResizeCard(key),26,26,"#E64C4C51",13,"切换尺寸 · 小 / 中 / 大");
                grow.MouseLeftButtonDown+=(o,e)=>e.Handled=true;
                At(item,grow,card.Width-19,card.Height-19);
                item.LayoutTransform=new ScaleTransform(tileScale,tileScale);
                At(board,item,ox+c.X*unit,oy+c.Y*unit);
            }
            UpdateTime();
        }
        void ResizeCard(int id){
            Cell c=baseline[id];
            var wanted=new Cell(c.X,c.Y,(c.Size+1)%3);
            int w=current.Across>0?gridW:Math.Min(cols,Math.Max(gridW,c.X+wanted.W));
            int h=current.Down>0?gridH:Math.Min(rows,Math.Max(gridH,c.Y+wanted.H));
            wanted.X=Math.Min(c.X,w-wanted.W);wanted.Y=Math.Min(c.Y,h-wanted.H);
            var plan=Flow(baseline,id,wanted,w,h);
            if(plan==null&&current.Across==0)plan=Flow(baseline,id,wanted,Math.Min(w+1,cols),Math.Min(h+1,rows));
            if(plan==null){Status("空间不足，请切换更大的网格");return;}
            RememberLayout(current);current.Cells=plan;Changed();Status("已调整尺寸  ·  Ctrl + Z 撤销");
        }
        void DrawTray(){
            if(tray!=null)desk.Children.Remove(tray);
            var toggle=Button(Row(Icon(folded?0xe710:0xe70d,13),M(T(folded?"添加小组件":"收起组件库",13,White,true),6)),
                ()=>{folded=!folded;DrawTray();},126,32,"#26FFFFFF",16);
            gallerySearch=null;statusText=T(status,12,"#BBC0C8");
            if(folded)tray=GlassBar(Row(toggle,M(statusText,15,0,8)),7);
            else{
                var search=Size(new TextBox{Text=query,Foreground=Brushes.White,Background=Brushes.Transparent,
                    BorderThickness=new Thickness(0),FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,
                    CaretBrush=Brushes.White,ToolTip="搜索小组件"},125,30);
                gallerySearch=search;var field=new Grid();field.Children.Add(search);
                var placeholder=T("搜索小组件",12,Muted);placeholder.IsHitTestVisible=false;
                placeholder.Visibility=query.Length==0?Visibility.Visible:Visibility.Collapsed;
                field.Children.Add(placeholder);
                var find=Box(Row(M(Icon(0xe721,14,Muted),11,0,7),field),"#58000000",15,0,"#42FFFFFF");
                var previews=Size(new Canvas(),813,double.NaN);
                trayScroll=Size(Scroll(previews),815,TrayHeight());
                search.KeyDown+=(o,e)=>{if(e.Key==Key.Enter&&AuthorSearch(search.Text)){e.Handled=true;SearchAuthor(search.Text);}};
                Action refresh=()=>{FillGallery(previews,query,false);trayScroll.ScrollToTop();};
                refresh();search.TextChanged+=(o,e)=>{query=search.Text;placeholder.Visibility=query.Length==0?Visibility.Visible:Visibility.Collapsed;refresh();};
                var entries=Col();
                Action<string,int,string> category=(txt,icon,filter)=>{
                    var row=Row(M(filter=="ChatGPT"?ChatIcon(16):Icon(icon,15),12,0,10),T(txt=="ChatGPT"?"ChatGPT / Codex":txt,13,White,true));
                    var b=Size(Box(row,query==filter?"#32FFFFFF":"Transparent",10),167,34);
                    Tap(b,()=>{query=filter;DrawTray();});entries.Children.Add(b);
                };
                category("所有小组件",0xe80a,"");category("性能监控",0xe9d9,"性能监控");category("ChatGPT",0xe8bd,"ChatGPT");
                category("CPU",0xe9d9,"CPU");category("GPU",0xe9d9,"GPU");category("帧率",0xe9d9,"帧率");
                category("组合",0xe8a9,"组合");category("应用",0xe8b7,"应用");
                if(recipes.Count>0){
                    var mine=Button(T("我的组件   ·   "+recipes.Count,12,"#9BF1D9",true),()=>{query="自定义";DrawTray();},126,28,"#253DC6A8",14);
                    entries.Children.Insert(1,M(mine,6,2,0,4));
                }
                var sizes=SizeTabs(false);
                trayCategories=Size(Scroll(entries),167,TrayHeight()+1);
                var side=Col(find,M(trayCategories,0,10));
                var create=Button(T("＋  DIY 设计",12,"#9AF4DC",true),()=>OpenAuthor(0),105,28,"#3539B5A5",14,"添加小组件");
                var expand=Button(Icon(TrayHeight()>270?0xe73f:0xe740,13),()=>{trayExtent=TrayHeight()>270?269:MaxTray();DrawTray();},34,28,"#2BFFFFFF",14,"放大 / 还原组件库");
                var main=Col(Ends(M(T("样式预览   ·   示例数据",13,"#CCD0D2",true),7),Row(create,M(sizes,12),M(expand,12))),M(trayScroll,0,6));
                side.VerticalAlignment=VerticalAlignment.Top;
                trayRule=Size(Box(null,Line,0),1,TrayHeight()+39);
                var row1=Row(side,M(trayRule,18,0,13),main);
                var revert=Button(T("撤销布局",12),RestoreLayout,86,30,"#34465C",15,"撤销上次放置、移除、缩放或换网格");
                revert.IsEnabled=undoLayout!=null;revert.Opacity=revert.IsEnabled?1:.4;
                var foot=Ends(Row(T("点击添加，或拖到边缘网格",13,White,true),M(statusText,20)),Row(revert,M(toggle,8)));
                tray=GlassBar(Col(row1,M(Size(Box(null,Line,0),double.NaN,1),0,12,0,12),foot),20,29);
                Grip();
            }
            tray.LayoutTransform=new ScaleTransform(zoom,zoom);
            tray.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            CenterTop(desk,tray,TrayTop());
            Reveal(tray,current.Side==3?-12:12);
        }
        double Distance(Point p,int side){
            return new[]{p.X,p.Y,width-p.X,height-p.Y}[side];
        }
        int Nearest(Point p){return Enumerable.Range(0,4).OrderBy(i=>Distance(p,i)).First();}
        int Along(Point p,int side){
            return Limit((int)Math.Round(100*(side%2==0?p.Y/height:p.X/width)),0,100);
        }
        void DrawRim(){
            rim.Children.Clear();
            for(int i=0;i<4;i++){
                bool v=i%2==0;
                var track=Size(Box(null,adding?"#9961B6FF":"#20FFFFFF",5),v?7:width,v?height:7);
                track.Cursor=Cursors.Cross;At(rim,track,i==2?width-7:0,i==3?height-7:0);
            }
            foreach(Zone z in model.All.OrderBy(z=>z==current))DrawEdge(z);
            string hint=adding?"按住鼠标拖出新触发区 · Esc 取消":Sides[current.Side]+"   "+current.Start+"–"+current.End+
                "%    ·    宽 "+current.Depth+" px    ·    拖动空白边缘新建，拉两端调长度，拉内侧调宽度";
            edgeInfo=T(hint,12,"#F0F1F5",true);
            CenterTop(rim,Box(M(edgeInfo,13,4,13,4),"#AD12161A",13),current.Side==1?height-120*zoom:90*zoom);
        }
        void DrawEdge(Zone z){
            int side=z.Side;bool v=side%2==0,far=side>=2;
            double span=(v?height:width)/100,from=span*z.Start,len=span*z.Length;
            double d=z.Depth/scale,pos=far?(v?width:height)-d:0;
            bool active=z==current;
            Action<FrameworkElement,int,double,double> part=(item,op,a,b)=>{
                item.Cursor=op==0?Cursors.SizeAll:(op==3)==v?Cursors.SizeWE:Cursors.SizeNS;
                item.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;BeginEdge(z,op,e.GetPosition(desk));};
                At(rim,item,v?b:a,v?a:b);
            };
            if(dragging&&changing==null){
                double targetDepth=Math.Max(90,d);
                var guide=Size(Box(null,active?"#243E9EFF":"#4E3E9EFF",14,0,"#8886CBFF"),v?targetDepth:len,v?len:targetDepth);
                guide.IsHitTestVisible=false;At(rim,guide,v?(far?width-targetDepth:0):from,v?from:(far?height-targetDepth:0));
            }
            var line=Size(Box(null,z.Enabled?(active?"#C11D89FF":"#905181A2"):"#99858A91",6,0,active?"#EDB6E1FF":"#55FFFFFF"),
                v?d:len,v?len:d);
            line.ToolTip=z.Title+" · 拖到其他边缘";part(line,0,from,pos);
            if(!active){
                var text=T(Sides[z.Side]+" "+z.Id+(z.Enabled?"":" · 停用"),11,"#E2EBF6",true);
                text.TextAlignment=TextAlignment.Center;
                var tag=Size(Box(text,"#DD1B2936",12,0,"#6692BADA"),92,24);
                tag.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;Select(z,false);};tag.Cursor=Cursors.Hand;
                At(rim,tag,v?(far?width-d-100:d+8):Bound(from+len/2-46,0,width-92),
                    v?Bound(from+len/2-12,0,height-24):(far?height-d-32:d+8));
                return;
            }
            for(int i=0;i<2;i++){
                var dot=Size(Box(null,"White",8,0,"#B3308EFF"),15,15);
                dot.ToolTip="拖动改变长度";
                part(dot,i+1,Math.Min(span*100-15,Math.Max(0,from+i*len-7)),Math.Max(0,Math.Min((v?width:height)-15,pos+d*.5-7)));
            }
            var handle=Size(Box(null,"#F3FAFCFF",5,0,"#819FBCD0"),v?9:30,v?30:9);
            handle.ToolTip="拉向屏幕内侧调宽触发范围";
            part(handle,3,from+len*.5-15,far?pos-5:d-4);
        }
        Point origin;
        Zone changing,old,prior;
        int partId,widgetId,librarySize=-1;
        int LibrarySize(int kind){return librarySize<0?PreferredSize(kind):librarySize;}
        bool fromTray,moved;
        Cell target;
        Border ghost;
        static Zone CopyZone(Zone z){return new Zone{Id=z.Id,Start=z.Start,Length=z.Length,Depth=z.Depth,Side=z.Side,Enabled=z.Enabled};}
        void BeginEdge(Zone z,int part,Point p){
            prior=current;origin=p;partId=part;widgetId=-1;
            if(z==null){
                int side=Nearest(p),t=Along(p,side);
                z=new Zone{Id=model.All.Max(q=>q.Id)+1,Side=side,Depth=20};
                if(!model.Place(z,side,t-2,4,false)&&!model.Place(z,side,t,4,false)&&!model.Place(z,side,t-4,4,false)){
                    Status("与已有区域重叠");return;}
                model.All.Add(z);
            }
            changing=z;old=CopyZone(z);model.Selected=z;adding=false;
            DrawCards();DrawBar();DrawRim();DrawTray();
            dragging=true;editor.CaptureMouse();
        }
        void DragEdge(Point p){
            int side=old.Side,start=old.Start,len=old.Length,t=Along(p,side);
            int delta=t-Along(origin,side);
            switch(partId){
            case 0:
                side=Nearest(p);start=side==old.Side?start+delta:Along(p,side)-len/2;break;
            case 1:start=Limit(start+delta,0,old.End-4);len=old.End-start;break;
            case 2:len=Limit(len+delta,4,100-start);break;
            case 3:changing.Depth=Limit(old.Depth+(int)Math.Round((Distance(p,side)-Distance(origin,side))*scale),4,64);break;
            case 4:
                int anchor=Along(origin,side);len=Math.Max(4,Math.Abs(t-anchor));
                start=Math.Min(t,anchor);break;
            }
            bool ok=model.Place(changing,side,start,len,partId==0);
            LocateDock();MoveBoard();DrawRim();if(!ok)edgeInfo.Text="已到其他区域边界";
        }
        Zone EdgeAt(Point p){
            return model.All.Where(z=>Distance(p,z.Side)<=Math.Max(dragging&&changing==null?90:32,z.Depth/scale+8) &&
                Along(p,z.Side)>=z.Start && Along(p,z.Side)<z.End).OrderByDescending(z=>z==current).FirstOrDefault();
        }
        void BeginCard(int id,bool library,Point p){
            if(presetMenu!=null)desk.Children.Remove(presetMenu);
            ghost=null;proposal=null;prior=current;sourceKey=id;origin=p;changing=null;widgetId=library&&id>=6?FreeId(current,id):id;fromTray=library;moved=false;target=null;
            editor.Focus();dragging=true;if(!editor.CaptureMouse())CancelDrag();
        }
        void MoveOnDesk(object sender,MouseEventArgs e){
            if(!dragging)return;
            Point p=e.GetPosition(desk);
            if(changing!=null){DragEdge(p);return;}
            if(!moved && (origin-p).Length<5)return;
            if(!moved){moved=true;tray.Visibility=Visibility.Hidden;DrawRim();}
            PreviewDrop(p);
        }
        void ReleaseOnDesk(object sender,MouseButtonEventArgs e){
            if(!dragging)return;
            Point p=e.GetPosition(desk);
            if(p.X<0||p.Y<0||p.X>=width||p.Y>=height){CancelDrag();return;}
            if(changing==null && (origin-p).Length>=5)moved=true;
            if(changing==null && moved)PreviewDrop(p);
            dragging=false;editor.ReleaseMouseCapture();e.Handled=true;
            if(changing==null){
                if(!moved&&fromTray){Add(widgetId,LibrarySize(Kind(widgetId)));return;}
                if(moved){CommitDrop();return;}
                BuildEditor();return;
            }
            Changed();
        }
        void CancelDrag(){
            if(dragging&&changing==null)model.Selected=prior;
            if(dragging && changing!=null){
                if(partId==4)model.All.Remove(changing);
                else{changing.Side=old.Side;changing.Start=old.Start;changing.Length=old.Length;changing.Depth=old.Depth;}
                model.Selected=prior;
            }
            dragging=false;editor.ReleaseMouseCapture();BuildEditor();Status("已取消拖动");
        }
        Zone testPoint;
        static void ExportView(Window w,string name){
            var body=(FrameworkElement)w.Content;body.UpdateLayout();
            double factor=Math.Min(1,1550/w.Width);
            var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(w.Width*factor),
                (int)Math.Ceiling(w.Height*factor),96*factor,96*factor,PixelFormats.Pbgra32);
            image.Render(body);
            SavePreview(image,name);
            Write(K.Beat,Now);
        }
        void ExportTray(Border bar,string name="Widget-Gallery.png"){
            var top=bar.TranslatePoint(new Point(),desk);
            var rect=new Int32Rect((int)top.X-8,(int)top.Y-8,(int)bar.DesiredSize.Width+16,(int)bar.DesiredSize.Height+16);
            var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)width,(int)height,96,96,PixelFormats.Pbgra32);
            bmp.Render(desk);
            SavePreview(new System.Windows.Media.Imaging.CroppedBitmap(bmp,rect),name);
            Write(K.Beat,Now);
        }
        static void SavePreview(System.Windows.Media.Imaging.BitmapSource image,string name){
            var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
            var directory=System.IO.Path.GetFullPath(System.IO.Path.Combine(Home,"..","..","outputs"));
            if(Directory.Exists(directory))
                using(var stream=File.Create(System.IO.Path.Combine(directory,name)))png.Save(stream);
        }
        void BeginChecks(){
            try{
                ChatSource.Check();
                Zone orig=current;
                Require(orig.Cells[0].Y==orig.Cells[1].Y && orig.Cells[2].Size==DefaultSize(2),"migration");
                var group=new Zone{Items=new List<int>{3,4,2,1}};
                group.Cells.Add(3,new Cell(2,1,0));group.Cells.Add(4,new Cell(3,1,0));group.Cells.Add(2,new Cell(2,2,2));
                group.Arrange(10,6);
                Require(group.Cells[1].X==2 && group.Cells[1].Y==4,"append below offset group");
                Require(model.Hit(999,500,1000,1000)==orig && model.Hit(900,500,1000,1000)==null,"bounds");
                BeginEdge(null,4,new Point(width*.2,2));DragEdge(new Point(width*.6,2));
                var z=current;
                Require(EdgeAt(new Point(width*.43,2))==z,"edge drop");
                Require(z.Side==1&&z.Start==20&&z.Length==40,"draw");
                dragging=false;editor.ReleaseMouseCapture();
                Require(!model.Place(z,orig.Side,orig.Start,orig.Length,false),"overlap");
                BeginEdge(z,3,new Point(width*.3,20));DragEdge(new Point(width*.3,35));
                Require(z.Depth>20,"width");CancelDrag();Require(z.Depth==20,"undo");
                foreach(int side in new[]{0,1,2,3}){
                    Require(model.Place(z,side,10,15,false),"edge move");
                    Require(model.Hit(new[]{0,150,999,150}[side],new[]{150,0,150,999}[side],1000,1000)==z,"edge hit");
                }
                z.Enabled=false;
                Require(model.Hit(150,999,1000,1000)==null,"disabled");
                z.Depth=31;z.Delay=270;
                z.Items.AddRange(new[]{6,3,4,2,1,0,5,7,8,9,10,11,110,106});z.Arrange(cols,rows);
                foreach(var cell in z.Cells.Values)Require(!z.Cells.Values.Any(c=>c!=cell && cell.Touches(c)),"collision");
                orig.Across=4;orig.Down=3;
                model.Block=76;model.Save(file);orig.Across=orig.Down=0;
                var read=Layout.Load(file);
                Require(read.All[0].Across==4&&read.All[0].Down==3&&read.Block==76 && read.All.Count==2 && read.Selected.Items.SequenceEqual(z.Items) && !read.Selected.Enabled &&
                    read.Selected.Depth==31 && read.Selected.Delay==270 && read.Selected.Length==15 &&
                    read.Selected.Cells.All(p=>p.Value.X==z.Cells[p.Key].X && p.Value.Y==z.Cells[p.Key].Y &&
                    p.Value.Size==z.Cells[p.Key].Size),"roundtrip");
                File.Delete(file);
                BuildEditor();Require(board.Children.Count==14 && FreeId(current,10)==210,"variant instances");
                for(int i=0;i<Names.Length;i++)for(int j=0;j<3;j++)
                    DashTile(i,j).Measure(new Size(340,340));
                ToggleTimer();Require(timerEnd!=0,"timer");ResetTimer();
                z.Items.Clear();z.Cells.Clear();z.Items.AddRange(new[]{6,10,11,12,13});z.Arrange(cols,rows);
                if(cols>=4){z.Cells[10]=new Cell(2,0,0);z.Cells[11]=new Cell(3,0,0);z.Cells[12]=new Cell(2,1,0);z.Cells[13]=new Cell(3,1,0);}z.Enabled=true;
                model.Place(z,0,12,48,false);BuildEditor();editor.UpdateLayout();
                CheckDock(orig,z);
                Write(K.Beat,Now);
                CheckGallery();
                CheckAttention();
                ShowPresets();editor.UpdateLayout();ExportView(editor,"Widget-Grid.png");ShowPresets();
                query="Codex";DrawTray();editor.UpdateLayout();ExportTray(tray,"Widget-Codex.png");
                query="应用";DrawTray();editor.UpdateLayout();ExportTray(tray,"Widget-Ranks.png");
                query="";DrawTray();
                editor.UpdateLayout();ExportTray(tray);
                ExportView(editor,"Widget-Editor.png");
                CheckAuthor();
                CloseEditor();PlaceSlide(1);panel.UpdateLayout();ExportView(panel,"Widget-Panel.png");
                showingPicker=true;BuildPanel();panel.UpdateLayout();ExportView(panel,"Widget-Picker.png");showingPicker=false;
                Report("CHECK desktop draw, migration, overlap, four hit boundaries, disabled, 2D persistence, 53 types x3, concurrent variants, duplicates and picker OK");
                FinishHide();blocked=false;testPoint=orig;
                CheckEdge(false);
                var later=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(420)};
                later.Tick+=(o,e)=>{
                    later.Stop();
                    try{
                        Require(strip.IsVisible&&!panel.IsVisible,"dwell");
                        Require(Math.Abs(strip.Height-screenH*orig.Length/100.0)<1&&Math.Abs(strip.Width-orig.Depth/scale)<1,"rail tracks trigger");
                        foreach(int side in new[]{0,1,2,3}){
                            var probe=new Zone{Side=side,Start=18,Length=45,Depth=10};
                            ShowRail(probe);strip.UpdateLayout();
                            bool vertical=side%2==0;
                            Require(Math.Abs((vertical?strip.Height:strip.Width)-(vertical?screenH:screenW)*.45)<1 &&
                                Math.Abs((vertical?strip.Top:strip.Left)-(vertical?screenH:screenW)*.18)<1,"all rail bounds");
                        }
                        Report("CHECK reflective rail all four edges OK");
                        Select(orig,true);
                        Require(!strip.IsVisible&&panel.IsVisible,"expand");
                        MotionCheck();
                    }catch(Exception ex){Report("CHECK ERROR "+ex);app.Shutdown(1);}
                };
                later.Start();
            }catch(Exception ex){Report("CHECK ERROR "+ex);app.Shutdown(1);}
        }
    }
}
