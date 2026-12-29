using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

partial class Probe {
    partial class Studio {
        TextBlock timeLabel,dateLabel,timerLabel,timerAction;
        long timerEnd;
        int remaining=1500;
        bool details;
        const string GlassColor="#F21C1C1F";
        Border Card(UIElement body,int pad=18) {
            var b=Box(body,GlassColor,23,pad,"#34FFFFFF");
            return b;
        }
        static Border Badge(int glyph,string from,string to,double size=34){
            var b=Size(Box(Icon(glyph,size*.52),"Transparent",size*.27),size,size);
            b.Background=Gradient(from,to,55);
            return b;
        }
        static Border Sample(){
            return Box(M(T("示例",10,"#CACAD0"),6,2,6,2),"#1BFFFFFF",7);
        }
        FrameworkElement Notice(){
            var stack=new Grid();
            if(!expandedNotice){
                stack.Children.Add(M(Box(null,"#D51D1D20",20,0,"#18000000"),19,19,19,0));
                stack.Children.Add(M(Box(null,"#EC242427",21,0,"#14FFFFFF"),9,8,9,6));
            }
            var heading=Ends(T("控制中心",14,White,true),T("现在",12,"#B8B8BE"));
            var content=Size(Col(heading,M(T("新的小组件已就绪",14,White,true),0,4),
                M(T("在编辑模式下拖动卡片调整位置。",13,"#DEDDE2"),0,2)),242,double.NaN);
            var row=Row(M(Badge(0xe74c,"#6E73FA","#995FE8",40),0,0,13),content);
            var first=Card(row,16);
            first.ToolTip=expandedNotice?"收起示例通知":"查看下一条示例通知";
            Tap(first,()=>{expandedNotice=!expandedNotice;BuildPanel();});
            stack.Children.Add(M(first,0,0,0,expandedNotice?0:12));
            var title=Ends(Row(T("通知中心",21,White,true),M(Sample(),9,2)),Circle(0xe711,()=>Remove(0),"从当前布局移除通知中心",24));
            Shadow(title,6);
            var group=Col(M(title,2,0,2,9),stack);
            if(expandedNotice)group.Children.Add(M(Card(Row(M(Badge(0xe81c,"#3DABFA","#2065EB",40),0,0,13),
                Col(T("日程提醒",14,White,true),M(T("下午 3:00   ·   设计评审",13,"#DEDEE4"),0,3))),16),0,8));
            return group;
        }
        static FrameworkElement BatteryGraphic(int percent) {
            var can=Size(new Canvas(),32,15);
            At(can,Size(Box(null,"Transparent",4,0,"#8B8B90"),28,14),0,0);
            At(can,Size(Box(null,"#8B8B90",1),2,6),29,4);
            At(can,Size(Box(null,"#49D368",2),Math.Round(.24*percent),10),2,2);
            return can;
        }
        static FrameworkElement BatteryLine(int glyph,string text,int pct) {
            return Ends(Row(Size(Icon(glyph,21,"#E6E6EB"),27,26),M(T(text,14,White,true),11)),
                Row(M(T(pct+"%",14,"#DEDEE1",true),0,0,10),BatteryGraphic(pct)));
        }
        FrameworkElement Battery(){
            var top=Ends(T("电池",14,Muted,true),Sample());
            var box=Col(top,M(BatteryLine(0xe770,"笔记本电脑",80),0,13),
                M(Size(Box(null,"#29FFFFFF",0),double.NaN,1),38,10,0,10),
                BatteryLine(0xe7f6,"无线耳机",66));
            return Card(box);
        }
        static void Cloud(Canvas c,double x,double y,double k,bool sun,bool rain) {
            if(sun)At(c,Size(new Ellipse{Fill=B("#FFFFCC48")},16*k,16*k),x+14*k,y);
            Action<double,double,double> puff=(a,b,d)=>At(c,Size(new Ellipse{Fill=Brushes.White},d*k,d*k),x+a*k,y+b*k);
            puff(0,11,11);puff(6,5,17);puff(17,10,12);
            At(c,Size(Box(null,"White",0),18*k,8*k),x+5*k,y+14*k);
            if(rain)for(int i=0;i<3;i++)At(c,new Line{X1=3*k,X2=0,Y1=0,Y2=5*k,Stroke=B("#60D8FF"),StrokeThickness=1.5},x+(6+i*7)*k,y+24*k);
        }
        static FrameworkElement WeatherGlyph(bool sun,bool rain,double k=1){
            var c=Size(new Canvas(),31*k,29*k);Cloud(c,0,0,k,sun,rain);return c;
        }
        FrameworkElement Weather(){
            var left=Col(Row(T("天气",18,White,true),M(Sample(),8)),M(T("16°",48),-2,-5));
            var right=Col(WeatherGlyph(true,false,1.12),T("多云",15,White,true),T("最高 19°  最低 9°",13,"#EEF3FE"));
            foreach(FrameworkElement e in right.Children)e.HorizontalAlignment=HorizontalAlignment.Right;
            var hours=Size(new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=6},double.NaN,81);
            string[] labels={"现在","14时","15时","16时","17时","18时"};
            int[] temp={16,17,17,16,15,13};
            for(int i=0;i<6;i++){
                var column=Col(T(labels[i],12,"#DFE4ED"),M(WeatherGlyph(i<2,i==4,.76),0,8,0,6),T(temp[i]+"°",14,White,true));
                foreach(FrameworkElement e in column.Children)e.HorizontalAlignment=HorizontalAlignment.Center;
                hours.Children.Add(column);
            }
            var box=Col(Ends(left,right),M(Size(Box(null,"#65FFFFFF",0),double.NaN,1),0,8,0,12),hours);
            for(int i=0;i<(details?5:3);i++) {
                var range=Size(new Canvas(),127,9);
                At(range,Size(Box(null,"#35282F40",4),127,5),0,2);
                At(range,Size(Box(null,"#72D8E9",4),new[]{80,68,89,88,72}[i],5),new[]{18,4,10,25,32}[i],2);
                box.Children.Add(M(Size(Box(null,"#27FFFFFF",0),double.NaN,1),0,4,0,4));
                box.Children.Add(Ends(Row(Size(T(new[]{"明天","后天","第三天","第四天","第五天"}[i],13,White,true),49,25),
                    M(WeatherGlyph(i>1,i==1,.72),2),M(T((8+i)+"°",13,"#D7DFED"),14)),Row(range,M(T((17+i)+"°",13,White,true),12))));
            }
            var card=Card(box);
            card.Background=Gradient("#F46B7C96","#F2313E56",105);card.ToolTip="点击展开或收起预报";
            Tap(card,()=>{details=!details;BuildPanel();});return card;
        }
        FrameworkElement ClockCard(){
            timeLabel=T("",40);dateLabel=T("",14,"#CFCFD4");
            return Card(Ends(Col(T("本地时间",13,Muted,true),timeLabel,dateLabel),Icon(0xe823,49,"#ABD6FF")));
        }
        FrameworkElement CalendarCard(){
            DateTime now=DateTime.Now;
            var header=Ends(T(now.ToString("yyyy 年 M 月"),16,"#FF6864",true),T("今天",13,Muted));
            var days=new System.Windows.Controls.Primitives.UniformGrid{Columns=7};
            foreach(char ch in "一二三四五六日"){
                var label=T(ch.ToString(),12,Muted);label.HorizontalAlignment=HorizontalAlignment.Center;days.Children.Add(label);
            }
            int skip=((int)new DateTime(now.Year,now.Month,1).DayOfWeek+6)%7;
            for(int n=0;n<skip;n++)days.Children.Add(new Border());
            for(int n=1;n<=DateTime.DaysInMonth(now.Year,now.Month);n++){
                var number=T(n.ToString(),13,White,n==now.Day);
                number.HorizontalAlignment=HorizontalAlignment.Center;
                days.Children.Add(M(Size(Box(number,n==now.Day?"#FA514C":"Transparent",13),26,26),0,2));
            }
            return Card(Col(header,M(days,0,12)));
        }
        FrameworkElement FocusCard(){
            timerLabel=T("",32);timerAction=T("",14,White,true);
            return Card(Ends(Col(T("专注计时",14,"#FFB443",true),timerLabel),Row(
                Button(timerAction,ToggleTimer,64,34,"#825022",17),
                M(Circle(0xe72c,ResetTimer,"重置",34),8))));
        }
        void UpdateTime(){
            if(hands!=null)TickFace(hands);
            if(timeLabel!=null){
                timeLabel.Text=DateTime.Now.ToString("HH:mm:ss");
                dateLabel.Text=DateTime.Now.ToString("M 月 d 日  dddd",new CultureInfo("zh-CN"));
            }
            if(timerEnd!=0){
                remaining=Math.Max(0,(int)Math.Ceiling(Ms(timerEnd-Now)/1000.0));
                if(remaining==0)timerEnd=0;
            }
            if(timerLabel!=null){
                timerLabel.Text=(remaining/60).ToString("00")+":"+(remaining%60).ToString("00");
                timerAction.Text=timerEnd!=0?"暂停":remaining==1500?"开始":"继续";
            }
        }
        FrameworkElement Widget(int id){
            switch(id) {
            case 0:return Notice();
            case 1:return Battery();
            case 2:return Weather();
            case 3:return ClockCard();
            case 4:return CalendarCard();
            case 6:return ChatCard(2,false,true);
            default:return FocusCard();
            }
        }
        RotateTransform[] hands;
        static void TickFace(RotateTransform[] clocks){
            var n=DateTime.Now;
            clocks[0].Angle=(n.Hour%12+n.Minute/60.0)*30;
            clocks[1].Angle=(n.Minute+n.Second/60.0)*6;
            clocks[2].Angle=n.Second*6;
        }
        FrameworkElement Face(bool preview){
            var c=Size(new Canvas(),142,142);
            At(c,Size(new Ellipse{Fill=Brushes.White},142,142),0,0);
            for(int i=0;i<60;i++){
                double a=i*Math.PI/30,dx=Math.Sin(a),dy=-Math.Cos(a);
                double r=i%5==0?61:64;
                c.Children.Add(new Line{X1=71+dx*r,Y1=71+dy*r,X2=71+dx*68,Y2=71+dy*68,
                    StrokeThickness=i%5==0?1.6:1,Stroke=B(i%5==0?"#161619":"#99999E")});
                if(i%5==0){
                    var number=Size(T((i==0?12:i/5).ToString(),16,"#1B1B1E",true),26,22);
                    number.TextAlignment=TextAlignment.Center;At(c,number,58+dx*50,60+dy*50);
                }
            }
            var arms=new RotateTransform[3];
            for(int i=0;i<3;i++){
                arms[i]=new RotateTransform(0,71,71);
                c.Children.Add(new Line{X1=71,Y1=i==2?82:72,X2=71,Y2=new[]{39,13,6}[i],
                    Stroke=B(i==2?"#FF9000":"#17171A"),StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                    StrokeThickness=new[]{5.0,3.5,1.1}[i],RenderTransform=arms[i]});
            }
            At(c,Size(Box(null,"#FF9000",3),6,6),68,68);
            TickFace(arms);if(!preview)hands=arms;
            return Card(c,0);
        }
        FrameworkElement Month(){
            var n=DateTime.Now;
            var days=Size(new System.Windows.Controls.Primitives.UniformGrid{Columns=7,Rows=7},140,123);
            foreach(char ch in "一二三四五六日"){
                var t=T(ch.ToString(),10,Muted,true);t.TextAlignment=TextAlignment.Center;days.Children.Add(t);
            }
            int skip=((int)new DateTime(n.Year,n.Month,1).DayOfWeek+6)%7;
            for(int i=0;i<skip;i++)days.Children.Add(new Border());
            for(int i=1;i<=DateTime.DaysInMonth(n.Year,n.Month);i++){
                var t=T(i.ToString(),10.5,(i==n.Day||(skip+i-1)%7<5)?White:"#B8B8C0",true);
                t.TextAlignment=TextAlignment.Center;
                days.Children.Add(Size(Box(t,i==n.Day?"#FF4E49":"Transparent",9),17,17));
            }
            var card=Card(Col(M(T(n.ToString("MMMM",new CultureInfo("zh-CN")),12,"#FF645F",true),5,0,0,3),days),9);
            card.Background=Gradient("#F747474A","#F52A2A2D",75);return card;
        }
        FrameworkElement Mini(int id,bool preview){
            if(id==6)return ChatCard(0,preview,false);
            if(id==3)return Face(preview);
            if(id==4)return Month();
            if(id==2){
                var weather=Card(Col(Ends(Row(T("天气",16,White,true),M(Sample(),6)),WeatherGlyph(true,false,.86)),
                    T("16°",45),T("多云",14,White,true),M(T("最高 19°  最低 9°",12),0,2)),15);
                weather.Background=Gradient("#F76B819F","#F3314057",112);return weather;
            }
            if(id==1){
                var line=Size(Box(null,"#24FFFFFF",0),double.NaN,1);
                return Card(Col(Ends(T("电池",15,White,true),Sample()),
                    M(Ends(Icon(0xe770,20),Row(T("80%",14),M(BatteryGraphic(80),9))),0,20),
                    M(line,0,13,0,13),Ends(Icon(0xe7f6,20),Row(T("66%",14),M(BatteryGraphic(66),9)))),16);
            }
            if(id==5){
                var label=T("25:00",33);var cmd=T("开始",14,White,true);
                if(!preview){timerLabel=label;timerAction=cmd;}
                return Card(Col(T("专注计时",14,"#FFB443",true),M(label,0,8),
                    M(Row(Button(cmd,ToggleTimer,70,32,"#825022",16),M(Circle(0xe72c,ResetTimer,"重置",32),9)),0,10)),16);
            }
            return Card(Col(Ends(Badge(0xe7f4,"#9371FF","#5D46C4",35),Sample()),M(T("通知中心",17,White,true),0,13),
                M(T("小组件已就绪",13,"#DFDFE6"),0,5),M(T("现在",11,Muted),0,5)),16);
        }
        void ToggleTimer(){
            if(timerEnd!=0){UpdateTime();timerEnd=0;}
            else {if(remaining==0)remaining=1500;timerEnd=Now+(long)remaining*System.Diagnostics.Stopwatch.Frequency;}
            UpdateTime();
        }
        void ResetTimer(){timerEnd=0;remaining=1500;UpdateTime();}
        static Viewbox Fit(FrameworkElement el,double w,double h){
            return Size(new Viewbox{Stretch=Stretch.Uniform,Child=el},w,h);
        }
        FrameworkElement TileCard(int id,int size,bool preview=false){
            if(id==6)return ChatCard(size,preview,false);
            if(size==0)return Size(Mini(id,preview),160,160);
            double h=size==1?160:340;
            if(size==2 && id==3)return Fit(Size(Face(preview),160,160),340,340);
            if(size==2 && id==4)return Fit(Size(Month(),160,160),340,340);
            if(size==1 && id==2){
                var hours=Row();
                for(int i=0;i<5;i++){
                    var col=Col(T((14+i)+"时",12,"#DAE3ED"),M(WeatherGlyph(i<2,i==4,.83),0,8,0,6),T(new[]{17,17,16,15,13}[i]+"°",14,White,true));
                    foreach(FrameworkElement item in col.Children)item.HorizontalAlignment=HorizontalAlignment.Center;
                    hours.Children.Add(Size(col,41,85));
                }
                var b=Card(Ends(Col(Row(T("天气",15,White,true),M(Sample(),6)),M(T("16°",43),0,4),T("多云",14)),hours),16);
                b.Background=Gradient("#F76B819F","#F3314057",105);return Size(b,340,160);
            }
            var content=Widget(id);
            if(id==0||id==2||id==4){
                content.Width=340;
                return Fit(content,340,h);
            }
            content.VerticalAlignment=VerticalAlignment.Stretch;
            if(content is Border)((FrameworkElement)((Border)content).Child).VerticalAlignment=VerticalAlignment.Center;
            return Size(content,340,h);
        }
        void ClearTime(){liveTiles.Clear();chatHost=null;hands=null;timeLabel=dateLabel=timerLabel=timerAction=null;}
        int detailId=-1;
        // Round each outside edge once in physical pixels, before positioning.
        double PixelScale(double side,double factor){
            return Math.Max(1,Math.Round(side*factor*scale))/(side*scale);
        }
        static double PanelScale(double w,double h,double limit){
            var area=SystemParameters.WorkArea;
            return Math.Min(limit,Math.Min((area.Width-36)/w,(area.Height-98)/h));
        }
        // Predict click-to-add without writing to the active layout.
        double DesignScale(int size,out bool fits){
            var map=Local(current);
            var slot=PlanAdd(map,size);
            fits=slot!=null&&map.Count<256;
            if(fits)map[-1]=slot;
            int w=Math.Max(SpanX(current,map),size==0?1:2);
            int h=Math.Max(SpanY(current,map),size==2?2:1);
            return PanelScale(w*Pitch-Gap,h*Pitch-Gap,BlockScale);
        }
        void BuildPanel(){
            ClearTime();
            FrameworkElement body;
            if(showingPicker)body=Size(Picker(),344,double.NaN);
            else if(detailId>=0){
                var large=detailId>=43||detailId>=10&&!IsChat(detailId)?DashTile(detailId,2,true):Widget(IsChat(detailId)?6:detailId);
                body=Size(Col(large,M(Button(T("返回布局"),()=>{detailId=-1;BuildPanel();},112,32,"#EB37373A",16),0,10)),344,double.NaN);
            }
            else if(current.Items.Count==0)body=Size(Card(Col(T("添加第一个小组件",17,White,true),M(T("点击下方的 ＋ 或打开编辑器",13,Muted),0,7))),340,double.NaN);
            else {
                var cells=current.Cells.Values;
                int left=current.Across==0?cells.Min(c=>c.X):0,top=current.Down==0?cells.Min(c=>c.Y):0;
                var board=Size(new Canvas(),(Math.Max(current.Across,cells.Max(c=>c.X+c.W))-left)*Pitch-Gap,(Math.Max(current.Down,cells.Max(c=>c.Y+c.H))-top)*Pitch-Gap);
                foreach(int id in current.Items){
                    var c=current.Cells[id];
                    var tile=DashTile(id,c.Size);
                    tile=WithActivation(tile,Kind(id));
                    if(Custom(Kind(id))&&tile is Border&&((Border)tile).Child is Art){
                        double f=PanelScale(board.Width,board.Height,BlockScale);
                        tile.RenderTransformOrigin=new Point();
                        tile.RenderTransform=new ScaleTransform(PixelScale(tile.Width,f)/f,PixelScale(tile.Height,f)/f);
                    }
                    At(board,tile,(c.X-left)*Pitch,(c.Y-top)*Pitch);
                }
                body=board;
            }
            UpdateTime();
            var footer=Row(
                Circle(0xe710,()=>{detailId=-1;showingPicker=!showingPicker;BuildPanel();},"添加小组件",36),
                M(Button(T("编辑小组件",14,White,true),OpenEditor,132,36,"#F039393E",18),8,0,8),
                Circle(0xe711,HidePanel,"收起浮窗",36));
            footer.HorizontalAlignment=HorizontalAlignment.Center;
            body.Measure(new Size(body.Width,double.PositiveInfinity));
            double factor=PanelScale(body.Width,body.DesiredSize.Height,
                detailId<0&&!showingPicker&&current.Items.Count>0?BlockScale:1);
            var view=Fit(body,body.Width*factor,body.DesiredSize.Height*factor);
            view.UseLayoutRounding=false;
            if(current.Side%2==0)view.HorizontalAlignment=current.Side==0?HorizontalAlignment.Left:HorizontalAlignment.Right;
            panel.Width=Math.Max(224,view.Width)+20;panel.Height=view.Height+70;
            panel.Background=null;
            SetLayer(M(Col(view,M(footer,0,14)),10,10,10,10));
            PositionPanel();
        }
    }
}
