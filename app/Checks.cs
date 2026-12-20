using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace DenseChat {
internal sealed partial class Muse {
    static readonly string Tests=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-results");
    static void LogTest(string f,string content){File.WriteAllText(Path.Combine(Tests,f),content,System.Text.Encoding.UTF8);}
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    void ExportIcon(){
        var sizes=new[]{16,20,24,32,40,48,64,128,256};
        var pics=new List<byte[]>();
        foreach(var n in sizes){
            var shape=new Border{Width=n,Height=n,CornerRadius=new CornerRadius(n*.26),Background=(Brush)Resources["Box"]};
            var mark=Mark(n*.84);mark.Resources["Accent"]=Resources["Accent"];shape.Child=mark;
            shape.Measure(new Size(n,n));shape.Arrange(new Rect(0,0,n,n));shape.UpdateLayout();
            var b=new RenderTargetBitmap(n,n,96,96,PixelFormats.Pbgra32);b.Render(shape);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(b));
            using(var stream=new MemoryStream()){encoder.Save(stream);pics.Add(stream.ToArray());}
        }
        using(var w=new BinaryWriter(File.Create(Path.Combine(Tests,"Muse.ico")))){
            w.Write((short)0);w.Write((short)1);w.Write((short)pics.Count);int offset=6+16*pics.Count;
            for(int i=0;i<sizes.Length;i++){
                w.Write((byte)sizes[i]);w.Write((byte)sizes[i]);w.Write((short)0);w.Write((short)1);w.Write((short)32);
                w.Write(pics[i].Length);w.Write(offset);offset+=pics[i].Length;
            }
            foreach(var png in pics)w.Write(png);
        }
    }
    async Task Layout(){
        await Dispatcher.InvokeAsync(()=>frame.UpdateLayout(),DispatcherPriority.ApplicationIdle);
        await Task.Delay(120);
        frame.UpdateLayout();
    }
    async Task Snapshot(string name){
        await Layout();
        var b=new RenderTargetBitmap((int)frame.ActualWidth,(int)frame.ActualHeight,96,96,PixelFormats.Pbgra32);
        b.Render(frame);
        var img=new PngBitmapEncoder();img.Frames.Add(BitmapFrame.Create(b));
        using(var f=File.Create(Path.Combine(Tests,name+".png")))img.Save(f);
    }
    async Task LayoutChecks(){
        Width=1160;Height=808;await Snapshot("home");
        Check(current.turns.Count==0&&!send.IsEnabled,"initial state");
        Prefill("下書き");var draft=current;New();SelectThread(draft);
        Check(entry.Text=="下書き"&&send.IsEnabled,"saved draft");
        entry.Clear();
        var ticks=new String((char)96,3);
        Turn Example(string q,string a,int n,double s,double elapsed){
            return new Turn{question=q,answer=new Answer{text=a,reason="stop",speed=s,used=68,output=n,elapsed=elapsed,first=.83}};
        }
        current.turns.Add(Example("1週間の読書時間を、Python で集計したいです。","毎日の読書時間を分単位で記録すると、**合計と1日あたりの平均**を一緒に出せます。\n\n"+ticks+"python\nminutes = [20, 30, 0, 15, 25, 40, 10]\ntotal = sum(minutes)\nprint(f'合計 {total} 分、1日平均 {total / len(minutes):.0f} 分')\n"+ticks+"\n今週の合計は **140分**、平均は **20分** です。",214,123.4,2.06));
        current.turns.Add(Example("読まなかった日を除くと？","読書したのは6日なので、**1日あたり約23分** です。\n0分の日も含めた平均より、約3分長くなります。",122,116.3,1.49));
        Height=848;Render();RefreshList();Reflow();Ready();End();await Snapshot("conversation");
        Check(feed.Children.Count==4 && AtEnd(),"complete conversation");
        OpenSettings();await Snapshot("settings-default");
        Check(modes.Length==2 && choices.Length==2 && currentEffort.Text==effortLabels[effort],"settings count");
        Check(settingsScroll.ScrollableHeight<1,"default settings scroll");
        choices[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Snapshot("settings");Check(cap==0 && automatic && !manualBox.IsVisible,"auto initial");
        Check(Session.OutputBudget(200,0,client.Context)==client.Context-200,"auto calculation");
        Check(Session.OutputBudget(client.Context-31,1536,client.Context)==31,"clamp to remaining");
        Check(Session.OutputBudget(client.Context-1,0,client.Context)==1,"last token");
        bool full=false;
        try{Session.OutputBudget(client.Context,0,client.Context);}catch(InvalidOperationException){full=true;}
        Check(full,"full context rejected");
        limits[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Layout();
        Check(manualBox.IsVisible && tokenCount.Text=="1536","manual initial");
        Adjust(256);Check(tokenCount.Text=="1792","plus");
        Adjust(-256);Check(tokenCount.Text=="1536","minus");
        tokenCount.Text="999999";CloseSettings();
        Check(method==1 && cap==client.Context,"method and capacity");
        OpenSettings();
        foreach(int i in Enumerable.Range(0,efforts.Length)){
            effortChoices[i].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(effort==i && currentEffort.Text==effortLabels[i] && current.turns.Count==2,"effort selector");
        }
        CloseSettings();
        OpenSettings();
        Check(tokenCount.Text==client.Context.ToString(),"limit retained");
        tokenCount.Text="4096";CloseSettings();
        Check(cap==4096,"manual entered");
        OpenSettings();SetLimit(true);CloseSettings();
        Check(cap==0,"automatic restored");Ready();
        Prefill("週末だけの平均も教えてください。");SwitchTheme();await Snapshot("light");
        Width=626;Height=650;await Layout();End();await Snapshot("compact");
        Check(!showSide,"compact sidebar");
        Width=552;Height=462;await Layout();FlipSide();await Layout();
        Check(showSide,"manual sidebar");
        OpenSettings();await Snapshot("narrow-settings");
        SetLimit(false);await Snapshot("manual");
        Check(tokenCount.Text=="4096" && manualBox.IsVisible && manualBox.ActualWidth>=118 && settingsScroll.ScrollableWidth<1,"manual full width");
        SetLimit(true);await Layout();
        Check(effortChoices.All(x=>x.ActualWidth>=66),"effort clipping");
        Check(settingsScroll.ScrollableHeight<1 && choices.All(x=>x.IsVisible && x.ActualWidth>=150),"compact settings scroll");
        choices[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(method==0 && planTitle.Text==names[0],"switch back");CloseSettings();
        SetEffort(0);
        New();Check(current.turns.Count==0&&sessions.Count==2,"new thread");
        Prefill(new string('あ',520));await Layout();Check(entry.ActualHeight<=92,"input wraps");
        FlipSide();await Snapshot("small");
        SelectThread(draft);Check(entry.Text.Contains("週末")&&current.turns.Count==2,"retained context");
        Prefill("");current.turns.Add(Example("長文の折り返し",new string('a',490),231,125,2));
        Render();End();await Layout();Check(AtEnd(),"scroll to end");
        Check(scroll.ScrollableWidth<1,"horizontal bounds");
        Check(client.PID==0,"no backend during layout checks");
        LogTest("layout.json",Session.Json.Serialize(new{ok=true,width=ActualWidth,height=ActualHeight,conversations=sessions.Count,
            modes=modes,levels=efforts,outputLimit=cap,context=client.Context,history=current.History().Count,scrollWidth=scroll.ScrollableWidth}));
    }
async Task LiveChecks(){
        var log=new List<object>();
        async Task<Answer> Ask(string q){
            int n=current.turns.Count;
            Prefill(q);await Send(238921);await Layout();
            Check(client.Loaded && current.turns.Count==n+1,"send "+notice.Text);
            var answer=current.turns.Last().answer;
            Check(answer.reason=="stop" && answer.text.Trim().Length>0 && answer.speed>0,"empty");
            Check(answer.limit==Session.OutputBudget(answer.used,cap,client.Context),"request budget");
            log.Add(new{mode=modes[method],answer,cap,pid=client.PID,sampler=client.samplerSelection,proposal=client.proposalSelection});
            LogTest("live.json",Session.Json.Serialize(log));
            return answer;
        }
        Check(modes.Length==2 && method==0,"initial settings");
        OpenSettings();SetEffort(0);CloseSettings();
        var one=await Ask("今回の企画は「海辺の本棚」です。担当は青木です。企画名だけ書いてください。");
        int first=client.PID;
        Check(one.strength==8 && !one.direct && one.cached==0,"first");
        var two=await Ask("担当者の名字だけ答えてください。");
        Check(two.text.Contains("青木") && two.cached>0 && first==client.PID,"follow");
        OpenSettings();SetEffort(4);CloseSettings();
        var three=await Ask("企画名をもう一度教えてください。");
        Check(three.direct && three.cached==0 && client.PID==first && three.reasoningChars==0,"switch effort");
        OpenSettings();choices[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CloseSettings();
        Check(method==1 && client.Loaded && current.turns.Count==3,"change mode");
        var four=await Ask("先ほどの企画名と担当を1行でまとめてください。");
        Check(four.direct && four.cached==0 && client.PID==first && four.text.Contains("青木"),"switch method");
        await Snapshot("conversation-live");
        Check(client.samplerSelection==1 && client.proposalSelection==1,"both fast flags");
        OpenSettings();choices[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CloseSettings();
        Check(client.Loaded && client.PID==first,"back to standard");
        var back=await Ask("この企画の担当者だけ答えてください。");
        Check(back.cached==0 && back.text.Contains("青木") && client.samplerSelection==0 && client.proposalSelection==0,"both standard flags");
        New();var five=await Ask("「こんにちは」を英語で一言だけ書いて。");
        Check(five.cached==0 && five.direct,"fresh start");
        OpenSettings();SetLimit(false);tokenCount.Text="256";CloseSettings();
        var small=await Ask("日本の首都の名前だけを答えて。");
        Check(small.limit==256 && small.text.Contains("東京"),"manual send");
        OpenSettings();SetLimit(true);CloseSettings();
        var large=await Ask("直前の地名を英語で一言だけ書いて。");
        Check(large.limit>256 && large.text.ToLowerInvariant().Contains("tokyo") && large.cached>0,"auto followup");
        Release();Check(!client.Loaded,"released");
    }

    async Task SpeedChecks(){ Choose(1);SetEffort(0);
        var answers=new List<object>();
        Check(modes[method]=="bundle" && efforts[effort]=="low","default configuration");
        async Task<Answer> Ask(string question){
            int before=current.turns.Count;
            Prefill(question);await Send(20261220);await Layout();
            Check(current.turns.Count==before+1 && client.Loaded,"send: "+notice.Text);
            var a=current.turns.Last().answer;
            Check(!String.IsNullOrWhiteSpace(a.text) && a.speed>0,"empty result");
            answers.Add(new{question,answer=a,mode=modes[method],pid=client.PID});
            LogTest("speed.json",Session.Json.Serialize(answers));
            return a;
        }
        var first=await Ask("小学生に、冷たい飲み物が入ったコップの外側になぜ水滴がつくのか聞かれました。身近な例と、家で試せる簡単な観察を交えて説明してください。");
        int pid=client.PID;
        Check(first.strength==8 && first.cached==0,"Low request");
        await Snapshot("speed-explanation");
        var follow=await Ask("その観察をするときの注意点を3つ、理由と一緒に教えてください。");
        Check(follow.cached>0 && client.PID==pid,"conversation cache");
        OpenSettings();SetEffort(1);CloseSettings();
        var medium=await Ask("今の説明を保護者に渡す短い案内にまとめてください。必要な道具も含めてください。");
        Check(medium.strength==32 && medium.effort=="medium" && client.PID==pid,"Medium without reload");
        await Snapshot("speed-followup");
        
        New();OpenSettings();SetEffort(4);CloseSettings();
        var off=await Ask("小学生に、冷たい飲み物が入ったコップの外側になぜ水滴がつくのか聞かれました。身近な例と、家で試せる簡単な観察を交えて説明してください。");
        Check(off.direct && off.reasoningChars==0 && off.prefill>0 && off.cached==0 && client.PID==pid,"Off first");
        await Snapshot("pace-off");
        var again=await Ask("仕組みを家で確かめるときに気をつけることを、理由もあわせて3つ挙げてください。");
        Check(again.direct && again.reasoningChars==0 && again.cached>0 && client.PID==pid,"Off follow-up");
        OpenSettings();SetEffort(0);CloseSettings();
        var resumed=await Ask("ここまでの内容を家族に渡す案内にまとめてください。");
        Check(!resumed.direct && resumed.reasoningChars>0 && resumed.cached==0 && client.PID==pid,"Low after Off");
        Release();Check(!client.Loaded,"release");
        OpenSettings();Choose(0);SetEffort(0);await Layout();await Snapshot("settings-precise");CloseSettings();
        Check(modes[method]=="precise","method");
        var exact=await Ask("この説明の要点を日本語の箇条書きで簡潔にまとめてください。");
        Check(exact.strength==8 && exact.reason=="stop","verification switch");
        Release();Check(!client.Loaded,"release precise");
        LogTest("speed-complete.json",Session.Json.Serialize(new{ok=true,requests=answers.Count,defaultMode=modes[0],levels=efforts}));
    }
    async Task Checks(){
        try{
            if(test=="icon")ExportIcon();
            else if(test=="layout")await LayoutChecks();
            else if(test=="live")await LiveChecks();
            else if(test=="speed")await SpeedChecks();
            else if(test=="inspect"){await Layout();await Task.Delay(60000);}
            else throw new ArgumentException("unknown test");
        }catch(Exception err){LogTest(test+"-error.txt",err.ToString());Application.Current.Shutdown(1);return;}
        Close();
    }
}
}
