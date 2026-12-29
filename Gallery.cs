using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Probe {
    partial class Studio {
        // No live subscriptions, layout file, or account reads in the specimen renderer.
        Studio(int block){
            testing=true;
            model=Layout.Example();model.Block=block;
            var now=DateTime.UtcNow;
            chat.Plan="plus";chat.Listed=true;chat.ReadAt=now;
            chat.Windows.Add(new ChatSource.Quota{Minutes=300,Left=76,Reset=now.AddHours(3)});
            chat.Windows.Add(new ChatSource.Quota{Minutes=10080,Left=48,Reset=now.AddDays(4)});
            chat.Tasks.Add(new ChatSource.Work{Number=1,State="运行中",Start=now.AddMinutes(-8),Last=now});
            chat.Tasks.Add(new ChatSource.Work{Number=2,State="已完成",Last=now.AddMinutes(-26)});
            chat.Tasks.Add(new ChatSource.Work{Number=3,State="等待确认",ApprovalAt=now.AddMinutes(-1),Start=now.AddMinutes(-9),Last=now.AddMinutes(-1)});
            chat.Tasks.Add(new ChatSource.Work{Number=4,State="等待输入",InputAt=now.AddMinutes(-2),Start=now.AddMinutes(-6),Last=now.AddMinutes(-2)});
            chat.Tasks.Add(new ChatSource.Work{Number=5,State="出现错误",Last=now.AddHours(-1)});
            chat.Usage=new Usage{Files=6,Stamp=now.ToLocalTime(),Day=new TokenStats{Input=765000,Cache=630000,Output=63000,Reason=23000,Total=828000,Calls=18},
                Week=new TokenStats{Total=3510000},Month=new TokenStats{Total=21800000},Last=new TokenStats{Total=88600,Context=258400,Latest=1320000,Input=86200,Output=2400}};
            for(int i=0;i<=30;i++){
                chat.Usage.Bars[i]=(long)(520000+Math.Sin(i*2.7)*230000+Math.Cos(i*.56)*120000);
                double a=40+16*Math.Sin(i*.52)+10*Math.Cos(i*2.34);
                double b=58+22*Math.Cos(i*.35)+13*Math.Sin(i*1.84);
                reading=new Sample{At=now.ToLocalTime().AddSeconds(i-30),Cpu=a,Gpu=b,
                    Clock=3+a*.02,GHz=1.5+b*.01,Temp=45+b*.28,Power=20+b*1.8,Fan=21+b*.4,
                    CpuTemp=42+a*.31,CpuW=11+a*.7,Ram=12+a*.05,RamTotal=32,Vram=3+b*.04,VramTotal=12,
                    Read=a*2,Write=b*.6,Free=312,Total=960,Down=b*.1,Up=a*.04,Latency=8,Fps=100+a,Low=92,
                    CpuName="12 核处理器",GpuName="独立显卡",
                    Cores=Enumerable.Range(0,24).Select(j=>Math.Max(2,Math.Min(99,40+22*Math.Sin(j+i*.48)+20*Math.Cos(j*.7+i*1.3)))).ToArray(),
                    Apps=new List<AppUsage>{new AppUsage{Name="Browser",Cpu=a*.38,Ram=1520,Gpu=8,Vram=612},
                        new AppUsage{Name="Studio",Cpu=4,Ram=821,Gpu=11,Vram=913},
                        new AppUsage{Name="Music",Cpu=2,Ram=170,Gpu=1,Vram=48}}};
                history.Add(reading);
            }
        }
        readonly Dictionary<int,BitmapSource> pictures=new Dictionary<int,BitmapSource>();
        Studio specimens;
        BitmapSource Picture(int kind,int format){
            if(specimens==null || (specimens.model.Block<92)!=(model.Block<92) ||
                specimens.reading.At.Date!=DateTime.Today){
                specimens=new Studio(model.Block){recipes=recipes};
                pictures.Clear();
            }
            int key=3*kind+format;
            BitmapSource cached;
            if(pictures.TryGetValue(key,out cached))return cached;
            // Use the same content and aspect ratio as the final edge tile.
            var tile=specimens.DashTile(kind,format,false,true);
            specimens.UpdateTime();
            var bounds=new Rect(0,0,tile.Width,tile.Height);
            tile.Measure(bounds.Size);tile.Arrange(bounds);tile.UpdateLayout();
            var image=new RenderTargetBitmap((int)bounds.Width*2,(int)bounds.Height*2,192,192,PixelFormats.Pbgra32);
            image.Render(tile);image.Freeze();specimens.ClearTime();
            pictures[key]=image;
            return image;
        }

        static readonly int[] Order={43,51,32,47,44,54,52,46,45,53,6,18,10,11,12,13,16,37,48,49,50,7,8,9,27,28,29,30,31,17,33,34,35,36,15,19,20,14,38,39,40,41,42,21,22,23,24,3,4,2,5,1,0};
        static readonly string[] Formats={"小","中","大"};
        StackPanel SizeTabs(bool compact){
            var sizes=Row();
            for(int k=-1;k<3;k++){
                int index=k;
                sizes.Children.Add(M(Button(T(k<0?"推荐尺寸":Formats[k],12),()=>{
                    librarySize=index;
                    if(compact)BuildPanel();else DrawTray();
                },k<0?84:compact?67:48,28,k==librarySize?"#117AE5":"#27FFFFFF",14),k<0?0:6));
            }
            return sizes;
        }
        // The enlarged picker can put a card directly under the old + button.
        // Ignore the release that opened it and the second half of a double-click.
        static void PickOnClick(FrameworkElement tile,Action choose){
            bool pressed=false;
            tile.Cursor=Cursors.Hand;
            tile.MouseLeftButtonDown+=(o,e)=>{
                pressed=e.ClickCount==1 && tile.CaptureMouse();
                e.Handled=true;
            };
            tile.LostMouseCapture+=(o,e)=>pressed=false;
            tile.MouseLeftButtonUp+=(o,e)=>{
                bool select=pressed && tile.IsMouseCaptured &&
                    new Rect(new Point(),tile.RenderSize).Contains(e.GetPosition(tile));
                tile.ReleaseMouseCapture();e.Handled=true;
                if(select)choose();
            };
        }
        void FillGallery(Canvas grid,string filter,bool compact){
            grid.Children.Clear();
            bool wide=librarySize>0;
            int columns=compact?(wide?2:3):(wide?6:7);
            double pitch=(compact?312:812)/(double)columns,step=wide?(compact?157:135):pitch+19;
            if(librarySize==2)step=compact?165:135;
            var placed=new List<Cell>();
            // Keep the first two rows complete in the editor and the first four in the narrow picker.
            IEnumerable<int> order=Order;
            if(!compact&&!wide)order=new[]{43,51,6,32,47,54,18,44,46,52,45,53}.Union(Order);
            if(!compact&&AuthorSearch(filter)){
                bool xml=IsCodeSearch(filter);
                var entry=Button(Row(T(xml?"</>":"＋",23,"#83EADA",true),M(Col(T("添加小组件",15,White,true),T(xml?"编辑 XML，实时预览":"拖放图形，绑定数据",12,"#B7C4D6")),18)),()=>SearchAuthor(filter),295,76,"#433DAEA7",18);
                entry.BorderBrush=B("#6091ECD9");entry.BorderThickness=new Thickness(1);
                Hover(entry);At(grid,entry,6,8);grid.Height=100;return;
            }
            foreach(int id in recipes.Keys.OrderByDescending(k=>k).Concat(order)){
                string tag=Label(id)+(IsChat(id)?" ChatGPT Codex":id>=10?" 性能监控":"")+(id==16||id==24||id==54?" 游戏 FPS 帧率":"")+
                    (id==37?" 耗电 功耗":"")+(id>=43||id==6||id==32?" 组合":"")+(id==32?" 批准 输入":"")+
                    (id==43?" CPU GPU 内存 显存 功耗":"")+(id==44?" GPU":"")+(id==46||id>=33&&id<=37||id==17?" 应用":"")+
                    (id==47||id==49||id==50?" Token":"")+(id==53?" 日历 时钟":"");;
                if(Custom(id))tag=Label(id)+" 自定义 代码";
                if(tag.IndexOf(filter.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
                int format=LibrarySize(id);
                var slot=new Cell(0,0,format);
                while(placed.Any(other=>other.Touches(slot))){
                    if(++slot.X+slot.W>columns){slot.X=0;slot.Y++;}
                }
                placed.Add(slot);
                bool used=id<6&&current.Items.Contains(id);
                var src=Picture(id,format);
                double w=Math.Min(slot.W*pitch-16,(slot.H*step-35)*src.Width/src.Height),h=w*src.Height/src.Width;
                var art=Size(new Image{Source=src,IsHitTestVisible=false},w,h);
                RenderOptions.SetBitmapScalingMode(art,BitmapScalingMode.HighQuality);
                var stamp=Size(new Canvas(),w,h);
                At(stamp,art,0,0);
                var badge=Size(Box(Icon(used?0xe73e:0xe710,11),used?"#FF505256":"#1683FB",10,0,"#50FFFFFF"),19,19);
                At(stamp,badge,w-14,-5);
                var label=Size(M(T(Label(id),11,"#E2E3E6",true),0,4),w,17);
                label.TextAlignment=TextAlignment.Center;
                var pick=Box(Col(stamp,label),"Transparent",14);Hover(stamp);
                pick.Tag=id;pick.ToolTip=Label(id)+" · "+Formats[format]+"  "+slot.W+" × "+slot.H+
                    (used?(compact?" · 已添加":" · 拖动可重新定位"):compact?" · 点击添加":" · 点击添加或拖到边缘区域");
                if(compact){
                    if(!used)PickOnClick(pick,()=>Add(id,format));
                    else pick.Opacity=.72;
                }else{
                    if(Custom(id)){
                        pick.ToolTip+=" · 右键编辑组件";
                        pick.MouseRightButtonUp+=(o,e)=>{e.Handled=true;OpenAuthor(id);};
                        var pencil=Button(Icon(0xe70f,10),()=>OpenAuthor(id),21,21,"#FF305661",11,"编辑组件");
                        pencil.MouseLeftButtonDown+=(o,e)=>e.Handled=true;
                        At(stamp,pencil,-4,-5);
                    }
                    pick.Cursor=Cursors.Hand;
                    pick.MouseLeftButtonDown+=(o,e)=>{
                        e.Handled=true;
                        if(e.ClickCount==1)BeginCard(id,true,e.GetPosition(desk));
                    };
                }
                pick.MouseEnter+=(o,e)=>label.Foreground=B("#7EBFFF");
                pick.MouseLeave+=(o,e)=>label.Foreground=B("#E2E3E6");
                At(grid,pick,slot.X*pitch+(slot.W*pitch-w)/2,slot.Y*step+(slot.H*step-h-21)/2);
            }
            grid.Height=placed.Count==0?80:placed.Max(c=>c.Y+c.H)*step;
            if(placed.Count==0)At(grid,T("没有匹配的小组件",14,Muted),8,15);
        }
        void CheckGallery(){
            var source=reading;var account=chat;int count=liveTiles.Count;
            var grid=new Canvas();
            for(int format=-1;format<3;format++){
                librarySize=format;
                foreach(bool compact in new[]{false,true}){
                    grid.Width=compact?312:813;
                    FillGallery(grid,"",compact);
                    grid.Measure(new Size(grid.Width,grid.Height));
                    grid.Arrange(new Rect(0,0,grid.Width,grid.Height));
                    var taken=new List<Rect>();
                    Require(grid.Children.Count==Order.Length,"gallery count");
                    foreach(Border tile in grid.Children){
                        var bounds=new Rect(Canvas.GetLeft(tile),Canvas.GetTop(tile),tile.ActualWidth,tile.ActualHeight);
                        Require(bounds.Right<=grid.Width+1 && bounds.Bottom<=grid.Height+1 &&
                            !taken.Any(b=>b.IntersectsWith(bounds)),"gallery overlap or overflow");
                        taken.Add(bounds);
                        int id=(int)tile.Tag;
                        var stamp=(Canvas)((StackPanel)tile.Child).Children[0];
                        var pic=(Image)stamp.Children[0];
                        var bmp=(BitmapSource)pic.Source;
                        Require(bmp==Picture(id,LibrarySize(id)) && !pic.IsHitTestVisible,"gallery image");
                        byte[] pixels=new byte[4*bmp.PixelWidth*bmp.PixelHeight];
                        bmp.CopyPixels(pixels,4*bmp.PixelWidth,0);
                        int bright=0;
                        for(int j=1;j<pixels.Length;j+=4)if(pixels[j]>130)bright++;
                        Require(bright>40,"blank picture "+id+" size "+format);
                    }
                }
                Write(K.Beat,Now);
            }
            librarySize=-1;
            FillGallery(grid,"cpu",false);Require(grid.Children.Count==5,"CPU search");
            FillGallery(grid,"ChatGPT",false);Require(grid.Children.Count==16,"ChatGPT search");
            Require(source==reading && account==chat && liveTiles.Count==count &&
                specimens.liveTiles.Count==0 && pictures.Count==Order.Length*3,"gallery isolation");
            Report("CHECK gallery 53 x 3 rendered, both grids, search, no overlaps, isolated samples OK");
        }
        TextBlock pickerMessage;
        FrameworkElement Picker(){
            var close=Circle(0xe711,()=>{showingPicker=false;BuildPanel();},"关闭",24);
            pickerMessage=Size(T("预览使用示例数据",11,Muted),172,20);
            var title=Ends(Row(T("添加小组件",17,White,true),M(pickerMessage,11)),close);
            var grid=Size(new Canvas(),312,double.NaN);
            FillGallery(grid,"",true);
            return Card(Col(title,M(SizeTabs(true),0,12,0,6),
                Size(Scroll(grid),312,Math.Min(librarySize==2?330:librarySize==1?471:492,SystemParameters.WorkArea.Height-245))),15);
        }
    }
}
