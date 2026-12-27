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
            OpenAuthor(0);editor.UpdateLayout();
            Require(designer!=null&&authorLayer!=null&&!saveButton.IsEnabled,"empty design");
            designer.Exercise();
            CommitAuthor();editor.UpdateLayout();Write(K.Beat,Now);
            Require(authorLayer==null&&current.Items.Count==placed&&recipes.Count==before+1,"library only");
            int id=recipes.Keys.Max();
            var saved=recipes[id];
            var store=new Studio(104){widgetFolder=widgetFolder};store.ReadRecipes();
            Require(store.recipes[id].Source==saved.Source&&store.PreferredSize(id)==1&&store.UsesChat(id),"reload visual definition");
            foreach(int f in new[]{0,1,2})Require(Picture(id,f).PixelWidth==(f==0?224:472),"visual gallery format");
            var snapshot=Picture(id,1);
            OpenAuthor(id);designer.Revise();CommitAuthor();
            Require(snapshot!=Picture(id,1)&&!UsesChat(id)&&UsesHardware(new LiveTile{Id=id}),"revise and invalidate");
            Add(id,0);Require(liveTiles.Any(t=>t.Id==id&&t.Host.Child is Art),"placed design");Remove(id);
            Require(current.Items.Count==placed,"placement restored");
            File.Delete(RecipeFile(id));recipes.Remove(id);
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
                Resize(0);Capture("DIY-Start.png");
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
