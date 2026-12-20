using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;
using H=System.Windows.HorizontalAlignment;
namespace DenseChat {
internal sealed partial class Muse {
    sealed class Turn {
        internal string question;
        internal Answer answer;
        internal int method;
    }
    sealed class Conversation {
        internal List<Turn> turns=new List<Turn>();
        internal string draft="";
        internal string title {get {
            var label=turns.Count==0?draft:turns[0].question;
            if(string.IsNullOrWhiteSpace(label))return "新しいチャット";
            var first=label.Trim().Split('\r','\n')[0].Trim();
            return first.Length>80?first.Substring(0,79)+"…":first;
        }}
        internal List<Map> History(){
            var result=new List<Map>();
            foreach(var t in turns){
                result.Add(new Map{{"role","user"},{"content",t.question}});
                result.Add(new Map{{"role","assistant"},{"content",t.answer.text}});
            }
            return result;
        }
    }
    readonly List<Conversation> sessions=new List<Conversation>();
    readonly Session client=new Session();
    Conversation current;
    CancellationTokenSource cancel;
    string test;
    bool active,closing,stick=true;
    bool priming;
    int? queuedSeed;
    bool AtEnd(){return scroll.ScrollableHeight-scroll.VerticalOffset<=26;}
    void End(){stick=true;scroll.ScrollToEnd();}
    void New(){
        if(active||priming)return;
        if(current!=null && current.turns.Count==0 && entry.Text.Length==0){if(test==null)entry.Focus();return;}
        var item=new Conversation();sessions.Insert(0,item);SelectThread(item);
    }
    void SelectThread(Conversation item){
        if(active||priming||current==item)return;
        client.ClearReuse();
        if(current!=null){
            current.draft=entry.Text;
            if(current.turns.Count==0 && String.IsNullOrWhiteSpace(current.draft))sessions.Remove(current);
        }
        current=item;entry.Text=item.draft;entry.CaretIndex=entry.Text.Length;
        Info("");Status("");Render();if(ActualWidth<915 && ActualWidth>0)hideSide=true;
        Reflow();RefreshList();Ready();End();if(test==null)entry.Focus();
    }
    void RefreshList(){
        list.Children.Clear();
        foreach(var item in sessions){
            if(item.turns.Count==0 && string.IsNullOrWhiteSpace(item.draft))continue;
            var text=T(item.title,13,item==current?"Ink":"Sub",item==current);
            text.TextTrimming=TextTrimming.CharacterEllipsis;text.TextWrapping=TextWrapping.NoWrap;
            var line=GridOf("*","23 *");Add(line,Icon("chat",15,item==current?"Ink":"Muted"));Space(Add(line,text,0,1),5);
            var b=B(line,item.title,()=>SelectThread(item),Double.NaN,38);
            b.HorizontalContentAlignment=H.Stretch;
            if(item==current)Paint(b,BackgroundProperty,"Hover");
            list.Children.Add(Space(b,0,0,3,3));
        }
        recents.Visibility=list.Children.Count>0?Visibility.Visible:Visibility.Collapsed;
        list.IsEnabled=!active;
    }
    void Info(string message){
        notice.Text=message;notice.Visibility=string.IsNullOrEmpty(message)?Visibility.Collapsed:Visibility.Visible;
    }
    void Status(string message){
        state.Text=message;state.Visibility=string.IsNullOrEmpty(message)?Visibility.Collapsed:Visibility.Visible;
        shortcut.Visibility=message.Length==0?Visibility.Visible:Visibility.Collapsed;
    }
    void Ready(){
        if(current==null||send==null)return;
        var last=current.turns.LastOrDefault()?.answer;
        bool loaded=!active&&!priming&&client.Loaded;
        bool enabled=!String.IsNullOrWhiteSpace(entry.Text);
        meter.Text=((last==null?0:last.used+last.output).ToString("N0"))+" / "+client.Context.ToString("N0");
        meter.ToolTip="直前の入力・思考・回答の合計。次の送信では会話履歴と新しい入力を数え直します。";
        currentEffort.Text=effortLabels[effort];planTitle.Text=names[method];
        Tip(gear,"生成設定　"+detail[method]+"　推論強度 "+currentEffort.Text+"　思考と回答 "+(cap==0?"自動（残りすべて）":"最大 "+cap.ToString("N0")+" トークン"));
        deviceText.Text=priming?"読み込み中":active?"処理中":loaded?"読み込み済み":"待機中";
        Paint(dot,Shape.FillProperty,active||priming?"Accent":loaded?"Good":"Muted");
        bool waiting=active||queuedSeed.HasValue;
        send.IsEnabled=waiting?cancel!=null&&!cancel.IsCancellationRequested:enabled;
        Tip(send,waiting?"停止  Esc":"送信  Ctrl+Enter");
        Paint(send,BackgroundProperty,waiting||enabled?"Strong":"Active");
        if(waiting){
            var square=new Rectangle{Width=12,Height=12,RadiusX=2,RadiusY=2};Paint(square,Shape.FillProperty,"OnInk");send.Content=square;
        }else send.Content=Icon("up",21,enabled?"OnInk":"Muted",2.1);
        entry.IsReadOnly=waiting;
        gear.IsEnabled=list.IsEnabled=quickNew.IsEnabled=newButton.IsEnabled=examples.IsEnabled=!active&&!priming;
        inlinePower.IsEnabled=unload.IsEnabled=!active;
        var label=priming?"読み込みを中止  Esc":loaded?"GPU を解放":"モデルを読み込む";
        Tip(unload,label);Tip(inlinePower,label);
    }
    void KeyPress(object sender,KeyEventArgs e){
        if(e.IsRepeat)return;
        if(settings.Visibility==Visibility.Visible){
            if(e.Key==Key.Escape || (tokenCount.IsKeyboardFocusWithin && e.Key==Key.Enter)){CloseSettings();e.Handled=true;}
            return;
        }
        if(e.Key==Key.Escape && (active||priming)){e.Handled=true;Stop();return;}
        if(Keyboard.Modifiers!=ModifierKeys.Control)return;
        if(e.Key==Key.Enter){e.Handled=true;if(!active)_=Send();}
        if(e.Key==Key.N){e.Handled=true;New();}
        if(e.Key==Key.L){e.Handled=true;entry.Focus();}
    }
    async Task Power(){
        if(active||closing)return;
        if(priming){Stop();return;}
        if(client.Loaded){Release();return;}
        priming=true;cancel=new CancellationTokenSource();
        var ct=cancel.Token;
        bool ready=false;
        var mode=modes[method];
        Info("");Status("モデルを読み込んでいます…");Ready();
        if(test==null)entry.Focus();
        try{
            await Task.Run(()=>client.Ensure(mode,_=>{},ct));
            ct.ThrowIfCancellationRequested();ready=true;
            Status("");
        }catch(Exception err){
            client.Dispose();Status("");
            Info(ct.IsCancellationRequested?"読み込みを中止しました。":err.Message);
        }finally{
            priming=false;cancel.Dispose();cancel=null;
            if(closing)client.Dispose();
        }
        int? pending=queuedSeed;queuedSeed=null;
        if(closing)return;
        Ready();
        if(pending.HasValue&&ready)await Send(pending.Value);
    }
    void Release(){
        if(active)return;
        client.Dispose();Status("GPU を解放しました。次回の送信時に再読み込みします。");Ready();
    }
    void Stop(){
        if((!active&&!priming)||cancel==null||cancel.IsCancellationRequested)return;
        cancel.Cancel();client.Abort();Status("生成を停止しています…");Ready();
    }
    async Task Send(int seed=0){
        if(active||closing||string.IsNullOrWhiteSpace(entry.Text)||settings.Visibility==Visibility.Visible)return;
        if(priming){
            if(queuedSeed.HasValue||cancel.IsCancellationRequested)return;
            queuedSeed=seed;Status("読み込みが終わると送信します…");Ready();return;
        }
        string question=entry.Text;
        var history=current.History();
        var ans=new Answer();
        cancel=new CancellationTokenSource();var ct=cancel.Token;
        active=true;Info("");Status("接続しています…");
        current.draft=question;sessions.Remove(current);sessions.Insert(0,current);
        entry.Clear();Reflow();RefreshList();Ready();
        Question(question);
        var answer=Assistant();
        var live=T("",16);live.LineHeight=29;live.TextWrapping=TextWrapping.Wrap;answer.Children.Add(live);
        var wait=Space(T("準備しています…",14,"Sub"),0,1);answer.Children.Add(wait);
        End();
        object sync=new object();
        var pending=new StringBuilder();string status=null;
        var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(46)};
        timer.Tick+=(s,e)=>{
            lock(sync){
                if(status!=null&&!ct.IsCancellationRequested){Status(status);wait.Text=status;status=null;}
                if(pending.Length>0){live.Text+=pending.ToString();pending.Clear();if(!String.IsNullOrWhiteSpace(live.Text))wait.Visibility=Visibility.Collapsed;}
            }
            if(stick)scroll.ScrollToEnd();
        };
        timer.Start();
        bool ok=false;
        try{
            await Task.Run(()=>client.Chat(current,history,question,cap,modes[method],efforts[effort],seed,ans,
                s=>{lock(sync)status=s;},s=>{lock(sync)pending.Append(s);},ct));
            ct.ThrowIfCancellationRequested();
            if(string.IsNullOrWhiteSpace(ans.text))throw new InvalidOperationException(cap>0&&ans.limit==cap?"本文が返りませんでした。思考と回答の上限を自動にして再送信できます。":"本文が返りませんでした。推論強度を下げるか、入力を短くして再送信してください。");
            current.turns.Add(new Turn{question=question,answer=ans,method=method});
            ok=true;current.draft="";Status("");
            if(ans.reason=="length")Info(ans.limit==client.Context-ans.used?"会話の上限に達したため、回答が途中で終わりました。":"指定した思考と回答の上限に達しました。");
        }catch(Exception err){
            Status("");
            if(ct.IsCancellationRequested){
                if(!string.IsNullOrWhiteSpace(ans.text)){
                    ans.reason="cancelled";ans.speed=0;ans.elapsed=0;
                    current.turns.Add(new Turn{question=question,answer=ans,method=method});
                    ok=true;current.draft="";Info("生成を停止しました。表示された回答までを会話に残しました。");
                }else Info("生成を停止しました。入力を戻しました。");
            }
            else Info(err.Message);
        }finally{
            timer.Stop();
            if(ct.IsCancellationRequested||closing)client.Dispose();
            active=false;cancel.Dispose();cancel=null;
            if(!closing){
                bool atBottom=stick;
                if(!ok){entry.Text=question;entry.CaretIndex=entry.Text.Length;Render();}
                else{answer.Children.Clear();Fill(answer,current.turns.Last());}
                Reflow();RefreshList();Ready();
                if(atBottom)End();
                if(test==null && atBottom)entry.Focus();
            }
        }
    }
}
}
