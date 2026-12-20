using System;
using System.IO;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Eime {
using Map=Dictionary<string,object>;
using Series=SortedDictionary<string,long[]>;
sealed partial class Studio {
    static IEnumerable<string> Lines(string path) {
        if(!File.Exists(path)) yield break;
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using(var reader=new StreamReader(stream,Utf)) {
            string s;
            while((s=reader.ReadLine())!=null) yield return s;
        }
    }
    static void Add(Series series,string date,long w,long k) {
        if(!series.ContainsKey(date)) series[date]=new long[2];
        series[date][0]+=w;series[date][1]+=k;
    }
    static bool ValidDate(string s) {
        DateTime d;
        return DateTime.TryParseExact(s,s.Length==8?"yyyyMMdd":"yyyyMMddHHmm",CultureInfo.InvariantCulture,
            DateTimeStyles.None,out d) && d.Year>=1900 && d.Year<3000;
    }
    static object[][] Rows(Series s) {
        return s.Select(p=>new object[]{p.Key,p.Value[0],p.Value[1]}).ToArray();
    }
    object ReadStats() {
        var days=new Series();
        var mins=new Series();
        var dir=At("stats");
        if(Directory.Exists(dir)) {
            foreach(var file in Directory.GetFiles(dir,"*.counts").Concat(new[]{At("stats","history.tsv"),At("stats","minutes.tsv")})) {
                foreach(var row in Lines(file)) {
                    string[] f=row.Split(' ');
                    long w,k,r=0;
                    if(f.Length<3 || !ValidDate(f[0]) || !long.TryParse(f[1],out w) ||
                       !long.TryParse(f[2],out k) || (f.Length==4 && !long.TryParse(f[3],out r))) continue;
                    if(f[0].Length==12) Add(mins,f[0],w,k);
                    if(f.Length==4 || f[0].Length==8) Add(days,f[0].Substring(0,8),w,k-r);
                }
            }
        }
        return new{days=Rows(days),minutes=Rows(mins),settings=Read(At("settings.yaml")),today=DateTime.Now.ToString("yyyyMMdd")};
    }
    static string Serialize(Series data) {
        var b=new StringBuilder();
        foreach(var p in data) b.AppendLine(p.Key+" "+p.Value[0]+" "+p.Value[1]);
        return b.ToString();
    }
    static readonly Regex DayRow=new Regex(@"^day=(\d{8})\s+day_words=(-?\d{1,12})\s+day_keys=(-?\d{1,12})$");
    static readonly Regex MinuteRow=new Regex(@"^e=(\d{12})\s+w=(-?\d{1,12})\s+k=(-?\d{1,12})$");
    static void Legacy(string source,Series days,Series mins) {
        foreach(var line in Lines(Path.Combine(source,"input_count.txt"))) {
            Match m=DayRow.Match(line.Trim());
            if(m.Success && ValidDate(m.Groups[1].Value)) days[m.Groups[1].Value]=new long[]{long.Parse(m.Groups[2].Value),long.Parse(m.Groups[3].Value)};
        }
        var files=new List<string>();
        var dir=Path.Combine(source,"input_count_raw");
        if(Directory.Exists(dir)) files.AddRange(Directory.GetFiles(dir,"??????.txt"));
        files.Add(Path.Combine(source,"input_count_raw.txt"));
        files.Add(Path.Combine(source,"input_count_raw.tmp"));
        foreach(string f in files)
            foreach(string line in Lines(f)) {
                Match m=MinuteRow.Match(line.Trim());
                if(!m.Success || !ValidDate(m.Groups[1].Value)) continue;
                Add(mins,m.Groups[1].Value,long.Parse(m.Groups[2].Value),long.Parse(m.Groups[3].Value));
            }
        var fallback=new Series();
        foreach(var p in mins) Add(fallback,p.Key.Substring(0,8),p.Value[0],p.Value[1]);
        foreach(var p in fallback) if(!days.ContainsKey(p.Key)) days[p.Key]=p.Value;
    }
    async Task<object> ChooseLegacy() {
        string source;
        using(var pick=new FolderBrowserDialog{Description="选择旧的 Rime-input-count 统计文件夹。仅从这个目录读取数据。",ShowNewFolderButton=false}) {
            if(pick.ShowDialog(this)!=DialogResult.OK) return null;
            source=pick.SelectedPath;
        }
        if(source.StartsWith(@"\\"))throw new Exception("请选择本地文件夹。");
        var d=new Series();var m=new Series();
        await Task.Run(()=>Legacy(source,d,m));
        if(d.Count==0) throw new Exception("没有找到有效日汇总或分钟记录。");
        if(MessageBox.Show(this,"将导入 "+d.Count+" 天、"+m.Count+" 个分钟点。\n这会替换上一次导入的统计快照，保留 EIME 自己的记录。\n同时关联所选文件夹，以便在图表中只读查看旧按键明细。继续吗？",
            "导入旧统计",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK) return null;
        Atomic(At("stats","history.tsv"),Serialize(d));
        Atomic(At("stats","minutes.tsv"),Serialize(m));
        Atomic(At("stats","legacy.path"),source);
        await Deploy();
        return State();
    }
    object Detail(Map p) {
        DateTime first,last;
        if(!DateTime.TryParseExact(Get(p,"d1"),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out first) ||
           !DateTime.TryParseExact(Get(p,"d2"),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out last) ||
           last<first || last>first.AddDays(365)) throw new ArgumentException("日期范围无效");
        int m1=Convert.ToInt32(p["m1"]),m2=Convert.ToInt32(p["m2"]);
        bool open=Get(p,"action")=="open";
        string root=Read(At("stats","legacy.path")).Trim();
        var data=new List<object>();
        int length=0;
        var stamps=new Dictionary<string,StringBuilder>();
        string from=first.ToString("yyyyMMdd"),to=last.ToString("yyyyMMdd");
        for(var month=first.Date.AddDays(1-first.Day);month<=last;month=month.AddMonths(1)) {
            foreach(string row in Lines(At("stats",month.ToString("yyyyMM")+".times"))) {
                if(row.Length!=17 || row.Any(c=>c<'0'||c>'9')) continue;
                var day=row.Substring(0,8);
                if(String.CompareOrdinal(day,from)<0 || String.CompareOrdinal(day,to)>0)continue;
                int minute=int.Parse(row.Substring(8,2))*60+int.Parse(row.Substring(10,2));
                if(minute<m1 || minute>m2) continue;
                if(!stamps.ContainsKey(day)) stamps[day]=new StringBuilder("编码增长时间（不含内容）\r\n");
                stamps[day].Append(row.Substring(8,2)+":"+row.Substring(10,2)+":"+row.Substring(12,2)+"."+row.Substring(14,3)+"  ");
                length+=14;
                if(length>=1500000) break;
            }
        }
        for(var date=first;date<=last;date=date.AddDays(1)) {
            string day=date.ToString("yyyyMMdd");
            var b=new StringBuilder();
            if(root.Length>0 && !root.StartsWith(@"\\") && Path.IsPathRooted(root)) {
                bool found=false;
                foreach(var line in Lines(Path.Combine(root,"keylog",day+".txt"))) {
                    if(line.Length<4 || !Regex.IsMatch(line,@"^\d{4}")) continue;
                    int minute=int.Parse(line.Substring(0,2))*60+int.Parse(line.Substring(2,2));
                    if(minute>=m1 && minute<=m2) found=true;
                    if(!found || (!open && minute>m2))continue;
                    b.AppendLine(line);length+=line.Length;
                    if(length>=2000000){ b.AppendLine("已达到显示上限，请缩小时间范围。");break;}
                }
            }
            if(stamps.ContainsKey(day)) b.Append(stamps[day]);
            if(b.Length==0) continue;
            if(open) {
                string copy=Path.Combine(local,"copies","EIME-"+day+"-"+m1+".txt");
                Atomic(copy,b.ToString());
                Process.Start(new ProcessStartInfo(copy){UseShellExecute=true});
                return new{ok=true};
            }
            data.Add(new{day=day,text=b.ToString()});
            if(length>=2000000)break;
        }
        return new{ok=!open,total=data.Count,days=data,reason="no_keys"};
    }
}
}
