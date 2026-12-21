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
    struct Sample {
        public DateTime Time;
        public long Words,Keys;
        public Sample(DateTime time,long words,long keys){Time=time;Words=words;Keys=keys;}
    }
    sealed class Ledger {
        public SortedDictionary<string,long[]> days;
        public List<Sample> minutes;
        public IEnumerable<Sample> Samples(bool minute){
            return minute?(IEnumerable<Sample>)minutes:days.Select(kv=>new Sample(ParseDate(kv.Key),kv.Value[0],kv.Value[1]));
        }
    }
    struct Bin {
        public DateTime start,end;public long words,keys;
        public long Value(int i){return i==0?words:keys;}
        public string Caption(bool minute){
            string date=start.ToString(minute?"yyyy-MM-dd HH:mm":"yyyy-MM-dd",Inv);
            return date+(end==start?"":" – "+end.ToString(minute?"HH:mm":"yyyy-MM-dd",Inv));
        }
    }
    // Empty intervals can number in the millions. For a dense view derive
    // their dates by index and keep only intervals that have actual records.
    sealed class Bins {
        public DateTime first,last;
        public bool minute,dense,limited;
        public int width,perDay,Count;
        public List<Bin> visible=new List<Bin>();

        public int[] peak={0,0};
        public double[] mean={0,0};
        public Bin AtIndex(int index){
            var date=minute?first.AddDays(index/perDay):first.AddDays(index*width);
            if(!minute)return new Bin{start=date,end=date.AddDays(Math.Min(width-1,(last-date).Days))};
            int begin=(index%perDay)*width;
            return new Bin{start=date.AddMinutes(begin),end=date.AddMinutes(Math.Min(1439,begin+width-1))};
        }
        public Bin this[int index] {
            get{
                if(!dense)return visible[index];
                int low=0,high=visible.Count-1;
                while(low<=high){
                    int mid=low+(high-low)/2;int key=Index(visible[mid]);
                    if(key==index)return visible[mid];
                    if(key>index)high=mid-1;else low=mid+1;
                }
                return AtIndex(index);
            }
        }
        public int Index(Bin b){
            int days=(b.start.Date-first).Days;
            return minute?days*perDay+(b.start.Hour*60+b.start.Minute)/width:days/width;
        }
        public Bins(Ledger data,DateTime from,DateTime to,bool mins,int interval,bool unlock,int metric,int threshold){
            first=from;last=to;minute=mins;width=interval;dense=threshold<0;
            perDay=(1440+width-1)/width;
            if(mins&&!unlock&&(last-first).Days+1>14400/perDay){
                first=last.AddDays(1-14400/perDay);limited=true;
            }
            // Input is sorted. Reduce contiguous slots without a second index
            // or allocating a bin for each minute without activity.
            int previous=-1;
            Bin current=default(Bin);
            foreach(var sample in data.Samples(mins)){
                if(sample.Time<first)continue;
                if(sample.Time.Date>last)break;
                int index=Index(new Bin{start=sample.Time});
                if(previous!=index){
                    if(previous>=0&&(dense||current.Value(metric)>threshold))visible.Add(current);
                    current=AtIndex(index);previous=index;
                }
                current.words+=sample.Words;current.keys+=sample.Keys;
            }
            if(previous>=0&&(dense||current.Value(metric)>threshold))visible.Add(current);
            Count=dense?(mins?((last-first).Days+1)*perDay:(last-first).Days/width+1):visible.Count;
            for(int j=0;j<2;j++){
                long max=0;
                for(int k=0;k<visible.Count;k++){
                    var b=visible[k];long n=b.Value(j);
                    if(n>=max){peak[j]=dense?Index(b):k;max=n;}
                    mean[j]+=(double)n/Count;
                }
            }
        }
    }
    static DateTime ParseDate(string key){return DateTime.ParseExact(key,key.Length==8?"yyyyMMdd":"yyyyMMddHHmm",Inv);}
    static readonly string[] week={"周日","周一","周二","周三","周四","周五","周六"};
    static readonly string[] marks={"#9255BD","#CF4944","#E47C32","#D29C00","#34945A","#118C90","#457AD4"};
    Brush PlotColor(int i){return ColorOf(i==0?(dark?"#97BCFF":"#3E61B6"):(dark?"#FFB185":"#B9501B"));}
    sealed class Plot : FrameworkElement {
        Studio ui;
        public Bins series;
        public int offset,hover=-1;
        public ScrollBar slider;
        bool weekday,average,hist;
        long binSize;
        int[][] bars;
        double[] limits={0,0};
        public int Span {get{return Math.Max(1,(int)((ActualWidth-106)/12));}}
        int Items {get{return hist?bars[0].Length:Math.Min(Span,series.Count);}}
        double Gap {get{return Math.Max(1,(ActualWidth-106)/Math.Max(1,Items));}}
        int Locate(double x){return Math.Max(0,Math.Min(Items-1,(int)((x-53)/Gap)))+offset;}
        public Plot(Studio owner,Bins bins,bool showDays,bool showMean,int histogram=-1){
            ui=owner;series=bins;weekday=showDays;average=showMean;hist=histogram>=0;
            Height=hist?260:325;Cursor=Cursors.Hand;
            if(hist){
                long max=bins.visible.Select(b=>Math.Max(b.words,b.keys)).DefaultIfEmpty(0).Max();
                binSize=Math.Max(1,Math.Max(histogram,(long)Math.Ceiling((max+1.0)/(histogram==0?30:120))));
                int count=(int)(max/binSize)+1;
                bars=new[]{new int[count],new int[count]};
                for(int j=0;j<2;j++){
                    bars[j][0]=bins.Count-bins.visible.Count;
                    foreach(var b in bins.visible)bars[j][Math.Max(0,b.Value(j))/binSize]++;
                }
            }else{
                slider=new ScrollBar{Template=scrollTemplate,Orientation=Orientation.Horizontal,Height=24,SmallChange=1,Margin=Pad(45,0)};
                SizeChanged+=(s,e)=>{
                    bool last=slider.Value==slider.Maximum;
                    slider.Maximum=Math.Max(0,series.Count-Span);slider.ViewportSize=Span;slider.LargeChange=Span;
                    if(last)slider.Value=slider.Maximum;InvalidateVisual();
                };
                Loaded+=(s,e)=>slider.Value=slider.Maximum;
                slider.ValueChanged+=(s,e)=>{offset=(int)slider.Value;hover=-1;InvalidateVisual();};
            }
            MouseMove+=(s,e)=>{
                var p=e.GetPosition(this);
                int at=p.X<53||p.X>=ActualWidth-53||p.Y<20||p.Y>Height-38||series.Count==0?-1:Locate(p.X);
                if(at!=hover){hover=at;InvalidateVisual();}
            };
            MouseLeave+=(s,e)=>{hover=-1;InvalidateVisual();};
            MouseLeftButtonDown+=(s,e)=>{
                if(series.Count==0)return;
                var p=e.GetPosition(this);
                if(p.X<53||p.X>=ActualWidth-53){
                    int j=p.X<53?0:1;
                    double ratio=Math.Round((Height-38-p.Y)/(Height-60)*5)/5;
                    limits[j]=ratio<=0?0:ratio>=1?Top(j)*(ui.ChartValue("axis_top")=="half"?2:1.2):Math.Max(1,Top(j)*ratio);
                    cached=null;InvalidateVisual();return;
                }
                int i=Locate(p.X);
                if(hist)ui.HistogramDetails(series,i,binSize,p.Y<Height/2?0:1);
                else ui.SelectPoint(series[i],series.minute,e.ClickCount>1);
            };
        }
        double Top(int j){
            if(limits[j]>0)return limits[j];
            double max=hist?bars[j].Max():series[series.peak[j]].Value(j);
            double step=Math.Pow(10,Math.Floor(Math.Log10(Math.Max(1,max))))/2;
            return Math.Max(5,Math.Ceiling(max/step)*step);
        }
        void TextAt(DrawingContext dc,string text,double x,double y,Brush color,bool center=false,double size=11){
            var f=new FormattedText(text,Inv,FlowDirection.LeftToRight,new Typeface(ui.FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),size,color,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(f,new Point(x-(center?f.Width/2:0),y));
        }
        DrawingGroup cached;
        Size cachedSize;
        int cachedOffset;
        protected override void OnRender(DrawingContext dc){
            base.OnRender(dc);
            if(cached==null||RenderSize!=cachedSize||offset!=cachedOffset){
                cached=new DrawingGroup();
                using(var drawing=cached.Open())DrawBase(drawing);
                if(cached.CanFreeze)cached.Freeze();
                cachedSize=RenderSize;cachedOffset=offset;
            }
            dc.DrawDrawing(cached);
            if(hover<offset||hover>=offset+Items||series.Count==0||ActualWidth<130)return;
            double step=Gap,y=22,h=Height-60;
            DrawHover(dc,step,y,h);
        }
        void DrawBase(DrawingContext dc){
            dc.DrawRectangle(ui.paper,null,new Rect(RenderSize));
            if(series.Count==0||ActualWidth<130){TextAt(dc,ui.T("暂无记录"),ActualWidth/2,100,ui.sub,true,15);return;}
            double w=ActualWidth-106,h=Height-60,y=22;
            var step=Gap;var mid=y+h/2;
            var colors=marks.Select(c=>Mix(ui.paper,ColorOf(c),ui.dark?.22:.13)).ToArray();
            if(!hist&&weekday){
                int start=0;
                while(start<Items){
                    var date=series[offset+start].start.Date;int end=start+1;
                    while(end<Items&&series[offset+end].start.Date==date)end++;
                    var bg=colors[(int)date.DayOfWeek];
                    dc.DrawRectangle(bg,null,new Rect(53+start*step,y,(end-start)*step,h));
                    if(start>0){
                        var prev=colors[(int)series[offset+start-1].start.DayOfWeek];
                        double x=53+start*step,r=Math.Min(9,step*.48);
                        var fade=new LinearGradientBrush(prev.Color,bg.Color,0);
                        fade.GradientStops.Add(new GradientStop(Mix(prev,bg,.1).Color,.2));
                        fade.GradientStops.Add(new GradientStop(Mix(prev,bg,.9).Color,.8));
                        dc.DrawRectangle(fade,null,new Rect(x-r,y,2*r,h));
                    }
                    start=end;
                }
            }
            for(int k=0;k<= (hist?6:5);k++){
                double ypos=y+h*k/(hist?6:5);
                dc.DrawLine(new Pen(Mix(ui.paper,ui.ink,.12),1),new Point(53,ypos),new Point(53+w,ypos));
                for(int j=0;j<2;j++){
                    if(hist&&(j==0?k>3:k<3))continue;
                    TextAt(dc,(Top(j)*(hist?Math.Abs(3-k)/3.0:1-k/5.0)).ToString("0.#"),j==0?26:w+79,ypos-8,ui.PlotColor(j),true);
                }
            }
            for(int j=0;j<2;j++){
                var color=ui.PlotColor(j);
                TextAt(dc,ui.T(j==0?"字":"次"),j==0?18:w+73,0,color);
                double top=Top(j);
                dc.PushClip(new RectangleGeometry(new Rect(53,hist&&j==1?mid:y,w,hist?h/2:h)));
                var pen=new Pen(color,2.2);
                Point? prev=null;
                for(int i=0;i<Items;i++){
                    double x=53+(i+.5)*step;
                    if(hist){
                        if(bars[j][i]==0)continue;
                        double thickness=Math.Min(9,step*.8);
                        double length=Math.Max(thickness,h*.5*bars[j][i]/top);
                        double radius=RoundEnd(thickness,length);
                        dc.DrawRoundedRectangle(color,null,new Rect(x-thickness/2,mid-(j==0?length:0),thickness,length),radius,radius);
                    }else{
                        var b=series[offset+i];var pt=new Point(x,y+h-h*b.Value(j)/top);
                        if(prev.HasValue)dc.DrawLine(pen,prev.Value,pt);
                        dc.DrawEllipse(color,null,pt,3,3);prev=pt;
                    }
                }
                if(average&&!hist){
                    double line=y+h-h*series.mean[j]/top;
                    dc.DrawLine(new Pen(color,1.3){DashStyle=DashStyles.Dash},new Point(53,line),new Point(53+w,line));
                }
                dc.Pop();
                if(average&&!hist)TextAt(dc,"Ø "+series.mean[j].ToString("0.#"),j==0?58:w-2,1,color);
            }
            for(int i=0;i<Items;i+=Math.Max(1,(int)Math.Ceiling(86/step))){
                double x=53+(i+.5)*step;
                if(hist)TextAt(dc,(i*binSize).ToString(),x,y+h+6,ui.sub,true);
                else{
                    var date=series[offset+i].start;
                    TextAt(dc,date.ToString(series.minute?"HH:mm":"MM-dd",Inv),x,y+h+5,ui.sub,true);
                    if(series.minute)TextAt(dc,date.ToString("MM-dd",Inv),x,y+h+20,ui.sub,true);
                }
            }
        }
        void DrawHover(DrawingContext dc,double step,double y,double h){
            if(hover>=offset&&hover<offset+Items){
                double x=53+(hover-offset+.5)*step,left=Math.Max(0,Math.Min(x+10,ActualWidth-231));
                dc.DrawLine(new Pen(ui.sub,1),new Point(x,y),new Point(x,y+h));
                dc.DrawRoundedRectangle(ui.paper,new Pen(ui.edge,1),new Rect(left,32,227,70),14,14);
                TextAt(dc,hist?hover*binSize+" – "+((hover+1)*binSize-1):series[hover].Caption(series.minute),left+12,42,ui.ink,false,14);
                for(int j=0;j<2;j++)TextAt(dc,ui.T(j==0?"字":"次")+"  "+(hist?bars[j][hover]:series[hover].Value(j)).ToString("N0"),left+12+j*102,72,ui.PlotColor(j),false,14);
            }
        }
    }
    Dictionary<string,string> chartOptions;
    string ChartValue(string key){return chartOptions.ContainsKey(key)?chartOptions[key]:"";}
    int NumberOf(string key,int min,int max){
        int n;return int.TryParse(ChartValue(key),out n)?Math.Max(min,Math.Min(max,n)):min;
    }
    bool Flag(string key){return ChartValue(key)=="true";}
    void ReadChartOptions(string source){
        chartOptions=new Dictionary<string,string>{{"render_keys","true"}};
        foreach(Match m in Regex.Matches(source,@"(?m)^(\w+):\s*([^\s#]+)"))chartOptions[m.Groups[1].Value]=m.Groups[2].Value;
    }
    static DateTime Day(string key){return ParseDate(key.Substring(0,8));}
    Ledger ledger;
    DateTime since,until;
    int heatMetric;
    string chartRevision;
    Plot trend,histogram;
    StackPanel plotArea,heatArea;
    Expander dailyPanel;
    ScrollViewer chartScroll;
    async void Charts(){
        int token=epoch;ledger=null;ShowPage(LabelOf(T("正在扫描…")));
        var data=await Task.Run(()=>ReadStats());
        if(epoch!=token)return;
        ledger=data;chartRevision=Revision(Snapshot());ReadChartOptions(Read(At("settings.yaml")));
        SetRange();DrawCharts();
    }
    void SetRange(){
        var dates=new List<DateTime>();
        if(ledger.days.Count>0){dates.Add(Day(ledger.days.First().Key));dates.Add(Day(ledger.days.Last().Key));}
        if(ledger.minutes.Count>0){dates.Add(ledger.minutes[0].Time.Date);dates.Add(ledger.minutes[ledger.minutes.Count-1].Time.Date);}
        if(dates.Count==0)dates.Add(StatisticalNow().Date);
        since=dates.Min();until=dates.Max();
    }
    void Csv(bool minutes){
        var lines=ledger.Samples(minutes).Select(r=>r.Time.ToString(minutes?"yyyy-MM-dd HH:mm":"yyyy-MM-dd",Inv)+","+r.Words+","+r.Keys);
        SaveAs(minutes?"minutes.csv":"daily.csv",L("日期,上屏字数,按键次数","Date,Characters,Keys")+"\r\n"+string.Join("\r\n",lines));
    }
    void DrawCharts(){
        bool mins=ChartValue("view")=="minute";
        string prefix=mins?"minute_":"day_";
        string metric=ChartValue(prefix+"metric")=="keys"?"keys":"words";
        var dayData=ledger.days;long[] today;dayData.TryGetValue(StatisticalNow().ToString("yyyyMMdd",Inv),out today);
        var totals=new long[]{today==null?0:today[0],dayData.Count,dayData.Sum(p=>p.Value[0]),dayData.Sum(p=>p.Value[1]),ledger.minutes.Count};
        var cards=Columns(totals.Select((v,i)=>(UIElement)Box(Stack(Row(Glyph(new[]{"edit","backup","edit","keyboard","stats"}[i],primary,14),LabelOf(T(new[]{"今日上屏","记录天数","累计上屏","累计按键","分钟记录"}[i]),13,sub)),LabelOf(v.ToString("N0"),21,ink,true)),i==0?tint:soft,13)).ToArray());
        var from=Field(since.ToString("yyyy-MM-dd",Inv));var to=Field(until.ToString("yyyy-MM-dd",Inv));
        var dates=Row(LabelOf(T("图表日期")),DayPicker(from),LabelOf("–"),DayPicker(to),Btn("应用",()=>{
            DateTime? a=ReadDay(from),b=ReadDay(to);
            if(!a.HasValue||!b.HasValue||a>b||a.Value.Year<1900||b.Value.Year>2999)throw new ArgumentException(T("日期范围无效"));
            since=a.Value;until=b.Value;DrawCharts();
        },1),Btn("全部",()=>{SetRange();DrawCharts();}));
        int off=Offset();
        var zone=Row(LabelOf("UTC"+(off<0?"−":"+")+TimeSpan.FromMinutes(Math.Abs(off)).ToString(@"hh\:mm"),12,sub),Info(L("固定首次启用的 UTC 时差。旅行或夏令时不会重排历史记录，今日也按此时差计算。","The UTC offset at first use is kept across travel and daylight saving time, including today's totals.")));
        var legend=Row();
        if(Flag("weekday"))for(int i=1;i<=7;i++)legend.Children.Add(LabelOf("● "+T(week[i%7])+" ",12,dark?Mix(ColorOf(marks[i%7]),Brushes.White,.44):ColorOf(marks[i%7])));
        legend.HorizontalAlignment=HorizontalAlignment.Center;
        var tabs=Line(Row(Btn("按天聚合",()=>{chartOptions["view"]="day";DrawCharts();},mins?0:1),Btn("按分钟聚合",()=>{chartOptions["view"]="minute";DrawCharts();},mins?1:0),
            mins?Toggle("解除范围限制",Flag("unlimited"),v=>{chartOptions["unlimited"]=v?"true":"false";DrawCharts();}):null),
            Row(Toggle("平均线",Flag("average"),v=>{chartOptions["average"]=v?"true":"false";DrawCharts();}),Toggle("星期底色",Flag("weekday"),v=>{chartOptions["weekday"]=v?"true":"false";DrawCharts();})));
        var width=Field(NumberOf(prefix+"width",1,mins?1440:365).ToString(),63);
        var thr=Field(NumberOf(prefix+metric,-1,int.MaxValue).ToString(),74);
        var hist=Field(NumberOf("histogram_width",0,int.MaxValue).ToString(),75);
        Action render=()=>{
            int interval,threshold,band;
            if(!int.TryParse(width.Text,out interval)||interval<1||interval>(mins?1440:365)||!int.TryParse(thr.Text,out threshold)||threshold< -1||!int.TryParse(hist.Text,out band)||band<0)
                throw new ArgumentException(L("请检查组距与隐藏阈值。","Check group size and threshold."));
            chartOptions[prefix+"width"]=width.Text;chartOptions[prefix+metric]=thr.Text;chartOptions["histogram_width"]=hist.Text;
            var bins=new Bins(ledger,since,until,mins,interval,Flag("unlimited"),metric=="keys"?1:0,threshold);
            trend=new Plot(this,bins,Flag("weekday"),Flag("average"));
            histogram=new Plot(this,bins,false,false,band);
            var peaks=Row(LabelOf(bins.Count.ToString("N0")+" "+T("个点"),13,sub));
            if(bins.limited)peaks.Children.Add(LabelOf(" · "+bins.first.ToString("yyyy-MM-dd",Inv)+" →",12,primary,true));
            if(bins.Count>0)for(int i=0;i<2;i++){
                int j=i;var b=bins[bins.peak[i]];
                var btn=Tap(LabelOf("▲ "+b.Value(i).ToString("N0")+" "+T(i==0?"字":"次"),13,PlotColor(i),true),()=>{
                    trend.slider.Value=bins.peak[j]-trend.Span/2;trend.hover=bins.peak[j];trend.InvalidateVisual();
                },null,5);btn.ToolTip=b.Caption(mins);peaks.Children.Add(btn);
            }
            plotArea.Children.Clear();plotArea.Children.Add(peaks);plotArea.Children.Add(trend);plotArea.Children.Add(trend.slider);
        };
        Action redraw=()=>{render();if(histogram.Parent==null&&histHost!=null)histHost.Child=histogram;};
        foreach(var field in new[]{width,thr,hist}){
            string which=field==width?"width":field==thr?"threshold":"histogram";
            field.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)redraw();};
            field.PreviewMouseWheel+=(s,e)=>{
                int n;if(!field.IsKeyboardFocused||!int.TryParse(field.Text,out n))return;
                int step=NumberOf(which+"_step",1,999999);
                if(Flag(which+"_auto")){
                    step=Math.Max(1,(int)Math.Pow(10,Math.Floor(Math.Log10(Math.Max(1,n)))-1));
                    if(field==thr){
                        var vals=new Bins(ledger,since,until,mins,NumberOf(prefix+"width",1,mins?1440:365),Flag("unlimited"),0,-1).visible.Select(b=>b.Value(metric=="keys"?1:0)).Concat(new long[]{-1,0});
                        n=(int)(e.Delta>0?vals.Where(v=>v>n).DefaultIfEmpty(n).Min():vals.Where(v=>v<n).DefaultIfEmpty(n).Max());step=0;
                    }
                }
                field.Text=Math.Max(field==width?1:field==thr?-1:0,Math.Min(field==width?(mins?1440:365):int.MaxValue,n+Math.Sign(e.Delta)*step)).ToString();redraw();e.Handled=true;
            };
        }
        var tools=Line(Row(LabelOf(T("组距")),width,LabelOf(T(mins?"分钟":"天")),Btn("绘图",redraw,2,"stats")),
            Row(Choices(new[]{"上屏字数","按键次数"},metric=="keys"?1:0,i=>{chartOptions[prefix+"metric"]=i==1?"keys":"words";DrawCharts();},120),LabelOf(">"),thr,
            Info(L("只显示大于阈值的组。填 -1 显示零值。单击点看明细，点击坐标轴缩放，底端重置。","Show values above this threshold. Use -1 to keep zeroes. Click points for details. Click an axis to zoom or its bottom to reset."))));
        plotArea=Stack();histHost=new Border();redraw();
        heatArea=Stack();Heat();
        var daily=Stack();
        dailyPanel=Fold("每日明细数据",daily,Flag("details_open"));
        Action showDaily=()=>{if(daily.Children.Count==0)daily.Children.Add(Daily());};
        dailyPanel.Expanded+=(s,e)=>showDaily();
        if(dailyPanel.IsExpanded)showDaily();
        var review=Reviewing();
        var reviewRow=Box(Line(Row(Glyph("keyboard",primary,17),LabelOf(T(Read(At("counting.txt")).Trim()=="off"?"统计已暂停":review?"中文选词明细已开启":"中文选词明细已关闭"),13,sub),
            Info(L("单击折线点查看已记录的拼音与选词键，展开时间戳查看毫秒记录。","Click a point for recorded pinyin and selection keys. Expand timestamps for milliseconds."))),Btn(review?"停止记录":"开启选词明细",ReviewToggle,1),0),soft,5);
        chartScroll=Scroll(Stack(cards,reviewRow,Line(dates,zone),Box(Stack(tabs,tools,legend,plotArea)),
            Box(Stack(Line(LabelOf(T("频数分布"),19,ink,true),Row(LabelOf(T("组距")),hist,Btn("绘图",redraw,1),Info(L("填 0 自动分档。上方是字数，下方是按键。单击柱子查看时段。","Use zero for automatic bins. Characters above, keys below. Select a bar for intervals.")))),histHost)),
            Box(heatArea),Box(dailyPanel)));
        ShowPage(Frame(Heading(L("统计按落盘数据展示。刷新可查看最新记录。","Refresh to load the latest saved records."),Btn("刷新",async()=>{
            int token=epoch;var oldEnd=until;
            var next=await Task.Run(()=>ReadStats());if(epoch!=token)return;
            var previous=since;var max=ledger.days.Keys.LastOrDefault();
            ledger=next;SetRange();since=previous;if(max==null||Day(max)!=oldEnd)until=oldEnd;DrawCharts();
        },0,"refresh"),Btn("导出每日",()=>Csv(false)),Btn("导出分钟",()=>Csv(true)),Btn("图表设置",()=>ChartDialog().ShowDialog(),1,"options")),chartScroll));
    }
    Border histHost;
    ListView Daily(){
        var list=TableView(new[]{"日期","上屏字数","按键次数"},new[]{"Date","Words","Keys"},new[]{220,205,205});
        list.Height=400;
        list.ItemsSource=ledger.days.Reverse().Select(p=>new{Date=Day(p.Key).ToString("yyyy-MM-dd",Inv),Words=p.Value[0].ToString("N0"),Keys=p.Value[1].ToString("N0")}).ToList();
        return list;
    }
}
}
