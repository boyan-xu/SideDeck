using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

partial class Probe {
    partial class Studio {
        void CheckDesign(int placed){
            Write(K.Beat,Now);
            int before=recipes.Count;
            int previousBlock=model.Block;model.Block=104;
            OpenAuthor(0);editor.UpdateLayout();
            Require(designer!=null&&authorLayer!=null&&!saveButton.IsEnabled,"empty design");
            designer.CheckScale();designer.Exercise();
            designer.ClickControl(saveButton);editor.UpdateLayout();Write(K.Beat,Now);
            Require(authorLayer==null&&current.Items.Count==placed&&recipes.Count==before+1,"library only");
            int id=recipes.Keys.Max();
            var saved=recipes[id];
            var store=new Studio(104){widgetFolder=widgetFolder};store.ReadRecipes();
            Require(store.recipes[id].Source==saved.Source&&store.PreferredSize(id)==1&&store.UsesChat(id),"reload visual definition");
            foreach(int f in new[]{0,1,2})Require(Picture(id,f).PixelWidth==(f==0?224:472),"visual gallery format");
            var snapshot=Picture(id,1);
            OpenAuthor(id);designer.Revise();CommitAuthor();
            Require(snapshot!=Picture(id,1)&&!UsesChat(id)&&UsesHardware(new LiveTile{Id=id}),"revise and invalidate");
            editor.UpdateLayout();
            var selected=(Canvas)trayScroll.Content;
            var mine=selected.Children.OfType<Border>().Single(b=>b.Tag is int&&(int)b.Tag==id);
            var hwnd=new System.Windows.Interop.WindowInteropHelper(editor).Handle;
            Designer.ClickInWindow(editor,hwnd,mine);
            Require(liveTiles.Any(t=>t.Id==id&&t.Host.Child is Art),"placed design");Remove(id);
            Require(current.Items.Count==placed,"placement restored");
            undoLayout();undoLayout=null;
            Require(current.Items.Contains(id),"restore removed tile");Remove(id);undoLayout=null;
            File.Delete(RecipeFile(id));recipes.Remove(id);
            OpenAuthor(0);designer.QuickAdd();
            int quick=recipes.Keys.Max();
            Require(authorLayer==null&&current.Items.Contains(quick)&&recipes[quick].Board.Items[0].Data.Key=="gpu","quick place");
            editor.UpdateLayout();
            var item=(Canvas)board.Children[current.Items.IndexOf(quick)];
            var edit=item.Children.OfType<Border>().Single(b=>((string)b.ToolTip??"").StartsWith("编辑设计"));
            // The tray may cover the board on a small screen. Collapse it before clicking the pencil.
            folded=true;DrawTray();
            Designer.ClickInWindow(editor,new System.Windows.Interop.WindowInteropHelper(editor).Handle,edit);
            Require(designer!=null&&authorId==quick,"pencil opens placed design");
            CancelAuthor();RestoreLayout();
            Require(current.Items.Count==placed&&!current.Items.Contains(quick)&&recipes.ContainsKey(quick),"undo quick place only");
            File.Delete(RecipeFile(quick));recipes.Remove(quick);model.Block=previousBlock;folded=false;query="";BuildEditor();
            Report("CHECK quick place, reopen with pencil and undo layout while retaining definition OK");
            Report("CHECK visual editor sources, shapes, drop, 8 handles, nested groups, undo, redo, save, edit, placement and isolation OK");
            Write(K.Beat,Now);
        }
        sealed partial class Designer {
            void Capture(string file){
                host.editor.UpdateLayout();
                var view=host.authorBox;
                var bmp=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth),(int)Math.Ceiling(view.ActualHeight),96,96,PixelFormats.Pbgra32);
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen()){
                    dc.DrawRoundedRectangle(view.Background,null,new Rect(0,0,view.ActualWidth,view.ActualHeight),22,22);
                    var child=(FrameworkElement)view.Child;
                    dc.DrawRectangle(new VisualBrush(child),null,new Rect(22,22,child.ActualWidth,child.ActualHeight));
                }
                bmp.Render(visual);
                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                using(var stream=File.Create(Path.Combine(Home,file)))enc.Save(stream);
            }
            static Vector Extent(FrameworkElement element){
                return element.PointToScreen(new Point(element.ActualWidth,element.ActualHeight))-element.PointToScreen(new Point());
            }
            static Vector Exact(FrameworkElement element){
                var source=PresentationSource.FromVisual(element);
                var b=element.TransformToAncestor(source.RootVisual).TransformBounds(new Rect(element.RenderSize));
                return source.CompositionTarget.TransformToDevice.Transform(new Vector(b.Width,b.Height));
            }
            static byte[] Pixels(FrameworkElement element){
                var bmp=new RenderTargetBitmap((int)element.ActualWidth,(int)element.ActualHeight,96,96,PixelFormats.Pbgra32);
                var v=new DrawingVisual();
                using(var dc=v.RenderOpen()){
                    dc.DrawRectangle(new VisualBrush(element){ViewboxUnits=BrushMappingMode.Absolute,
                        Viewbox=new Rect(element.RenderSize)},null,new Rect(element.RenderSize));
                }
                bmp.Render(v);var bytes=new byte[bmp.PixelHeight*bmp.PixelWidth*4];
                bmp.CopyPixels(bytes,bmp.PixelWidth*4,0);return bytes;
            }
            public void CheckScale(){
                var original=host.model.Selected;int block=host.model.Block;
                var saved=doc;
                int id=CustomEnd-1000;int tests=0;double worst=0;
                foreach(int n in new[]{64,104,160,160}){
                    host.model.Block=n;
                    for(int i=0;i<3;i++){
                        Write(K.Beat,Now);
                        var z=new Zone{Id=1,Side=2,Start=20,Length=40};
                        if(tests>=9){z.Across=(int)(host.width/70)+2;z.Down=6;}
                        host.model.Selected=z;
                        doc=new Design{Size=i};Preset(0);
                        if(!clean)TogglePreview();
                        host.editor.UpdateLayout();
                        var area=Extent(card);var inside=Extent(art);var frame=Exact(card);var ink=Exact(art);
                        var recipe=Recipe.Parse(doc.Source());host.recipes[id]=recipe;
                        z.Items.Add(id);z.Cells[id]=new Cell(0,0,i);
                        host.BuildPanel();host.PlaceSlide(1);host.panel.Show();host.panel.UpdateLayout();
                        var placed=host.liveTiles.Single(t=>t.Id==id).Host;
                        var image=(Art)placed.Child;image.Source=examples;image.InvalidateVisual();
                        host.panel.UpdateLayout();
                        var actual=Extent(placed);
                        double delta=(area-actual).Length;
                        worst=Math.Max(worst,delta);
                        Require(delta==0&&(inside-Extent(image)).Length<=Math.Sqrt(2)&&(frame-Exact(placed)).Length<.01&&(ink-Exact(image)).Length<.01,
                            "screen size "+area+" vs "+actual+" exact "+frame+" vs "+Exact(placed)+" inner "+ink+" vs "+Exact(image));
                        var content=Pixels(art);
                        Require(content.Any(v=>v>0)&&content.SequenceEqual(Pixels(image)),"text or shape mismatch "+n+" "+i);
                        if(n==104)Report("CHECK physical "+i+" editor="+area+" panel="+actual);
                        if(tests>=9)Require(actual.X<doc.W*n/112,"work area fit");
                        host.panel.Hide();z.Cells.Clear();z.Items.Clear();
                        TogglePreview();host.editor.UpdateLayout();
                        foreach(var grip in surface.Children.OfType<Border>().Where(b=>b.Tag is int)){
                            Point point=grip.TranslatePoint(new Point(7,7),paper);
                            DependencyObject hit=paper.InputHitTest(point) as DependencyObject;
                            while(hit!=null&&hit!=grip)hit=VisualTreeHelper.GetParent(hit);
                            Require(hit==grip,"handle hit "+grip.Tag+" at "+point+" size "+n+"/"+i);
                        }
                        SetZoom(true);host.editor.UpdateLayout();
                        Require(surface.Children.OfType<Border>().Count(b=>b.Tag is int)==8,"grip count");
                        string source=doc.Source();
                        Nudge(1,0,1);Require(doc.Source()!=source,"keyboard nudge");
                        History(false);Require(doc.Source()==source,"nudge undo");
                        SetZoom(false);host.editor.UpdateLayout();
                        Require((Exact(card)-frame).Length<.01,"return to actual size");
                        tests++;
                    }
                }

                host.recipes.Remove(id);host.model.Selected=original;host.model.Block=block;
                doc=saved;undo.Clear();redo.Clear();picked.Clear();clean=false;field=DataFields["cpu"];Refresh();
                Report("CHECK "+tests+" editor vs live panel, frame + artwork pixels, max screen delta "+worst+" px, DPI "+host.scale);
            }
            public void ClickControl(FrameworkElement target){
                ClickInWindow(host.editor,new System.Windows.Interop.WindowInteropHelper(host.editor).Handle,target);
            }
            public static void ClickInWindow(Window window,IntPtr hwnd,FrameworkElement target){
                window.UpdateLayout();
                Point at=target.PointToScreen(new Point(target.ActualWidth/2,target.ActualHeight/2));
                var local=new System.Drawing.Point((int)at.X,(int)at.Y);
                Require(ScreenToClient(hwnd,ref local),"mouse test window");
                var pos=new IntPtr(local.X|(local.Y<<16));IntPtr result;
                foreach(uint msg in new uint[]{0x200,0x201,0x202})
                    Require(SendMessageTimeout(hwnd,msg,new IntPtr(msg==0x201?1:0),pos,2,250,out result)!=IntPtr.Zero,"editor click");
            }
            public void QuickAdd(){
                ClickControl(templates.Children.OfType<Border>().First(b=>(string)b.Tag=="number"));
                ClickControl(surface);
                ClickControl(sources.Children.OfType<Border>().First(b=>(string)b.Tag=="gpu"));
                ClickControl((FrameworkElement)insertMode.Children[1]);
                ClickControl(templates.Children.OfType<Border>().First(b=>(string)b.Tag=="ring"));
                Require(picked.Single().Data.Key=="gpu"&&picked[0].CenterValue&&doc.Items.Count==1,"restyle keeps data");
                ClickControl(placeButton);
            }
            void MouseFlow(){
                ClickControl(templates.Children.OfType<Border>().First(b=>(string)b.Tag=="ring"));
                Require(picked.Count==1&&picked[0].CenterValue,"click ring");
                ClickControl(surface);Require(choosing,"open data by clicking center");
                Capture("DIY-Data.png");
                var gpu=sources.Children.OfType<Border>().First(b=>(string)b.Tag=="gpu");
                var mouse=System.Windows.Input.Mouse.PrimaryDevice;
                gpu.RaiseEvent(new System.Windows.Input.MouseEventArgs(mouse,1){RoutedEvent=UIElement.MouseEnterEvent});
                Require(art.Model.Items[0].Data.Key=="gpu"&&doc.Items[0].Data.Key=="cpu","hover isolation");
                gpu.RaiseEvent(new System.Windows.Input.MouseEventArgs(mouse,2){RoutedEvent=UIElement.MouseLeaveEvent});
                Require(art.Model==doc,"leave preview");

                ClickControl(sources.Children.OfType<Border>().First(b=>(string)b.Tag=="gpu"));
                Require(!choosing&&picked[0].Data.Key=="gpu"&&Recipe.Parse(doc.Source()).Board.Items[0].CenterValue,"click GPU");
                Capture("DIY-Value.png");
                ClickControl((FrameworkElement)actions.Children[1]);Require(!picked[0].CenterValue,"toggle value");
                ClickControl(previewToggle);Require(clean,"enter preview");
                ClickControl((FrameworkElement)actions.Children[0]);Require(!clean,"exit preview");
                ClickControl((FrameworkElement)actions.Children[4]);Require(doc.Items.Count==0,"delete via mouse");
                Insert("number",new Point(500,500),true);
                Insert("number",new Point(500,500),true);
                Require(!doc.Items[0].Area.IntersectsWith(doc.Items[1].Area),"second reading is visible");
                picked=doc.Items.ToList();Delete();
                field=DataFields["cpu"];undo.Clear();Refresh();
                Report("CHECK editor native mouse route: ring, center, GPU, value toggle, preview and delete OK");
            }
            void CheckGuides(){
                var original=doc;
                foreach(bool zoomed in new[]{false,true}){
                    var top=Create("bar",DataFields["cpu"]);top.Area=new Rect(110,180,640,150);top.Weight=12;
                    var ring=Create("ring",DataFields["gpu"]);ring.CenterValue=true;ring.Color=Palette[1];
                    ring.Area=new Rect(170,535,240,240);
                    doc=new Design{Size=2,Items={top,ring}};enlarged=zoomed;Select(ring);
                    var g=new Gesture{Start=new Point(290,655),Box=ring.Area,Before=new[]{ring.Area},Moved=true};
                    var lines=surface.Children.OfType<System.Windows.Shapes.Line>();
                    var right=new Point(635,655);
                    PreviewDrag(g,right);
                    Require(ring.Area.Right==top.Area.Right&&g.GuideX==750,"peer right edge");
                    Require(lines.Count()==1&&lines.First().StrokeDashArray.Count==2&&!lines.First().IsHitTestVisible,"vertical dashed guide");
                    if(zoomed)Capture("DIY-Align-Right.png");
                    PreviewDrag(g,new Point(553,655));
                    Require(lines.Count()==0&&ring.Area.X==433,"leave magnet");
                    var middle=new Point(435,655);
                    PreviewDrag(g,middle);
                    Require(ring.Area.X+ring.Area.Width/2==top.Area.X+top.Area.Width/2&&g.GuideX==430,"peer center");
                    if(zoomed)Capture("DIY-Align-Center.png");
                    Complete(g,middle);
                    Require(!lines.Any()&&Recipe.Parse(doc.Source()).Board.Items[1].Area.X==310,"commit snap and clear guides");
                    var grip=new Gesture{Handle=5,Box=ring.Area,Before=new[]{ring.Area},Moved=true};
                    PreviewDrag(grip,new Point(195,0));
                    Require(ring.Area.Right==750&&ring.Area.Left==310&&lines.Count()==1,"resize moving edge only");
                    gesture=grip;Abort();
                    Require(!lines.Any()&&ring.Area.Right==550,"cancel resize restores edge");
                    var both=new Gesture{Start=new Point(430,655),Box=ring.Area,Before=new[]{ring.Area},Moved=true};
                    PreviewDrag(both,new Point(873,260));
                    Require(ring.Area.Left==750&&ring.Area.Top==135&&lines.Count()==2,"adjacent edge and horizontal center");
                    gesture=both;Abort();
                    var drop=new Gesture{Kind="number",Moved=true};
                    var at=new Point(435,864);
                    Select(top);PreviewDrag(drop,at);
                    Require(drop.GuideX==430&&lines.Any(),"insert snaps to previously selected peer");
                    var preview=surface.Children.OfType<Art>().Single().Model.Items[0].Area;
                    Release();Complete(drop,at);
                    Require(picked.Single().Area==preview&&!lines.Any(),"drop equals preview");
                    Write(K.Beat,Now);
                }
                doc=original;enlarged=false;picked.Clear();field=DataFields["cpu"];undo.Clear();redo.Clear();Refresh();
                Report("CHECK dashed alignment 1:1 and zoom, right/adjacent/centres, resize, insert, release, cancel, roundtrip OK");
            }
            public void Exercise(){
                var blank=new Studio(104){reading=new Sample(),chat=new ChatSource.Snapshot()};
                Require(DataFields["gpu"].Show(blank)=="—"&&DataFields["week"].Show(blank)=="—","honest missing");
                Require(DataFields["five"].Show(examples)=="76%"&&DataFields["week"].Show(examples)=="48%","quota values");
                examples.chat.Windows.First().Reset=DateTime.UtcNow.AddMinutes(-1);
                Require(DataFields["five"].Show(examples)=="—","expired quota");
                examples.chat.Windows.First().Reset=DateTime.UtcNow.AddHours(3);
                foreach(var d in DataFields.Values){
                    d.Show(examples);
                    foreach(string kind in Shapes.Where(k=>Supports(k,d))){
                        var item=Create(kind,d);item.Area=new Rect(60,60,880,880);
                        var temp=new Design{Items={item}};
                        var parsed=Recipe.Parse(temp.Source());
                        Require(parsed.Board.Source()==temp.Source()&&parsed.Sensors==(item.Data!=null&&d.Hardware),"roundtrip "+d.Key);
                    }
                }
                Write(K.Beat,Now);
                CheckGuides();Resize(0);Capture("DIY-Start.png");MouseFlow();
                foreach(string kind in Shapes){
                    Insert(kind,new Point(500,500));host.editor.UpdateLayout();
                    Require(art.ActualWidth>0&&doc.Items.Count==1,"shape "+kind);Delete();
                }
                Complete(new Gesture{Kind="text",Moved=true},new Point(500,210));
                Complete(new Gesture{Data=DataFields["cpu"],Moved=true},new Point(785,210));
                Capture("DIY-Text.png");
                Require(doc.Items.Count==1&&picked[0].Text=="CPU"&&picked[0].Data.Key=="cpu","text drop");
                Complete(new Gesture{Kind="ring",Moved=true},new Point(500,590));
                Complete(new Gesture{Data=DataFields["gpu"],Moved=true},new Point(550,550));
                Require(doc.Items.Count==2&&picked[0].Data.Key=="gpu","gauge drop");
                for(int i=-1;i<9;i++){
                    if(i==4)continue;
                    var g=new Gesture{Handle=i,Box=Selection(),Before=picked.Select(p=>p.Area).ToArray(),Moved=true,Start=new Point(500,500)};
                    Apply(g,new Point(-1000,1500));
                    Recipe.Parse(doc.Source());Restore(g);
                }
                double guide;
                Require(Snap(doc.Items[0].Area.Left+2,170,true,out guide)==doc.Items[0].Area.Left&&guide==doc.Items[0].Area.Left,"peer snap");
                var snap=new Gesture{Box=new Rect(100,100,200,200),Start=new Point(200,200)};
                Require(TransformBox(snap,new Point(505,496))==new Rect(400,400,200,200),"center snap");
                Select(doc.Items[0],true);Group();
                Insert("number",new Point(510,610));Select(doc.Items[0],true);Group();
                Require(doc.Items[0].Group.Contains(".")&&picked.Count==3,"nested grouping");
                var shift=new Gesture{Before=picked.Select(p=>p.Area).ToArray(),Handle=8,Box=Selection(),Start=new Point(1000,1000),Moved=true};
                string old=doc.Source();Complete(shift,new Point(777,799));
                Require(doc.Source()!=old,"multi resize");History(false);Require(doc.Source()==old,"undo");
                History(true);Select(doc.Items.First());Ungroup();Require(!doc.Items[0].Group.Contains("."),"ungroup");
                Preset(0);Capture("DIY-Rings.png");Resize(2);Preset(2);Capture("DIY-Trend.png");
                Resize(1);Preset(1);
                foreach(var bad in new[]{doc.Source().Replace("five","unknown"),doc.Source().Replace("five","power"),
                    doc.Source().Replace("angle=\"270\"","angle=\"999\""),doc.Source().Replace("x=\"10\"","x=\"900\""),
                    doc.Source().Replace("<part ","<part command=\"run\" ")}){
                    bool rejected=false;try{Recipe.Parse(bad);}catch(FormatException){rejected=true;}
                    Require(rejected,"invalid visual recipe");
                }
                Capture("DIY-Quota.png");
            }
            public void Revise(){Resize(0);Preset(0);}
        }
    }
}
