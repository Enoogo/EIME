using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace Eime {
using Map=Dictionary<string,object>;
sealed partial class Studio {
    bool Reviewing() {return Read(At("composition-review.txt")).Trim()=="enabled";}
    async Task<object> ReviewSetting(Map data) {
        bool value=Convert.ToBoolean(data["enabled"]);
        if(value==Reviewing())return State();
        if(value && MessageBox.Show(
            english?"EIME will save pinyin and selection keys when you use Space or a number to commit a Chinese candidate in the default schema. Pinyin can reveal personal content. Records are protected by your Windows account. You can stop or clear them at any time. Enable now?":"开启后，EIME 只在默认拼音方案用空格或数字选中纯中文候选时，保存该次的拼音编码和选词键。拼音可能透露私人内容。\n\n仅保存在本机，使用当前 Windows 账户保护。未上屏的内容、直接英文和上屏原文不会写入此明细。可随时关闭并单独清除记录。\n\n现在开启吗？",
            T("中文选词明细"),MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=System.Windows.Forms.DialogResult.Yes)return State();
        string file=At("composition-review.txt");
        string before=Read(file);
        Atomic(file,value?"enabled":"disabled");
        try {await Deploy();} catch {Atomic(file,before);throw;}
        return State();
    }
    object ClearReview() {
        if(Reviewing())throw new Exception("请先关闭中文选词明细。");
        if(MessageBox.Show(english?"Permanently clear EIME Chinese selection records? Counts, timestamps, dictionaries and legacy files will be kept.":"确定清除 EIME 保存的全部中文选词明细吗？此操作无法撤销。\n\n统计数字、时间戳、个人词库和原输入法的文件都会保留。",
             T("清除选词明细"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=System.Windows.Forms.DialogResult.Yes)return false;
        var dir=At("stats");
        if(Directory.Exists(dir))foreach(var path in Directory.GetFiles(dir,"*.pinyin"))
            if(Regex.IsMatch(Path.GetFileName(path),@"^\d{6}\.pinyin$"))File.Delete(path);
        return true;
    }
    static string ReviewLine(string encoded) {
        if(encoded.Length>48000)return "";
        try {
            var protectedBytes=Convert.FromBase64String(encoded);
            byte[] decoded=ProtectedData.Unprotect(protectedBytes,null,DataProtectionScope.CurrentUser);
            try {return Utf.GetString(decoded);} finally {Array.Clear(decoded,0,decoded.Length);}
        } catch(FormatException){return "";} catch(CryptographicException){return "";}
    }
    static string Clock(string s) {
        return s.Substring(0,2)+":"+s.Substring(2,2)+":"+s.Substring(4,2)+"."+s.Substring(6,3);
    }
    static bool InWindow(string hhmm,int start,int end) {
        if(hhmm.Length<4)return false;
        int h,m;
        if(!int.TryParse(hhmm.Substring(0,2),out h) || !int.TryParse(hhmm.Substring(2,2),out m) || h<0 || m<0 || h>=24 || m>=60)return false;
        return 60*h+m>=start && 60*h+m<=end;
    }
    sealed class MinuteDetail {
        public string Day{get;set;}
        public string Time{get;set;}
        public string Body{get;set;}
    }
    sealed class DetailPage {
        public List<MinuteDetail> Rows=new List<MinuteDetail>();
        public int Unreadable;
        public bool Truncated;
    }
    static string ChooseText(string code,string key,bool en){
        return code+" ["+(key=="Space"?(en?"Space":"空格"):key)+"]";
    }
    DetailPage Detail(Map p) {
        DateTime first,last;
        if(!DateTime.TryParseExact(Get(p,"d1"),"yyyyMMdd",Inv,System.Globalization.DateTimeStyles.None,out first) ||
           !DateTime.TryParseExact(Get(p,"d2"),"yyyyMMdd",Inv,System.Globalization.DateTimeStyles.None,out last) ||
           last<first || first.Year<1899 || last.Year>3001 || last>first.AddDays(365))throw new ArgumentException("日期范围无效");
        int m1=Convert.ToInt32(p["m1"]),m2=Convert.ToInt32(p["m2"]);
        if(m1<0||m2<m1||m2>=1440)throw new ArgumentException("分钟范围无效");
        string action=Get(p,"action");
        bool timestamps=action=="times",open=action=="open";
        string root=Read(At("stats","legacy.path")).Trim();
        var result=new DetailPage();
        string from=first.ToString("yyyyMMdd",Inv),to=last.ToString("yyyyMMdd",Inv);
        var localRows=new SortedDictionary<string,List<string>>(StringComparer.Ordinal);
        int count=0;
        // Keep the payload bounded for year-long day groups. Single minutes
        // can always be queried independently, including on busy days.
        const int limit=100000;
        for(var month=first.AddDays(1-first.Day);!open&&month<=last&&!result.Truncated;month=month.AddMonths(1)) {
            string suffix=timestamps?".times":".pinyin";
            foreach(string row in Lines(At("stats",month.ToString("yyyyMM",Inv)+suffix))) {
                if(row.Length<14||String.CompareOrdinal(row,0,from,0,8)<0||String.CompareOrdinal(row,0,to,0,8)>0)continue;
                var minute=row.Substring(8,4);
                if(!InWindow(minute,m1,m2))continue;
                string slot=row.Substring(0,12);
                List<string> entries;
                if(!localRows.TryGetValue(slot,out entries))localRows.Add(slot,entries=new List<string>());
                if(timestamps) {
                    if(row.Length!=17||!row.All(Char.IsDigit))continue;
                    entries.Add(Clock(row.Substring(8))); count++;
                } else {
                    if(row[12]!=' ')continue;
                    string records=ReviewLine(row.Substring(13));
                    if(records.Length==0){result.Unreadable++;continue;}
                    foreach(var record in records.Split('\n')){
                        if(!Regex.IsMatch(record,@"^[a-z']{1,96}\t(Space|\d)$"))continue;
                        string[] pair=record.Split('\t');
                        entries.Add(ChooseText(pair[0],pair[1],english));count++;
                    }
                }
                if(count>=limit){result.Truncated=true;break;}
            }
        }
        var days=localRows.GroupBy(x=>x.Key.Substring(0,8)).ToDictionary(g=>g.Key,g=>g.ToList());
        for(var current=first;current<=last;current=current.AddDays(1)) {
            string day=current.ToString("yyyyMMdd",Inv);
            var groups=new SortedDictionary<string,List<string>>(StringComparer.Ordinal);
            var imported=At("stats","legacy-details",LegacyName(day,timestamps));
            bool external=root.Length>0&&!root.StartsWith(@"\\")&&Path.IsPathRooted(root);
            var linked=external?Path.Combine(root,timestamps?"keylog_ts":"keylog",day+".txt"):"";
            var legacy=Enumerable.Empty<string>();
            if(!open&&File.Exists(imported)){
                try{legacy=LegacyLines(DecodeLegacy(imported,timestamps));}
                catch(CryptographicException){result.Unreadable++;}
                catch(InvalidDataException){result.Unreadable++;}
            }else if(external)legacy=Lines(linked);
            bool found=false;
            var lines=new List<string>();
            int length=0;
            foreach(string line in legacy){
                if(line.Length<4)continue;
                if(InWindow(line,m1,m2))found=true;
                else if(!open||!found)continue;
                if(open){
                    lines.Add(line);length+=line.Length;
                    if(length>=1000000||lines.Count>=4000)break;
                    continue;
                }
                if(timestamps&&(line.Length!=9||!line.All(Char.IsDigit)))continue;
                if(count>=limit){result.Truncated=true;break;}
                string slot=line.Substring(0,4);
                if(!groups.ContainsKey(slot))groups.Add(slot,new List<string>());
                groups[slot].Add(timestamps?Clock(line):line.Substring(4).Trim());count++;
            }
            // Only explicitly linked plaintext documents support "open copy".
            if(open&&lines.Count>0){
                string copy=Path.Combine(local,"copies","EIME-"+day+"-"+m1+".txt");
                string copies=Path.GetDirectoryName(copy);
                if(Directory.Exists(copies))foreach(var file in Directory.GetFiles(copies,"EIME-*.txt")){
                    if(!Regex.IsMatch(Path.GetFileName(file),@"^EIME-\d{8}-\d{1,4}\.txt$")||file==copy)continue;
                    try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                Atomic(copy,string.Join("\r\n",lines));
                Process.Start(new ProcessStartInfo(copy){UseShellExecute=true});
                return result;
            }
            if(days.ContainsKey(day))foreach(var item in days[day]){
                string slot=item.Key.Substring(8);
                if(!groups.ContainsKey(slot))groups.Add(slot,item.Value);
                else groups[slot].AddRange(item.Value);
            }
            bool header=true;
            foreach(var item in groups){
                if(item.Value.Count==0)continue;
                if(timestamps)item.Value.Sort(StringComparer.Ordinal);
                result.Rows.Add(new MinuteDetail{
                    Day=header?current.ToString("yyyy-MM-dd",Inv):"",
                    Time=item.Key.Insert(2,":"),
                    Body=string.Join("   ",item.Value)});
                header=false;
            }
        }
        return result;
    }
}
}
