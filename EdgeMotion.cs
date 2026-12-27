using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Linq;

partial class Probe {
    partial class Studio {
        // Slide the whole layer under a stationary clip. Transparent pixels stay
        // outside the input region of the layered window, also on adjacent monitors.
        TranslateTransform slide;
        int generation;
        bool pulling,openingDrag,inMotion;
        Point dragStart;
        Zone pullZone;
        double pullFraction;
        int Axis {get{return current.Side%2;}}
        double Travel {get{return Axis==0?panel.Width:panel.Height;}}
        double Direction {get{return current.Side<2?-1:1;}}
        DependencyProperty Offset {get{return Axis==0?TranslateTransform.XProperty:TranslateTransform.YProperty;}}
        void SetLayer(FrameworkElement content){
            generation++;inMotion=false;
            slide=new TranslateTransform();
            content.RenderTransform=slide;
            var frame=new Grid{ClipToBounds=true};
            frame.Children.Add(content);panel.Content=frame;
        }
        double Fraction(){
            return Math.Max(0,Math.Min(1,1-(double)slide.GetValue(Offset)/(Travel*Direction)));
        }
        void PlaceSlide(double fraction){
            generation++;inMotion=false;
            slide.BeginAnimation(Offset,null);
            slide.SetValue(Offset,Direction*Travel*(1-fraction));
        }
        void Animate(bool open){
            double start=Fraction(),end=open?1:0;
            int revision=++generation;
            double dest=(1-end)*Travel*Direction;
            if(Math.Abs(start-end)<0.001){
                PlaceSlide(end);if(!open)FinishHide();return;
            }
            inMotion=true;
            var animation=new DoubleAnimation((1-start)*Travel*Direction,dest,
                TimeSpan.FromMilliseconds((open?345:245)*Math.Sqrt(Math.Abs(end-start))));
            animation.EasingFunction=open?(IEasingFunction)new QuadraticEase{EasingMode=EasingMode.EaseInOut}:
                new QuadraticEase{EasingMode=EasingMode.EaseInOut};
            animation.FillBehavior=FillBehavior.Stop;
            animation.Completed+=(o,e)=>{
                if(revision!=generation)return;
                PlaceSlide(end);if(!open)FinishHide();
            };
            slide.SetValue(Offset,dest);
            slide.BeginAnimation(Offset,animation,HandoffBehavior.SnapshotAndReplace);
        }
        void HidePanel(){
            if(panel.IsVisible && !pulling)Animate(false);else FinishHide();
        }
        void PreparePanel(){
            DropTrigger();BuildPanel();PlaceSlide(0);
            if(!panel.IsVisible)panel.Show();
        }
        void ShowPanel(){
            PreparePanel();
            int ticket=generation;
            inMotion=true;
            // Commit the fully recessed layer before moving it into the viewport.
            panel.UpdateLayout();
            panel.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                if(generation==ticket&&panel.IsVisible)Animate(true);
            }));
        }
        void WireGestures(){
            strip.MouseLeftButtonDown+=(o,e)=>{
                if(pending==null)return;
                pullZone=pending;pullFraction=0;openingDrag=false;
                dragStart=strip.PointToScreen(e.GetPosition(strip));pulling=strip.CaptureMouse();e.Handled=true;
            };
            strip.MouseMove+=(o,e)=>{
                if(!pulling)return;
                var pos=strip.PointToScreen(e.GetPosition(strip));
                double delta=(pullZone.Side%2==0?pos.X-dragStart.X:pos.Y-dragStart.Y)*(pullZone.Side<2?1:-1)/scale;
                if(!openingDrag&&delta<5)return;
                if(!openingDrag){
                    openingDrag=true;
                    if(current!=pullZone){model.Selected=pullZone;Dirty();expandedNotice=details=false;}
                    BuildPanel();PlaceSlide(0);panel.Show();
                }
                pullFraction=Math.Min(1,Math.Max(0,delta/Travel));PlaceSlide(pullFraction);
            };
            strip.MouseLeftButtonUp+=(o,e)=>{
                if(!pulling)return;
                pulling=false;strip.ReleaseMouseCapture();e.Handled=true;
                if(!openingDrag)Select(pullZone,true);
                else{DropTrigger();Animate(pullFraction>=.30);}
            };
            strip.LostMouseCapture+=(o,e)=>{
                if(!pulling)return;
                pulling=false;DropTrigger();if(openingDrag)Animate(false);
            };
            panel.PreviewMouseDown+=(o,e)=>{if(inMotion||pulling)e.Handled=true;};
            panel.PreviewMouseUp+=(o,e)=>{if(inMotion||pulling)e.Handled=true;};
        }
        // Accept horizontal wheel events only if Windows routes them to this
        // particular handle or panel. Never intercept another application's gestures.
        IntPtr WheelMessage(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg!=0x020e||pulling||inMotion)return IntPtr.Zero;
            int delta=unchecked((short)((w.ToInt64()>>16)&65535));
            if(strip.IsVisible&&pending!=null&&pending.Side%2==0&&delta*(pending.Side==2?-1:1)>0){
                handled=true;Select(pending,true);
            }else if(panel.IsVisible&&Axis==0&&delta*Direction>0){
                handled=true;HidePanel();
            }
            return IntPtr.Zero;
        }
        void MotionCheck(){
            var fps=new DesktopRate();fps.Read(new Sample());
            var traces=new List<double>();int phase=0;
            var item=new Border();Canvas.SetLeft(item,0);Canvas.SetTop(item,0);Glide(item,100,0);
            var path=new List<double>();
            var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
            clock.Tick+=(o,e)=>{
                try{
                    double f=Fraction();traces.Add(f);
                    if(phase==0)path.Add(Canvas.GetLeft(item)+((TranslateTransform)item.RenderTransform).X);
                    if(inMotion&&traces.Count<90)return;
                    Require(!inMotion&&traces.Any(x=>x>.01&&x<.99),"animated intermediate frames");
                    for(int n=1;n<traces.Count;n++)Require(phase==0?traces[n]+.001>=traces[n-1]:traces[n]-.001<=traces[n-1],"motion direction");
                    Report("CHECK slide "+(phase==0?"in ":"out ")+string.Join(",",traces.Select(x=>x.ToString("F2"))));
                    var measured=new Sample();fps.Read(measured);
                    Report("CHECK DXGI animation rate="+measured.Fps.ToString("F2")+"  "+Frames.Message);
                    if(phase==0){
                        Require(panel.IsVisible&&f>.999,"open end");
                        Require(path.Any(x=>x>0&&x<99.9)&&path.Last()>99.9,"reflow intermediate frames");
                        for(int i=1;i<path.Count;i++)Require(path[i]>=path[i-1],"reflow monotonic");
                        Report("CHECK reflow "+string.Join(",",path.Select(x=>x.ToString("F1"))));
                        phase=1;traces.Clear();HidePanel();
                    }else{
                        Require(!panel.IsVisible&&f<.001,"closed end");
                        clock.Stop();fps.Dispose();saver.Stop();Report("CHECK PASS");Quit();
                    }
                }catch(Exception ex){clock.Stop();Report("CHECK ERROR "+ex);app.Shutdown(1);}
            };
            clock.Start();
        }
    }
}
