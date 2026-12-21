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
    // One hit-tested visual replaces 168 independently templated buttons.
    sealed class HeatMap : FrameworkElement {
        readonly Studio ui;
        readonly long[,] values=new long[7,24];
        readonly Brush[,] colors=new Brush[7,24];
        readonly int metric;
        int focus=-1;
        double CellWidth{get{return Math.Max(1,(ActualWidth-40)/24);}}
        public HeatMap(Studio owner){
            ui=owner;metric=ui.heatMetric;Height=238;Focusable=true;Cursor=Cursors.Hand;
            long max=1;
            foreach(var sample in ui.ledger.minutes){
                var date=sample.Time;
                if(date<ui.since||date.Date>ui.until)continue;
                long n=Amount(sample);
                int r=((int)date.DayOfWeek+6)%7;
                values[r,date.Hour]+=n;max=Math.Max(max,values[r,date.Hour]);
            }
            for(int r=0;r<7;r++)for(int h=0;h<24;h++)
                colors[r,h]=Mix(ui.soft,ui.primary,Math.Sqrt(Math.Max(0,(double)values[r,h]/max)));
            MouseMove+=(s,e)=>Highlight(AtPoint(e.GetPosition(this)));
            MouseLeave+=(s,e)=>{if(!IsKeyboardFocused)Highlight(-1);};
            MouseLeftButtonDown+=(s,e)=>{int i=AtPoint(e.GetPosition(this));if(i>=0){Highlight(i);Focus();Open();}};
            GotKeyboardFocus+=(s,e)=>{if(focus<0)Highlight(0);};
            LostKeyboardFocus+=(s,e)=>Highlight(-1);
            KeyDown+=(s,e)=>{
                int next=focus;
                switch(e.Key){
                    case Key.Left: if(focus%24!=0)--next;break;
                    case Key.Right: if(focus%24!=23)++next;break;
                    case Key.Up: next-=24;break;
                    case Key.Down: next+=24;break;
                    case Key.Space:case Key.Enter: Open();e.Handled=true;return;
                    default:return;
                }
                if(next>=0&&next<168)Highlight(next);
                e.Handled=true;
            };
        }
        long Amount(Sample p){return metric==2?(p.Words>0||p.Keys>0?1:0):metric==0?p.Words:p.Keys;}
        int AtPoint(Point p){
            if(p.X<40||p.Y<28||p.Y>=238||p.X>=ActualWidth)return -1;
            return (int)((p.Y-28)/30)*24+(int)((p.X-40)/CellWidth);
        }
        string Caption(int i){
            return ui.T(week[(i/24+1)%7])+"  "+(i%24).ToString("00")+":00  ·  "+values[i/24,i%24].ToString("N0");
        }
        void Highlight(int i){
            if(i==focus)return;
            focus=i;ToolTip=i<0?null:Caption(i);
            System.Windows.Automation.AutomationProperties.SetName(this,i<0?ui.T("一周输入节奏"):Caption(i));
            InvalidateVisual();
        }
        void Open(){
            if(focus<0)return;
            int col=focus%24,row=focus/24;
            var entries=ui.Stack();var win=ui.Dialog(Caption(focus),ui.Scroll(ui.Box(entries)));
            var data=ui.ledger.minutes.Where(p=>p.Time>=ui.since&&p.Time.Date<=ui.until&&
                p.Time.Hour==col&&((int)p.Time.DayOfWeek+6)%7==row).GroupBy(p=>p.Time.Date);
            foreach(var group in data){
                var date=group.Key;
                entries.Children.Add(ui.Btn(date.ToString("yyyy-MM-dd",Inv)+"   ·   "+group.Sum(p=>Amount(p)).ToString("N0"),()=>{
                    win.Close();ui.since=ui.until=date;ui.chartOptions["view"]="minute";ui.DrawCharts();
                },1));
            }
            if(entries.Children.Count==0)entries.Children.Add(ui.LabelOf(ui.T("暂无记录")));
            win.ShowDialog();
        }
        protected override void OnRender(DrawingContext dc){
            double w=CellWidth;
            var style=new Typeface(ui.FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
            Action<string,double,double> label=(s,x,y)=>{
                var text=new FormattedText(s,Inv,FlowDirection.LeftToRight,style,12,ui.sub,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(text,new Point(x-text.Width/2,y-text.Height/2));
            };
            for(int i=0;i<24;i++)label(i.ToString("00"),40+(i+.5)*w,14);
            for(int r=0;r<7;r++){
                label(ui.T(week[(r+1)%7]),16,43+30*r);
                for(int h=0;h<24;h++){
                    var rect=new Rect(42+h*w,30+30*r,Math.Max(1,w-4),26);
                    dc.DrawRoundedRectangle(colors[r,h],focus==r*24+h?new Pen(ui.ink,2):null,rect,7,7);
                }
            }
        }
    }
    void Heat(){
        heatArea.Children.Clear();
        heatArea.Children.Add(Line(Row(LabelOf(T("一周输入节奏"),19,ink,true),Info(L("每格为所选范围内同一星期和小时的总量，不受隐藏阈值影响。","Each cell totals that weekday and hour over the chosen dates, before thresholds."))),
            Choices(new[]{"上屏字数","按键次数","活跃分钟"},heatMetric,v=>{heatMetric=v;Heat();})));
        heatArea.Children.Add(new HeatMap(this));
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
    async Task<DetailPage> ReadDetail(Bin b,bool minute,string action){
        var p=new Map{{"d1",b.start.ToString("yyyyMMdd",Inv)},{"d2",b.end.ToString("yyyyMMdd",Inv)},
            {"m1",minute?b.start.Hour*60+b.start.Minute:0},{"m2",minute?b.end.Hour*60+b.end.Minute:1439},{"action",action}};
        return await Task.Run(()=>Detail(p));
    }
    enum DetailStyle { Keys, Raw, Times }
    static readonly Dictionary<DetailStyle,DataTemplate> rowTemplates=new Dictionary<DetailStyle,DataTemplate>();
    static DataTemplate RowTemplate(DetailStyle style){
        DataTemplate template;
        if(rowTemplates.TryGetValue(style,out template))return template;
        string body=style==DetailStyle.Keys?
            @"<ui:KeyStrip AutomationProperties.Name='{Binding Body}'/>":
            @"<TextBlock Text='{Binding Body}' TextWrapping='Wrap' LineHeight='26' FontSize='14'/>";
        string content=style==DetailStyle.Raw?
            @"<TextBlock Text='{Binding Raw}' TextWrapping='Wrap' xml:space='preserve' FontFamily='Consolas, Microsoft YaHei UI' FontSize='15' LineHeight='23'/>":
            @"<DockPanel>
                <Border Background='{DynamicResource Tonal}' VerticalAlignment='Top' Padding='9,3' CornerRadius='8' Margin='0,0,12,0'>
                  <TextBlock Text='{Binding Time}' Foreground='{DynamicResource OnTonal}' FontWeight='SemiBold' FontSize='13'/>
                </Border>"+body+"</DockPanel>";
        string markup=@"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
          xmlns:ui='clr-namespace:Eime;assembly="+typeof(Studio).Assembly.GetName().Name+@"'>
          <StackPanel Margin='8,4'>
            <TextBlock Text='{Binding Day}' FontSize='13' FontWeight='SemiBold' Foreground='{DynamicResource Primary}' Margin='0,3,0,9'>
              <TextBlock.Style><Style TargetType='TextBlock'><Style.Triggers><DataTrigger Binding='{Binding Day}' Value=''><Setter Property='Visibility' Value='Collapsed'/></DataTrigger></Style.Triggers></Style></TextBlock.Style>
            </TextBlock>"+content+"</StackPanel></DataTemplate>";
        template=(DataTemplate)System.Windows.Markup.XamlReader.Parse(markup);
        rowTemplates[style]=template;
        return template;
    }
    ListBox openRecords;
    DetailStyle KeysStyle{get{return Flag("render_keys")?DetailStyle.Keys:DetailStyle.Raw;}}
    ListBox Timeline(double height,DetailStyle styleId){
        var list=new ListBox{ItemTemplate=RowTemplate(styleId),Height=height,Background=paper,Foreground=ink,BorderThickness=new Thickness(0)};
        var style=new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
        list.ItemContainerStyle=style;
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(list,ScrollUnit.Pixel);
        return list;
    }
    void FillTimeline(ListBox list,DetailPage data){
        if(data.Unreadable>0)data.Rows.Add(new MinuteDetail{Body=L("当前账户无法读取部分记录。","Some records are unavailable to this Windows account."),Time="!"});
        if(data.Truncated)data.Rows.Add(new MinuteDetail{Body=L("记录较多，请缩小时间范围。","Narrow the time range for more details."),Time="…"});
        if(data.Rows.Count==0)data.Rows.Add(new MinuteDetail{Body=T("暂无记录"),Time="—"});
        list.ItemsSource=data.Rows;
    }
    async void SelectPoint(Bin b,bool minute,bool open){
        if(open){await ReadDetail(b,minute,"open");return;}
        if(detailWindow!=null)detailWindow.Close();
        var records=Timeline(215,KeysStyle);var times=Timeline(185,DetailStyle.Times);
        openRecords=records;
        var fold=Fold("毫秒时间戳",times);
        bool loading=false;
        fold.Expanded+=async(s,e)=>{
            if(loading)return;loading=true;
            try{
                var data=await ReadDetail(b,minute,"times");
                if(openRecords==records)FillTimeline(times,data);
            }
            catch{loading=false;throw;}
        };
        var panel=Stack(LabelOf(b.Caption(minute),21,ink,true),Columns(Box(LabelOf(T("上屏字数")+"    "+b.words,16,PlotColor(0),true),soft),
            Box(LabelOf(T("按键次数")+"    "+b.keys,16,PlotColor(1),true),soft)),records,new Border{Height=1,Background=edge,Margin=Pad(6,8)},fold);
        var win=Dialog("中文选词明细",Scroll(Box(panel)),650,525);detailWindow=win;
        fold.Expanded+=(s,e)=>win.Height=Math.Min(SystemParameters.WorkArea.Height-30,730);
        fold.Collapsed+=(s,e)=>win.Height=525;
        win.Closed+=(s,e)=>{
            // A closed WPF window can survive a dispatcher turn. Drop its
            // collection views immediately when switching between points.
            bool large=records.Items.Count>2048||times.Items.Count>2048;
            records.ItemsSource=null;times.ItemsSource=null;
            if(large)Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                new Action(()=>GC.Collect(GC.MaxGeneration,GCCollectionMode.Optimized,false)));
            if(detailWindow==win){detailWindow=null;openRecords=null;}
        };
#if PREVIEW
        win.Opacity=0;win.ShowActivated=false;
#endif
        win.Show();var detail=await ReadDetail(b,minute,"keys");
        if(detailWindow==win)FillTimeline(records,detail);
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
            rows.Children.Add(Row(check("render_keys",L("渲染按键明细","Render key details")),
                Info(L("显示已记录的数字、空格、回车、标点和功能键。关闭后按原样显示四位时间与连续按键，保留空格和数字。只影响显示。","Highlight recorded digits, spaces, Enter, punctuation and function keys. Turn off to see HHMM followed by the unmodified key sequence. Display only."))));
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
            chartOptions=options;chartRevision=Revision(Snapshot());
            if(openRecords!=null)openRecords.ItemTemplate=RowTemplate(KeysStyle);
            DrawCharts();
        },2));
        win=Dialog("图表设置",Frame(controls,Scroll(Box(rows))),650,Math.Min(830,SystemParameters.WorkArea.Height-55));
        return win;
    }
}
}
