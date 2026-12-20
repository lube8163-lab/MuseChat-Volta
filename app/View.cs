using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
namespace DenseChat {
internal sealed partial class Muse {
    Grid frame,root,side,chat,center,stream,settings,editor,compactRow;
    Border composer,pane;
    StackPanel feed,list,examples,footer;
    TextBlock hint,state,meter,planTitle,headLabel,notice,deviceText,shortcut,recents;
    ScrollViewer scroll;
    Ellipse dot;
    TextBox entry;
    Button send,themeButton,unload,inlinePower,newButton,quickNew,gear,goDown,toggle,sideToggle;
    readonly Button[] choices=new Button[2];
    bool hideSide=false,showSide=true;
    double widthKnown;
    readonly string[] names={"標準","高速・近似"};
    readonly string[] detail={"標準","高速・近似"};
    readonly string[] modes={"precise","bundle"};
    int method=0, cap=0, savedLimit=1536;
    bool automatic=true;
    Grid manualBox;
    TextBlock budgetHint;
    readonly Button[] limits=new Button[2];
    static readonly string[] efforts={"low","medium","high","xhigh","direct"};
    static readonly string[] effortLabels={"Low","Medium","High","xHigh","Off"};
    readonly Button[] effortChoices=new Button[efforts.Length];
    int effort=0;
    TextBlock currentEffort;
    void Build(){
        frame=GridOf();Paint(frame,Panel.BackgroundProperty,"Bg");Content=frame;root=Add(frame,GridOf("*","244 *"));
        side=Add(root,GridOf("60 a a * a"));Paint(side,Panel.BackgroundProperty,"Side");
        var logo=Add(side,GridOf("*","* a"));
        Space(Add(logo,Row(Mark(26),Space(T("Muse",19,"Ink",true),9))),18);
        sideToggle=Space(Add(logo,B(Icon("side",19),"サイドバーを閉じる",FlipSide,34),0,1),0,0,12);
        newButton=Space(Add(side,B(Row(Icon("new",18,"Ink"),Space(T("新しいチャット",14,"Ink",true),10)),"新しいチャット  Ctrl+N",New,Double.NaN,40),1),12,5,12);
        newButton.HorizontalContentAlignment=H.Left;
        Paint(newButton,Control.BackgroundProperty,"Box");
        recents=Space(Add(side,T("最近の会話",12,"Muted"),2),23,31,10,9);
        var recent=Space(Add(side,new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},3),11,0,9,4);
        list=new StackPanel();recent.Content=list;
        var low=Space(Add(side,GridOf("a a","* a"),4),13,8,13,13);
        var rule=Add(low,Box("Line",0),0);rule.Height=1;Grid.SetColumnSpan(rule,2);
        deviceText=T("待機中",12,"Sub");var device=new StackPanel();device.Children.Add(T("Tesla V100",13,"Ink",true));device.Children.Add(Space(deviceText,0,2));
        dot=new Ellipse{Width=7,Height=7};Paint(dot,Shape.FillProperty,"Muted");
        Space(Add(low,Row(dot,Space(device,10)),1),9,17,0,4);
        var tools=Space(Add(low,Row(),1,1),0,13);
        themeButton=B(Icon("sun"),"ライトモード",SwitchTheme,31);
        unload=B(Icon("power"),"モデルを読み込む",()=>{_=Power();},31);
        tools.Children.Add(themeButton);tools.Children.Add(unload);
        chat=Add(root,GridOf("56 * a a"),0,1);
        var bar=Add(chat,GridOf("*","a * a a"));
        compactRow=Add(bar,GridOf("*","a a"));
        toggle=Space(Add(compactRow,B(Icon("side",19),"サイドバーを開く",FlipSide,32)),11);
        quickNew=Add(compactRow,B(Icon("new",18),"新しいチャット  Ctrl+N",New,32),0,1);
        headLabel=T("Muse Glimmer 1.5",16,"Ink",true);
        var badge=Box("Hover",6,new Thickness(7,3,7,3));badge.Child=T("30B",11,"Sub",true);
        var header=Space(Add(bar,Row(headLabel,Space(badge,9)),0,1),20,0,2,0);
        header.HorizontalAlignment=H.Left;
        inlinePower=Space(Add(bar,B(Icon("power"),"モデルを読み込む",()=>{_=Power();},30),0,2),0,0,8);
        var chrome=Add(bar,Row(B(Icon("min",15),"最小化",()=>WindowState=WindowState.Minimized,40,32),
          B(Icon("max",15),"最大化 / 元に戻す",()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized,40,32),
          B(Icon("close",16),"閉じる",Close,42,32)),0,3);
        chrome.VerticalAlignment=V.Top;chrome.Margin=new Thickness(0,4,4,0);
        stream=Add(chat,GridOf(),1);scroll=Add(stream,new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false});
        feed=new StackPanel{MaxWidth=778,Margin=new Thickness(24,10,24,4)};
        scroll.Content=feed;
        scroll.ScrollChanged+=(s,e)=>{
            if(e.ExtentHeightChange==0 && e.ViewportHeightChange==0) stick=AtEnd();
            if(stick && e.ExtentHeightChange!=0)scroll.ScrollToEnd();
            goDown.Visibility=AtEnd()?Visibility.Collapsed:Visibility.Visible;
        };
        goDown=Add(stream,B(Icon("down",19,"Ink"),"末尾へ",End,34,34));
        goDown.Visibility=Visibility.Collapsed;goDown.HorizontalAlignment=H.Center;goDown.VerticalAlignment=V.Bottom;
        Paint(goDown,BackgroundProperty,"Box");Paint(goDown,BorderBrushProperty,"Line");Space(goDown,0,0,0,10);
        center=Add(chat,GridOf("a a a a"),1);
        center.MaxWidth=818;center.Margin=new Thickness(22,0,22,0);center.VerticalAlignment=V.Center;
        var hero=Add(center,new StackPanel{HorizontalAlignment=H.Center});
        hero.Children.Add(Mark(56));hero.Children.Add(Space(welcome=T("何から始めましょうか？",28,"Ink",true),2,16,0,33));
        composer=Add(center,Box("Box",22,new Thickness(0),"Line"),1);
        composer.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Colors.Black,Opacity=.10,BlurRadius=20,ShadowDepth=3};
        editor=GridOf("a a");composer.Child=editor;
        entry=Space(Add(editor,new TextBox {MaxLength=0,BorderThickness=new Thickness(0),Background=Brushes.Transparent,AcceptsReturn=true,
            TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            MinHeight=36,MaxHeight=185,FontSize=16,Padding=new Thickness(0),UndoLimit=60}),18,16,14,9);
        Paint(entry,ForegroundProperty,"Ink");Paint(entry,TextBox.CaretBrushProperty,"Ink");
        entry.SetValue(TextBlock.LineHeightProperty,25.0);
        AutomationProperties.SetName(entry,"メッセージ入力");
        hint=Space(Add(editor,T("Muse にメッセージを送信",16,"Muted")),20,17);
        hint.VerticalAlignment=V.Top;hint.IsHitTestVisible=false;
        entry.TextChanged+=(s,e)=>{hint.Visibility=entry.Text.Length==0?Visibility.Visible:Visibility.Collapsed;Ready();};
        var controls=Space(Add(editor,GridOf("*","a * a a"),1),8,0,10,9);
        planTitle=T(names[method],13,"Ink",true);
        currentEffort=T(effortLabels[effort],13,"Sub");
        gear=Add(controls,B(Row(Icon("options",17),Space(planTitle,8,0,7),T("·",14,"Muted"),Space(currentEffort,7,0,8),Icon("chev",13)),"生成設定",OpenSettings));
        meter=Space(Add(controls,T("0 / "+client.Context.ToString("N0"),12,"Muted"),0,2),0,0,13);meter.ToolTip="直前の会話のトークン使用量の目安";
        send=Add(controls,B(null,"送信",()=>{if(active||queuedSeed.HasValue)Stop();else _=Send();},36,36),0,3);
        send.Template=(ControlTemplate)XamlReaderRound();
        examples=Space(Add(center,Row(),2),0,17);examples.HorizontalAlignment=H.Center;
        string[] prompts={"次の文章を、意味を変えずに読みやすい日本語に整えてください。\n\n","以下の条件を満たすコードを書いてください。\n\n","次のテーマについて、切り口の異なるアイデアを3つ提案してください。\n\n"};
        string[] topics={"文章を整える","コードを書く","アイデアを出す"};
        for(int i=0;i<3;i++){
            int j=i;
            var x=B(Row(Icon(new[]{"write","code","idea"}[i],16,"Sub"),Space(T(topics[i],13,"Sub"),7)),topics[i],()=>Prefill(prompts[j]),Double.NaN,35);
            Paint(x,BorderBrushProperty,"Line");examples.Children.Add(Space(x,4,0,4));
        }
        Space(Add(center,new Border{Height=74},3),0);
        footer=Space(Add(chat,new StackPanel(),3),17,6,17,11);
        state=T("",12,"Muted");state.TextWrapping=TextWrapping.Wrap;state.HorizontalAlignment=H.Center;
        notice=T("",13,"Bad");notice.TextWrapping=TextWrapping.Wrap;notice.HorizontalAlignment=H.Center;
        shortcut=T("Ctrl + Enter で送信　 ·　 Enter で改行　 ·　 会話は終了時に消去されます",12,"Muted");shortcut.HorizontalAlignment=H.Center;
        footer.Children.Add(notice);footer.Children.Add(state);footer.Children.Add(shortcut);
        BuildSettings();New();
    }
    object XamlReaderRound(){
        return System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='{TemplateBinding Background}' CornerRadius='18' Name='face'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='face' Property='Opacity' Value='0.8'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    }
    void SwitchTheme(){Theme(!light);Ready();}
    void Prefill(string question){if(active)return;entry.Text=question;entry.CaretIndex=entry.Text.Length;if(test==null)entry.Focus();}
    void FlipSide(){hideSide=showSide;Reflow(true);}
    void Reflow(bool manual=false){
        if(root==null || center==null || current==null)return;
        double w=ActualWidth>0?ActualWidth:Width;
        if(!manual && Math.Abs(w-widthKnown)>0.1){
            if(w<915 && widthKnown>=915 || widthKnown==0 && w<915)hideSide=true;
            if(w>=915 && widthKnown<915 && widthKnown>0)hideSide=false;
            widthKnown=w;
        }
        showSide=!hideSide;
        bool overlay=showSide && w<915;
        root.ColumnDefinitions[0].Width=new GridLength(showSide?(overlay?204:228):0);
        side.Visibility=showSide?Visibility.Visible:Visibility.Collapsed;
        compactRow.Visibility=showSide?Visibility.Collapsed:Visibility.Visible;
        inlinePower.Visibility=showSide?Visibility.Collapsed:Visibility.Visible;
        double content=w-root.ColumnDefinitions[0].Width.Value;
        headLabel.FontSize=content<500?13:16;meter.Visibility=content<452?Visibility.Collapsed:Visibility.Visible;
        welcome.FontSize=content<412?21:28;
        shortcut.Text=content>512?"Ctrl + Enter で送信　 ·　 Enter で改行　 ·　 会話は終了時に消去されます":"Ctrl + Enter で送信　 ·　 Enter で改行";
        examples.Visibility=content<525 || ActualHeight<557?Visibility.Collapsed:Visibility.Visible;
        entry.MaxHeight=ActualHeight<580?88:180;
        bool home=current.turns.Count==0 && !active;
        center.Visibility=home?Visibility.Visible:Visibility.Collapsed;
        stream.Visibility=home?Visibility.Collapsed:Visibility.Visible;
        if(home && composer.Parent!=center || !home && composer.Parent!=chat){
            ((Panel)composer.Parent).Children.Remove(composer);
            if(home){Add(center,composer,1);Space(composer,0);composer.MaxWidth=Double.PositiveInfinity;}
            else{Add(chat,composer,2);Space(composer,22);composer.MaxWidth=778;}
        }
        if(!home)Space(composer,22,0,22,0);
        if(pane!=null)pane.MaxHeight=Math.Max(326,ActualHeight-36);
    }
    TextBox tokenCount;
    TextBlock welcome;
    Button themeChoice;
    void BuildSettings(){
        settings=Add(frame,GridOf());
        settings.Background=new SolidColorBrush(Color.FromArgb(126,0,0,0));
        settings.Visibility=Visibility.Collapsed;
        settings.MouseDown+=(s,e)=>{if(e.OriginalSource==settings)CloseSettings();};
        pane=Add(settings,Box("Box",19,new Thickness(21,17,18,14),"Line"));
        pane.Width=456;pane.Height=348;pane.VerticalAlignment=V.Center;pane.HorizontalAlignment=H.Center;
        var body=GridOf("a * a");pane.Child=body;
        var head=Add(body,GridOf("*","* a"));
        Space(Add(head,T("生成設定",18,"Ink",true)),6);
        Add(head,B(Icon("close"),"設定を閉じる",CloseSettings,32),0,1);
        var options=Space(Add(body,new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},1),0,10,0,9);
        settingsScroll=options;
        var column=new StackPanel();options.Content=column;
        column.Children.Add(Space(T("推論強度",14,"Ink",true),8,4,4,8));
        var strip=Space(Box("Side",10,new Thickness(3)),4,0,5,17);
        var segments=GridOf("*",String.Join(" ",Enumerable.Repeat("*",efforts.Length)));
        strip.Child=segments;column.Children.Add(strip);
        for(int i=0;i<efforts.Length;i++){
            int j=(i+efforts.Length-1)%efforts.Length;
            effortChoices[j]=Add(segments,B(null,"推論強度 "+effortLabels[j],()=>SetEffort(j),Double.NaN,33),0,i);
            effortChoices[j].Padding=new Thickness(0);
        }
        column.Children.Add(Space(T("生成方式",14,"Ink",true),8,1,4,8));
        var modesBar=Space(Box("Side",10,new Thickness(3)),4,0,5,6);
        var modeRow=GridOf("*","* *");
        modesBar.Child=modeRow;column.Children.Add(modesBar);
        for(int i=0;i<choices.Length;i++){
            int j=i;
            choices[i]=Add(modeRow,B(null,detail[i],()=>Choose(j),Double.NaN,33),0,i);
            choices[i].Padding=new Thickness(0);
            choices[i].ToolTip=i==0?"本体の確率に従って生成します":"本文の一部で先読み候補を優先します。結果が変わることがあります";
        }
