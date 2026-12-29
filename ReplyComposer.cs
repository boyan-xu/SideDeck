using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Speech.Recognition;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

partial class Probe {
    partial class Studio {
        // Never persist a reply or attach a draft to a different question.
        sealed class ReplyDraft {
            public string[] Answers,Typed;
            public ChatSource.Request Original;
            public ReplyDraft(ChatSource.Request form){
                Original=form;Answers=Enumerable.Repeat("",form.Questions.Count).ToArray();Typed=(string[])Answers.Clone();
            }
            public bool Complete {get{return Answers.All(a=>!string.IsNullOrWhiteSpace(a));}}
            public string ForClipboard(){
                if(!Complete)return null;
                return Answers.Length==1?Answers[0]:string.Join(Environment.NewLine,Answers.Select((a,i)=>(i+1)+". "+a));
            }
        }
        readonly Dictionary<string,ReplyDraft> drafts=new Dictionary<string,ReplyDraft>();
        static string DraftKey(ChatSource.Work job){return job.FileName+"#"+job.InputAt.Ticks;}
        SpeechRecognitionEngine speech;
        DispatcherTimer speechLimit;
        Action<string> speechDone;
        int voiceGeneration;
        static SpeechRecognitionEngine Recognizer(){
            var list=SpeechRecognitionEngine.InstalledRecognizers();
            var info=list.FirstOrDefault(i=>i.Culture.Name=="zh-CN")??
                list.FirstOrDefault(i=>i.Culture.TwoLetterISOLanguageName==CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
            if(info==null)throw new InvalidOperationException();
            var engine=new SpeechRecognitionEngine(info);
            try{engine.LoadGrammar(new DictationGrammar());return engine;}
            catch{engine.Dispose();throw;}
        }
        void EndVoice(string message="语音已停止，可修改后再提交"){
            voiceGeneration++;
            if(speechLimit!=null){speechLimit.Stop();speechLimit=null;}
            var old=speech;speech=null;
            var done=speechDone;speechDone=null;
            if(old!=null){
                try{old.RecognizeAsyncCancel();}catch(InvalidOperationException){}
                old.Dispose();
            }
            if(done!=null)done(message);
        }
        static string AppendVoice(string current,string phrase){
            string text=phrase.Trim();
            if(string.IsNullOrWhiteSpace(current))return text;
            return current.TrimEnd()+" "+text;
        }
        async void Voice(TextBox input,TextBlock label,Action<string> report){
            if(speechDone!=null){
                bool same=label.Text=="停止";EndVoice();if(same)return;
            }
            if(testing){report("演示模式 · 不启用麦克风");return;}
            notice.Activate();input.Focus();
            speechDone=message=>{label.Text="语音";report(message);};
            int token=voiceGeneration;
            try{
                label.Text="停止";report("正在准备本机听写…");
                var engine=await System.Threading.Tasks.Task.Run(()=>Recognizer());
                if(token!=voiceGeneration||!input.IsVisible){engine.Dispose();return;}
                speech=engine;
                engine.SpeechRecognized+=(s,e)=>{
                    var text=e.Result.Text;
                    input.Dispatcher.BeginInvoke(new Action(()=>{
                        if(speech!=engine||!input.IsVisible)return;
                        input.Text=AppendVoice(input.Text,text);input.CaretIndex=input.Text.Length;
                        report("听写中 · 请核对文字，点停止结束");
                    }));
                };
                engine.RecognizeCompleted+=(s,e)=>input.Dispatcher.BeginInvoke(new Action(()=>{
                    if(speech==engine)EndVoice(e.Error==null?"听写结束，请核对文字":"识别失败，请使用键盘");
                }));
                engine.SetInputToDefaultAudioDevice();
                engine.RecognizeAsync(RecognizeMode.Multiple);
                label.Text="停止";report("正在听写 · 停顿后显示文字，最长 60 秒");
                speechLimit=new DispatcherTimer{Interval=TimeSpan.FromSeconds(60)};
                speechLimit.Tick+=(s,e)=>EndVoice();speechLimit.Start();
            }catch(Exception){if(token==voiceGeneration)EndVoice("语音不可用，请检查麦克风与语音包或用键盘输入");}
        }
        // Synthetic speech only. No microphone, clipboard, server or network in this test.
        public static int TestSpeech(){
            try{
                using(var engine=Recognizer())
                using(var audio=new MemoryStream())
                using(var synth=new System.Speech.Synthesis.SpeechSynthesizer()){
                    var voice=synth.GetInstalledVoices().FirstOrDefault(v=>v.Enabled&&v.VoiceInfo.Culture.Equals(engine.RecognizerInfo.Culture));
                    if(voice==null)return 2;
                    synth.SelectVoice(voice.VoiceInfo.Name);synth.SetOutputToWaveStream(audio);
                    synth.Speak(engine.RecognizerInfo.Culture.Name=="zh-CN"?"你好，今天的天气很好。":"Hello, the weather is nice today.");
                    synth.SetOutputToNull();audio.Position=0;
                    engine.SetInputToWaveStream(audio);
                    var result=engine.Recognize();
                    if(result==null||string.IsNullOrWhiteSpace(result.Text))return 3;
                    Report("CHECK synthesized dictation "+engine.RecognizerInfo.Culture.Name+" "+result.Text);
                    return 0;
                }
            }catch(Exception ex){Report("CHECK speech unavailable "+ex.GetType().Name);return 1;}
        }
        FrameworkElement ReplyBody(ChatSource.Request form,ChatSource.Review channel,string key){
            var body=Col();
            ReplyDraft state;
            if(!drafts.TryGetValue(key,out state)||!state.Original.SameQuestions(form))
                drafts[key]=state=new ReplyDraft(form);
            bool direct=channel!=null&&channel.Form==form&&!channel.Closed&&!channel.Submitted&&channel.Id!=null;
            bool sent=channel!=null&&channel.Submitted;
            var statusLine=Paragraph("",12,"#FFCE8F");
            var actionText=T(direct?"发送回答":sent?"请核对原会话":"复制回答并打开 Codex",13,White,true);
            Action<string> report=msg=>statusLine.Text=msg;
            Action send=()=>{
                if(sent)return;
                if(speechDone!=null){EndVoice("听写已停止，请核对后再点按钮");return;}
                if(!state.Complete){report("请先回答每个问题，当前尚未发送");return;}
                if(testing){report("演示模式 · 没有发送或复制");return;}
                if(direct){
                    if(channel!=review||channel.Form!=form||channel.Submitted||channel.Closed){report("请求已变更，未发送");return;}
                    channel.Submit(form,true,state.Answers);
                    return;
                }
                try{Clipboard.SetText(state.ForClipboard());}
                catch(Exception){report("剪贴板暂不可用，回答未发送，请重试");return;}
                report("已复制，尚未发送。请在原问题粘贴并确认。");
                LaunchChat();
                if(notice!=null)notice.Hide();
            };
            var action=Decision(actionText,send,313,36,direct?"#1575E4":"#305872",14);
            Action refresh=()=>{
                action.IsEnabled=state.Complete&&!sent;action.Opacity=action.IsEnabled?1:.56;
                report(sent?"已尝试提交，请在原会话核对结果":direct?"已连接 · 确认无误后点发送回答":
                    state.Complete?"尚未发送 · 复制后请在原问题粘贴并发送":"未连接 · 可先选择或输入，需回原会话发送");
            };
            for(int i=0;i<form.Questions.Count;i++){
                int n=i;var q=form.Questions[n];
                body.Children.Add(M(Paragraph(q.Text,14,White),0,8,0,5));
                var buttons=new List<Border>();var marks=new List<TextBlock>();
                TextBox input=null;bool changing=false;var recover=T("恢复输入",12,"#86F5CB");
                Action update=()=>{
                    for(int j=0;j<buttons.Count;j++){
                        bool chosen=q.Options[j]==state.Answers[n]&&(input==null||input.Text=="");
                        buttons[j].Background=B(chosen?"#284D4A":"#26FFFFFF");
                        buttons[j].BorderBrush=B(chosen?"#69DEBA":"#15FFFFFF");
                        marks[j].Text=chosen?"✓":"○";marks[j].Foreground=B(chosen?"#86F5CB":Muted);
                    }
                    recover.Visibility=state.Typed[n]!=""&&state.Typed[n]!=state.Answers[n]?Visibility.Visible:Visibility.Collapsed;
                    refresh();
                };
                for(int j=0;j<q.Options.Length;j++){
                    string value=q.Options[j];var mark=Size(T("○",16,Muted,true),22,22);
                    var content=Col(Paragraph(value,13,White));
                    if(q.Notes[j]!="")content.Children.Add(M(Paragraph(q.Notes[j],11,Muted),0,4));
                    content.Width=264;
                    var option=Box(Row(mark,content),"#24FFFFFF",11,9,"#20FFFFFF");
                    option.IsEnabled=!sent;option.Focusable=true;buttons.Add(option);marks.Add(mark);
                    Action pick=()=>{
                        EndVoice();changing=true;if(input!=null)input.Clear();changing=false;
                        state.Answers[n]=value;update();
                    };
                    PickOnClick(option,pick);
                    option.KeyDown+=(o,e)=>{if(e.Key==Key.Space||e.Key==Key.Enter){e.Handled=true;pick();}};
                    option.MouseEnter+=(o,e)=>option.BorderBrush=B("#82D7F7");
                    option.MouseLeave+=(o,e)=>option.BorderBrush=B(state.Answers[n]==value?"#69DEBA":"#15FFFFFF");
                    body.Children.Add(M(option,0,4));
                }
                if(q.Free){
                    input=new TextBox{Text=q.Options.Contains(state.Answers[n])?"":state.Answers[n],Foreground=Brushes.White,
                        CaretBrush=Brushes.White,Background=Brushes.Transparent,BorderThickness=new Thickness(0),IsReadOnly=sent,
                        FontSize=14,Padding=new Thickness(3),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
                        Height=62,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
                    var hint=M(T("输入回答，或点语音开始听写",12,Muted),5,3);
                    hint.VerticalAlignment=VerticalAlignment.Top;hint.IsHitTestVisible=false;
                    hint.Visibility=input.Text==""?Visibility.Visible:Visibility.Hidden;
                    input.TextChanged+=(o,e)=>{
                        hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;
                        if(!changing){state.Typed[n]=state.Answers[n]=input.Text;update();}
                    };
                    input.PreviewKeyDown+=(o,e)=>{
                        if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;send();}
                    };
                    var textArea=new Grid{Children={input,hint}};
                    var voice=T("语音",12,White,true);
                    var keyboard=Button(Row(Icon(0xe765,14),M(T("键盘",12),6)),()=>{
                        EndVoice();notice.Activate();Keyboard.Focus(input);input.CaretIndex=input.Text.Length;
                    },83,29,"#29394B",13,"键盘输入 · Ctrl + Enter 执行下方操作");
                    var mic=Button(Row(Icon(0xe720,14),M(voice,6)),()=>Voice(input,voice,report),83,29,"#29534B",13,"使用本机语音识别，不自动发送");
                    Tap(recover,()=>{EndVoice();input.Text=state.Typed[n];input.Focus();input.CaretIndex=input.Text.Length;});
                    var controls=Row(keyboard,M(mic,7),M(recover,12));controls.IsEnabled=!sent;
                    body.Children.Add(M(Box(Col(textArea,M(controls,2,6)),"#AD0C141D",15,10,"#37FFFFFF"),0,9));
                }
                update();
            }
            body.Children.Add(M(statusLine,1,10,1,9));body.Children.Add(action);
            return body;
        }
    }
}
