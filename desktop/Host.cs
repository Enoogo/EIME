using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Web.Script.Serialization;
using Microsoft.Win32;
namespace Eime {
using Map=Dictionary<string,object>;
sealed partial class Studio : Window {
    readonly string home = AppDomain.CurrentDomain.BaseDirectory;
    readonly string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EIME");
    readonly string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EIME");
    readonly JavaScriptSerializer json=new JavaScriptSerializer { MaxJsonLength=64000000 };
    static readonly Encoding Utf=new UTF8Encoding(false);
    static readonly string Version=typeof(Studio).Assembly.GetName().Version.ToString(3);
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static readonly string[] ids={"home","dict","stats","options","expert","backup","storage"};
    static readonly string[] titles={"概览","我的词库","输入统计","输入偏好","更多设置","数据与备份","存储空间"};
    static readonly string[] accents={"#006B58","#385F97","#6750A4","#90445B","#8D501B","#506522"};
    Dictionary<string,string> icons,en;
    Map appearance;
    string pageId;
    bool unsaved,english,dark;
    Brush ink,sub,primary,paper,surface,tint,soft,edge,onPrimary;
    Grid shell;
    int epoch;
    string Resource(string name){
        using(var r=new StreamReader(typeof(Studio).Assembly.GetManifestResourceStream(name)))return r.ReadToEnd();
    }
    string T(string s){return english&&s!=null&&en.ContainsKey(s)?en[s]:s;}
    string L(string zh,string us){return english?us:zh;}
    [STAThread] static void Main(string[] args){
        try{
            RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
            var app=new Application();
#if PREVIEW
            if(args.Contains("/test-stats")){ProbeStats();return;}
#endif
            var window=new Studio(args);
            app.DispatcherUnhandledException+=(s,e)=>{
#if PREVIEW
                Console.Error.WriteLine(e.Exception);Environment.Exit(2);
#else
                e.Handled=true;window.Warn(e.Exception);
#endif
            };
            app.Run(window);
        }catch(Exception ex){
#if PREVIEW
            Console.Error.WriteLine(ex);Environment.Exit(1);
#else
            MessageBox.Show(ex.Message,"EIME");
#endif
        }
    }
    Studio(string[] args){
        Title="EIME  ·  Enoogo IME";
        FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");
        FontSize=14;UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
        Width=Math.Min(1230,SystemParameters.WorkArea.Width-32);
        Height=Math.Min(860,SystemParameters.WorkArea.Height-40);
        MinWidth=890;MinHeight=580;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        pageId=args.Length>0?args[0].TrimStart('/'):"home";
        if(!ids.Contains(pageId))pageId="home";
#if PREVIEW
        profile=Path.GetFullPath(Path.Combine(home,"..","preview","EIME"));
        local=Path.GetFullPath(Path.Combine(home,"..","preview","local"));
        Width=1300;Height=894;ShowInTaskbar=false;ShowActivated=false;Opacity=0;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
#endif
        icons=json.Deserialize<Dictionary<string,string>>(Resource("icons.json"));
        en=json.Deserialize<Dictionary<string,string>>(Resource("en.json"));
        Directory.CreateDirectory(profile);Directory.CreateDirectory(local);
        LoadLook();
        Closing+=(s,e)=>{if(changing||!Discard())e.Cancel=true;};
        Loaded+=async(s,e)=>{
#if PREVIEW
            await Preview(args);
#else
            if(!File.Exists(At("build","default.yaml"))) await Busy(()=>Deploy());
            Navigate(pageId);
            SystemEvents.UserPreferenceChanged+=SystemThemeChanged;
            Closed+=(x,y)=>SystemEvents.UserPreferenceChanged-=SystemThemeChanged;
#endif
        };
    }
    void SystemThemeChanged(object sender,UserPreferenceChangedEventArgs args){
        Dispatcher.BeginInvoke(new Action(()=>{
            if(Mode("mode")!=0||unsaved||changing)return;
            bool wasDark=dark;Palette();
            if(wasDark!=dark)Navigate(pageId);
        }));
    }
    bool Ask(string msg){return MessageBox.Show(this,msg,"EIME",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
    bool Discard(){return !unsaved||Ask(L("放弃未保存的修改？","Discard unsaved changes?"));}
    void Warn(Exception ex){MessageBox.Show(this,T(ex.Message),"EIME",MessageBoxButton.OK,MessageBoxImage.Warning);}
    async Task Busy(Func<Task> task){
        if(changing)return;
        changing=true;IsEnabled=false;Cursor=Cursors.Wait;
        try{await task();}
        finally{Cursor=null;IsEnabled=true;changing=false;}
    }
    void LoadLook(){
        try{appearance=json.Deserialize<Map>(Read(At("appearance.json")))??new Map();}
        catch{appearance=new Map();}
        Palette();
    }
    int Mode(string key){int n;return int.TryParse(Get(appearance,key),out n)&&n>=0&&n<(key=="accent"?6:3)?n:0;}
    void SetLook(string key,int value){
        using(StoreLock()){appearance[key]=value;Atomic(At("appearance.json"),json.Serialize(appearance));}Palette();Navigate("home");
    }
    static SolidColorBrush ColorOf(string value){
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));b.Freeze();return b;
    }
    static SolidColorBrush Mix(Brush a,Brush b,double factor){
        var x=((SolidColorBrush)a).Color;var y=((SolidColorBrush)b).Color;
        var result=new SolidColorBrush(Color.FromRgb((byte)(x.R+(y.R-x.R)*factor),(byte)(x.G+(y.G-x.G)*factor),(byte)(x.B+(y.B-x.B)*factor)));
        result.Freeze();return result;
    }
    void Palette(){
        english=Mode("language")==1||Mode("language")==0&&CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh";
        dark=Mode("mode")==2||Mode("mode")==0&&Convert.ToInt32(Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;
        Brush seed=ColorOf(accents[Mode("accent")]);
        primary=dark?Mix(seed,Brushes.White,.61):seed;
        paper=dark?ColorOf("#202523"):Brushes.White;
        surface=Mix(dark?ColorOf("#101412"):Brushes.White,primary,dark?.02:.036);
        ink=dark?ColorOf("#E2EAE6"):ColorOf("#182320");
        sub=Mix(ink,primary,.32);
        edge=Mix(paper,sub,.24);
        tint=Mix(paper,primary,dark?.23:.17);
        soft=Mix(paper,primary,dark?.1:.075);
        onPrimary=dark?ColorOf("#11201B"):Brushes.White;
        Foreground=ink;Background=surface;
    }
    static Thickness Pad(double x,double y){return new Thickness(x,y,x,y);}
    TextBlock LabelOf(string s,double size=14,Brush color=null,bool bold=false){
        return new TextBlock{Text=s,FontSize=size,Foreground=color??ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=Pad(3,3)};
    }
    StackPanel Stack(params UIElement[] children){
        var p=new StackPanel();foreach(var c in children)if(c!=null)p.Children.Add(c);return p;
    }
    StackPanel Row(params UIElement[] children){var p=Stack(children);p.Orientation=Orientation.Horizontal;p.VerticalAlignment=VerticalAlignment.Center;return p;}
    DockPanel Line(UIElement left,UIElement right,double gap=5){
        var p=new DockPanel{Margin=Pad(0,gap)};
        if(right!=null){DockPanel.SetDock(right,Dock.Right);p.Children.Add(right);}
        p.Children.Add(left);return p;
    }
    UniformGrid Columns(params UIElement[] children){
        var g=new UniformGrid{Rows=1};foreach(var child in children)g.Children.Add(child);return g;
    }
    Border Box(UIElement content,Brush bg=null,double pad=18){
        return new Border{Background=bg??paper,Padding=new Thickness(pad),Margin=new Thickness(4,5,4,9),CornerRadius=new CornerRadius(21),Child=content};
    }
    ScrollViewer Scroll(UIElement e){
        return new ScrollViewer{Content=e,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,8,16)};
    }
    FrameworkElement Glyph(string name,Brush color=null,double size=20){
        if(name=="info"){
            // Material Symbols Outlined, info, 24 dp.
            return new System.Windows.Shapes.Path{Data=Geometry.Parse("M11 17H13V11H11Z M12 9A1 1 0 1 0 12 7A1 1 0 1 0 12 9 M12 22A10 10 0 1 0 12 2A10 10 0 1 0 12 22 M12 20A8 8 0 1 1 12 4A8 8 0 1 1 12 20"),
                Stretch=Stretch.Uniform,Fill=color??primary,Width=18,Height=18,Margin=Pad(4,0)};
        }
        return new System.Windows.Shapes.Path{Data=Geometry.Parse(icons[name]),Stroke=color??primary,StrokeThickness=1.65,StrokeLineJoin=PenLineJoin.Round,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Stretch=Stretch.Uniform,Width=size,Height=size,Margin=Pad(5,0)};
    }
    static readonly ControlTemplate buttonTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
        <Border CornerRadius='21' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
        <Grid><Border Name='hover' Margin='-4' CornerRadius='18' Background='{TemplateBinding Foreground}' Opacity='0'/>
        <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Grid></Border>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hover' Property='Opacity' Value='0.09'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='hover' Property='Opacity' Value='0.17'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    Button Tap(UIElement child,Action action,Brush bg=null,double pad=12){
        var b=new Button{Template=buttonTemplate,Background=bg??Brushes.Transparent,Foreground=primary,Content=child,
            Cursor=Cursors.Hand,Padding=Pad(pad,Math.Min(9,pad)),Margin=Pad(3,3)};
        b.Click+=(s,e)=>action();return b;
    }
    Button Btn(string title,Action action,int kind=0,string icon=null){
        var color=kind==2?onPrimary:primary;
        var b=Tap(Row(icon==null?null:Glyph(icon,color,16),title==""?null:LabelOf(T(title),14,color,true)),action,
            kind==2?primary:kind==1?tint:Brushes.Transparent,title==""?5:12);
        b.Foreground=color;return b;
    }
    Button Info(string message){
        Button button=null;
        button=Btn("",()=>{
            var text=LabelOf(T(message),14,ink);text.TextWrapping=TextWrapping.Wrap;text.MaxWidth=340;
            var card=Box(text,soft,14);card.BorderBrush=edge;card.BorderThickness=new Thickness(1);
            var pop=new Popup{PlacementTarget=button,Placement=PlacementMode.Bottom,AllowsTransparency=true,PopupAnimation=PopupAnimation.Fade,StaysOpen=false,Child=card};
            pop.IsOpen=true;
        },0,"info");
        System.Windows.Automation.AutomationProperties.SetName(button,L("说明","Information"));
        return button;
    }
    TextBox Field(string text,double width=140,bool multi=false){
        return new TextBox{Template=textTemplate,Text=text,Width=width,Padding=Pad(9,6),Margin=Pad(4,3),Background=surface,BorderBrush=edge,Foreground=ink,CaretBrush=primary,
            AcceptsReturn=multi,TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,VerticalScrollBarVisibility=multi?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden,VerticalAlignment=VerticalAlignment.Center};
    }
    ComboBox Choices(IEnumerable<string> values,int current,Action<int> action,double width=155){
        var c=new ComboBox{Template=choiceTemplate,Background=surface,Foreground=ink,BorderBrush=edge,Width=width,Margin=Pad(4,3),Padding=Pad(9,6),VerticalAlignment=VerticalAlignment.Center};
        foreach(var v in values)c.Items.Add(T(v));
        c.SelectedIndex=current;
        c.SelectionChanged+=(s,e)=>{if(c.SelectedIndex>=0)action(c.SelectedIndex);};return c;
    }
    CheckBox Toggle(string name,bool value,Action<bool> change){
        var b=new CheckBox{Cursor=Cursors.Hand,Template=switchTemplate,BorderBrush=edge,Background=primary,Content=T(name),IsChecked=value,VerticalContentAlignment=VerticalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Foreground=ink,Margin=Pad(8,6)};
        b.Click+=(s,e)=>change(b.IsChecked==true);return b;
    }
    Expander Fold(string title,UIElement panel,bool opened=false){
        return new Expander{Header=LabelOf(T(title),16,ink,true),Content=panel,IsExpanded=opened,Foreground=primary,Padding=Pad(3,6)};
    }
    Window Dialog(string title,UIElement content,double w=510,double h=405){
        var win=new Window{Title=T(title),Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=w,Height=h,MinWidth=360,MinHeight=250,
            FontFamily=FontFamily,FontSize=14,Background=surface,Foreground=ink,Content=content,ShowInTaskbar=false};
        win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)win.Close();};
        return win;
    }
    DockPanel Frame(UIElement header,UIElement content){
        var p=new DockPanel();DockPanel.SetDock(header,Dock.Top);p.Children.Add(header);p.Children.Add(content);return p;
    }
    DockPanel Heading(string hint,params UIElement[] buttons){
        return Line(Row(LabelOf(T(titles[Array.IndexOf(ids,pageId)]),29,ink,true),Info(hint)),Row(buttons),10);
    }
    void Navigate(string id){
        if(!Discard())return;
        unsaved=false;pageId=id;epoch++;
        if(id!="stats"){
            ledger=null;trend=histogram=null;plotArea=heatArea=null;chartScroll=null;dailyPanel=null;histHost=null;
            if(detailWindow!=null)detailWindow.Close();
        }
        shell=new Grid();
        var nav=Stack();
        System.Windows.Media.Imaging.BitmapSource logo;
        using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(
            System.Reflection.Assembly.GetExecutingAssembly().Location))logo=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
        var brand=Row(new Image{Source=logo,Height=42,Width=42,Margin=Pad(10,0)},Stack(LabelOf("EIME",24,primary,true),LabelOf("Enoogo IME",11,sub)));
        brand.Margin=new Thickness(0,8,0,31);nav.Children.Add(brand);
        for(int i=0;i<ids.Length;i++){
            var route=ids[i];bool selected=id==route;
            if(i==4)nav.Children.Add(new Border{Background=edge,Height=1,Margin=Pad(14,14)});
            var btn=Tap(Row(Glyph(route,selected?primary:sub,18),LabelOf("  "+T(titles[i]),14,selected?primary:sub,selected)),()=>Navigate(route),selected?tint:null);
            btn.Height=48;btn.HorizontalContentAlignment=HorizontalAlignment.Left;nav.Children.Add(btn);
        }
        var foot=Stack(Btn("使用指南",()=>Process.Start("https://github.com/Enoogo/EIME#readme"),0,"help"),LabelOf("     EIME  "+Version+"   ·   x64",11,sub));
        var sidebar=new DockPanel{Background=Mix(surface,primary,.035),Width=205};
        DockPanel.SetDock(foot,Dock.Bottom);foot.Margin=Pad(10,18);sidebar.Children.Add(foot);
        nav.Margin=Pad(12,16);sidebar.Children.Add(nav);
        var layout=new DockPanel();DockPanel.SetDock(sidebar,Dock.Left);layout.Children.Add(sidebar);
        shell.Margin=new Thickness(27,18,22,8);layout.Children.Add(shell);
        Action fit=()=>{
            double factor=Math.Min(1,Math.Max(.70,ActualWidth/(english?1190:1080)));
            if(Math.Abs(layout.LayoutTransform.Value.M11-factor)>.001)layout.LayoutTransform=new ScaleTransform(factor,factor);
        };
        layout.SizeChanged+=(s,e)=>{if(e.WidthChanged&&layout.IsLoaded)fit();};
        fit();Content=layout;
        switch(id){
            case "home":Overview();break;
            case "dict":DictionaryPage();break;
            case "expert":case "options":Options(id=="expert");break;
            case "backup":BackupPage();break;
            case "storage":DiskPage();break;
            case "stats":Charts();break;
        }
    }
    void ShowPage(UIElement content){
        shell.Children.Clear();shell.Children.Add(content);
#if !PREVIEW
        if(SystemParameters.ClientAreaAnimation){
            shell.BeginAnimation(OpacityProperty,new DoubleAnimation(.5,1,TimeSpan.FromMilliseconds(155)));
            var shift=new TranslateTransform();shell.RenderTransform=shift;
            shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(8,0,TimeSpan.FromMilliseconds(185)){EasingFunction=new QuadraticEase()});
        }
