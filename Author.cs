using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

partial class Probe {
    partial class Studio {
        ScrollViewer trayScroll,trayCategories;
        Border trayRule;
        double trayExtent=269;
        double MaxTray(){return Math.Max(269,height/zoom-310);}
        double TrayHeight(){return Bound(trayExtent,269,MaxTray());}
        double TrayTop(){return current.Side==3?132*zoom:height-tray.DesiredSize.Height-(current.Side==1?134:36)*zoom;}
        void ResizeTray(double size){
            trayExtent=Bound(size,269,MaxTray());
            trayCategories.Height=trayExtent+1;trayScroll.Height=trayExtent;trayRule.Height=trayExtent+39;
            tray.UpdateLayout();
            tray.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            Canvas.SetTop(tray,TrayTop());
        }
        void Grip(){
            var content=tray.Child;tray.Child=null;
            var frame=new Grid();frame.Children.Add(content);tray.Child=frame;
            var grip=Size(new Grid(),122,20);
            bool down=current.Side==3;
            grip.VerticalAlignment=down?VerticalAlignment.Bottom:VerticalAlignment.Top;
            grip.Margin=down?new Thickness(0,0,0,-20):new Thickness(0,-20,0,0);
            var line=Size(Box(null,"#80FFFFFF",3),60,5);
            var thumb=new Thumb{Cursor=Cursors.SizeNS,ToolTip="拖动调整组件库高度 · 双击放大或还原"};
            var hit=new FrameworkElementFactory(typeof(Border));hit.SetValue(Border.BackgroundProperty,Brushes.Transparent);
            thumb.Template=new ControlTemplate(typeof(Thumb)){VisualTree=hit};
            grip.Children.Add(line);grip.Children.Add(thumb);frame.Children.Add(grip);
            grip.MouseEnter+=(o,e)=>{line.Background=B("#ACDFFF");line.Width=81;};
            grip.MouseLeave+=(o,e)=>{line.Background=B("#80FFFFFF");line.Width=60;};
            double start=0,initial=0;
            thumb.DragStarted+=(o,e)=>{start=Mouse.GetPosition(desk).Y;initial=TrayHeight();};
            thumb.DragDelta+=(o,e)=>ResizeTray(initial+(down?1:-1)*(Mouse.GetPosition(desk).Y-start)/zoom);
            thumb.MouseDoubleClick+=(o,e)=>{ResizeTray(TrayHeight()>270?269:MaxTray());e.Handled=true;};
        }
        void Reveal(FrameworkElement view,double dy){
            if(testing||!SystemParameters.ClientAreaAnimation)return;
            var move=new TranslateTransform();view.RenderTransform=move;
            move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(dy,0,TimeSpan.FromMilliseconds(250)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
            view.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.24,1,TimeSpan.FromMilliseconds(165)){FillBehavior=FillBehavior.Stop});
        }
        static bool AuthorSearch(string filter){
            string q=filter.Trim().ToLowerInvariant();
            return new[]{"添加","添加小组件","新建","新建小组件","创建小组件","写代码","自定义小组件","代码","添加组件","code","add widget","xml","diy","设计","图形化"}.Contains(q);
        }
        const string SystemExample=@"<widget name=""负载速览"" accent=""#78EDD2""
        background=""#16535B"">
  <text>CPU  ·  处理器</text>
  <value size=""30"">{cpu}</value>
  <bar value=""cpu""/>
  <text color=""#D1E1F9"">GPU   {gpu}</text>
</widget>";
        const string TimeExample=@"<widget name=""此刻"" accent=""#C5B1FF""
        background=""#443567"">
  <text>{date}</text>
  <value size=""23"">{seconds}</value>
  <text color=""#E6ECFF"">LOCAL TIME</text>
</widget>";
        const string NoteExample=@"<widget name=""阅读计划"" accent=""#FFD290""
        background=""#633E32"">
  <text>READING</text>
  <value>18 / 24</value>
  <bar value=""75""/>
  <text>本周阅读进度</text>
</widget>";
        Border authorLayer,authorBox,saveButton;
        TextBox code;
        TextBlock feedback,previewName;
        Grid preview;
        StackPanel formats;
        int authorId,authorSize;
        Recipe draft;
        bool discard;
        string original;
        static readonly Sample ExampleMetrics=new Sample{Cpu=37,Gpu=62,Ram=12.4,Vram=3.6,Temp=56,Power=87,Down=3.8,Up=1.4};
        void TickRecipes(){
            if(designer!=null)designer.Tick();
            if(authorLayer!=null&&draft!=null&&draft.Source.Contains("{seconds}"))RefreshPreview(false);
            if(panel.IsVisible||editor.IsVisible)foreach(var t in liveTiles.Where(t=>Custom(t.Id)&&t.Host.IsVisible))DrawRecipe(t);
        }
        void RefreshPreview(bool animate){
            if(draft==null)return;
            double w=authorSize==0?112:236,h=authorSize==2?236:112;
            var tile=Size(Box(null,"#152532",19,0,"#40FFFFFF"),w,h);
            if(draft.Board==null)PaintRecipe(tile,draft,ExampleMetrics);else (new Studio(104)).PaintRecipe(tile,draft,ExampleMetrics);
            preview.Children.Clear();
            var view=Fit(tile,authorSize==0?181:262,authorSize==0?181:authorSize==1?125:262);
            Shadow(view,23);preview.Children.Add(view);
            if(animate)Reveal(view,6);
            previewName.Text=draft.Name;
        }
        void FormatPreview(int size){
            authorSize=size;formats.Children.Clear();
            for(int i=0;i<3;i++){
                int k=i;
                formats.Children.Add(M(Button(T(new[]{"1 × 1","2 × 1","2 × 2"}[i],12),()=>FormatPreview(k),72,29,i==size?"#286CD3":"#16FFFFFF",14),4,0,4));
            }
            RefreshPreview(true);
        }
        void ValidateCode(){
            bool first=draft==null;
            discard=false;
            try{
                draft=Recipe.Parse(code.Text);
                RefreshPreview(first);
                feedback.Text="✓  语法正确   ·   Ctrl + S 保存";feedback.Foreground=B("#80E6C5");
            }catch(Exception error){
                draft=null;
                var xml=error as XmlException;
                feedback.Text=xml==null?error.Message:"第 "+xml.LineNumber+" 行，第 "+xml.LinePosition+" 列 · 请检查 XML 标签和引号";
                feedback.Foreground=B("#FFA78D");
            }
            feedback.ToolTip=feedback.Text;
            saveButton.IsEnabled=draft!=null;saveButton.Opacity=draft==null?.38:1;
        }
        void AuthorKey(KeyEventArgs e){
            if(designer!=null&&designer.KeyDown(e)){e.Handled=true;return;}
            if(e.Key==Key.Escape){CancelAuthor();e.Handled=true;}
            if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){CommitAuthor();e.Handled=true;}
        }
        void CancelAuthor(){
            if(designer!=null){designer.Cancel();return;}
            if(code.Text!=original&&!discard){
                discard=true;feedback.Text="尚未保存，再次取消或按 Esc 放弃修改";feedback.Foreground=B("#FFCB84");return;
            }
            EndAuthor();
        }
        void EndAuthor(){
            designer=null;desk.Children.Remove(authorLayer);authorLayer=authorBox=saveButton=null;
            code=null;preview=null;formats=null;draft=null;feedback=previewName=null;
            toolbar.IsEnabled=tray.IsEnabled=board.IsEnabled=rim.IsEnabled=true;
            editor.Focus();
        }
        void CommitAuthor(){SaveDesign(false);}
        void SaveDesign(bool place){
            if(saveButton==null||!saveButton.IsEnabled)return;
            if(designer!=null&&!designer.Prepare())return;
            if(draft==null)return;
            int id;
            try{id=SaveRecipe(authorId,draft);}
            catch(Exception ex){feedback.Text="保存失败 · "+ex.Message;feedback.Foreground=B("#FFA78D");return;}
            librarySize=authorSize;query="自定义";folded=false;EndAuthor();
            Status("已保存到组件库");
            if(place){
                Add(id,authorSize);
                if(!current.Items.Contains(id)){Status("已保存到组件库，当前网格没有空位");BuildEditor();}
            }else BuildEditor();
        }
        Border ExampleButton(string title,string source){
            return Button(T(title,12),()=>{code.SelectAll();code.SelectedText=source;code.CaretIndex=0;code.Focus();},65,27,"#21FFFFFF",14,"套用模板 · Ctrl + Z 撤销");
        }
        void CheckAuthor(){
            var grid=new Canvas{Width=813};FillGallery(grid,"添加小组件",false);
            Require(grid.Children.Count==1&&grid.Children[0] is Border&&AuthorSearch("代码"),"author search");
            ResizeTray(MaxTray()+300);editor.UpdateLayout();
            Require(trayScroll.Height==MaxTray()&&Canvas.GetTop(tray)>0&&Canvas.GetTop(tray)+tray.DesiredSize.Height<height,"resize within work area "+trayScroll.Height+" max "+MaxTray()+" top "+Canvas.GetTop(tray)+" h "+tray.DesiredSize.Height+"/"+height);
            ExportTray(tray,"Widget-Expanded.png");
            ResizeTray(269);editor.UpdateLayout();
            string oldFolder=widgetFolder;
            widgetFolder=Path.Combine(Home,"widget-check","test"+Guid.NewGuid().ToString("N"));
            int count=current.Items.Count;
            OpenCode(0);editor.UpdateLayout();
            Require(draft!=null&&draft.Sensors&&preview.Children.Count==1,"initial code preview "+feedback.Text+" count "+preview.Children.Count);
            ExportTray(authorBox,"Widget-Code.png");
            foreach(var bad in new[]{"<widget>","<!DOCTYPE x><widget name='x'><text>xx</text></widget>",
                "<widget name='x'><run/></widget>",SystemExample.Replace("cpu","oops"),TimeExample.Replace("#C5B1FF","red"),NoteExample.Replace("75","101")}){
                code.Text=bad;Require(draft==null&&!saveButton.IsEnabled&&preview.Children.Count==1,"invalid code protection");
            }
            code.Text=TimeExample;
            Require(!draft.Sensors&&previewName.Text=="此刻","live update");
            FormatPreview(2);CommitAuthor();editor.UpdateLayout();
            Require(recipes.Count==1&&current.Items.Count==count&&authorLayer==null,"no placement on save");
            int id=recipes.Keys.First();var before=Picture(id,2);
            var customGrid=new Canvas{Width=813};FillGallery(customGrid,"自定义",false);
            Require(customGrid.Children.Count==1&&(int)((Border)customGrid.Children[0]).Tag==id,"custom result");
            Add(id,0);
            Require(current.Items.Count==count+1&&liveTiles.Any(t=>t.Id==id&&!UsesHardware(t)),"place custom clock");
            Remove(id);
            Require(current.Items.Count==count&&recipes.ContainsKey(id),"remove instance only");
            OpenAuthor(id);code.Text=NoteExample;FormatPreview(0);CommitAuthor();
            Require(Picture(id,2)!=before&&Label(id)=="阅读计划","refresh on edit");
            var copy=new Studio(104){widgetFolder=widgetFolder};copy.ReadRecipes();
            Require(copy.Label(id)=="阅读计划"&&!copy.UsesHardware(new LiveTile{Id=id}),"reopen widget library");
            var layout=Layout.Example();var z=layout.Selected;z.Items.Clear();z.Cells.Clear();
            Layout.Put(z,id,0);Layout.Put(z,FreeId(z,id),1);z.Arrange(4,4);
            string path=Path.Combine(widgetFolder,"test.xml");layout.Save(path);
            var loaded=Layout.Load(path);
            Require(loaded.Selected.Items.Count==2&&loaded.Selected.Items.Distinct().Count()==2&&loaded.Selected.Items.All(i=>Kind(i)==id),"custom layout roundtrip");
            File.Delete(path);CheckDesign(count);File.Delete(RecipeFile(id));Directory.Delete(widgetFolder);widgetFolder=oldFolder;
            recipes.Clear();librarySize=-1;BuildEditor();editor.UpdateLayout();
            Write(K.Beat,Now);Report("CHECK author search, resize, live edit, invalid XML, save, reload, cache, duplicate layout and isolation OK");
        }
        void OpenCode(int id){
            if(authorLayer!=null||dragging)return;
            authorId=id;
            original=id==0?SystemExample:recipes[id].Source;
            code=Size(new TextBox{Text=original,FontFamily=new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI"),FontSize=16,
                Background=Brushes.Transparent,Foreground=B("#CDEAEF"),CaretBrush=Brushes.White,SelectionBrush=B("#437DD4"),
                AcceptsReturn=true,AcceptsTab=true,TextWrapping=TextWrapping.NoWrap,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,BorderThickness=new Thickness(0),Padding=new Thickness(0)},493,250);
            var leftTitle=Ends(T("组件代码  ·  XML",14,"#E2E8F2",true),Row(ExampleButton("性能",SystemExample),
                M(ExampleButton("时钟",TimeExample),6),M(ExampleButton("计划",NoteExample),6)));
            var tags=new WrapPanel{Width=515};
            foreach(var key in Recipe.Fields){
                string token="{"+key+"}";
                var insert=Button(T(token,11,"#BED6FA"),()=>{
                    int pos=code.SelectionStart;code.SelectedText=token;code.CaretIndex=pos+token.Length;code.Focus();
                },key.Length*7+22,24,"#1C85ADFA",8);
                tags.Children.Add(M(insert,0,5,5));
            }
            var source=Box(code,"#DB0C1119",17,15,"#34FFFFFF");
            code.GotKeyboardFocus+=(o,e)=>source.BorderBrush=B("#8D6FAFFF");
            code.LostKeyboardFocus+=(o,e)=>source.BorderBrush=B("#34FFFFFF");
            var left=Size(Col(leftTitle,M(source,0,12),M(tags,4,7)),525,double.NaN);
            formats=Row();formats.HorizontalAlignment=HorizontalAlignment.Center;
            previewName=T("",14,White,true);previewName.TextAlignment=TextAlignment.Center;
            preview=Size(new Grid(),305,280);
            var stage=Box(Col(preview,previewName,M(formats,0,14)),"#192532",20,10,"#2EFFFFFF");
            stage.Background=Polish(63,"#253E4A","#18202F","#29263C");
            var right=Col(Ends(T("实时预览",14,White,true),T("硬件为示例数据",12,Muted)),M(stage,0,17));
            var header=Ends(Row(Box(T("  </>  ",17,"#8FFAD9",true),"#2E3AC7AD",11,7),
                M(T(id==0?"添加小组件":"编辑小组件",21,White,true),12)),T("SideDeck   /   Studio",13,"#97A4B7",true));
            feedback=Size(T("",13),560,31);
            saveButton=Button(T("保存到组件库",14,White,true),CommitAuthor,142,37,"#137EF3",19);
            var bottom=Ends(feedback,Row(Button(T("取消",13),CancelAuthor,77,37,"#22FFFFFF",19),M(saveButton,10)));
            authorBox=GlassBar(Col(header,M(Row(left,M(right,23)),0,21,0,23),bottom),26,28);
            authorBox.Background=Polish(85,"#FF272C36","#FF171B23","#FF16181E");
            authorBox.LayoutTransform=new ScaleTransform(zoom,zoom);
            var layer=Size(new Grid(),width,height);
            authorBox.HorizontalAlignment=HorizontalAlignment.Center;authorBox.VerticalAlignment=VerticalAlignment.Center;
            layer.Children.Add(authorBox);authorLayer=Box(layer,"#B0070910",0);
            toolbar.IsEnabled=tray.IsEnabled=board.IsEnabled=rim.IsEnabled=false;
            Panel.SetZIndex(authorLayer,5000);At(desk,authorLayer,0,0);
            FormatPreview(Math.Max(0,librarySize));ValidateCode();code.TextChanged+=(o,e)=>ValidateCode();
            code.Focus();Reveal(authorBox,22);
        }
    }
}
