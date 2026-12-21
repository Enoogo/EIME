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
    // These two installer actions always run in the interactive user's process.
    // The elevated part only installs code and handles machine registration.
    bool HasProfile(){
        return Directory.EnumerateFileSystemEntries(profile).Any(s=>!Same(Path.GetFileName(s),".write.lock"));
    }
    string PrepareUpgrade(){
        if(!HasProfile())return null;
        var dir=RecoveryFolder();Directory.CreateDirectory(dir);
        if(Link(dir))throw new IOException(dir);
        string target=UniquePath("before-update-"+Version)+".zip";
        return Transfer(target,false);
    }
    Dictionary<string,string> ProfileDigests(){
        var digest=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var file in Tree(profile)){
            var name=file.Substring(profile.Length+1);
            if(name.StartsWith(@"build\",StringComparison.OrdinalIgnoreCase)||Same(name,"user.yaml")||Same(name,"installation.yaml"))continue;
            digest.Add(name,HashFile(file));
        }
        return digest;
    }
    void MigrateProfile(){
        using(StoreLock())
        using(var guard=new FileStream(At(".write.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
            Dictionary<string,string> evidence=null;
            // The previous engine is already stopped. The lease also prevents a
            // new client opening the database while the schema is compiled.
            Maintenance(()=>{evidence=ProfileDigests();},true);
            foreach(var item in evidence)if(HashFile(At(item.Key))!=item.Value)
                throw new InvalidDataException("Changed during deployment: "+item.Key);
        }
    }
    bool RestartPending(){
#if PREVIEW
        return false;
#else
        try{
            var pending=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager","PendingFileRenameOperations",null) as string[];
            var root=Directory.GetParent(home.TrimEnd('\\')).FullName;
            return pending!=null&&pending.Any(s=>s.IndexOf(root+@"\v",StringComparison.OrdinalIgnoreCase)>=0&&
                (s.EndsWith(@"\Eimex64.dll",StringComparison.OrdinalIgnoreCase)||s.EndsWith(@"\Eimex86.dll",StringComparison.OrdinalIgnoreCase)));
        }catch{return false;}
#endif
    }
}
}
