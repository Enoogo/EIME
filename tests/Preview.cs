using System.Windows.Media.Imaging;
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
sealed partial class Studio {
    static async Task AwaitReady(Func<bool> ready){
        for(int i=0;i<300;i++){if(ready())return;await Task.Delay(60);}
        throw new TimeoutException("UI load");
    }
    async Task Shot(string name,Window owner=null,FrameworkElement element=null){
        var win=owner??this;
        if(owner!=null&&!win.IsVisible){
            win.Opacity=0;win.ShowActivated=false;win.Show();
        }
        await Task.Delay(250);
        var root=element??(FrameworkElement)win.Content;
        win.UpdateLayout();
        var target=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
        var layer=new DrawingVisual();
        using(var dc=layer.RenderOpen()){
            var rect=new Rect(0,0,root.ActualWidth,root.ActualHeight);
            dc.DrawRectangle(Background,null,rect);dc.DrawRectangle(new VisualBrush(root){Stretch=Stretch.Fill},null,rect);
        }
        target.Render(layer);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(target));
        string dir=Path.GetFullPath(Path.Combine(home,"..","..","Pictures"));
        Directory.CreateDirectory(dir);
        using(var s=File.Create(Path.Combine(dir,name+".png")))png.Save(s);
        Console.WriteLine("Screenshot "+name);
    }
    static IEnumerable<T> All<T>(DependencyObject parent) where T:DependencyObject{
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
            var child=VisualTreeHelper.GetChild(parent,i);
            if(child is T)yield return (T)child;
            foreach(var descendant in All<T>(child))yield return descendant;
        }
    }
    // README illustration. Highlight the new stroke over the preceding ones.
    FrameworkElement StrokeGuide(){
        string[] codes={"反引号","h","s","p","n","空格"};
        string[] names={"进入笔画","横","竖","撇","捺","选中首字"};
        string[] paths={"M16,36 L84,36","M50,13 L50,87","M49,37 Q37,63 13,77","M53,38 Q67,64 87,76"};
        var cells=new UniformGrid{Rows=1,Columns=6,Margin=new Thickness(16,14,16,18)};
        for(int i=0;i<codes.Length;i++){
            bool end=i==0||i==5;
            var key=LabelOf(codes[i],22,end?onPrimary:primary,true);
            key.HorizontalAlignment=HorizontalAlignment.Center;
            var cap=new Border{Child=key,Width=end?106:62,Height=44,CornerRadius=new CornerRadius(12),
                Background=end?primary:tint,HorizontalAlignment=HorizontalAlignment.Center};
            var grid=new Canvas{Width=100,Height=100,Margin=Pad(0,11),HorizontalAlignment=HorizontalAlignment.Center};
            if(end){
                var label=LabelOf(i==0?"笔画":"木",i==0?28:56,primary,true);
                label.TextAlignment=TextAlignment.Center;
                grid.Children.Add(new Border{Child=label,Width=100,Height=100,CornerRadius=new CornerRadius(14),Background=soft});
            }else{
                grid.Children.Add(new Border{Width=100,Height=100,CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),BorderBrush=edge});
                grid.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,50 H100 M50,0 V100"),Stroke=edge,StrokeDashArray=new DoubleCollection{4,4}});
                for(int k=0;k<i;k++)grid.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(paths[k]),StrokeThickness=6,
                    Stroke=k==i-1?ColorOf("#B34720"):ink,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
            }
            var name=LabelOf(names[i],18,sub,true);name.HorizontalAlignment=HorizontalAlignment.Center;
            cells.Children.Add(Stack(cap,grid,name));
        }
        var guide=new Border{Child=cells,Width=1000,Background=paper,CornerRadius=new CornerRadius(20)};
        System.Windows.Documents.TextElement.SetFontFamily(guide,FontFamily);
        guide.Measure(new Size(1000,300));guide.Arrange(new Rect(guide.DesiredSize));guide.UpdateLayout();
        return guide;
    }
    void CheckShapes(){
        var dates=CalendarCard(Field("2026-02-16"),()=>{});
        dates.Measure(new Size(460,620));dates.Arrange(new Rect(dates.DesiredSize));
        var days=All<ShapeButton>(dates).Where(b=>b.Content is TextBlock).ToArray();
        Require(days.Length==28&&days.All(b=>b.ActualHeight==40&&b.ActualWidth==40&&b.ShapeRadius==20),
            "Calendar selected, hover and normal states use circles");
        var cats=new[]{"All","A","B","C","D","Programs"};
        var buckets=new List<Bucket>{new Bucket{group="A",size=100000000},new Bucket{group="B",size=1},
            new Bucket{group="C",size=2},new Bucket{group="D",size=0}};
        var metric=(StackPanel)MetricsBar(buckets,cats,b=>b.size,0,i=>{});
        var track=(Grid)metric.Children[1];
        foreach(int width in new[]{420,760,1200}){
            metric.Measure(new Size(width,400));metric.Arrange(new Rect(0,0,width,300));
            Require(track.Children.Count==3&&track.Children.Cast<Border>().All(x=>x.ActualWidth>=x.ActualHeight&&
                x.CornerRadius.TopLeft==x.ActualHeight/2)&&((Border)track.Children[2]).ActualWidth==StorageDiameter,
                "Nonzero storage segments never narrower than diameter at "+width);
        }
        Require(Share(1,100000000)=="<0.1%"&&Share(0,100000000)=="0%","Storage labels keep the unrounded denominator");
    }
    async Task CheckInteraction(){
        CheckShapes();
        Require(Mode("accent")==5,"Olive default");
        appearance["accent"]=0;Require(Mode("accent")==0,"Keep explicit accent");
        appearance.Clear();
        ReadChartOptions("view: day\n");
        Require(Flag("render_keys"),"Default rendering on upgrade");
        ReadChartOptions(Setting("view: day\n","render_keys",false));
        Require(!Flag("render_keys")&&KeysStyle==DetailStyle.Raw,"Raw display setting survives a reload");
        int consumed;
        Require(KeyStrip.KeyLabel(" ",0,false,out consumed)=="空格"&&consumed==1&&
                KeyStrip.KeyLabel("ENTERBACK",0,false,out consumed)=="回车"&&consumed==5&&
                KeyStrip.KeyLabel("BACK",0,false,out consumed)=="退格"&&consumed==4&&
                KeyStrip.KeyLabel("CR",0,true,out consumed)=="Enter"&&
                KeyStrip.KeyLabel("1",0,false,out consumed)=="1"&&consumed==1&&
                KeyStrip.KeyLabel(".",0,false,out consumed)=="."&&
                KeyStrip.KeyLabel("F24",0,false,out consumed)=="F24","Space, Enter, older tokens, digits, punctuation and function keys");
        foreach(char digit in "0123456789"){
            string line="z"+digit+"p";
            Require(KeyStrip.KeyLabel(line,1,false,out consumed)==digit.ToString()&&consumed==1,"Independent digit keycap "+digit);
        }
        var p=Preferences();
        Require(!p.ContainsKey("strokeTab"),"No Tab shortcut in new preferences");
        p["strokeTab"]=false;
        p["pageSize"]=7;p["horizontal"]=true;p["right"]="commit_code";p["theme"]="azure";p["digit"]=true;
        p["n_l_bufen"]=true;p["margin_x"]=21;p["extra"]="{\"weasel\":{\"style/layout/margin_y\":17}}";
        var files=Config(p);
        string learn=Table(ParseList(Read(At(dictFiles[0])),false,true))+"春日来信\tchun ri lai xin\t20000\n";
        string fixedText=Table(ParseList(Read(At(dictFiles[1])),true,true))+"EIME 测试短语\teimetest\t10000\n";
        foreach(var x in DictionaryFiles(learn,fixedText))files[x.Key]=x.Value;
        await SaveChanges(files,Revision(Snapshot()));
        Require(!Preferences().ContainsKey("strokeTab")&&!Read(At("preferences.json")).Contains("strokeTab"),
            "Obsolete stroke shortcut is removed on save");
        var first=History()[0];DeleteBackup(first);Require(!History().Contains(first),"Delete single backup");
        string file=At("stats","utc-offset.txt");Atomic(file,"480");
        Require(Offset()==480&&Math.Abs((StatisticalNow()-DateTime.UtcNow).TotalMinutes-480)<.1,"Persistent time offset");
        var stats=(Ledger)ReadStats();
        var a=stats.minutes.First().Time.Date;var b=stats.minutes.Last().Time.Date;
        var range=new Bins(stats,a,b,true,1,false,0,-1);
        var all=new Bins(stats,a,b,true,1,true,0,-1);
        Require(range.limited&&range.Count==14400&&all.Count==60*1440&&all.visible.Count==stats.minutes.Count,"Bounded and full minute ranges");
        Require(all.visible.Sum(x=>x.words)==stats.minutes.Sum(x=>x.Words),"Full minute totals");
        string dir=Path.GetDirectoryName(profile);
        var target=Path.Combine(dir,"时刻 "+Guid.NewGuid().ToString("N").Substring(0,6));
        Maintenance(()=>MoveStore(At("stats"),target),false);
        Require(Managed(At("stats"))&&Same(Physical(At("stats")),target)&&Offset()==480,"Junction migration");
        Atomic(At("test.userdb","000003.ldb"),"sample learned data");
        Atomic(Path.Combine(local,"copies","sample.txt"),"extra");
        var source=Path.Combine(dir,"old-detail.zip");
        using(var z=System.IO.Compression.ZipFile.Open(source,System.IO.Compression.ZipArchiveMode.Create)){
            using(var output=new StreamWriter(z.CreateEntry("old/keylog/20241201.txt").Open(),Utf))
                output.Write("1012 sample-A\n1012 sample-B\n1013 sample-C\n");
            using(var output=new StreamWriter(z.CreateEntry("old/keylog_ts/20241201.txt").Open(),Utf))
                output.Write("101200123\n101200451\n101354888\n");
            using(var output=new StreamWriter(z.CreateEntry("unrelated/script.lua").Open(),Utf))
                output.Write("ignored");
        }
        var counts=RestoreDetails(source);
        Require(counts.SequenceEqual(new long[]{1,1,3,3})&&RestoreDetails(source).SequenceEqual(counts),"Legacy details stay local and reimport is idempotent");
        var protectedFile=At("stats","legacy-details",LegacyName("20241201",false));
        Require(!Utf.GetString(File.ReadAllBytes(protectedFile)).Contains("sample-A"),"Old text is protected");
        var request=new Map{{"d1","20241201"},{"d2","20241201"},{"m1",612},{"m2",612},{"action","keys"}};
        var detail=Detail(request);
        Require(detail.Rows.Count==1&&detail.Rows[0].Time=="10:12"&&detail.Rows[0].Body==" sample-A sample-B","One row per minute");
        var span=new Map(request);span["d1"]="20241130";
        Require(Detail(span).Rows.Single().Raw=="1012 sample-A sample-B","Raw multi-day detail keeps literal leading and interior spaces");
        request["action"]="times";
        Require(Detail(request).Rows.Single().Body=="10:12:00.123   10:12:00.451","Grouped millisecond precision");
        var today=stats.minutes.Last().Time;
        var sample=await ReadDetail(new Bin{start=today,end=today},true,"keys");
        Require(sample.Rows.Count==1&&sample.Rows[0].Body.Contains("nihao")&&sample.Rows[0].Body.Contains("shurufa")&&sample.Rows[0].Body.Contains("jintian"),"Native selections grouped per minute");
        string raw=sample.Rows[0].Raw;
        Require(raw.StartsWith(today.ToString("HHmm",Inv)+"nihao shurufa1jintian ")&&raw.EndsWith(" ")&&!raw.Contains("["),"Native minute: literal spaces and digits, no delimiters");
        Require(ReadStats().minutes.Count==stats.minutes.Count,"No duplicate counts from restored history");
        bool blocked=false;
        using(var busy=new FileStream(At(".write.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
            try{PrepareUpgrade();}catch(IOException){blocked=true;}
        }
        Require(blocked,"Abort upgrade when backup is locked");
        var auto=await Task.Run(()=>PrepareUpgrade());
        Require(File.Exists(auto),"Automatic pre-upgrade ZIP");
        await Task.Run(()=>MigrateProfile());
        Require(Offset()==480&&Detail(request).Rows.Count==1,"Upgrade checked in-place with moved data");
        var archive=Path.Combine(dir,"migration.zip");
        var originals=Roots().Where(x=>x.Key!="logs").SelectMany(r=>Tree(r.Value)).Where(f=>!f.Contains("\\build\\")&&!f.EndsWith("installation.yaml")&&!f.EndsWith("user.yaml")).ToDictionary(f=>f,HashFile);
        await Task.Run(()=>Transfer(archive,false));
        File.Delete(protectedFile);
        Atomic(At("test.userdb","000003.ldb"),"changed");
        Atomic(At("stats","new.counts"),"must be replaced");
        Atomic(file,"-480");
        var restore=await Task.Run(()=>Transfer(archive,true));
        Require(originals.All(x=>HashFile(x.Key)==x.Value)&&File.Exists(restore)&&!File.Exists(At("stats","new.counts")),"Byte-identical full restore with learned data and relocated history");
        request["action"]="keys";
        Require(Detail(request).Rows.Single().Body==" sample-A sample-B","Legacy records survived ZIP round trip");
        bool rejected=false;
        try{ResolveArchiveName("profile/../escape",Roots());}catch(InvalidDataException){rejected=true;}
        Require(rejected,"Traversal rejected");
        using(var zip=System.IO.Compression.ZipFile.Open(archive,System.IO.Compression.ZipArchiveMode.Update)){
            var item=zip.GetEntry("profile/stats/utc-offset.txt");
            using(var stream=item.Open())stream.WriteByte(48);
        }
        rejected=false;
        try{Transfer(archive,true);}catch(InvalidDataException){rejected=true;}
        Require(rejected&&Offset()==480,"Modified ZIP rejected before writing");
        // Archive tests use a disposable location. Return it to an ordinary directory.
        Directory.Delete(At("stats"));Directory.Move(target,At("stats"));File.Delete(At("stats",LocationMarker));
        Navigate("dict");UpdateLayout();
        var sidebar=((DockPanel)Content).Children[0];
        var items=All<ShapeButton>(sidebar).Where(button=>button.Height==56).ToArray();
        Require(items.Length==ids.Length&&items.All(button=>button.Margin.Top>=3&&button.Margin.Bottom>=3),
            "Sidebar leaves room for the focus ring on every entry");
        Require(All<ListView>(shell).First().Items.Count>30,"Continuous dictionary");
        Navigate("stats");await AwaitReady(()=>trend!=null);UpdateLayout();
        Require(trend.series.Count==60,"Day view");
        chartOptions["view"]="minute";chartOptions["unlimited"]="true";
        chartOptions["minute_words"]="-1";chartOptions["minute_width"]="1";
        DrawCharts();await Task.Delay(120);UpdateLayout();
        var buttons=All<ShapeButton>(shell).Where(btn=>!Equals(btn.Tag,"card")&&btn.IsVisible&&btn.ActualWidth>0).ToArray();
        Require(buttons.Length>=6&&buttons.All(btn=>Math.Abs(btn.ShapeRadius*2-Math.Min(btn.ActualWidth,btn.ActualHeight))<.001),
            "Round plot, date and chart settings buttons");
        var bar=trend.slider;
        var track=(Track)bar.Template.FindName("PART_Track",bar);
        Require(bar.Maximum>80000&&track.Thumb.ActualWidth>=39&&track.Thumb.ActualHeight>=20,"Usable thumb over 86,400 minutes");
        bar.Value=0;UpdateLayout();
        Require(trend.offset==0&&track.Thumb.TranslatePoint(new Point(),track).X<1,"Slider reaches first minute");
        bar.Value=bar.Maximum;UpdateLayout();
        Require(trend.offset+trend.Span==trend.series.Count&&
            Math.Abs(track.Thumb.TranslatePoint(new Point(),track).X+track.Thumb.ActualWidth-track.ActualWidth)<1,"Slider reaches last minute");
        var cfg=ChartDialog();cfg.Opacity=0;cfg.ShowActivated=false;cfg.Show();cfg.UpdateLayout();
        var opt=All<CheckBox>(cfg).Single(box=>box.Content.ToString()==L("渲染按键明细","Render key details"));
        Require(opt.IsChecked==true,"Render keys toggle defaults on");
        opt.IsChecked=false;opt.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var apply=All<ShapeButton>(cfg).Single(btn=>All<TextBlock>(btn).Any(t=>t.Text==T("保存设置")));
        apply.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        await AwaitReady(()=>!changing&&!cfg.IsVisible);
        ReadChartOptions(Read(At("settings.yaml")));
        Require(!Flag("render_keys")&&KeysStyle==DetailStyle.Raw&&Read(At("settings.yaml")).Contains("keylog_timestamp: true"),
            "Raw setting persisted without changing timestamp policy");
        var reread=await ReadDetail(new Bin{start=today,end=today},true,"keys");
        Require(reread.Rows.Single().Raw==raw,"Reread preserves original native minute");
    }
    async Task Preview(string[] args){
        try{
            if(args.Contains("/test-live")){
                string zip=Path.Combine(Path.GetDirectoryName(profile),"live.zip");
                await Task.Run(()=>Transfer(zip,false));
                using(var z=System.IO.Compression.ZipFile.OpenRead(zip)){
                    Require(z.Entries.Any(e=>e.FullName.Contains(".userdb/")&&e.Length>0),"Live LevelDB files archived");
                    Require(z.Entries.Any(e=>e.FullName.EndsWith(".times")),"Live timestamps archived");
                }
                await Task.Run(()=>Transfer(zip,true));
                Close();return;
            }
            if(args.Contains("/test-ui")){await CheckInteraction();Close();return;}
            appearance=new Map{{"language",2}};Palette();
            Navigate("home");await Shot("overview");await Shot("stroke",null,StrokeGuide());
            appearance["mode"]=2;appearance["language"]=1;appearance["accent"]=2;Palette();Navigate("home");await Shot("appearance");
            appearance=new Map{{"language",2}};Palette();Navigate("dict");await Shot("dictionary");
            var editor=Editor(new Entry{Word="春日来信",Code="chun ri lai xin",Weight=20000},false,e=>{});await Shot("editor",editor);editor.Close();
            foreach(string name in new[]{"options","expert","backup","storage"}){
                Navigate(name);
                if(name=="storage")await AwaitReady(()=>All<Expander>(shell).Any());
                await Shot(name);
                if(name=="options"){
                    All<ScrollViewer>(shell).First(v=>v.ScrollableHeight>0).ScrollToBottom();
                    var header=All<TextBlock>(shell).Single(t=>t.Text==T("快捷键"));
                    await Shot("shortcuts",null,(Border)((StackPanel)header.Parent).Parent);
                }
                if(name=="backup"){
                    All<Expander>(shell).First().IsExpanded=true;
                    await Shot("legacy");
                }
            }
            All<Expander>(shell).First().IsExpanded=true;await Shot("storage-files");
            Navigate("stats");await AwaitReady(()=>trend!=null);await Shot("stats");
            var cal=CalendarCard(Field(until.ToString("yyyy-MM-dd",Inv)),()=>{});
            cal.Measure(new Size(420,600));cal.Arrange(new Rect(cal.DesiredSize));cal.UpdateLayout();
            await Shot("calendar",null,cal);
            chartOptions["view"]="minute";chartOptions["minute_width"]="3";chartOptions["average"]="true";DrawCharts();await Task.Delay(160);UpdateLayout();
            int boundary=Enumerable.Range(1,trend.series.Count-1).Last(i=>trend.series[i].start.Date!=trend.series[i-1].start.Date);
            trend.slider.Value=Math.Max(0,boundary-trend.Span/2);await Shot("minute");
            // Show more than one reading in the same period in the guide.
            int point=Enumerable.Range(trend.offset,Math.Min(trend.Span,trend.series.Count-trend.offset))
                .OrderByDescending(i=>trend.series[i].words).First();
            trend.hover=point;trend.InvalidateVisual();await Shot("hover");
            var example=trend.series[trend.hover];
            var sampleFile=At("stats","legacy-details",LegacyName(example.start.ToString("yyyyMMdd",Inv),false));
            Directory.CreateDirectory(Path.GetDirectoryName(sampleFile));
            File.WriteAllBytes(sampleFile,EncodeLegacy(Utf.GetBytes(example.start.ToString("HHmm",Inv)+"nihao ,shi2.ENTER\n"),false));
            SelectPoint(example,true,false);var detail=detailWindow;
            await AwaitReady(()=>openRecords.Items.Count>0);
            await Shot("point",detail);
            openRecords.ItemTemplate=RowTemplate(DetailStyle.Raw);
            await Shot("point-raw",detail);
            openRecords.ItemTemplate=RowTemplate(DetailStyle.Keys);
            All<Expander>(detail).First().IsExpanded=true;await Shot("timing",detail);detail.Close();
            var cfg=ChartDialog();await Shot("chart-settings",cfg);cfg.Close();
            trend.hover=-1;trend.InvalidateVisual();chartScroll.ScrollToVerticalOffset(680);await Shot("histogram");
            chartScroll.ScrollToBottom();await Shot("rhythm");
            dailyPanel.IsExpanded=true;UpdateLayout();chartScroll.ScrollToBottom();await Shot("details");
            Close();
        }catch(Exception ex){Console.Error.WriteLine(ex);Environment.Exit(2);}
    }
}
}
