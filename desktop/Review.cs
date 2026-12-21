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
    static int Digits(string text,int offset,int length){
        if(text.Length<offset+length)return -1;
        int number=0;
        for(int i=0;i<length;i++){
            int digit=text[offset+i]-'0';
            if(digit<0||digit>9)return -1;
            number=number*10+digit;
        }
        return number;
    }
    static bool InWindow(string text,int start,int end,int offset=0) {
        int h=Digits(text,offset,2),m=Digits(text,offset+2,2);
        return h>=0&&h<24&&m>=0&&m<60&&60*h+m>=start&&60*h+m<=end;
    }
    // A long selection indexes the pre-existing daily snapshots by minute.
    // Resolve only the two days straddling the visible scroll position.
    internal sealed class LegacyWindow {
        string recent,previous;
        Dictionary<string,string> active,prior;
        readonly string unavailable;
        public LegacyWindow(string message){unavailable=message;}
        public string AtMinute(string file,string minute){
            if(file!=recent){
                if(file==previous){
                    var tmp=prior;prior=active;active=tmp;
                    previous=recent;recent=file;
                }else{
                    var data=new Dictionary<string,string>();
                    try{
                        foreach(var text in ImportedKeys(file)){
                            if(text.Length<4)continue;
                            var slot=text.Substring(0,4);
                            string earlier;
                            data.TryGetValue(slot,out earlier);
                            data[slot]=earlier+text.Substring(4);
                        }
                    }catch(Exception ex){
                        if(ex is IOException||ex is UnauthorizedAccessException||
                            ex is CryptographicException||ex is InvalidDataException)return unavailable;
                        throw;
                    }
                    previous=recent;prior=active;recent=file;active=data;
                }
            }
            string value;
            return active.TryGetValue(minute,out value)?value:unavailable;
        }
    }
    internal sealed class MinuteDetail {
        public bool English{get;set;}
        public string Raw {get{return Time!=null&&Time.Length==5?Time.Remove(2,1)+Body:Body;}}
        public string Day{get;set;}
        public string Time{get;set;}
        string body;
        public LegacyWindow Source;
        public string Snapshot;
        public List<ushort> Stamps;
        public string Body{
            get{
                if(Source!=null)return Source.AtMinute(Snapshot,Time.Remove(2,1))+body;
                if(Stamps==null)return body;
                // Only materialize the timestamp strings for visible rows.
                var text=new StringBuilder(Stamps.Count*15);
                foreach(int ms in Stamps){
                    if(text.Length>0)text.Append("   ");
                    text.Append(Time).Append(':').Append((ms/1000).ToString("00",Inv))
                        .Append('.').Append((ms%1000).ToString("000",Inv));
                }
                return text.ToString();
            }
            set{body=value;}
        }
    }
    const int MaxDetailEvents=100000;
    static void AddTimestamp(Dictionary<long,List<ushort>> times,string row,int offset,int day,int first,int last,ref int count){
        if(row.Length!=offset+9||!InWindow(row,first,last,offset))return;
        int ms=Digits(row,offset+4,5);
        if(ms<0||ms>=60000)return;
        long minute=day*10000L+Digits(row,offset,4);
        List<ushort> values;
        if(!times.TryGetValue(minute,out values))times[minute]=values=new List<ushort>();
        values.Add((ushort)ms);count++;
    }
    DetailPage TimestampDetails(DateTime first,DateTime last,int m1,int m2,string root){
        var result=new DetailPage();
        var times=new Dictionary<long,List<ushort>>();
        int count=0,lo=int.Parse(first.ToString("yyyyMMdd",Inv)),hi=int.Parse(last.ToString("yyyyMMdd",Inv));
        for(var month=first.AddDays(1-first.Day);month<=last&&count<MaxDetailEvents;month=month.AddMonths(1)){
            foreach(var row in Lines(At("stats",month.ToString("yyyyMM",Inv)+".times"))){
                int day=Digits(row,0,8);
                if(day>=lo&&day<=hi)AddTimestamp(times,row,8,day,m1,m2,ref count);
                if(count>=MaxDetailEvents)break;
            }
        }
        for(var current=first;current<=last&&count<MaxDetailEvents;current=current.AddDays(1)){
            string day=current.ToString("yyyyMMdd",Inv);
            var imported=At("stats","legacy-details",LegacyName(day,true));
            IEnumerable<string> legacy;
            if(File.Exists(imported))legacy=TimestampLines(imported);
            else if(root.Length>0&&!root.StartsWith(@"\\")&&Path.IsPathRooted(root))legacy=Lines(Path.Combine(root,"keylog_ts",day+".txt"));
            else continue;
            int key=int.Parse(day,Inv);
            try{
                foreach(var line in legacy){
                    AddTimestamp(times,line,0,key,m1,m2,ref count);
                    if(count>=MaxDetailEvents)break;
                }
            }catch(InvalidDataException){result.Unreadable++;}
        }
        int previous=-1;
        foreach(var entry in times.OrderBy(x=>x.Key)){
            int day=(int)(entry.Key/10000);
            var date=day.ToString("D8",Inv);
            if(!ValidDate(date))continue;
            entry.Value.Sort();
            result.Rows.Add(new MinuteDetail{Day=day==previous?"":Day(date).ToString("yyyy-MM-dd",Inv),
                Time=(entry.Key%10000).ToString("D4",Inv).Insert(2,":"),Stamps=entry.Value});
            previous=day;
        }
        result.Truncated=count>=MaxDetailEvents;
        return result;
    }
    sealed class DetailPage {
        public List<MinuteDetail> Rows=new List<MinuteDetail>();
        public int Unreadable;
        public bool Truncated;
    }
    // Project accepted compositions into the historical HHMM + keys format.
    // Only the display is flattened; protected records remain untouched.
    static string ChooseText(string code,string key){return code+(key=="Space"?" ":key);}
    DetailPage Detail(Map p) {
        DateTime first,last;
        if(!DateTime.TryParseExact(Get(p,"d1"),"yyyyMMdd",Inv,System.Globalization.DateTimeStyles.None,out first) ||
           !DateTime.TryParseExact(Get(p,"d2"),"yyyyMMdd",Inv,System.Globalization.DateTimeStyles.None,out last) ||
           last<first || first.Year<1899 || last.Year>3001 || last>first.AddDays(365))throw new ArgumentException("日期范围无效");
        int m1=Convert.ToInt32(p["m1"]),m2=Convert.ToInt32(p["m2"]);
        if(m1<0||m2<m1||m2>=1440)throw new ArgumentException("分钟范围无效");
        string action=Get(p,"action");
        bool open=action=="open";
        string root=Read(At("stats","legacy.path")).Trim();
        if(action=="times")return TimestampDetails(first,last,m1,m2,root);
        var result=new DetailPage();
        string from=first.ToString("yyyyMMdd",Inv),to=last.ToString("yyyyMMdd",Inv);
        var localRows=new SortedDictionary<string,List<string>>(StringComparer.Ordinal);
        int count=0;
        // Keep the payload bounded for year-long day groups. Single minutes
        // can always be queried independently, including on busy days.
        const int limit=MaxDetailEvents;
        for(var month=first.AddDays(1-first.Day);!open&&month<=last&&!result.Truncated;month=month.AddMonths(1)) {
            foreach(string row in Lines(At("stats",month.ToString("yyyyMM",Inv)+".pinyin"))) {
                if(row.Length<14||String.CompareOrdinal(row,0,from,0,8)<0||String.CompareOrdinal(row,0,to,0,8)>0)continue;
                if(!InWindow(row,m1,m2,8))continue;
                string slot=row.Substring(0,12);
                List<string> entries;
                if(!localRows.TryGetValue(slot,out entries))localRows.Add(slot,entries=new List<string>());
                if(row[12]!=' ')continue;
                string records=ReviewLine(row.Substring(13));
                if(records.Length==0){result.Unreadable++;continue;}
                foreach(var record in records.Split('\n')){
                    if(!Regex.IsMatch(record,@"^[a-z']{1,96}\t(Space|\d)$"))continue;
                    string[] pair=record.Split('\t');
                    entries.Add(ChooseText(pair[0],pair[1]));count++;
                }
                if(count>=limit){result.Truncated=true;break;}
            }
        }
        var window=first==last?null:new LegacyWindow(L("明细暂时不可读","Details unavailable"));
        var labels=new Dictionary<string,string>(StringComparer.Ordinal);
        var days=localRows.GroupBy(x=>x.Key.Substring(0,8)).ToDictionary(g=>g.Key,g=>g.ToList());
        for(var current=first;current<=last;current=current.AddDays(1)) {
            string day=current.ToString("yyyyMMdd",Inv);
            var groups=new SortedDictionary<string,List<string>>(StringComparer.Ordinal);
            var imported=At("stats","legacy-details",LegacyName(day,false));
            bool external=root.Length>0&&!root.StartsWith(@"\\")&&Path.IsPathRooted(root);
            var linked=external?Path.Combine(root,"keylog",day+".txt"):"";
            bool saved=!open&&File.Exists(imported);
            bool indexed=saved&&window!=null;
            var oldMinutes=indexed?new HashSet<string>(StringComparer.Ordinal):null;
            var legacy=saved?ImportedKeys(imported):external?Lines(linked):Enumerable.Empty<string>();
            if(!open&&count>=limit){result.Truncated=true;legacy=Enumerable.Empty<string>();}
            bool found=false;
            var lines=new List<string>();
            int length=0;
            try{
                foreach(string line in legacy){
                    if(line.Length<4)continue;
                    if(InWindow(line,m1,m2))found=true;
                    else if(!open||!found)continue;
                    if(open){
                        lines.Add(line);length+=line.Length;
                        if(length>=1000000||lines.Count>=4000)break;
                        continue;
                    }
                    if(count>=limit){result.Truncated=true;break;}
                    string slot=line.Substring(0,4);
                    if(!groups.ContainsKey(slot))groups.Add(slot,new List<string>());
                    if(indexed)oldMinutes.Add(slot);
                    else groups[slot].Add(line.Substring(4));
                    count++;
                }
            }catch(CryptographicException){result.Unreadable++;}
            catch(InvalidDataException){result.Unreadable++;}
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
                bool lazy=indexed&&oldMinutes.Contains(item.Key);
                if(!lazy&&item.Value.Count==0)continue;
                string label;
                if(!labels.TryGetValue(item.Key,out label))labels[item.Key]=label=item.Key.Insert(2,":");
                var row=new MinuteDetail{Day=header?current.ToString("yyyy-MM-dd",Inv):"",
                    Time=label,English=english,Body=string.Concat(item.Value)};
                if(lazy){row.Source=window;row.Snapshot=imported;}
                result.Rows.Add(row);
                header=false;
            }
        }
        return result;
    }
}
}
