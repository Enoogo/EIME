using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Eime {
// A lightweight inline layout per visible minute. The original text stays on
// the row, including every space; there is no control or binding per key.
public sealed class KeyStrip : FrameworkElement {
    static readonly string[] Tokens={
        "SCRLOCK","ENTER","SHIFT","PRTSC","PAUSE","BACK","CAPS","CTRL","HOME","PGUP","PGDN","MENU",
        "ESC","TAB","ALT","WIN","DEL","INS","END","NUM","UNK","PRT","SCL","PAU","MNU",
        "FN","BS","CR","SH","CT","AL","WN","HM","ED","PU","PD","DL","IS"
    };
    static readonly Dictionary<string,string> Aliases=new Dictionary<string,string>{
        {"BS","BACK"},{"CR","ENTER"},{"SH","SHIFT"},{"CT","CTRL"},{"AL","ALT"},{"WN","WIN"},
        {"HM","HOME"},{"ED","END"},{"PU","PGUP"},{"PD","PGDN"},{"DL","DEL"},{"IS","INS"},
        {"PRT","PRTSC"},{"SCL","SCRLOCK"},{"PAU","PAUSE"},{"MNU","MENU"}
    };
    static readonly Dictionary<string,string> Names=new Dictionary<string,string>{
        {"BACK","退格"},{"ENTER","回车"},{"ESC","Esc"},{"TAB","Tab"},{"CAPS","Caps"},{"SHIFT","Shift"},
        {"CTRL","Ctrl"},{"ALT","Alt"},{"WIN","Win"},{"FN","Fn"},{"DEL","Del"},{"INS","Ins"},
        {"HOME","Home"},{"END","End"},{"PGUP","PgUp"},{"PGDN","PgDn"},{"NUM","Num"},
        {"PRTSC","PrtSc"},{"SCRLOCK","ScrLk"},{"PAUSE","Pause"},{"MENU","Menu"},{"UNK","?"}
    };
    internal static string KeyLabel(string raw,int at,bool english,out int consumed){
        char c=raw[at];
        consumed=1;
        if(c>='0'&&c<='9')return c.ToString();
        if(c==' ')return english?"Space":"空格";
        if(c=='\t')return "Tab";
        if(c>='A'&&c<='Z'){
            if(c=='F'&&at+1<raw.Length&&raw[at+1]>='1'&&raw[at+1]<='9'){
                consumed=2;
                if(at+2<raw.Length&&raw[at+2]>='0'&&raw[at+2]<='9'&&
                    ((raw[at+1]=='2'&&raw[at+2]<='4')||raw[at+1]=='1'))consumed++;
                return raw.Substring(at,consumed);
            }
            foreach(var token in Tokens){
                if(token[0]!=c||raw.Length-at<token.Length||
                    string.CompareOrdinal(raw,at,token,0,token.Length)!=0)continue;
                consumed=token.Length;
                string name;
                if(!Aliases.TryGetValue(token,out name))name=token;
                if(english&&name=="BACK")return "Backspace";
                if(english&&name=="ENTER")return "Enter";
                return Names[name];
            }
        }
        if((c>='!'&&c<='~'&&!char.IsLetterOrDigit(c))||"，。！？、；：‘’“”↑↓←→".IndexOf(c)>=0)
            return c.ToString();
        return null;
    }

    static readonly Typeface TextFont=new Typeface("Consolas, Microsoft YaHei UI");
    static readonly Typeface KeyFont=new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"),
        FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    DrawingGroup drawing;
    double available,used,height;
    public KeyStrip(){
        DataContextChanged+=(s,e)=>{drawing=null;InvalidateMeasure();InvalidateVisual();};
    }
    protected override Size MeasureOverride(Size constraint){
        var row=DataContext as Studio.MinuteDetail;
        if(row==null)return new Size();
        double width=double.IsInfinity(constraint.Width)?520:Math.Max(1,constraint.Width);
        if(drawing==null||Math.Abs(width-available)>.01){
            available=width;
            Compose(row,width);
        }
        return new Size(Math.Min(used,width),height);
    }
    void Compose(Studio.MinuteDetail row,double width){
        var text=(Brush)FindResource("Ink");
        var key=(Brush)FindResource("OnTonal");
        var fill=(Brush)FindResource("Tonal");
        var dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        string source=row.Body??"";
        var box=new DrawingGroup();
        double x=0,y=0;
        used=0;
        using(var dc=box.Open()){
            int start=0;
            while(start<source.Length){
                int consumed;
                string label=KeyLabel(source,start,row.English,out consumed);
                bool chip=label!=null;
                if(!chip){
                    // Keep runs of plain text together, but wrap long spellings.
                    int end=start+1,ignore;
                    int cap=Math.Max(1,(int)Math.Floor(width/9));
                    while(end<source.Length&&end-start<cap&&KeyLabel(source,end,row.English,out ignore)==null)end++;
                    if(end<source.Length&&char.IsHighSurrogate(source[end-1])&&char.IsLowSurrogate(source[end]))end++;
                    consumed=end-start;
                    label=source.Substring(start,consumed);
                }
                var glyphs=new FormattedText(label,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    chip?KeyFont:TextFont,chip?12:15,chip?key:text,dpi);
                double len=chip?Math.Max(21,Math.Ceiling(glyphs.Width)+12):glyphs.WidthIncludingTrailingWhitespace;
                double gap=chip&&x>0?3:0;
                if(x>0&&x+gap+len>width){x=0;y+=28;gap=0;}
                x+=gap;
                if(chip)dc.DrawRoundedRectangle(fill,null,new Rect(x,y+3,len,22),6,6);
                dc.DrawText(glyphs,new Point(x+(len-glyphs.Width)/2,y+(28-glyphs.Height)/2));
                used=Math.Max(used,x+len);x+=len+(chip?2:0);
                start+=consumed;
            }
        }
        height=y+28;
        if(box.CanFreeze)box.Freeze();
        drawing=box;
    }
    protected override void OnRender(DrawingContext dc){
        if(drawing!=null)dc.DrawDrawing(drawing);
    }
}
}
