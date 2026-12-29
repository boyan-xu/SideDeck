using System;
using System.Linq;
using System.IO;
using System.Xml;
using System.Xml.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Probe {
    // Built-ins retain their old keys. Reserve 1000 instance IDs per definition.
    const int CustomStart=1000000, CustomEnd=100000000;
    static bool Custom(int id){return id>=CustomStart && id<CustomEnd;}
    static bool ValidKey(int id){return Custom(id)||id>=0&&id<=100000&&Kind(id)<Names.Length&&(id<100||Kind(id)>=6);}
    partial class Studio {
        class Recipe {
            public string Source,Name,Accent,Background;
            public XElement Root;
            public bool Sensors;
            public Design Board;
            public static readonly string[] Fields={"time","seconds","date","cpu","gpu","ram","vram","temp","power","down","up"};
            public static readonly Regex Token=new Regex(@"\{([a-z]+)\}");
            public static void Check(bool ok,XObject x,string error){
                if(!ok)throw new FormatException("第 "+((IXmlLineInfo)x).LineNumber+" 行 · "+error);
            }
            public static void Attributes(XElement e,params string[] allowed){
                foreach(var a in e.Attributes()){
                    Check(allowed.Contains(a.Name.ToString()),a,"不支持属性 "+a.Name);
                    if(a.Name=="color"||a.Name=="accent"||a.Name=="background")
                        Check(Regex.IsMatch(a.Value,@"^#[a-fA-F0-9]{6}\z"),a,"颜色格式为 #RRGGBB");
                }
            }
            public static Recipe Parse(string code){
                if(code.Length>8192)throw new FormatException("最多 8192 个字符");
                var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8192,IgnoreComments=true,IgnoreWhitespace=true};
                XElement root;
                using(var reader=XmlReader.Create(new StringReader(code),settings))
                    root=XDocument.Load(reader,LoadOptions.SetLineInfo).Root;
                Check(root.Name=="widget",root,"最外层应为 widget");
                Attributes(root,"name","accent","background","canvas");
                var r=new Recipe{Root=root,Source=code,Name=((string)root.Attribute("name")??"").Trim(),
                    Accent=(string)root.Attribute("accent")??"#70E8CE",Background=(string)root.Attribute("background")??"#163E42"};
                Check(r.Name.Length>0&&r.Name.Length<=24,root,"名称需要 1–24 个字符");
                if(root.Attribute("canvas")!=null){r.Board=Design.Load(r);return r;}
                Check(root.Nodes().All(n=>n is XElement)&&root.Elements().Count()>=1&&root.Elements().Count()<=8,root,"请放入 1–8 行组件元素");
                foreach(var e in root.Elements()){
                    Check(!e.HasElements,e,"组件行不能嵌套");
                    if(e.Name=="bar"){
                        Attributes(e,"value","color");
                        string v=(string)e.Attribute("value");int percent;
                        Check(e.Value.Trim()==""&&(v=="cpu"||v=="gpu"||int.TryParse(v,out percent)&&percent>=0&&percent<=100),e,"进度应为 cpu、gpu 或 0–100");
                        r.Sensors|=v=="cpu"||v=="gpu";
                    }else{
                        Check(e.Name=="text"||e.Name=="value",e,"可用 text、value、bar");
                        Attributes(e,"color","size");
                        int size;
                        Check(e.Attribute("size")==null||int.TryParse((string)e.Attribute("size"),out size)&&size>=9&&size<=48,e,"字号范围 9–48");
                        string s=e.Value.Trim();
                        Check(s.Length>0&&s.Length<=90&&!s.Contains("\n"),e,"每行需要 1–90 个字符");
                        string rest=Token.Replace(s,m=>{
                            string field=m.Groups[1].Value;
                            Check(Fields.Contains(field),e,"未知字段 "+field);
                            r.Sensors|=Array.IndexOf(Fields,field)>=3;
                            return "";
                        });
                        Check(rest.IndexOfAny(new[]{'{','}'})<0,e,"检查字段的花括号");
                    }
                }
                return r;
            }
        }
        Dictionary<int,Recipe> recipes=new Dictionary<int,Recipe>();
        string widgetFolder=Path.Combine(Home,"widgets");
        string Label(int id){return !Custom(id)?Names[id]:recipes.ContainsKey(id)?recipes[id].Name:"缺少组件";}
        bool UsesHardware(LiveTile t){return Custom(t.Id)?recipes.ContainsKey(t.Id)&&recipes[t.Id].Sensors:t.Id>=10&&t.Id!=53&&!IsChat(t.Id);}
        public static int ImportWidget(string path,bool add){
            try{
                if(!File.Exists(path)||new FileInfo(path).Length>32768)return 2;
                var recipe=Recipe.Parse(File.ReadAllText(path));
                if(add){
                    var store=new Studio(104){model=Layout.Load(Path.Combine(Home,"widget-layout.xml"))};
                    store.ReadRecipes();
                    if(!store.recipes.Values.Any(r=>r.Source==recipe.Source))store.SaveRecipe(0,recipe);
                }
                return 0;
            }catch(FormatException){return 3;}
            catch(XmlException){return 3;}
            catch(Exception){return 4;}
        }
        string RecipeFile(int id){return Path.Combine(widgetFolder,id+".widget");}
        void ReadRecipes(){
            recipes.Clear();
            foreach(int key in pictures.Keys.Where(k=>Custom(k/3)).ToArray())pictures.Remove(key);
            if(!Directory.Exists(widgetFolder))return;
            try{
                foreach(string path in Directory.EnumerateFiles(widgetFolder,"*.widget")){
                    int id;
                    if(!int.TryParse(Path.GetFileNameWithoutExtension(path),out id)||!Custom(id)||Kind(id)!=id||path!=RecipeFile(id))continue;
                    try{
                        if(new FileInfo(path).Length<=32768)recipes[id]=Recipe.Parse(File.ReadAllText(path));
                    }catch(Exception){Report("Invalid widget "+id);}
                }
            }catch(IOException){Report("Widget library unavailable");}
            catch(UnauthorizedAccessException){Report("Widget library inaccessible");}
        }
        int SaveRecipe(int id,Recipe recipe){
            Directory.CreateDirectory(widgetFolder);
            bool replace=id!=0;
            if(!replace){
                id=CustomStart;
                while(id<CustomEnd&&(recipes.ContainsKey(id)||File.Exists(RecipeFile(id))||
                    model.All.Any(z=>z.Items.Any(i=>Kind(i)==id))))id+=1000;
                if(id>=CustomEnd)throw new IOException("组件库已满");
            }
            string fileName=RecipeFile(id),temp=fileName+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(temp,recipe.Source,new UTF8Encoding(false));
                if(replace){
                    if(File.ReadAllText(fileName)!=recipes[id].Source)throw new IOException("组件已在外部更改，请重新打开软件");
                    File.Replace(temp,fileName,null);
                }else File.Move(temp,fileName);
            }finally{if(File.Exists(temp))File.Delete(temp);}
            recipes[id]=recipe;
            for(int i=0;i<3;i++)pictures.Remove(id*3+i);
            return id;
        }
        static string Field(string key,Sample s,DateTime now){
            switch(key){
                case "time":return now.ToString("HH:mm");
                case "seconds":return now.ToString("HH:mm:ss");
                case "date":return now.ToString("M 月 d 日");
                case "cpu":return Num(s.Cpu,"%");
                case "gpu":return Num(s.Gpu,"%");
                case "temp":return Num(s.Temp,"°C");
                case "power":return Num(s.Power," W");
                case "ram":return Num(s.Ram*1024," MB");
                case "vram":return Num(s.Vram*1024," MB");
                case "down":return Speed(s.Down);
                default:return Speed(s.Up);
            }
        }
        static void VisualCard(Border box,Art art){
            box.UseLayoutRounding=false;
            box.Background=B(art.Model.Paper);box.BorderBrush=B("#22FFFFFF");
            box.BorderThickness=new Thickness(1);
            box.CornerRadius=new CornerRadius(18);
            art.IsHitTestVisible=false;
            box.Child=art;
        }
        void PaintRecipe(Border box,Recipe r,Sample sample){
            if(r==null){box.Child=M(T("缺少组件",12,Muted),12);return;}
            if(r.Board!=null){
                VisualCard(box,new Art{Model=r.Board,Source=this});
                return;
            }
            var now=DateTime.Now;
            box.Background=Polish(56,r.Background,"#F0181D26","#F2101218");
            box.BorderBrush=Polish(60,"#85"+r.Accent.Substring(1),"#16FFFFFF","#34FFFFFF");
            var stack=Col();stack.VerticalAlignment=VerticalAlignment.Center;
            double w=box.Width-28;
            foreach(var e in r.Root.Elements()){
                string color=(string)e.Attribute("color")??(e.Name=="value"?White:r.Accent);
                FrameworkElement line;
                if(e.Name=="bar"){
                    string v=(string)e.Attribute("value");
                    double p=v=="cpu"?sample.Cpu:v=="gpu"?sample.Gpu:int.Parse(v);
                    var rail=Size(Box(null,"#24FFFFFF",4),w,6);
                    if(p>0){
                        var fill=Size(Box(null,color,4),w*Math.Min(p,100)/100,6);
                        fill.HorizontalAlignment=HorizontalAlignment.Left;rail.Child=fill;
                    }
                    line=rail;
                }else{
                    var label=T(Recipe.Token.Replace(e.Value.Trim(),m=>Field(m.Groups[1].Value,sample,now)),
                        (int?)e.Attribute("size")??(e.Name=="value"?25:12),color,true);
                    var view=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=label,MaxWidth=w,HorizontalAlignment=HorizontalAlignment.Left};
                    line=view;
                }
                stack.Children.Add(M(line,0,stack.Children.Count==0?0:5));
            }
            stack.Width=w;
            box.Child=new Viewbox{Child=stack,StretchDirection=StretchDirection.DownOnly,Stretch=Stretch.Uniform,Margin=new Thickness(12)};
        }
        void DrawRecipe(LiveTile tile){
            Recipe r;recipes.TryGetValue(tile.Id,out r);
            PaintRecipe(tile.Host,r,reading);
        }
    }
}