var range=Space(GridOf("*","* a"),8,10,5,2);
        column.Children.Add(range);
        var info=Add(range,new StackPanel());
        info.VerticalAlignment=V.Center;
        info.Children.Add(T("思考と回答の上限",14,"Ink",true));
        budgetHint=Space(T("",12,"Muted"),0,3);info.Children.Add(budgetHint);
        var panel=Add(range,GridOf("*","a a"),0,1);
        var bar=Add(panel,Box("Side",10,new Thickness(3)));
        bar.VerticalAlignment=V.Center;
        var segment=GridOf("*","a a");bar.Child=segment;
        for(int i=0;i<2;i++){
            int j=i;
            limits[i]=Add(segment,B(null,i==0?"上限を自動設定":"上限を指定",()=>SetLimit(j==0),58,31),0,i);
            limits[i].Padding=new Thickness(0);
        }
        manualBox=Space(Add(panel,GridOf("*","a a a"),0,1),4,0,0,0);
        Add(manualBox,B(T("−",17),"256 減らす",()=>Adjust(-256),25),0,0);
        tokenCount=Add(manualBox,new TextBox{Width=74,VerticalAlignment=V.Center,Padding=new Thickness(2,5,2,5),TextAlignment=TextAlignment.Center,FontSize=14,MaxLength=7},0,1);
        Paint(tokenCount,BackgroundProperty,"Bg");Paint(tokenCount,ForegroundProperty,"Ink");Paint(tokenCount,BorderBrushProperty,"Line");Paint(tokenCount,TextBox.CaretBrushProperty,"Ink");
        AutomationProperties.SetName(tokenCount,"思考と回答のトークン数");
        Add(manualBox,B(T("＋",15),"256 増やす",()=>Adjust(256),25),0,2);

        var bottom=Add(body,GridOf("*","* a"),2);
        themeChoice=Add(bottom,B(null,"配色を変更",()=>{SwitchTheme();MarkChoice();}));
        themeChoice.HorizontalAlignment=H.Left;
        var ok=Add(bottom,B(T("完了",14,"OnInk",true),"完了",CloseSettings,82,34),0,1);
        Paint(ok,BackgroundProperty,"Strong");
    }
    void Adjust(int d){
        int n;
        if(!int.TryParse(tokenCount.Text.Replace(",","").Trim(),out n))n=savedLimit;
        tokenCount.Text=Math.Max(64,Math.Min(client.Context,n+d)).ToString();
    }
    void SetLimit(bool auto){
        if(!automatic){Adjust(0);savedLimit=int.Parse(tokenCount.Text);}
        automatic=auto;
        tokenCount.Text=savedLimit.ToString();
        MarkChoice();
        if(!auto&&test==null){tokenCount.Focus();tokenCount.SelectAll();}
    }
    void MarkChoice(){
        for(int i=0;i<effortChoices.Length;i++){
            var x=effortChoices[i];
            x.Content=T(effortLabels[i],13,i==effort?"Accent":"Sub",i==effort);
            Paint(x,BackgroundProperty,i==effort?"Tint":"Side");
            Paint(x,BorderBrushProperty,i==effort?"Accent":"Side");
            AutomationProperties.SetItemStatus(x,effort==i?"選択中":"");
        }
        for(int i=0;i<choices.Length;i++){
            var x=choices[i];
            x.Content=T(detail[i],13,i==method?"Accent":"Sub",i==method);
            Paint(x,BackgroundProperty,i==method?"Tint":"Side");
            Paint(x,BorderBrushProperty,i==method?"Tint":"Side");
            AutomationProperties.SetItemStatus(x,i==method?"選択中":"");
        }
        manualBox.Visibility=automatic?Visibility.Collapsed:Visibility.Visible;
        budgetHint.Text=automatic?"入力後の残りをすべて使用":"64 〜 "+client.Context.ToString("N0");
        for(int i=0;i<limits.Length;i++){
            bool selected=automatic==(i==0);
            var item=limits[i];
            item.Content=T(i==0?"自動":"指定",13,selected?"Accent":"Sub",selected);
            Paint(item,BackgroundProperty,selected?"Tint":"Side");
            Paint(item,BorderBrushProperty,selected?"Tint":"Side");
            AutomationProperties.SetItemStatus(item,selected?"選択中":"");
        }
        themeChoice.Content=Row(Icon(light?"moon":"sun",17),Space(T(light?"ダークモード":"ライトモード",13,"Sub"),8));
    }
    ScrollViewer settingsScroll;
    void SetEffort(int index){
        if(active || index<0 || index>=efforts.Length)return;
        effort=index;MarkChoice();Ready();
    }
    void Choose(int i){
        if(active||i<0||i>=modes.Length||i==method)return;
        client.SelectProfile(modes[i]);
        method=i;MarkChoice();Ready();
    }
    void OpenSettings(){
        if(active||priming)return;
        automatic=cap==0;tokenCount.Text=savedLimit.ToString();MarkChoice();
        settings.Visibility=Visibility.Visible;root.IsEnabled=false;
        settingsScroll.ScrollToTop();
        if(test==null)effortChoices[effort].Focus();
    }
    void CloseSettings(){
        if(automatic)cap=0;else{Adjust(0);cap=savedLimit=int.Parse(tokenCount.Text);}
        settings.Visibility=Visibility.Collapsed;root.IsEnabled=true;
        Ready();if(test==null)entry.Focus();
    }
}
}
