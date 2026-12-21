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
    sealed class Summary { public long words,keys; }
    Summary Today() {
        // The overview never needs the full minute history or timestamp files.
        string day=StatisticalNow().ToString("yyyyMMdd",CultureInfo.InvariantCulture);
        long words=0,keys=0;
        foreach(string file in new[]{At("stats","history.tsv"),At("stats",day.Substring(0,6)+".counts")}) {
            foreach(string line in Lines(file)) {
                if(!line.StartsWith(day,StringComparison.Ordinal))continue;
                string[] fields=line.Split(' ');
                long w,k,r=0;
                if((fields.Length!=3 && fields.Length!=4) ||
                    !long.TryParse(fields[1],out w) || !long.TryParse(fields[2],out k) ||
                    (fields.Length==4 && !long.TryParse(fields[3],out r)))continue;
                words+=w;keys+=k-r;
            }
        }
        return new Summary{words=words,keys=keys};
    }
    Ledger ReadStats() {
        var days=new Series();
        var mins=new List<Sample>();
        var dir=At("stats");
        if(Directory.Exists(dir)) {
            foreach(var file in Directory.GetFiles(dir,"*.counts").Concat(new[]{At("stats","history.tsv"),At("stats","minutes.tsv")})) {
                foreach(var row in Lines(file)) {
                    string[] f=row.Split(' ');
                    long w,k,r=0;
                    DateTime date;
                    if(f.Length<3||f.Length>4||!DateTime.TryParseExact(f[0],f[0].Length==8?"yyyyMMdd":"yyyyMMddHHmm",
                        CultureInfo.InvariantCulture,DateTimeStyles.None,out date)||date.Year<1900||date.Year>=3000||
                        !long.TryParse(f[1],out w)||!long.TryParse(f[2],out k)||(f.Length==4&&!long.TryParse(f[3],out r)))continue;
                    if(f[0].Length==12) mins.Add(new Sample(date,w,k));
                    if(f.Length==4 || f[0].Length==8) Add(days,f[0].Substring(0,8),w,k-r);
                }
            }
        }
        mins.Sort((a,b)=>a.Time.CompareTo(b.Time));
        int n=0;
        for(int i=0;i<mins.Count;i++){
            var sample=mins[i];
            if(n>0&&mins[n-1].Time==sample.Time){
                var prev=mins[n-1];
                mins[n-1]=new Sample(sample.Time,prev.Words+sample.Words,prev.Keys+sample.Keys);
            }else mins[n++]=sample;
        }
        mins.RemoveRange(n,mins.Count-n);
        if(mins.Count<mins.Capacity/2)mins.TrimExcess();
        return new Ledger{days=days,minutes=mins};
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
    async Task<object> ReplaceLegacy(Dictionary<string,string> update) {
        using(StoreLock())
        using(var exclusive=new FileStream(At(".write.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)) {
            var before=update.ToDictionary(item=>item.Key,item=>Read(At("stats",item.Key)));
            Exception failure=null;
            try {
                foreach(var item in update) Atomic(At("stats",item.Key),item.Value);
                await Deploy();
            } catch(Exception e) {failure=e;}
            if(failure!=null) {
                foreach(var item in before) Atomic(At("stats",item.Key),item.Value);
                try {await Deploy();} catch {throw new Exception("已恢复旧统计快照，请手动重新部署。");}
                throw new Exception("旧统计导入失败，已撤销更改。"+failure.Message);
            }
        }
        return State();
    }
    async Task<object> ChooseLegacy() {
        string source;
        using(var pick=new FolderBrowserDialog{Description=english?"Choose a local Rime-input-count folder. Files will only be read.":"选择旧的 Rime-input-count 统计文件夹。仅从这个目录读取数据。",ShowNewFolderButton=false}) {
            if(pick.ShowDialog()!=System.Windows.Forms.DialogResult.OK) return null;
            source=pick.SelectedPath;
        }
        if(source.StartsWith(@"\\"))throw new Exception("请选择本地文件夹。");
        var d=new Series();var m=new Series();
        await Task.Run(()=>Legacy(source,d,m));
        if(d.Count==0) throw new Exception("没有找到有效日汇总或分钟记录。");
        if(MessageBox.Show(english?"Import "+d.Count+" days and "+m.Count+" minutes? This replaces the previous legacy snapshot and links the selected folder for reading details. EIME records are kept.":"将导入 "+d.Count+" 天、"+m.Count+" 个分钟点。\n这会替换上一次导入的统计快照，保留 EIME 自己的记录。\n同时关联所选文件夹，以便在图表中只读查看旧按键明细。继续吗？",
            T("导入 Rime-input-count"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=System.Windows.Forms.DialogResult.OK) return null;
        return await ReplaceLegacy(new Dictionary<string,string>{
            {"history.tsv",Serialize(d)},{"minutes.tsv",Serialize(m)},{"legacy.path",source}});

    }
}
}
