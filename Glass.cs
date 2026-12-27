using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;

partial class Probe {
    partial class Studio {
        static LinearGradientBrush Polish(double angle,params string[] colors){
            var b=new LinearGradientBrush(Colors.Transparent,Colors.Transparent,angle);
            b.GradientStops.Clear();
            for(int i=0;i<colors.Length;i++)
                b.GradientStops.Add(new GradientStop(((SolidColorBrush)B(colors[i])).Color,i/(colors.Length-1.0)));
            return b;
        }
        static void FinishCard(Border box,int id){
            string accent=IsChat(id)?"#274239":id==11||id==13||id==44?"#283E37":
                id==12||id==45?"#37324B":id==16||id==24?"#442F41":id==37?"#4C3929":"#26384B";
            box.Background=Polish(49,"#F2"+accent.Substring(1),"#EE1D2229","#EF13151B");
            box.BorderBrush=Polish(61,"#65FFFFFF","#1EFFFFFF","#2AFFFFFF");
        }
        static void Hover(FrameworkElement element){
            var zoom=new ScaleTransform();
            element.RenderTransformOrigin=new Point(.5,.5);element.RenderTransform=zoom;
            Action<double> change=n=>{
                foreach(var dp in new[]{ScaleTransform.ScaleXProperty,ScaleTransform.ScaleYProperty})
                    zoom.BeginAnimation(dp,new DoubleAnimation(n,TimeSpan.FromMilliseconds(155)){
                        EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
            };
            element.MouseEnter+=(o,e)=>change(1.025);
            element.PreviewMouseLeftButtonDown+=(o,e)=>change(.96);
            element.PreviewMouseLeftButtonUp+=(o,e)=>change(element.IsMouseOver?1.025:1);
            element.MouseLeave+=(o,e)=>change(1);
        }
        void ShowRail(Zone z){
            bool vertical=z.Side%2==0;
            double length=(vertical?screenH:screenW)*z.Length/100.0;
            double d=Math.Max(1,z.Depth/scale);
            strip.Width=vertical?d:length;strip.Height=vertical?length:d;
            strip.Left=vertical?(z.Side==0?0:screenW-d):screenW*z.Start/100;
            strip.Top=vertical?screenH*z.Start/100:(z.Side==1?0:screenH-d);
            var rail=Box(null,"Transparent",d/2,0,"#66CFE4FF");
            rail.Background=Polish(vertical?0:90,"#AB080C14","#F0415064","#E08A9CAF","#DA475566","#C719222D","#A4070A0E");
            var sheen=Box(null,"Transparent",d/2);
            sheen.Background=Polish(vertical?90:0,"#220D1220","#827897BC","#15E6FBFF","#04FFFFFF","#8693BDDD","#04EBFAFF","#71A0B7DC","#260C1522");
            var glint=Box(null,"Transparent",d/2);
            glint.Background=Polish(vertical?90:0,"#01FFFFFF","#72E8FFFF","#F8FFFFFF","#46BBE4FF","#00FFFFFF");
            if(vertical){glint.Width=Math.Max(1,d*.17);glint.Height=length*.48;}
            else{glint.Width=length*.48;glint.Height=Math.Max(1,d*.17);}
            var stack=new Grid{Background=Brushes.Transparent};
            stack.Children.Add(rail);stack.Children.Add(sheen);stack.Children.Add(glint);
            var shift=new TranslateTransform();stack.RenderTransform=shift;
            strip.Content=new Grid{ClipToBounds=true,Background=Brushes.Transparent,Children={stack}};
            strip.Cursor=Cursors.Hand;
            strip.Show();
            shift.BeginAnimation(vertical?TranslateTransform.XProperty:TranslateTransform.YProperty,
                new DoubleAnimation(d*(z.Side<2?-1:1),0,TimeSpan.FromMilliseconds(195)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
            var reflection=new TranslateTransform();glint.RenderTransform=reflection;
            reflection.BeginAnimation(vertical?TranslateTransform.YProperty:TranslateTransform.XProperty,
                new DoubleAnimation(-length*.55,0,TimeSpan.FromMilliseconds(480)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        }
    }
}