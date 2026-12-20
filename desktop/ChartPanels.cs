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
    void Heat(){
        heatArea.Children.Clear();
        var values=new long[7,24];long max=1;
        var days=new SortedDictionary<DateTime,long>();
        foreach(var p in ledger.minutes){
            var time=ParseDate(p.Key);
            if(time<since||time.Date>until)continue;
            int i=(int)time.DayOfWeek,h=time.Hour;
            long n=heatMetric==2?(p.Value[0]>0||p.Value[1]>0?1:0):p.Value[heatMetric];
            values[i,h]+=n;max=Math.Max(max,values[i,h]);
            var stamp=time.Date.AddHours(h);
            if(!days.ContainsKey(stamp))days[stamp]=0;days[stamp]+=n;
        }
        heatArea.Children.Add(Line(Row(LabelOf(T("一周输入节奏"),19,ink,true),Info(L("每格为所选范围内同一星期和小时的总量，不受隐藏阈值影响。","Each cell totals that weekday and hour over the chosen dates, before thresholds."))),
            Choices(new[]{"上屏字数","按键次数","活跃分钟"},heatMetric,v=>{heatMetric=v;Heat();})));
        var grid=new UniformGrid{Columns=25,Rows=8};grid.Children.Add(new Border());
        for(int hour=0;hour<24;hour++)grid.Children.Add(LabelOf(hour.ToString("00"),11,sub));
        for(int i=1;i<=7;i++){
            int k=i%7;grid.Children.Add(LabelOf(T(week[k]),12,sub));
            for(int j=0;j<24;j++){
                int h=j;
                var title=T(week[k])+"  "+h.ToString("00")+":00  ·  "+values[k,h].ToString("N0");
                var cell=Tap(new Border(),()=>{
                    var entries=Stack();
                    Window win=Dialog(title,Scroll(Box(entries)));
                    foreach(var day in days.Where(x=>(int)x.Key.DayOfWeek==k&&x.Key.Hour==h)){
                        DateTime d=day.Key.Date;
                        entries.Children.Add(Btn(d.ToString("yyyy-MM-dd",Inv)+"   ·   "+day.Value.ToString("N0"),()=>{
                            win.Close();since=until=d;chartOptions["view"]="minute";DrawCharts();
                        },1));
                    }
                    if(entries.Children.Count==0)entries.Children.Add(LabelOf(T("暂无记录")));
                    win.ShowDialog();
                },Mix(soft,primary,Math.Sqrt((double)values[k,h]/max)),1);
                cell.PreviewKeyDown+=(s,e)=>{
                    if(e.Key==Key.Left||e.Key==Key.Right||e.Key==Key.Up||e.Key==Key.Down){
                        int next=grid.Children.IndexOf(cell)+(e.Key==Key.Left?-1:e.Key==Key.Right?1:e.Key==Key.Up?-25:25);
                        if(next>=26&&next<grid.Children.Count&&next%25!=0)grid.Children[next].Focus();
                        e.Handled=true;
                    }
                };
                cell.Height=25;cell.Margin=new Thickness(2);cell.ToolTip=title;
                System.Windows.Automation.AutomationProperties.SetName(cell,title);grid.Children.Add(cell);
            }
        }
        heatArea.Children.Add(grid);
    }
    void HistogramDetails(Bins bins,int i,long size,int j){
        var list=new ListBox{Background=paper,Foreground=ink};
        var win=Dialog(T(j==0?"上屏字数":"按键次数")+"  "+(i*size)+" – "+((i+1)*size-1),Box(list));
        var items=bins.visible.Where(b=>b.Value(j)/size==i).ToList();
        list.ItemsSource=items.Select(b=>b.Caption(bins.minute)+"    ·    "+b.Value(j).ToString("N0")).ToArray();
        if(i==0&&bins.Count>bins.visible.Count)win.Title+="   + "+(bins.Count-bins.visible.Count)+" "+T("空时段");
        list.MouseDoubleClick+=(s,e)=>{if(list.SelectedIndex>=0){var b=items[list.SelectedIndex];win.Close();SelectPoint(b,bins.minute,false);}};
        win.ShowDialog();
    }
    Window detailWindow;
    async Task<string> DetailText(Bin b,bool minute,string action){
        var p=new Map{{"d1",b.start.ToString("yyyyMMdd",Inv)},{"d2",b.end.ToString("yyyyMMdd",Inv)},
            {"m1",minute?b.start.Hour*60+b.start.Minute:0},{"m2",minute?b.end.Hour*60+b.end.Minute:1439},{"action",action}};
        dynamic result=await Task.Run(()=>Detail(p));
        if(action=="open")return "";
        var text=new StringBuilder();
        foreach(dynamic group in result.days){
            text.AppendLine(ParseDate(group.day).ToString("yyyy-MM-dd",Inv));
            foreach(string line in group.legacy)text.AppendLine(line);
            foreach(string line in group.rows)text.AppendLine(action=="times"?line:line.Insert(2,":").Replace("\t","     "));
        }
        if(result.unreadable>0)text.AppendLine(L("当前 Windows 账户无法读取部分明细。","Some records cannot be read by this Windows account."));
        if(result.truncated)text.AppendLine(L("已截断，请缩小时间范围。","Truncated. Select a shorter time range."));
        return text.Length==0?T("暂无记录"):text.ToString();
    }
    async void SelectPoint(Bin b,bool minute,bool open){
        if(open){await DetailText(b,minute,"open");return;}
        if(detailWindow!=null)detailWindow.Close();
        var records=Field("",double.NaN,true);records.IsReadOnly=true;records.Height=235;
        var times=Field("",double.NaN,true);times.IsReadOnly=true;times.Height=160;
        var fold=Fold("毫秒时间戳",times);
        fold.Expanded+=async(s,e)=>{if(times.Text=="")times.Text=await DetailText(b,minute,"times");};
        var panel=Stack(LabelOf(b.Caption(minute),20,ink,true),Columns(Box(LabelOf(T("上屏字数")+"    "+b.words,16,PlotColor(0),true),soft),
            Box(LabelOf(T("按键次数")+"    "+b.keys,16,PlotColor(1),true),soft)),records,fold);
        detailWindow=Dialog("中文选词明细",Scroll(Box(panel)),585,570);
        detailWindow.Closed+=(s,e)=>detailWindow=null;
        #if PREVIEW
        detailWindow.Opacity=0;detailWindow.ShowActivated=false;
#endif
        detailWindow.Show();records.Text=await DetailText(b,minute,"keys");
    }
    Window ChartDialog(){
        var options=new Dictionary<string,string>(chartOptions);
        if(!options.ContainsKey("keylog_timestamp"))options["keylog_timestamp"]="true";
        options["details_open"]=dailyPanel.IsExpanded?"true":"false";
        Window win=null;
        var rows=Stack();
        var inputs=new Dictionary<string,TextBox>();
        Action draw=()=>{
            rows.Children.Clear();inputs.Clear();
            Func<string,string> get=k=>options.ContainsKey(k)?options[k]:"";
            Func<string,string,UIElement> check=(key,title)=>Toggle(title,get(key)=="true",v=>options[key]=v?"true":"false");
            Action<string,string> field=(key,label)=>{
                var box=Field(get(key),100);inputs[key]=box;
                rows.Children.Add(Line(LabelOf(T(label)),box,1));
            };
            rows.Children.Add(Line(LabelOf(T("默认视图")),Choices(new[]{"按天聚合","按分钟聚合"},get("view")=="minute"?1:0,i=>options["view"]=i==0?"day":"minute")));
            rows.Children.Add(Row(check("weekday","星期底色"),check("average","平均线"),check("details_open","每日明细数据")));
            rows.Children.Add(Row(check("unlimited","解除范围限制"),check("keylog_timestamp","记录编码增长时间")));
            foreach(var prefix in new[]{"day_","minute_"}){
                string p=prefix;
                rows.Children.Add(Line(LabelOf(T(p=="day_"?"按天聚合":"按分钟聚合"),17,primary,true),
                    Choices(new[]{"上屏字数","按键次数"},get(p+"metric")=="keys"?1:0,i=>options[p+"metric"]=i==0?"words":"keys")));
                field(p+"width","组距");field(p+"words","字数阈值");field(p+"keys","按键阈值");
            }
            field("histogram_width","频数分布组距");
            foreach(var k in new[]{"width","threshold","histogram"}){
                var key=k+"_step";var box=Field(get(key),85);inputs[key]=box;
                rows.Children.Add(Line(LabelOf(T(k=="width"?"组距步长":k=="threshold"?"阈值步长":"频数步长")),Row(box,check(k+"_auto","自适应"))));
            }
            rows.Children.Add(Line(LabelOf(T("纵轴顶端")),Choices(new[]{"下移一格","移到一半"},get("axis_top")=="half"?1:0,i=>options["axis_top"]=i==0?"step":"half")));
        };
        draw();
        var controls=Row(Btn("恢复默认",()=>{
            string timing=options["keylog_timestamp"];var original=chartOptions;
            ReadChartOptions(Read(Path.Combine(home,"defaults","settings.yaml")));options=chartOptions;chartOptions=original;options["keylog_timestamp"]=timing;draw();
        }),Btn("使用当前图表值",()=>{options=new Dictionary<string,string>(chartOptions);draw();},1),
        Btn("保存设置",async()=>{
            foreach(var input in inputs){
                int value;var key=input.Key;
                int min=key.EndsWith("_keys")||key.EndsWith("_words")?-1:key=="histogram_width"?0:1;
                if(!int.TryParse(input.Value.Text,out value)||value<min||value>(key=="day_width"?365:key=="minute_width"?1440:1000000000)){
                    MessageBox.Show(win,key+" ?");input.Value.Focus();return;
                }
                options[key]=value.ToString();
            }
            string source=Read(At("settings.yaml"));
            foreach(var p in options)source=Setting(source,p.Key,p.Value);
            win.Close();await SaveChanges(new Map{{"settings.yaml",source}},chartRevision);
            chartOptions=options;chartRevision=Revision(Snapshot());DrawCharts();
        },2));
        win=Dialog("图表设置",Frame(controls,Scroll(Box(rows))),650,Math.Min(830,SystemParameters.WorkArea.Height-55));
        return win;
    }
}
}
