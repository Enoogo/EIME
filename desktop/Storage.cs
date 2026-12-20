using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;


namespace Eime {
using Map = Dictionary<string,object>;
sealed partial class Studio {
    bool changing;
    string At(params string[] relative) {return Path.Combine(profile,Path.Combine(relative));}
    static string Get(Map m,string k) {return m.ContainsKey(k) ? Convert.ToString(m[k]) : "";}
    int Offset() {
        int v;
        return int.TryParse(Read(At("stats","utc-offset.txt")),out v) && Math.Abs((long)v)<=840 ?
            v : (int)TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow).TotalMinutes;
    }
    DateTime StatisticalNow() {return DateTime.UtcNow.AddMinutes(Offset());}
    static readonly string[] Files={
        "custom_phrase.txt","custom_emoji.dict.yaml","luna_pinyin.extended.dict.yaml",
        "default.custom.yaml","weasel.custom.yaml","luna_pinyin_simp.custom.yaml",
        "preferences.json","settings.yaml","counting.txt"
    };
    static string Read(string name) {return File.Exists(name) ? File.ReadAllText(name,Utf) : "";}
    static void Atomic(string target,string text) {
        var dir=Path.GetDirectoryName(target);
        Directory.CreateDirectory(dir);
        var tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
        File.WriteAllText(tmp,text,Utf);
        if(File.Exists(target)) File.Replace(tmp,target,null);
        else File.Move(tmp,target);
    }
    Dictionary<string,string> Snapshot() {
        return Files.ToDictionary(k=>k,k=>Read(At(k)));
    }
    string Revision(Dictionary<string,string> state) {
        using(var h=SHA256.Create())
            return Convert.ToBase64String(h.ComputeHash(Utf.GetBytes(json.Serialize(state))));
    }
    object State() {
        var state=Snapshot();
        return new{review=Reviewing(),view=pageId,version=Version,files=state,revision=Revision(state),profile=profile,
            linked=Read(At("stats","legacy.path")).Trim().Length>0,running=Process.GetProcessesByName("EimeServer").Length>0,
            folders=Directory.GetFiles(profile,"*.schema.yaml").Select(p=>Path.GetFileName(p).Replace(".schema.yaml","")).ToArray()};
    }
    string[] History() {
        return Directory.Exists(At("backups")) ? Directory.GetDirectories(At("backups"))
           .Select(p=>Path.GetFileName(p)).Where(n=>Regex.IsMatch(n,@"^\d{8}-\d{6}-\d{3}$"))
           .OrderByDescending(n=>n).ToArray():new string[0];
    }
    async Task<object> Restore(string name) {
        if(!History().Contains(name)) throw new Exception("备份不存在。");
        var files=new Map();
        foreach(var k in Files) {
            var target=At("backups",name,k);
            if(!File.Exists(target)) throw new Exception("备份不完整，已取消恢复。");
            files[k]=Read(target);
        }
        return await Apply(new Map{{"files",files},{"revision",Revision(Snapshot())}});
    }
    async Task<object> Apply(Map request) {
        var files=(Map)request["files"];
        using(StoreLock())
        using(var exclusive=new FileStream(At(".write.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)) {
            var before=Snapshot();
            if(Get(request,"revision")!=Revision(before)) throw new Exception("配置已在其他窗口修改，请重新打开设置后再保存。");
            foreach(var pair in files) {
                if(!Files.Contains(pair.Key) || !(pair.Value is string) || ((string)pair.Value).Length>16000000)
                    throw new Exception("配置文件名或大小不符合要求。");
            }
            // Saving chart presentation only must not suspend a live input session.
            bool chartOnly=files.Count==1 && files.ContainsKey("settings.yaml");
            if(chartOnly) {
                Func<string,bool> timing=source=>!Regex.IsMatch(source,@"(?m)^keylog_timestamp:\s*false\s*$");
                chartOnly=timing(before["settings.yaml"])==timing(Get(files,"settings.yaml"));
            }
            string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",Inv);
            foreach(var item in before) Atomic(At("backups",stamp,item.Key),item.Value);
            Exception failure = null;
            try {
                foreach(var item in files) Atomic(At(item.Key),(string)item.Value);
                if(!chartOnly) await Deploy();
            } catch(Exception error) { failure=error; }
            if(failure!=null) {
                foreach(var item in files) Atomic(At(item.Key),before[item.Key]);
                try {if(!chartOnly) await Deploy();} catch {throw new Exception("原配置已还原，重新部署失败。请检查日志。");}
                throw new Exception("已回滚到上次配置。"+failure.Message);
            }
        }
        return State();
    }
    async Task Deploy(string arg="/quiet") {
        await Task.Run(()=>{
            var psi=new ProcessStartInfo(Path.Combine(home,"EimeDeploy.exe"),arg){
                WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true
            };
#if PREVIEW
            psi.EnvironmentVariables["APPDATA"]=Path.GetDirectoryName(profile);
            psi.EnvironmentVariables["TEMP"]=local;
            psi.EnvironmentVariables["TMP"]=local;
#endif
            using(var p=Process.Start(psi)) {
                p.WaitForExit();
                if(p.ExitCode!=0) throw new Exception("部署失败，错误码 "+p.ExitCode+"。请查看 %TEMP%\\rime.eime 日志。");
            }
        });
    }
}
}
