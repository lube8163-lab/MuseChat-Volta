using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Threading.Tasks;
using H=System.Windows.HorizontalAlignment;
namespace DenseChat {
internal sealed partial class Muse {
    void Render(){
        feed.Children.Clear();
        foreach(var t in current.turns){Question(t.question);Fill(Assistant(),t);}
    }
    RichTextBox Reader(string label){
        var doc=new FlowDocument{PagePadding=new Thickness(0),FontFamily=Body,FontSize=16,LineHeight=28,TextAlignment=TextAlignment.Left};
        var field=new RichTextBox(doc){IsReadOnly=true,IsUndoEnabled=false,BorderThickness=new Thickness(0),Background=Brushes.Transparent,
           Padding=new Thickness(0),VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
           IsDocumentEnabled=false,IsTabStop=false,MinWidth=22};
        Paint(field,ForegroundProperty,"Ink");doc.SetResourceReference(FlowDocument.ForegroundProperty,"Ink");
        field.PreviewMouseWheel+=(s,e)=>{
            if(System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.None){
                stick=false;scroll.ScrollToVerticalOffset(scroll.VerticalOffset-e.Delta*.75);
                e.Handled=true;
            }
        };
        AutomationProperties.SetName(field,label);return field;
    }
    void Question(string text){
        var row=GridOf("*","* a");
        var box=Space(Add(row,Box("Bubble",19,new Thickness(15,9,15,9)),0,1),22,4,0,26);
        var q=Reader("質問");box.Child=q;
        q.Document.Blocks.Add(new Paragraph(new Run(text)){Margin=new Thickness(0)});
        var measure=T(text,16);measure.FontFamily=Body;
        measure.Measure(new Size(720,double.PositiveInfinity));
        var fit=Math.Ceiling(measure.DesiredSize.Width)+45;
        row.SizeChanged+=(s,e)=>{box.Width=Math.Min(fit,Math.Max(200,Math.Floor(row.ActualWidth*.85)));};
        box.Width=Math.Min(fit,Math.Max(200,Math.Min(655,chat.ActualWidth*.75)));
        feed.Children.Add(row);
    }
    StackPanel Assistant(){
        var group=new StackPanel{Margin=new Thickness(0,1,0,21)};
        var a=Space(Row(Mark(23),Space(T("Glimmer",14,"Ink",true),9)),0,0,0,10);
        group.Children.Add(a);
        var result=new StackPanel();group.Children.Add(result);feed.Children.Add(group);
        return result;
    }
    Button CopyButton(string text,string name){
        Button button=null;
        button=B(Icon("copy",16),name,async()=>{
            try{
                Clipboard.SetText(text);
                button.Content=Icon("check",16,"Good");Tip(button,"コピーしました");
                await Task.Delay(1450);
                button.Content=Icon("copy",16);Tip(button,name);
            }catch(System.Runtime.InteropServices.ExternalException){Info("コピーできませんでした。もう一度お試しください。");}
        },29,29);
        return button;
    }
    static readonly Regex inline=new Regex(@"(\*\*[^*\n]+\*\*|"+@"\x60[^\x60\n]+\x60)",RegexOptions.CultureInvariant);
    void Paragraphs(StackPanel parent,string text){
        text=text.Trim('\n');if(text.Length==0)return;
        var field=Reader("回答");parent.Children.Add(field);
        bool next=false;
        foreach(string s in text.Split('\n')){
            if(s.Trim().Length==0){next=true;continue;}
            var p=new Paragraph{Margin=new Thickness(0,next?10:0,0,0)};next=false;
            string line=s;
            var heading=Regex.Match(s,@"^(#{1,6})\s+(.+)$");
            if(heading.Success){
                line=heading.Groups[2].Value;p.FontSize=heading.Groups[1].Length<=2?19:17;p.FontWeight=FontWeights.SemiBold;p.LineHeight=32;
            }else if(line.StartsWith("- ")||line.StartsWith("* "))line="•  "+line.Substring(2);
            int at=0;
            foreach(Match m in inline.Matches(line)){
                if(m.Index>at)p.Inlines.Add(new Run(line.Substring(at,m.Index-at)));
                bool bold=m.Value[0]=='*';int k=bold?2:1;
                var r=new Run(m.Value.Substring(k,m.Length-k*2));
                if(bold)r.FontWeight=FontWeights.Bold;
                else{r.FontFamily=Mono;r.FontSize=15;r.SetResourceReference(Run.BackgroundProperty,"Hover");}
                p.Inlines.Add(r);at=m.Index+m.Length;
            }
            if(at<line.Length)p.Inlines.Add(new Run(line.Substring(at)));
            field.Document.Blocks.Add(p);
        }
    }
    void CodeBlock(StackPanel parent,string text,string language){
        var shell=Space(Box("Code",12,new Thickness(14,9,10,13),"Line"),0,11,0,12);parent.Children.Add(shell);
        var body=GridOf("a a");shell.Child=body;
        var bar=Add(body,GridOf("*","* a"));
        var title=Add(bar,T(language.Length>0?language:"コード",12,"Sub",true));title.TextTrimming=TextTrimming.CharacterEllipsis;
        Add(bar,CopyButton(text,"コードをコピー"),0,1);
        var field=Space(Add(body,Reader("コード"),1),0,6,3,0);
        field.Document.FontFamily=Mono;field.Document.FontSize=14;field.Document.LineHeight=23;
        field.Document.Blocks.Add(new Paragraph(new Run(text)){Margin=new Thickness(0)});
    }
    void Fill(StackPanel parent,Turn t){
        var a=t.answer;var input=a.text.Replace("\r\n","\n").Trim('\n');
        string ticks=new string((char)96,3);
        bool code=false;string lang="";int start=0;
        foreach(Match m in Regex.Matches(input,@"(?m)^ {0,3}"+ticks+@"([^\n]*)(\n|$)")){
            string segment=input.Substring(start,m.Index-start);
            if(code){CodeBlock(parent,segment.TrimEnd('\n'),lang);}
            else{Paragraphs(parent,segment);lang=m.Groups[1].Value.Trim();}
            start=m.Index+m.Length;code=!code;
        }
        if(code)CodeBlock(parent,input.Substring(start),lang);else Paragraphs(parent,input.Substring(start));
        var actions=Space(Row(CopyButton(a.text,"回答をコピー")),0,8,0,0);
        var data=Space(T(a.speed.ToString("0.0")+" tok/s   ·   "+(a.first>0?"本文まで "+a.first.ToString("0.0")+" 秒   ·   ":"")+"完了 "+a.elapsed.ToString("0.0")+" 秒"+(a.reason=="length"?"   ·   上限":""),
              12,a.reason=="length"?"Bad":"Muted"),7);
        int level=Array.IndexOf(efforts,a.effort);
        data.TextWrapping=TextWrapping.Wrap;data.MaxWidth=320;data.ToolTip=detail[t.method]+"　推論強度 "+(level<0?a.effort:effortLabels[level])+
            "\n本文開始 "+a.first.ToString("0.00")+" 秒　完了 "+a.elapsed.ToString("0.00")+" 秒"+
            "\n入力 "+a.used.ToString("N0")+"　再利用 "+a.cached.ToString("N0")+" トークン"+
            "\n"+(a.prefill>0?"入力処理 "+a.prefill.ToString("N0")+" tok/s　"+a.promptMs.ToString("0")+" ms\n":"")+(a.direct?"回答 ":"思考と回答 ")+a.output.ToString("N0")+" トークン　平均 "+a.speed.ToString("0.0")+" tok/s"+
            (a.draft>0?"\n草稿の採用 "+a.accepted.ToString("N0")+" / "+a.draft.ToString("N0")+"  ("+(100.0*a.accepted/a.draft).ToString("0.0")+"%)":"");
        ToolTipService.SetShowDuration(data,20000);
        if(a.reason=="cancelled"){data.Text="停止しました";data.ToolTip=null;}
        actions.Children.Add(data);parent.Children.Add(actions);
    }
}
}
