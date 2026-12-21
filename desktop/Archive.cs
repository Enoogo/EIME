using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
namespace Eime {
sealed partial class Studio {
    sealed class ArchiveFile {
        public string PathName{get;set;}
        public string Digest{get;set;}
        public long Length{get;set;}
        public long ModifiedUtc{get;set;}
    }
    sealed class Manifest {
        public int Format{get;set;}
        public string Version{get;set;}
        public List<ArchiveFile> Files{get;set;}
    }
    string Logs(){
#if PREVIEW
        return Path.GetFullPath(Path.Combine(local,"..","diagnostics"));
#else
        return Path.Combine(Path.GetTempPath(),"rime.eime");
#endif
    }
    Dictionary<string,string> Roots(){
        return new Dictionary<string,string>{{"profile",profile},{"local",local},{"logs",Logs()}};
    }
    static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static bool Below(string file,string dir){return Same(file,dir)||file.StartsWith(dir.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
    static bool Link(string p){return (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0;}
    const string LocationMarker=".eime-location";
    static bool Managed(string path){
        if(!Directory.Exists(path))return false;
        string marker=Path.Combine(path,LocationMarker);
        return File.Exists(marker)&&!Link(marker)&&Same(Read(marker),Path.GetFullPath(path));
    }
    static IEnumerable<string> Tree(string root){
        if(!Directory.Exists(root))yield break;
        if(Link(root)&&!Managed(root))throw new IOException("Unknown link: "+root);
        foreach(var path in Directory.EnumerateFileSystemEntries(root)){
            if(Directory.Exists(path)){
                foreach(var item in Tree(path))yield return item;
            }else{
                if(Link(path))throw new IOException("Unknown link: "+path);
                var name=Path.GetFileName(path);
                if(!Same(name,LocationMarker)&&!Same(name,".write.lock"))yield return path;
            }
        }
    }
    static string Hash(Stream input){
        using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(input));
    }
    static string HashFile(string path){
        using(var f=File.OpenRead(path))return Hash(f);
    }
    // The deployment helper owns the per-session mutex. StartMaintenance waits
    // for counter flush and Rime finalization before acknowledging the lease.
    // glog retains a write handle across Rime maintenance. For operations
    // that replace log files, wait for an orderly shutdown of our own server.
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool QueryFullProcessImageNameW(IntPtr process,uint flags,StringBuilder file,ref int length);
    static bool RunningFrom(Process process,string path){
        // MainModule cannot enumerate a 64-bit engine from a 32-bit UI.
        int length=1024;
        var file=new StringBuilder(length);
        try{
            if(QueryFullProcessImageNameW(process.Handle,0,file,ref length))return Same(file.ToString(),path);
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }catch(InvalidOperationException){return false;}
    }
    void Offline(Action action){
        string exe=Path.Combine(home,"EimeServer.exe");
        var start=new ProcessStartInfo(exe,"/q"){WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true};
        int session=Process.GetCurrentProcess().SessionId;
        int pid=0;
#if PREVIEW
        if(!int.TryParse(Environment.GetEnvironmentVariable("EIME_TEST_PID"),out pid)){action();return;}
        if(!Regex.IsMatch(Environment.GetEnvironmentVariable("EIME_TEST_SESSION")??"","^[a-f0-9]{32}$"))throw new Exception("Missing isolated session");
        start.EnvironmentVariables["APPDATA"]=Path.GetDirectoryName(profile);
        start.EnvironmentVariables["TEMP"]=local;start.EnvironmentVariables["TMP"]=local;
#endif
        var servers=Process.GetProcessesByName("EimeServer").Where(p=>(pid==0||p.Id==pid)&&p.SessionId==session&&RunningFrom(p,exe)).ToList();
        if(servers.Count==0){action();return;}
        using(var quit=Process.Start(start))if(!quit.WaitForExit(15000))throw new IOException("EIME timeout");
        foreach(var p in servers)if(!p.WaitForExit(15000))throw new IOException("EIME timeout");
        try{action();}finally{start.Arguments="";Process.Start(start).Dispose();}
    }
    void Maintenance(Action change,bool deploy){
        var start=new ProcessStartInfo(Path.Combine(home,"EimeDeploy.exe"),"/snapshot"){
            WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true};
#if PREVIEW
        if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("EIME_TEST_SESSION")))throw new Exception("Test session missing");
        start.EnvironmentVariables["APPDATA"]=Path.GetDirectoryName(profile);
        start.EnvironmentVariables["TEMP"]=local;
        start.EnvironmentVariables["TMP"]=local;
#endif
        using(var process=Process.Start(start)){
            try{
                if(process.StandardOutput.ReadLine()!="ready")throw new IOException(L("输入服务正在维护，请稍后重试。","Maintenance is already running."));
                change();
                if(deploy)process.StandardInput.Write("D");
            }finally{process.StandardInput.Close();process.WaitForExit();}
            if(process.ExitCode!=0)throw new IOException(L("重新部署失败。","Deployment failed."));
        }
    }
    string ResolveArchiveName(string key,Dictionary<string,string> roots){
        string[] parts=key.Split('/');
        if(parts.Length<2||!roots.ContainsKey(parts[0])||parts.Any(x=>string.IsNullOrWhiteSpace(x)||x.EndsWith(".")||x!=x.Trim()||
            x.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Same(x,LocationMarker)||Same(x,".write.lock")||
            Regex.IsMatch(x,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",RegexOptions.IgnoreCase)))throw new InvalidDataException(key);
        string root=roots[parts[0]];
        string path=Path.GetFullPath(Path.Combine(root,Path.Combine(parts.Skip(1).ToArray())));
        if(!Below(path,root))throw new InvalidDataException(key);
        return path;
    }
    void Pack(string target){
        var roots=Roots();
        var parent=Path.GetDirectoryName(target);
        string actual=Path.Combine(Physical(parent),Path.GetFileName(target));
        foreach(string root in roots.Values){
            if(Below(actual,Physical(root))||Directory.Exists(root)&&Directory.GetDirectories(root).Any(child=>Link(child)&&Below(actual,Physical(child))))
                throw new IOException(L("请将压缩包保存在数据目录外。","Save outside the data folders."));
        }
        string temp=target+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            var manifest=new Manifest{Format=1,Version=Version,Files=new List<ArchiveFile>()};
            using(var zip=ZipFile.Open(temp,ZipArchiveMode.Create,Utf)){
                foreach(var pair in roots)foreach(var file in Tree(pair.Value)){
                    string name=pair.Key+"/"+file.Substring(pair.Value.Length+1).Replace('\\','/');
                    if(!Same(ResolveArchiveName(name,roots),file))throw new IOException(name);
                    using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                        var record=new ArchiveFile{PathName=name,Length=f.Length,ModifiedUtc=File.GetLastWriteTimeUtc(file).Ticks,Digest=Hash(f)};
                        f.Position=0;
                        using(var stream=zip.CreateEntry(name,CompressionLevel.Fastest).Open())f.CopyTo(stream);
                        manifest.Files.Add(record);
                    }
                }
                using(var w=new StreamWriter(zip.CreateEntry("EIME.json").Open(),Utf))w.Write(json.Serialize(manifest));
            }
            Unpack(temp,null);
            if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    void Unpack(string path,string stage){
        using(var zip=ZipFile.Open(path,ZipArchiveMode.Read,Utf)){
            var index=zip.GetEntry("EIME.json");
            if(index==null||index.Length>64000000)throw new InvalidDataException("EIME.json");
            Manifest manifest;
            using(var r=new StreamReader(index.Open(),Utf))manifest=json.Deserialize<Manifest>(r.ReadToEnd());
            if(manifest.Format!=1||manifest.Files.Count+1!=zip.Entries.Count)throw new InvalidDataException("EIME format");
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var roots=Roots().ToDictionary(p=>p.Key,p=>stage==null?p.Value:Path.Combine(stage,p.Key));
            long remaining=stage==null?long.MaxValue:new DriveInfo(Path.GetPathRoot(stage)).AvailableFreeSpace/2;
            foreach(var info in manifest.Files){
                string name=info.PathName;
                string file=ResolveArchiveName(name,roots);
                var entry=zip.GetEntry(name);
                if(!seen.Add(file)||entry==null||entry.Length!=info.Length||info.Length<0||info.Length>remaining)throw new InvalidDataException(name);
                remaining-=info.Length;
                using(var stream=entry.Open()){
                    if(stage==null){if(Hash(stream)!=info.Digest)throw new InvalidDataException(name);}
                    else{
                        Directory.CreateDirectory(Path.GetDirectoryName(file));
                        using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write)){
                            byte[] buf=new byte[81920];long left=entry.Length;int n;
                            while((n=stream.Read(buf,0,buf.Length))>0){
                                if((left-=n)<0)throw new InvalidDataException(name);
                                output.Write(buf,0,n);
                            }
                            if(left!=0)throw new InvalidDataException(name);
                        }
                        if(HashFile(file)!=info.Digest)throw new InvalidDataException(name);
                        File.SetLastWriteTimeUtc(file,new DateTime(info.ModifiedUtc,DateTimeKind.Utc));
                    }
                }
            }
            foreach(string item in new[]{"custom_phrase.txt","custom_emoji.dict.yaml","default.custom.yaml","settings.yaml"})
                if(!seen.Contains(Path.Combine(roots["profile"],item)))throw new InvalidDataException(item);
        }
    }
    static void RemoveTemp(string path){
        if(!Directory.Exists(path)||Link(path))return;
        foreach(var file in Directory.GetFiles(path))File.Delete(file);
        foreach(var child in Directory.GetDirectories(path))RemoveTemp(child);
        Directory.Delete(path);
    }
    void InstallSnapshot(string stage){
        foreach(var root in Roots()){
            string from=Path.Combine(stage,root.Key);
            // Enumerate before changing any file. This also rejects unknown links.
            var old=Tree(root.Value).ToList();
            var incoming=Tree(from).ToDictionary(f=>Path.Combine(root.Value,f.Substring(from.Length+1)),f=>f,StringComparer.OrdinalIgnoreCase);
            foreach(var kv in incoming){
                Directory.CreateDirectory(Path.GetDirectoryName(kv.Key));
                string temp=kv.Key+"."+Guid.NewGuid().ToString("N");
                File.Copy(kv.Value,temp);
                try{
                    if(File.Exists(kv.Key))File.Replace(temp,kv.Key,null);else File.Move(temp,kv.Key);
                    File.SetLastWriteTimeUtc(kv.Key,File.GetLastWriteTimeUtc(kv.Value));
                }catch(IOException ex){throw new IOException(kv.Key+"\n"+ex.Message,ex);}
                finally{if(File.Exists(temp))File.Delete(temp);}
            }
            foreach(var file in old)if(!incoming.ContainsKey(file))File.Delete(file);
        }
    }
    string RecoveryFolder(){return Path.Combine(Path.GetDirectoryName(local),"EIME-Recovery");}
    string UniquePath(string prefix){
        return Path.Combine(RecoveryFolder(),prefix+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
    }
    FileStream StoreLock(){
        return new FileStream(Path.Combine(Path.GetDirectoryName(local),".EIME-data.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
    }
    string Transfer(string path,bool restore){
        using(StoreLock())return LockedTransfer(path,restore);
    }
    string LockedTransfer(string path,bool restore){
        foreach(var root in Roots().Values)if(Below(path,root)||Below(path,Physical(root)))throw new IOException(L("请选择 EIME 数据目录以外的位置。","Choose a location outside EIME storage."));
        using(var guard=new FileStream(At(".write.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
            if(!restore){Maintenance(()=>Pack(path),false);return path;}
            Directory.CreateDirectory(RecoveryFolder());
            var stage=UniquePath("stage");var backup=UniquePath("before-import")+".zip";
            Directory.CreateDirectory(stage);
            bool replacing=false;
            try{
                Unpack(path,stage);
                Offline(()=>{
                try{
                    Maintenance(()=>{Pack(backup);replacing=true;InstallSnapshot(stage);},true);
                }catch(Exception error){
                    if(!replacing)throw;
                    var prior=UniquePath("rollback");Directory.CreateDirectory(prior);
                    try{
                        Unpack(backup,prior);
                        Maintenance(()=>InstallSnapshot(prior),true);
                    }catch(Exception failure){throw new IOException(L("需手动恢复，请保留 ","Manual recovery required. Keep ")+backup+"\n"+failure.Message);}
                    finally{RemoveTemp(prior);}
                    throw new IOException(L("导入失败，已恢复原数据。","Import failed. Original data restored.")+"\n"+error.Message+"\n"+backup);
                }
                });
                return backup;
            }finally{RemoveTemp(stage);}
        }
    }
}
}
