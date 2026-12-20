using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Shell;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using P=System.Windows.Shapes.Path;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
namespace DenseChat {
internal sealed partial class Muse : Window {
    const string Dark="17181A 101113 232528 2A2C30 34363A 393B41 F1F1F3 ABAEB6 90939D C1B5FF 27213A 1D1E21 82D8AE ECA098 17171A FFFFFF 222328";
    const string Light="FFFFFF F6F6F8 FFFFFF EFEFF3 E8E8ED E0E0E6 222226 555761 696C74 6951B5 EDE8FF F6F6F8 268259 BD4337 FFFFFF 28292F F3F3F6";
    bool light;
    static readonly FontFamily Body=new FontFamily("Segoe UI, Yu Gothic UI, Meiryo UI");
    static readonly FontFamily Mono=new FontFamily("Cascadia Mono, Consolas, Yu Gothic UI");
    void Theme(bool bright){
        light=bright;
        string[] keys="Bg Side Box Hover Active Line Ink Sub Muted Accent Tint Code Good Bad OnInk Strong Bubble".Split(' ');
        string[] values=(bright?Light:Dark).Split(' ');
        for(int i=0;i<keys.Length;i++){
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+values[i]));
            brush.Freeze();Resources[keys[i]]=brush;
        }
        if(themeButton!=null){themeButton.Content=Icon(bright?"moon":"sun",18); Tip(themeButton,bright?"ダークモード":"ライトモード");}
    }
    public Muse(string testMode){
        test=testMode;
        Title="MuseChat Volta";
        Width=Math.Min(1160,SystemParameters.WorkArea.Width);
        Height=Math.Min(808,SystemParameters.WorkArea.Height);
        MinWidth=552;MinHeight=462;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=Body;FontSize=14;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
        UseLayoutRounding=true;SnapsToDevicePixels=true;
        WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(this,new WindowChrome {CaptionHeight=42,GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),ResizeBorderThickness=new Thickness(6),UseAeroCaptionButtons=false});
        Theme(false);
        SetResourceReference(BackgroundProperty,"Bg");SetResourceReference(ForegroundProperty,"Ink");
        Resources.Add("ButtonShell",XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
           <Border Name='back' Background='{TemplateBinding Background}' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' CornerRadius='8' Padding='{TemplateBinding Padding}'>
           <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' RecognizesAccessKey='False'/></Border>
           <ControlTemplate.Triggers>
             <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='back' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
             <Trigger Property='IsPressed' Value='True'><Setter TargetName='back' Property='Background' Value='{DynamicResource Active}'/></Trigger>
             <Trigger Property='IsEnabled' Value='False'><Setter TargetName='back' Property='Opacity' Value='0.44'/></Trigger>
             <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='back' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
           </ControlTemplate.Triggers></ControlTemplate>"));
        Resources.Add("Scrollbar",XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>
           <Setter Property='Width' Value='10'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
             <Grid Background='Transparent'><Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
             <Track.DecreaseRepeatButton><RepeatButton Opacity='0' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
             <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Width='6' HorizontalAlignment='Center' Background='{DynamicResource Muted}' Opacity='0.45' Margin='1,0' CornerRadius='3'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
             <Track.IncreaseRepeatButton><RepeatButton Opacity='0' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
             </Track></Grid></ControlTemplate></Setter.Value></Setter></Style>"));
        Resources[typeof(ScrollBar)]=Resources["Scrollbar"];
        if(test!=null){ShowActivated=false;ShowInTaskbar=false;Opacity=0;Left=-20000;Top=-20000;WindowStartupLocation=WindowStartupLocation.Manual;}
        Build();
        PreviewKeyDown+=KeyPress;
        StateChanged+=(s,e)=>frame.Margin=new Thickness(WindowState==WindowState.Maximized?7:0);
        SizeChanged+=(s,e)=>Reflow();
        Loaded+=async(s,e)=>{Reflow();if(test==null)entry.Focus();else await Checks();};
        Closing+=(s,e)=>{closing=true;cancel?.Cancel();client.Abort();if(!active&&!priming)client.Dispose();};
    }
    static void Tip(FrameworkElement c,string name){ c.ToolTip=name;AutomationProperties.SetName(c,name); }
    static void Paint(FrameworkElement e,DependencyProperty prop,string key){e.SetResourceReference(prop,key);}
    static TextBlock T(string text,double size=14,string color="Ink",bool bold=false){
        var t=new TextBlock{Text=text,FontSize=size,VerticalAlignment=V.Center,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};
        Paint(t,TextBlock.ForegroundProperty,color);return t;
    }
    static Border Box(string shade,double radius,Thickness pad=new Thickness(),string edge=null){
        var b=new Border{CornerRadius=new CornerRadius(radius),Padding=pad};
        Paint(b,Border.BackgroundProperty,shade);
        if(edge!=null){Paint(b,Border.BorderBrushProperty,edge);b.BorderThickness=new Thickness(1);}
        return b;
    }
    static StackPanel Row(params UIElement[] elements){
        var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=V.Center};
        foreach(var x in elements)p.Children.Add(x);
        return p;
    }
    static Grid GridOf(string rows="*",string cols="*"){
        Grid g=new Grid();
        Func<string,GridLength> size=x=>x=="*"?new GridLength(1,GridUnitType.Star):x=="a"?GridLength.Auto:new GridLength(Int32.Parse(x));
        foreach(var x in rows.Split(' '))g.RowDefinitions.Add(new RowDefinition{Height=size(x)});
        foreach(var x in cols.Split(' '))g.ColumnDefinitions.Add(new ColumnDefinition{Width=size(x)});
        return g;
    }
    static U Add<U>(Grid g,U e,int r=0,int c=0) where U:UIElement{Grid.SetRow(e,r);Grid.SetColumn(e,c);g.Children.Add(e);return e;}
    static U Space<U>(U e,double l,double t=0,double r=0,double b=0) where U:FrameworkElement{e.Margin=new Thickness(l,t,r,b);return e;}
    static U Clickable<U>(U e) where U:FrameworkElement{WindowChrome.SetIsHitTestVisibleInChrome(e,true);return e;}
    Button B(object label,string name,Action action,double width=double.NaN,double height=34){
        var b=new Button{Content=label,Height=height,Width=width,Cursor=Cursors.Hand,Background=Brushes.Transparent,BorderThickness=new Thickness(1),BorderBrush=Brushes.Transparent,
            Padding=new Thickness(double.IsNaN(width)?10:0,0,double.IsNaN(width)?10:0,0),Template=(ControlTemplate)Resources["ButtonShell"],HorizontalContentAlignment=H.Center};
        Paint(b,ForegroundProperty,"Ink");Tip(b,name);b.Click+=(s,e)=>action();return Clickable(b);
    }
    static readonly Dictionary<string,string> paths=new Dictionary<string,string>{
        {"new","M13 5H5A2 2 0 0 0 3 7V19A2 2 0 0 0 5 21H17A2 2 0 0 0 19 19V12 M9 15L10 11L18.5 2.5Q19 2 20 3L21 4Q22 5 21 6L13 14Z"},
        {"side","M5 4H19Q21 4 21 6V18Q21 20 19 20H5Q3 20 3 18V6Q3 4 5 4Z M9 4V20"},
        {"sun","M12 7A5 5 0 1 1 11.99 7 M12 2V4 M12 20V22 M2 12H4 M20 12H22 M5 5L6.5 6.5 M17.5 17.5L19 19 M5 19L6.5 17.5 M17.5 6.5L19 5"},
        {"moon","M21 14A9 9 0 1 1 10 3A8 8 0 0 0 21 14Z"},
        {"power","M12 2V11 M6 5A9 9 0 1 0 18 5"},
        {"up","M12 20V4 M5 11L12 4L19 11"},
        {"down","M12 4V20 M5 13L12 20L19 13"},
        {"chev","M6 9L12 15L18 9"},
        {"copy","M9 8H19Q21 8 21 10V19Q21 21 19 21H10Q8 21 8 19V10Q8 8 9 8Z M4 15Q3 15 3 13V5Q3 3 5 3H14Q16 3 16 5"},
        {"check","M4 12L10 18L20 6"},
        {"min","M4 12H20"},{"max","M5 5H19V19H5Z"},{"close","M5 5L19 19 M5 19L19 5"},
        {"options","M3 7H6 M12 7H21 M3 17H12 M18 17H21 M9 4A3 3 0 1 1 8.99 4 M15 14A3 3 0 1 1 14.99 14"},
        {"write","M4 4H16L20 8V20H4Z M8 9H13 M8 13H16 M8 17H14"},
        {"idea","M9 17Q9 15 7 13A7 7 0 1 1 17 13Q15 15 15 17Z M10 21H14"},
        {"code","M7 6L1 12L7 18 M17 6L23 12L17 18 M14 3L10 21"},
        {"chat","M5 4H19Q21 4 21 6V16Q21 18 19 18H9L4 21V18Q3 18 3 16V6Q3 4 5 4Z"},
        {"again","M3 5V11H9 M3 11A9 9 0 1 1 6 19"},
        {"chip","M5 5H19V19H5Z M9 9H15V15H9Z M9 2V5 M15 2V5 M9 19V22 M15 19V22 M2 9H5 M2 15H5 M19 9H22 M19 15H22"}
    };
    new static Viewbox Icon(string id,double size=18,string color="Sub",double weight=1.7){
        var pad=new Canvas{Width=24,Height=24};
        var p=new P{Data=Geometry.Parse(paths[id]),StrokeThickness=weight,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
        Paint(p,Shape.StrokeProperty,color);pad.Children.Add(p);
        return new Viewbox{Width=size,Height=size,Child=pad,VerticalAlignment=V.Center};
    }
    static Viewbox Mark(double size){
        var g=new Canvas{Width=56,Height=56};
        for(int i=0;i<6;i++){
            var p=new P{Data=Geometry.Parse("M28 28 C16 19 16 6 25 4 C35 1 40 13 28 28"),StrokeThickness=3.25,StrokeLineJoin=PenLineJoin.Round,
                RenderTransform=new RotateTransform(60*i,28,28)};
            Paint(p,Shape.StrokeProperty,"Accent");g.Children.Add(p);
        }
        return new Viewbox{Width=size,Height=size,Child=g,VerticalAlignment=V.Center};
    }
    [STAThread]static int Main(string[] args){
        var app=new Application();
        string mode=args.Length>0 && args[0].StartsWith("--check-")?args[0].Substring(8):null;
        if(mode!=null) {
            if(!new[]{"layout","live","speed","icon"}.Contains(mode))return 2;
            System.IO.Directory.CreateDirectory(Tests);
            RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
        }
        try{return app.Run(new Muse(mode));}
        catch(Exception err) when(mode!=null){LogTest("error.txt",err.ToString());return 1;}
    }
}
}

