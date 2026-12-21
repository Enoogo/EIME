using System.IO.Compression;
using System.Security.Cryptography;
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
    // An archive contains existing records only. Never execute code from an
    // old project or merge its summary totals when restoring details.
    static readonly Regex DayFile = new Regex(@"(?:^|/)(keylog|keylog_ts)/([0-9]{8})\.txt$",RegexOptions.IgnoreCase);
    const int DayLimit=16*1024*1024;
    static byte[] ReadBounded(Stream s,int limit){
        using(var output=new MemoryStream()){
            var buffer=new byte[32768];int n;
            while((n=s.Read(buffer,0,buffer.Length))!=0){
                if(output.Length+n>limit)throw new InvalidDataException("Oversized legacy file");
                output.Write(buffer,0,n);
            }
            return output.ToArray();
        }
    }
    static string LegacyName(string day,bool time){
        return day+(time?".time.gz":".keys.dpapi");
    }
    static byte[] EncodeLegacy(byte[] data,bool time){
        using(var stream=new MemoryStream()){
            using(var gz=new GZipStream(stream,CompressionLevel.Fastest,true))gz.Write(data,0,data.Length);
            var bytes=stream.ToArray();
            return time?bytes:ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);
        }
    }
    static byte[] DecodeLegacy(string path,bool time){
        if(Link(path)||new FileInfo(path).Length>DayLimit*2)throw new InvalidDataException();
        byte[] data=File.ReadAllBytes(path);
        if(!time)data=ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser);
        using(var input=new MemoryStream(data))
        using(var gz=new GZipStream(input,CompressionMode.Decompress))return ReadBounded(gz,DayLimit);
    }
    // Avoid a copy of the entire decompressed day when building a window.
    static IEnumerable<string> ImportedKeys(string path){
        if(Link(path)||new FileInfo(path).Length>DayLimit*2)throw new InvalidDataException();
        byte[] packed=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
        try{
            using(var input=new MemoryStream(packed))
            using(var gz=new GZipStream(input,CompressionMode.Decompress))
            using(var reader=new StreamReader(gz,new UTF8Encoding(false,true))){
                int size=0;
                string line;
                while((line=reader.ReadLine())!=null){
                    if((size+=line.Length)>DayLimit)throw new InvalidDataException();
                    yield return line;
                }
            }
        }finally{Array.Clear(packed,0,packed.Length);}
    }
    static IEnumerable<string> TimestampLines(string path){
        if(Link(path)||new FileInfo(path).Length>DayLimit*2)throw new InvalidDataException();
        using(var stream=File.OpenRead(path))
        using(var gz=new GZipStream(stream,CompressionMode.Decompress))
        using(var reader=new StreamReader(gz,new UTF8Encoding(false,true))){
            int size=0;
            string line;
            while((line=reader.ReadLine())!=null){
                if((size+=line.Length)>DayLimit)throw new InvalidDataException();
                yield return line;
            }
        }
    }
    static IEnumerable<string> LegacyLines(byte[] bytes){
        using(var input=new MemoryStream(bytes))
        using(var reader=new StreamReader(input,new UTF8Encoding(false,true))){
            string line;
            while((line=reader.ReadLine())!=null)yield return line;
        }
    }
    static long[] ImportDetailFiles(string file,string stats){
        Directory.CreateDirectory(stats);
        if(Link(stats)&&!Managed(stats))throw new IOException(stats);
        string stage=Path.Combine(stats,".legacy-"+Guid.NewGuid().ToString("N"));
        string dest=Path.Combine(stats,"legacy-details");
        if(Directory.Exists(dest)&&Link(dest))throw new IOException(dest);
        var counts=new long[4];
        long remaining=1024L*1024*1024;
        Directory.CreateDirectory(stage);
        try{
            using(var source=ZipFile.OpenRead(file)){
                var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var entry in source.Entries){
                    var match=DayFile.Match(entry.FullName.Replace('\\','/'));
                    if(!match.Success)continue;
                    bool time=Same(match.Groups[1].Value,"keylog_ts");
                    var day=match.Groups[2].Value;
                    string name=LegacyName(day,time);
                    if(!ValidDate(day)||!seen.Add(name)||entry.Length>DayLimit||(remaining-=entry.Length)<0)
                        throw new InvalidDataException(name);
                    byte[] data;
                    using(var stream=entry.Open())data=ReadBounded(stream,(int)entry.Length);
                    if(data.Length!=entry.Length)throw new InvalidDataException(name);
                    foreach(string row in LegacyLines(data)){
                        if(row.Length==0)continue;
                        if(!InWindow(row,0,1439)||time&&(row.Length!=9||row[4]>'5'||!row.All(Char.IsDigit)))throw new InvalidDataException(name);
                        counts[time?3:2]++;
                    }
                    string current=Path.Combine(dest,name);
                    bool exists=File.Exists(current);
                    string staged=Path.Combine(stage,name);
                    if(!exists)File.WriteAllBytes(staged,EncodeLegacy(data,time));
                    if(!data.SequenceEqual(DecodeLegacy(exists?current:staged,time)))
                        throw new InvalidDataException("Conflicting data: "+day);
                    counts[time?1:0]++;
                }
            }
            if(counts[0]+counts[1]==0)throw new InvalidDataException("keylog / keylog_ts");
            // Only add new files after validating the complete set. Repeating
            // an import of identical data is safe, including after a crash.
            if(!Directory.Exists(dest))Directory.Move(stage,dest);
            else foreach(var f in Directory.GetFiles(stage))File.Move(f,Path.Combine(dest,Path.GetFileName(f)));
            return counts;
        }finally{RemoveTemp(stage);}
    }
    long[] RestoreDetails(string file){
        using(StoreLock())return ImportDetailFiles(file,At("stats"));
    }
    async void ChooseDetails(){
        var dlg=new OpenFileDialog{Filter="ZIP |*.zip"};
        if(dlg.ShowDialog(this)!=true||!Ask(L("只导入已有的旧按键明细和毫秒时间戳，不改变统计总数。旧按键可能包含隐私，将使用当前 Windows 账户保护。继续吗？","Import existing legacy details and timestamps without changing totals? Private key records are protected by your Windows account.")))return;
        long[] counts=null;
        await Busy(async()=>{counts=await Task.Run(()=>RestoreDetails(dlg.FileName));});
        MessageBox.Show(this,L("已核验并导入","Verified and imported")+"\n"+L("按键明细行","Detail rows")+"   "+counts[2].ToString("N0")+"\n"+T("毫秒时间戳")+"   "+counts[3].ToString("N0"),"EIME");
        BackupPage();
    }
}
}
