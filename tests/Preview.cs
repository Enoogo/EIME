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
    async Task Shot(string name,Window owner=null){
        var win=owner??this;
        if(owner!=null&&!win.IsVisible){
            win.Opacity=0;win.ShowActivated=false;win.Show();
        }
        await Task.Delay(250);
        var root=(FrameworkElement)win.Content;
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
    async Task CheckInteraction(){
        var p=Preferences();
        p["pageSize"]=7;p["horizontal"]=true;p["right"]="commit_code";p["theme"]="azure";p["digit"]=true;
        p["n_l_bufen"]=true;p["margin_x"]=21;p["extra"]="{\"weasel\":{\"style/layout/margin_y\":17}}";
        var files=Config(p);
        string learn=Table(ParseList(Read(At(dictFiles[0])),false,true))+"春日来信\tchun ri lai xin\t20000\n";
        string fixedText=Table(ParseList(Read(At(dictFiles[1])),true,true))+"EIME 测试短语\teimetest\t10000\n";
        foreach(var x in DictionaryFiles(learn,fixedText))files[x.Key]=x.Value;
        await SaveChanges(files,Revision(Snapshot()));
        var first=History()[0];DeleteBackup(first);Require(!History().Contains(first),"Delete single backup");
        string file=At("stats","utc-offset.txt");Atomic(file,"480");
        Require(Offset()==480&&Math.Abs((StatisticalNow()-DateTime.UtcNow).TotalMinutes-480)<.1,"Persistent time offset");
        var stats=(Ledger)ReadStats();
        var a=Day(stats.minutes.First().Key);var b=Day(stats.minutes.Last().Key);
        var range=new Bins(stats,a,b,true,1,false,0,-1);
        var all=new Bins(stats,a,b,true,1,true,0,-1);
        Require(range.limited&&range.Count==14400&&all.Count==60*1440&&all.visible.Count==stats.minutes.Count,"Bounded and full minute ranges");
        Require(all.visible.Sum(x=>x.words)==stats.minutes.Values.Sum(x=>x[0]),"Full minute totals");
        string dir=Path.GetDirectoryName(profile);
        var target=Path.Combine(dir,"时刻 "+Guid.NewGuid().ToString("N").Substring(0,6));
        Maintenance(()=>MoveStore(At("stats"),target),false);
        Require(Managed(At("stats"))&&Same(Physical(At("stats")),target)&&Offset()==480,"Junction migration");
        Atomic(At("test.userdb","000003.ldb"),"sample learned data");
        Atomic(Path.Combine(local,"copies","sample.txt"),"extra");
        var archive=Path.Combine(dir,"migration.zip");
        var originals=Roots().Where(x=>x.Key!="logs").SelectMany(r=>Tree(r.Value)).Where(f=>!f.Contains("\\build\\")&&!f.EndsWith("installation.yaml")&&!f.EndsWith("user.yaml")).ToDictionary(f=>f,HashFile);
        await Task.Run(()=>Transfer(archive,false));
        Atomic(At("test.userdb","000003.ldb"),"changed");
        Atomic(At("stats","new.counts"),"must be replaced");
        Atomic(file,"-480");
        var restore=await Task.Run(()=>Transfer(archive,true));
        Require(originals.All(x=>HashFile(x.Key)==x.Value)&&File.Exists(restore)&&!File.Exists(At("stats","new.counts")),"Byte-identical full restore with learned data and relocated history");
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
        Require(All<ListView>(shell).First().Items.Count>30,"Continuous dictionary");
        Navigate("stats");await AwaitReady(()=>trend!=null);UpdateLayout();
        Require(trend.series.Count==60,"Day view");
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
            Navigate("home");await Shot("overview");
            appearance["mode"]=2;appearance["language"]=1;appearance["accent"]=2;Palette();Navigate("home");await Shot("appearance");
            appearance=new Map{{"language",2}};Palette();Navigate("dict");await Shot("dictionary");
            var editor=Editor(new Entry{Word="春日来信",Code="chun ri lai xin",Weight=20000},false,e=>{});await Shot("editor",editor);editor.Close();
            foreach(string name in new[]{"options","expert","backup","storage"}){Navigate(name);if(name=="storage")await AwaitReady(()=>All<Expander>(shell).Any());await Shot(name);}
            All<Expander>(shell).First().IsExpanded=true;await Shot("storage-files");
            Navigate("stats");await AwaitReady(()=>trend!=null);await Shot("stats");
            chartOptions["view"]="minute";chartOptions["minute_width"]="3";chartOptions["average"]="true";DrawCharts();trend.slider.Value=Math.Max(0,trend.slider.Maximum-35);await Shot("minute");
            trend.hover=trend.offset+3;trend.InvalidateVisual();await Shot("hover");
            SelectPoint(trend.series[trend.hover],true,false);var detail=detailWindow;detail.Height=700;await Shot("point",detail);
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
