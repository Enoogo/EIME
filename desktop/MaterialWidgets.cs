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
    // Grid distributes the space left over after enforcing a full diameter
    // for each nonempty category. Labels always report the actual bytes.
    const double StorageDiameter=14;
    static string Share(long amount,long total){
        if(total<=0||amount<=0)return "0%";
        if(amount==total)return "100%";
        double percent=100.0*amount/total;
        if(percent<.1)return "<0.1%";
        if(percent>99.9)return ">99.9%";
        return percent.ToString("0.#",Inv)+"%";
    }
    Brush CategoryTone(int n){
        if(n==1)return primary;
        var c=ColorOf(new[]{"#506522","#506522","#006970","#78518E","#A34A26","#4E644C"}[n]);
        return dark?Mix(c,Brushes.White,.52):c;
    }
    UIElement MetricsBar(List<Bucket> groups,string[] categories,Func<Bucket,long> size,int selected,Action<int> select){
        var stack=Stack();
        var caption=LabelOf(L("个人数据占比","Personal storage breakdown"),14,sub,true);
        caption.Margin=new Thickness(3,16,3,5);
        stack.Children.Add(caption);
        var track=new Grid{Height=StorageDiameter,Margin=new Thickness(4,7,4,8)};
        var legend=new UniformGrid{Rows=1};
        long total=groups.Where(b=>b.group!=categories[5]).Sum(size);
        for(int i=1;i<5;i++){
            int index=i;
            var color=CategoryTone(i);
            long amount=groups.Where(b=>b.group==categories[i]).Sum(size);
            string name=T(categories[i]),value=SizeText(amount),share=Share(amount,total);
            if(amount>0){
                if(track.ColumnDefinitions.Count>0)track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(4)});
                track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(amount,GridUnitType.Star),MinWidth=StorageDiameter});
                var segment=new Border{Background=color,CornerRadius=new CornerRadius(StorageDiameter/2),MinWidth=StorageDiameter,Cursor=Cursors.Hand,
                    ToolTip=name+"    "+value+"    "+share,Opacity=selected==0||selected==i||selected==5?1:.45};
                segment.MouseLeftButtonUp+=(s,e)=>select(index);
                Grid.SetColumn(segment,track.ColumnDefinitions.Count-1);track.Children.Add(segment);
            }
            var marker=new System.Windows.Shapes.Ellipse{Fill=color,Width=10,Height=10,Margin=Pad(4,0)};
            var label=Stack(Row(marker,LabelOf(name,13,sub,true)),Row(LabelOf(value,16,ink,true),LabelOf(share,12,sub)));
            var button=Tap(label,()=>select(index),selected==i?tint:null,8);
            button.Tag="card";button.HorizontalContentAlignment=HorizontalAlignment.Left;
            legend.Children.Add(button);
        }
        if(total==0)track.Children.Add(new Border{CornerRadius=new CornerRadius(StorageDiameter/2),Background=soft});
        stack.Children.Add(track);stack.Children.Add(legend);
        return stack;
    }
    DateTime? ReadDay(TextBox field){
        DateTime date;
        return DateTime.TryParseExact(field.Text.Trim(),new[]{"yyyy-MM-dd","yyyy-M-d","yyyy/M/d","yyyyMMdd"},Inv,DateTimeStyles.None,out date)?(DateTime?)date:null;
    }
    UIElement DayPicker(TextBox field){
        field.Width=108;field.ToolTip="YYYY-MM-DD";
        var icon=Btn("",()=>CalendarPopup(field),0,"calendar");
        icon.ToolTip=L("选择日期","Pick date");
        field.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F4){CalendarPopup(field);e.Handled=true;}};
        return Row(field,icon);
    }
    void CalendarPopup(TextBox field){
        var popup=new Popup{PlacementTarget=field,Placement=PlacementMode.Bottom,AllowsTransparency=true,PopupAnimation=PopupAnimation.Fade,StaysOpen=false};
        popup.Child=CalendarCard(field,()=>popup.IsOpen=false);
        popup.IsOpen=true;
    }
    Border CalendarCard(TextBox field,Action close){
        var selected=ReadDay(field)??StatisticalNow().Date;
        if(selected.Year<1900||selected.Year>2999)selected=StatisticalNow().Date;
        DateTime cursor=new DateTime(selected.Year,selected.Month,1);
        var panel=Stack();
        var card=Box(panel,paper,18);card.CornerRadius=new CornerRadius(24);
        card.BorderBrush=edge;card.BorderThickness=new Thickness(1);
        Action render=null;
        render=()=>{
            panel.Children.Clear();
            var previous=Btn("",()=>{cursor=cursor.AddMonths(-1);render();},0,"left");
            var next=Btn("",()=>{cursor=cursor.AddMonths(1);render();},0,"right");
            previous.IsEnabled=cursor>new DateTime(1900,1,1);next.IsEnabled=cursor<new DateTime(2999,12,1);
            panel.Children.Add(Line(LabelOf(cursor.ToString(english?"MMMM yyyy":"yyyy 年 M 月",Inv),20,ink,true),Row(previous,next)));
            var grid=new UniformGrid{Columns=7};
            foreach(string day in new[]{"一","二","三","四","五","六","日"}){
                var name=LabelOf(english?T("周"+day):day,12,sub,true);name.HorizontalAlignment=HorizontalAlignment.Center;
                grid.Children.Add(name);
            }
            for(int k=0;k<((int)cursor.DayOfWeek+6)%7;k++)grid.Children.Add(new Border());
            var today=StatisticalNow().Date;
            for(int n=1;n<=DateTime.DaysInMonth(cursor.Year,cursor.Month);n++){
                var date=cursor.AddDays(n-1);bool current=date==selected;
                var day=Tap(LabelOf(n.ToString(),14,current?onPrimary:date==today?primary:ink,date==today||current),
                    ()=>{field.Text=date.ToString("yyyy-MM-dd",Inv);close();field.Focus();},
                    current?primary:date==today?tint:null,0);
                day.Width=day.Height=40;
                day.HorizontalAlignment=HorizontalAlignment.Center;
                day.VerticalAlignment=VerticalAlignment.Center;
                day.Margin=new Thickness(2);
                grid.Children.Add(day);
            }
            panel.Children.Add(grid);
            panel.Children.Add(Line(new Border(),Row(Btn(L("今天","Today"),()=>{field.Text=today.ToString("yyyy-MM-dd",Inv);close();}),Btn("取消",close))));
        };
        render();return card;
    }
}
}