#endif
    }
    void SaveAs(string name,string body){
        var dlg=new SaveFileDialog{FileName=name,Filter="EIME|*"+Path.GetExtension(name)};
        if(dlg.ShowDialog(this)==true)File.WriteAllText(dlg.FileName,body,new UTF8Encoding(name.EndsWith(".csv")));
    }
    string OpenText(string filter){
        var d=new OpenFileDialog{Filter=filter};
        if(d.ShowDialog(this)!=true)return null;
        if(new FileInfo(d.FileName).Length>16000000)throw new InvalidDataException("16 MB");
        return File.ReadAllText(d.FileName,new UTF8Encoding(false,true));
    }
    async void Overview(){
        int token=epoch;
        bool running=Process.GetProcessesByName("EimeServer").Any();
#if PREVIEW
        running=true;
#endif
        var numbers=new TextBlock[3];
        var metrics=new UIElement[3];
        for(int i=0;i<3;i++){
            var target=i==2?"dict":"stats";
            numbers[i]=LabelOf("…",31,ink,true);
            var stack=Stack(Row(Glyph(new[]{"edit","keyboard","dict"}[i],primary,17),LabelOf(T(new[]{"今日上屏","今日按键","我的词库"}[i]),14,sub)),
                Row(numbers[i],LabelOf(T(new[]{"字","次","条"}[i]),13,sub)));
            var b=Tap(stack,()=>Navigate(target),paper,20);b.Height=118;b.HorizontalContentAlignment=HorizontalAlignment.Left;
            metrics[i]=b;
        }
        Func<string,Button> tile=id=>{
            var b=Tap(Line(Row(Box(Glyph(id),soft,11),LabelOf(T(titles[Array.IndexOf(ids,id)]),16,ink,true)),Glyph("right",sub,13)),()=>Navigate(id),paper,17);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;return b;
        };
        var colors=Row();
        for(int i=0;i<accents.Length;i++){
            int index=i;
            var b=Tap(LabelOf(i==Mode("accent")?"✓":"",17,Brushes.White,true),()=>SetLook("accent",index),ColorOf(accents[i]),1);
            b.Width=b.Height=34;b.ToolTip=T(new[]{"松绿","靛蓝","紫藤","玫瑰","琥珀","橄榄"}[i]);colors.Children.Add(b);
        }
        var practice=Field("",double.NaN,true);practice.Height=84;
        var length=LabelOf("0",13,sub);practice.TextChanged+=(s,e)=>length.Text=new StringInfo(practice.Text).LengthInTextElements.ToString();
        var content=Stack(Columns(metrics),LabelOf(T("常用功能"),19,ink,true),Columns(tile("options"),tile("backup")),
            Box(Stack(Line(LabelOf(T("主题色"),16,ink,true),colors),
                Line(LabelOf(T("外观")),Choices(new[]{"跟随系统","浅色","深色"},Mode("mode"),v=>SetLook("mode",v),195)),
                Line(LabelOf(T("界面语言")),Choices(new[]{"跟随系统","English","简体中文"},Mode("language"),v=>SetLook("language",v),195)))),
            Box(Fold("试打区",Stack(practice,Line(Row(length,Info(L("切换到 EIME 后试打。离开本页清空内容，学习和计数仍然生效。","Practice with EIME. Leaving clears this field. Learning and counters still apply."))),Btn("清空",()=>practice.Clear()))))));
        ShowPage(Frame(Heading(L("管理输入方案、词库与本机统计。中文模式输入 ii 查看今日和累计统计，按 Esc 关闭。","Manage dictionaries, preferences and usage. Type ii in Chinese mode to see totals, Esc to close."),
            running?LabelOf("●  "+T("服务运行中"),13,primary,true):(UIElement)Btn("启动输入服务",()=>Process.Start(Path.Combine(home,"EimeServer.exe")),1),
            Btn("刷新",()=>Navigate("home"),0,"refresh")),Scroll(content)));
        var vals=await Task.Run(()=>{
            var today=Today();
            return new long[]{today.words,today.keys,dictFiles.Sum(f=>Lines(At(f)).Count(x=>x.Contains("\t")&&!x.StartsWith("#")))};
        });
        if(token==epoch)for(int i=0;i<3;i++)numbers[i].Text=vals[i].ToString("N0");
    }
}
}
