using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Eime {
using Map=Dictionary<string,object>;
sealed partial class Studio {
    [StructLayout(LayoutKind.Sequential)]
    struct FileStorage {
        public long Allocated,Length;
        public uint Links;
        public byte DeletePending,Directory;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path,uint access,uint sharing,IntPtr sa,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandleEx(SafeFileHandle handle,int kind,out FileStorage info,uint size);
    static long Allocation(string path) {
        // Metadata-only access with read/write/delete sharing. Do not hold open
        // a file the engine may be replacing or trigger a reparse target.
        using(var h=CreateFileW(path,0,7,IntPtr.Zero,3,0x00200000,IntPtr.Zero)) {
            FileStorage info;
            if(h.IsInvalid || !GetFileInformationByHandleEx(h,1,out info,(uint)Marshal.SizeOf(typeof(FileStorage))))return -1;
            return info.Allocated;
        }
    }
    // A path returned by the storage view is never passed directly to Explorer.
    // A new scan replaces the set of opaque handles available to this window.
    sealed class DiskItem {
        public string id, path;
        public long size,allocated;
        public bool file;
    }
    sealed class Bucket {
        public string id,title,group,description;
        public DiskItem location;
        public long size,allocated;
        public int count,skipped,unavailable;
        public List<DiskItem> largest=new List<DiskItem>();
        public void Include(string file,long bytes) {
            count++;
            size+=bytes;
            var actual=Allocation(file);
            if(actual<0)unavailable++;else allocated+=actual;
            if(largest.Count==20 && largest[19].size>=bytes)return;
            int i=largest.FindIndex(x=>x.size<bytes);
            largest.Insert(i<0?largest.Count:i,new DiskItem{path=file,size=bytes,allocated=actual,file=true});
            if(largest.Count>20)largest.RemoveAt(20);
        }
    }
    sealed class DiskReport {
        public List<Bucket> groups=new List<Bucket>();
        public int skipped;
        public string scanned;
        public long user,program,userAllocated,programAllocated;
        public int unavailable;
        public int files;
    }
    Dictionary<string,DiskItem> locations=new Dictionary<string,DiskItem>();
    Task<DiskReport> activeScan;
    async Task<object> ScanAsync() {
        if(activeScan!=null)return await activeScan;
        activeScan=Task.Run(()=>ScanUsage());
        try {
            var report=await activeScan;
            var known=new Dictionary<string,DiskItem>();
            foreach(var bucket in report.groups)
                foreach(var item in bucket.largest.Concat(new[]{bucket.location})){
                    item.id=Guid.NewGuid().ToString("N");
                    known[item.id]=item;
                }
            locations=known;
            return report;
        } finally {activeScan=null;}
    }
    object AccessLocation(Map data) {
        DiskItem item;
        if(!locations.TryGetValue(Get(data,"id"),out item))throw new Exception("路径已更新，请刷新存储页。");
        if(Get(data,"action")=="copy") {Clipboard.SetText(item.path);return true;}
        string dir=item.file?Path.GetDirectoryName(item.path):item.path;
        if(!Directory.Exists(dir))throw new Exception("该目录尚未生成或已移走。");
        string args=item.file && File.Exists(item.path)?"/select,\""+item.path+"\"":"\""+dir+"\"";
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),args){UseShellExecute=false});
        return true;
    }
    static bool FileAccessError(Exception e) {
        return e is UnauthorizedAccessException || e is IOException || e is System.Security.SecurityException;
    }
    static string Category(string area,string relative){
        string name=relative.ToLowerInvariant();
        string top=name.Split('\\')[0];
        if(area=="program"||area=="logs")return area;
        if(area=="local")return top=="webview"?"web":top=="copies"?"copies":"local";
        switch(top) {
          case "build": return "build";
          case "backups":return "backups";
          case "sync":return "sync";
          case "custom_phrase.txt":return "phrase";
          case "custom_emoji.dict.yaml":return "learned";
          case "stats":
            if(name.EndsWith(".counts"))return "counts";
            if(name.EndsWith(".time.gz"))return "times";
            if(name.EndsWith(".keys.dpapi"))return "history";
            if(name.EndsWith(".times"))return "times";
            if(name.EndsWith(".pinyin"))return "review";
            if(name.EndsWith(".tsv")||name.EndsWith(".path"))return "history";
            return "statOther";
          case "lua":case "opencc":return "extra";
          case "trash":return "other";
        }
        if(top.EndsWith(".userdb")||top.EndsWith(".userdb.kct")||top.EndsWith(".userdb.txt"))return "learning";
        if(top.EndsWith(".lua")||top.EndsWith(".dict.yaml")||top.EndsWith(".schema.yaml"))return "extra";
        if(top.EndsWith(".yaml")||top.EndsWith(".json")||top=="composition-review.txt"||top=="counting.txt")return "config";
        return "other";
    }
    static void Walk(DirectoryInfo dir,string root,string area,Dictionary<string,Bucket> targets,DiskReport report) {
        try{
            if(!dir.Exists)return;
            if((dir.Attributes&FileAttributes.ReparsePoint)!=0&&!Managed(dir.FullName)){report.skipped++;return;}
            foreach(var entry in dir.EnumerateFileSystemInfos()){
                var cat=targets[Category(area,entry.FullName.Substring(root.Length+1))];
                try {
                    if((entry.Attributes&FileAttributes.ReparsePoint)!=0&&!Managed(entry.FullName)){cat.skipped++;report.skipped++;continue;}
                    var sub=entry as DirectoryInfo;
                    if(sub!=null)Walk(sub,root,area,targets,report);
                    else cat.Include(entry.FullName,((FileInfo)entry).Length);
                } catch(Exception e) {if(!FileAccessError(e))throw;cat.skipped++;report.skipped++;}
            }
        } catch(Exception e) {if(!FileAccessError(e))throw;report.skipped++;}
    }
    DiskReport ScanUsage(){
        var report=new DiskReport();
        string roaming=Path.GetFullPath(profile).TrimEnd('\\');
        string cache=Path.GetFullPath(local).TrimEnd('\\');
        string bin=Path.GetFullPath(home).TrimEnd('\\');
        string log=Path.Combine(Path.GetTempPath(),"rime.eime");
#if PREVIEW
        log=Path.Combine(cache,"..","diagnostics");
        log=Path.GetFullPath(log);
#endif
        Action<string,string,string,string,string,bool> add=(id,title,group,description,path,file)=>{
            report.groups.Add(new Bucket{id=id,title=title,group=group,description=description,
                location=new DiskItem{path=Path.GetFullPath(path),file=file}});
        };
        add("phrase","固定短语","词库与方案","固定短语和快捷编码",At("custom_phrase.txt"),true);
        add("learned","可学习词条","词库与方案","自定义词条、符号及权重",At("custom_emoji.dict.yaml"),true);
        add("learning","学习词典","词库与方案","各方案的 .userdb 数据库",roaming,false);
        add("config","输入偏好与配置","词库与方案","配置、补丁和本地开关",roaming,false);
        add("extra","方案与扩展","词库与方案","自建方案、扩展词典、Lua 和 OpenCC",roaming,false);
        add("build","编译缓存","词库与方案","编译后的词库和配置",At("build"),false);
        add("counts","字数与按键统计","输入记录","按月保存的 .counts 数字记录",At("stats"),false);
        add("times","毫秒时间戳","输入记录","编码增长时刻，按月保存为 .times",At("stats"),false);
        add("review","中文选词明细","输入记录","当前 Windows 账户保护的 .pinyin 文件",At("stats"),false);
        add("history","旧统计快照","输入记录","已导入的汇总与关联路径，不包含旧目录本身",At("stats"),false);
        add("statOther","其他统计文件","输入记录","统计目录中的其他文件",At("stats"),false);
        add("copies","旧明细副本","输入记录","双击旧数据点时生成的文本副本",Path.Combine(cache,"copies"),false);
        add("backups","自动备份","备份与同步","保存设置前的配置及词库快照",At("backups"),false);
        add("sync","本地同步","备份与同步","默认同步目录中的用户词典",At("sync"),false);
        add("web","旧版窗口缓存","缓存与日志","旧版窗口的本机用户数据",Path.Combine(cache,"WebView"),false);
        add("logs","运行与部署日志","缓存与日志","当前用户临时目录中的 EIME 日志",log,false);
        add("other","其他个人文件","缓存与日志","用户文件夹内未分类的内容",roaming,false);
        add("local","其他本地文件","缓存与日志","本地缓存目录内未分类的内容",cache,false);
        add("program","EIME "+Version,"程序文件","当前版本程序、公共词典、界面与文档，单独计算",bin,false);
        var byKey=report.groups.ToDictionary(b=>b.id);
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var pair in new[]{new[]{roaming,"profile"},new[]{cache,"local"},new[]{log,"logs"},new[]{bin,"program"}}){
            if(!seen.Add(pair[0]))continue;
            Walk(new DirectoryInfo(pair[0]),pair[0],pair[1],byKey,report);
        }
        foreach(var b in report.groups){
            if(b.id=="learning"&&b.largest.Count>0) {
                var roots=b.largest.Select(item=>item.path.Substring(roaming.Length+1).Split('\\')[0])
                   .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if(roots.Count==1 && roots[0].EndsWith(".userdb",StringComparison.OrdinalIgnoreCase))
                    b.location.path=Path.Combine(roaming,roots[0]);
            }
            report.unavailable+=b.unavailable;
            if(b.id=="program"){report.program=b.size;report.programAllocated=b.allocated;}
            else{report.user+=b.size;report.userAllocated+=b.allocated;report.files+=b.count;}
        }
        report.scanned=DateTime.Now.ToString("HH:mm:ss");
#if PREVIEW
        // Do not expose builder or machine names in screenshots of the sample profile.
        foreach(var bucket in report.groups)
            foreach(var item in bucket.largest.Concat(new[]{bucket.location})){
                item.path=item.path.Replace(roaming,@"C:\Users\Demo\AppData\Roaming\EIME")
                    .Replace(cache,@"C:\Users\Demo\AppData\Local\EIME")
                    .Replace(log,@"C:\Users\Demo\AppData\Local\Temp\rime.eime")
                    .Replace(bin,@"D:\应用程序\EIME\v"+Version);
            }
#endif
        return report;
    }
}
}
