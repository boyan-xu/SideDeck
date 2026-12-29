using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Runtime.InteropServices;

partial class Probe {
    partial class Studio {
        const string White="#FAFAFC",Muted="#A2A2AC",Blue="#3899FF",Line="#23FFFFFF";
        static Brush B(string color) {
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();return brush;
        }
        static Brush Gradient(string from,string to,double angle=90){
            return new LinearGradientBrush(((SolidColorBrush)B(from)).Color,((SolidColorBrush)B(to)).Color,angle);
        }
        static TextBlock T(string text,double size=14,string color=White,bool bold=false){
            return new TextBlock{Text=text,FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI"),
                FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=B(color),
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        }
        static TextBlock Icon(int code,double size=16,string color=White) {
            var t=T(((char)code).ToString(),size,color);t.FontFamily=new FontFamily("Segoe Fluent Icons");
            t.HorizontalAlignment=HorizontalAlignment.Center;t.TextTrimming=TextTrimming.None;return t;
        }
        static Border Box(UIElement child,string color,double radius=12,double pad=0,string border=null){
            return new Border{Child=child,Background=B(color),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),
                BorderThickness=new Thickness(border==null?0:1),BorderBrush=border==null?null:B(border)};
        }
        static StackPanel Row(params UIElement[] children) {
            var s=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            foreach(var c in children)s.Children.Add(c);return s;
        }
        static StackPanel Col(params UIElement[] children) {
            var s=new StackPanel();
            foreach(var c in children)s.Children.Add(c);return s;
        }
        static RectangleGeometry Clip(double w,double h,double r) {return new RectangleGeometry(new Rect(0,0,w,h),r,r);}
        static Grid Ends(FrameworkElement left,FrameworkElement right) {
            var g=new Grid();
            left.HorizontalAlignment=HorizontalAlignment.Left;right.HorizontalAlignment=HorizontalAlignment.Right;
            g.Children.Add(left);g.Children.Add(right);return g;
        }
        static TEl M<TEl>(TEl x,double l,double t=0,double r=0,double b=0) where TEl:FrameworkElement {
            x.Margin=new Thickness(l,t,r,b);return x;
        }
        static TEl Size<TEl>(TEl x,double w,double h) where TEl:FrameworkElement {x.Width=w;x.Height=h;return x;}
        static void At(Canvas can,UIElement x,double left,double top) {
            Canvas.SetLeft(x,left);Canvas.SetTop(x,top);can.Children.Add(x);
        }
        static void Tap(FrameworkElement el,Action run) {
            PickOnClick(el,run);
        }
        static Border Button(FrameworkElement content,Action run,double width,double height,string color="#23FFFFFF",double radius=10,string tip=null){
            content.HorizontalAlignment=HorizontalAlignment.Center;content.VerticalAlignment=VerticalAlignment.Center;
            var b=Size(Box(content,color,radius),width,height);
            b.MouseEnter+=(o,e)=>b.Background=B(color==Blue?"#55A9FF":"#48FFFFFF");
            b.MouseLeave+=(o,e)=>b.Background=B(color);Tap(b,run);b.ToolTip=tip;return b;
        }
        static Border Circle(int glyph,Action run,string tip,double diameter=28){
            return Button(Icon(glyph,diameter*.44),run,diameter,diameter,"#37373B",diameter/2,tip);
        }
        static ScrollViewer Scroll(UIElement content){
            return new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,PanningMode=PanningMode.VerticalOnly};
        }
        static Window Glass(string title,bool pinned) {
            return new Window{Title=title,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                Background=Brushes.Transparent,AllowsTransparency=true,Topmost=pinned,ShowInTaskbar=!pinned,
                ShowActivated=!pinned,UseLayoutRounding=true,WindowStartupLocation=WindowStartupLocation.Manual};
        }
        static void Shadow(UIElement el,double blur=20){
            el.Effect=new DropShadowEffect{Color=Colors.Black,ShadowDepth=4,BlurRadius=blur,Opacity=.45,Direction=270};
        }
        static string Home {get{return AppDomain.CurrentDomain.BaseDirectory;}}
        readonly string file;
        readonly bool testing;
        Layout model;
        Zone current {get{return model.Selected;}}
        Window editor,panel,strip;
        readonly Application app;
        bool closing,ready,savingBlocked;
        readonly DispatcherTimer pulse=new DispatcherTimer(DispatcherPriority.Input);
        readonly DispatcherTimer saver=new DispatcherTimer();
        long entry;
        Zone pending;
        bool blocked;
        DwellAlarm alarm;
        double screenW,screenH,scale;
        string status="布局自动保存";
        long lastSecond=-1;
        bool showingPicker,expandedNotice;
        TextBlock statusText;
        static void Report(string text) {
            try{File.AppendAllText(Path.Combine(Home,"studio-run.log"),DateTime.Now.ToString("s")+" "+text+Environment.NewLine);}catch(IOException){}
        }
        public static int StartStudio(bool test) {
            try {
                var wpf=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var studio=new Studio(wpf,test);
                wpf.Startup+=(o,e)=>studio.Start();
                return wpf.Run();
            } catch(Exception ex){Report("ERROR "+ex);Write(K.Stop,1);return 1;}
        }
        Studio(Application wpf,bool test){
            app=wpf;testing=test;
            file=Path.Combine(Home,test?"studio-check.xml":"widget-layout.xml");
            if(testing && File.Exists(file))throw new IOException("Test file already exists");
            if(!testing)ReadRecipes();
            try{model=Layout.Load(file);}
            catch(Exception){model=Layout.Example();savingBlocked=true;status="布局文件异常，已保护原文件";}
            screenW=SystemParameters.PrimaryScreenWidth;screenH=SystemParameters.PrimaryScreenHeight;
            scale=System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width/screenW;
        }
        [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr recipient,ref Guid setting,int flags);
        [DllImport("user32.dll")] static extern bool UnregisterPowerSettingNotification(IntPtr registration);
        static Guid displaySetting=new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");
        IntPtr powerToken;
        static volatile int displayState=-1;
        IntPtr DisplayEvent(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==0x218&&w.ToInt64()==0x8013&&l!=IntPtr.Zero&&
                (Guid)Marshal.PtrToStructure(l,typeof(Guid))==displaySetting&&Marshal.ReadInt32(l,16)==4){
                displayState=Marshal.ReadInt32(l,20);
                if(testing)Report("CHECK console display state="+displayState);
            }
            return IntPtr.Zero;
        }
        void Start() {
            var tip=new Style(typeof(ToolTip));
            tip.Setters.Add(new Setter(Control.BackgroundProperty,B("#FA242426")));
            tip.Setters.Add(new Setter(Control.ForegroundProperty,B(White)));
            tip.Setters.Add(new Setter(Control.BorderBrushProperty,B("#55FFFFFF")));
            tip.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(10,6,10,6)));
            app.Resources.Add(typeof(ToolTip),tip);
            editor=Glass("控制中心 · 小组件与触发区域",false);
            panel=Glass("控制中心 · 小组件",true);
            panel.ShowInTaskbar=true;
            strip=Glass("控制中心 · 边缘",true);
            WireGestures();
            var source=HwndSource.FromHwnd(new WindowInteropHelper(strip).EnsureHandle());
            alarm=new DwellAlarm(source.Handle);
            source.AddHook(DisplayEvent);powerToken=RegisterPowerSettingNotification(source.Handle,ref displaySetting,0);
            source.AddHook(StripMessage);source.AddHook(WheelMessage);
            editor.Closing+=(o,e)=>{if(!closing){e.Cancel=true;CloseEditor();}};
            panel.Closing+=(o,e)=>{if(!closing){e.Cancel=true;HidePanel();}};
            editor.PreviewKeyDown+=(o,e)=>DeskKey(e);
            panel.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape){
                e.Handled=true;
                if(detailId>=0||showingPicker){detailId=-1;showingPicker=false;BuildPanel();}
                else HidePanel();
            }};
            saver.Interval=TimeSpan.FromMilliseconds(250);
            saver.Tick+=(o,e)=>Save();
            SetupDesk();
            if(Read(K.StudioMode)==3){OpenEditor();OpenAuthor(0);}
            else if(testing||!current.Enabled)OpenEditor();else ShowPanel();
            HwndSource.FromHwnd(new WindowInteropHelper(panel).EnsureHandle()).AddHook(WheelMessage);
            Write(K.P,new WindowInteropHelper(panel).Handle.ToInt64());
            pulse.Interval=TimeSpan.FromMilliseconds(16);
            pulse.Tick+=Pulse;
            pulse.Start();
            app.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                Write(K.Beat,Now);Write(K.Ready,Now);ready=true;
                Report(testing?"CHECK started":"Studio ready, zones="+model.All.Count+", active="+current.Id+", widgets="+string.Join(",",current.Items));
                if(testing)BeginChecks();
            }));
        }
        void Save(){
            if(dragging)return;
            saver.Stop();
            if(savingBlocked)return;
            try{model.Save(file);Status("已保存到本机");}catch(Exception){Status("保存失败，请检查文件权限");}
        }
        void Status(string text){
            status=text;
            if(statusText!=null)statusText.Text=text;
        }
        void Dirty(){
            if(savingBlocked||testing)return;
            saver.Stop();saver.Start();
        }
        void Quit(){
            if(closing)return;
            closing=true;
            if(powerToken!=IntPtr.Zero)UnregisterPowerSettingNotification(powerToken);
            EndVoice();drafts.Clear();
            if(review!=null)review.Dispose();
            if(sessions!=null)sessions.Dispose();
            if(!collecting&&hardware!=null){var h=hardware;System.Threading.Tasks.Task.Run(()=>h.Dispose());}
            if(saver.IsEnabled)Save();
            Write(K.Stop,1);
            pulse.Stop();alarm.Dispose();app.Shutdown();
        }
        void OpenEditor(){
            if(!testing)ReadRecipes();
            generation++;inMotion=false;DropTrigger();panel.Hide();detailId=-1;showingPicker=false;
            BuildEditor();
            if(!editor.IsVisible)editor.Show();
            editor.WindowState=WindowState.Normal;
            editor.Activate();
        }
        void FinishHide(){
            generation++;inMotion=false;
            detailId=-1;panel.Hide();pulse.Interval=TimeSpan.FromMilliseconds(16);blocked=true;showingPicker=false;DropTrigger();
            if(!model.All.Any(z=>z.Enabled) && !editor.IsVisible)OpenEditor();
        }
        void DropTrigger(){
            if(pending!=null)alarm.Cancel();
            pending=null;entry=0;
            if(strip.IsVisible)strip.Hide();
        }
        void Select(Zone z,bool show) {
            bool changed=z!=current;
            model.Selected=z;DropTrigger();blocked=true;
            if(changed){expandedNotice=false;showingPicker=false;details=false;Dirty();}
            if(show)ShowPanel();else BuildEditor();
        }
        void Pulse(object sender,EventArgs e){
            if(!ready)return;
            Write(K.Beat,Now);
            if(Stopping()){Quit();return;}
            if(!editor.IsVisible && !panel.IsVisible && !dragging && !pulling)CheckEdge(false);
            int tickMs=panel.IsVisible||editor.IsVisible?100:16;
            if(pulse.Interval.TotalMilliseconds!=tickMs)pulse.Interval=TimeSpan.FromMilliseconds(tickMs);
            long sec=DateTime.Now.Ticks/TimeSpan.TicksPerSecond;
            if(sec!=lastSecond){lastSecond=sec;UpdateTime();foreach(var clock in liveTiles.Where(t=>t.Id==53))Composite(clock);TickRecipes();PollChat(false);PollSensors();}
        }
        IntPtr StripMessage(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==DwellAlarm.Due && !pulling && pending!=null && !panel.IsVisible && !closing && !dragging)CheckEdge(true);
            if(msg==0x21){handled=true;return new IntPtr(3);}
            return IntPtr.Zero;
        }
        void CheckEdge(bool wake) {
            var p=System.Windows.Forms.Cursor.Position;
            var bounds=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            int x=p.X-bounds.Left,y=p.Y-bounds.Top;
            if(strip.IsVisible && new Rect(strip.Left,strip.Top,strip.Width,strip.Height).Contains(x/scale,y/scale))return;
            Zone z=testing?testPoint:model.Hit(x,y,bounds.Width,bounds.Height);
            if(z==null){blocked=false;DropTrigger();return;}
            if(blocked)return;
            bool changed=z!=pending;
            if(changed){DropTrigger();entry=Now;pending=z;}
            double remain=z.Delay-Ms(Now-entry);
            if(remain>0){if(changed||wake)alarm.Set(remain);return;}
            if(strip.IsVisible)return;
            ShowRail(z);
            if(testing)Report("strip side="+z.Side+" elapsed="+Ms(Now-entry).ToString("F1"));
        }
        void PositionPanel(){
            Rect work=SystemParameters.WorkArea;
            double t=(current.Start+current.Length*.5)/100;
            bool v=current.Side%2==0;
            double x=v?(current.Side==0?work.Left+6:work.Right-panel.Width-6):screenW*t-panel.Width/2;
            double y=v?screenH*t-panel.Height/2:(current.Side==1?work.Top+6:work.Bottom-panel.Height-6);
            panel.Left=Math.Max(work.Left,Math.Min(work.Right-panel.Width,x));
            panel.Top=Math.Max(work.Top,Math.Min(work.Bottom-panel.Height,y));
        }
        void Changed(){
            Dirty();
            if(!testing)UpdateNotice();
            if(editor.IsVisible)BuildEditor();else BuildPanel();
        }
        Cell PlanAdd(Dictionary<int,Cell> map,int size){
            int w=SpanX(current,map),h=SpanY(current,map);
            var wanted=new Cell(0,0,size);
            var place=NearestFree(map,wanted,w,h);
            if(place==null&&current.Across==0){
                w=Math.Max(w,wanted.W);h=Math.Max(h,wanted.H);
                place=NearestFree(map,wanted,w,h);
                if(place==null&&w<h&&w+wanted.W<=cols)place=NearestFree(map,wanted,w+wanted.W,h);
                if(place==null&&h+wanted.H<=rows)place=NearestFree(map,wanted,w,h+wanted.H);
                if(place==null)place=NearestFree(map,wanted,cols,rows);
            }
            return place;
        }
        void Add(int key,int requested=-1){
            int kind=Kind(key),id=kind>=6?FreeId(current,kind):kind;
            if(current.Items.Contains(id)){Status("已在当前区域，可拖动重新定位");return;}
            int size=requested<0?PreferredSize(kind):requested;
            var map=Local(current);
            var place=PlanAdd(map,size);
            if(place==null||map.Count>=256){
                if(showingPicker&&pickerMessage!=null){pickerMessage.Text="放不下，请换尺寸或调整网格";pickerMessage.Foreground=B("#FFBD72");}
                Status("没有空位，请调整网格或更换尺寸");return;
            }
            if(editor.IsVisible)RememberLayout(current);
            current.Items.Add(id);map[id]=place;current.Cells=map;
            UpdateCapacity();
            showingPicker=false;Changed();Status("已添加 "+Label(kind)+"  ·  "+Formats[size]);
        }
        void Remove(int id) {
            if(editor.IsVisible)RememberLayout(current);
            detailId=-1;current.Items.Remove(id);current.Cells.Remove(id);
            if(id==0)expandedNotice=false;
            Changed();Status("已从当前区域移除 "+Label(Kind(id)));
        }
    }
}
