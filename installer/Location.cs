using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using Microsoft.Win32;

// Runs once for read-only validation, then again in the elevated setup process.
// The executable is extracted to the installer's temporary plugins directory only.
class Location {
    const string Key=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Enoogo.EIME";
    const string Reg=@"HKEY_LOCAL_MACHINE\"+Key;
    static bool Equal(string left,string right) {return String.Equals(left,right,StringComparison.OrdinalIgnoreCase);}
    static bool SafeTree(DirectoryInfo root) {
        if ((root.Attributes & FileAttributes.ReparsePoint)!=0)return false;
        foreach(var item in root.EnumerateFileSystemInfos()) {
            if ((item.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            if(item is DirectoryInfo && !SafeTree((DirectoryInfo)item))return false;
        }
        return true;
    }
    static bool ComponentExists(string path) {
        try{
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new ArgumentException("reparse");
            return true;
        }catch(FileNotFoundException){return false;}catch(DirectoryNotFoundException){return false;}
    }
    static int Check(string path,bool create) {
        if(path.Length>170 || !Regex.IsMatch(path,@"^[a-zA-Z]:\\[^\\]") ||
           path.IndexOfAny(new[]{'"','*','?','<','>','|','/'})!=-1||
           path.Substring(2).Contains(":") || path.Contains("%") ||
           !Equal(path,Path.GetFullPath(path)))return 21;
        foreach(string segment in path.Substring(3).Split('\\')){
            if(segment.Length==0||segment.EndsWith(".")||segment.EndsWith(" ")||
               Regex.IsMatch(segment,@"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\..*)?$",RegexOptions.IgnoreCase)) return 21;
        }
        var target=new DirectoryInfo(path);
        var drive=new DriveInfo(target.Root.FullName);
        if(!drive.IsReady||drive.DriveType!=DriveType.Fixed ||
           !(Equal(drive.DriveFormat,"NTFS")||Equal(drive.DriveFormat,"ReFS")))return 22;
        for(var d=target;d!=null;d=d.Parent)ComponentExists(d.FullName);
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if(path.StartsWith(windows+"\\",StringComparison.OrdinalIgnoreCase)||Equal(path,windows))return 21;
        if(File.Exists(path))return 23;
        var previous=Registry.GetValue(Reg,"InstallLocation","") as string;
        var version=Registry.GetValue(Reg,"DisplayVersion","") as string;
        bool installed=Equal(previous,path)&&version!=null&&Regex.IsMatch(version,@"^\d+\.\d+\.\d+$")&&
            File.Exists(Path.Combine(path,"v"+version,"EimeServer.exe"))&&File.Exists(Path.Combine(path,"Uninstall.exe"));
        if(target.Exists&&target.EnumerateFileSystemInfos().Any()){
            if(!installed)return 23;
            if(!SafeTree(target))return 24;
        }
        if(!create)return 0;
        if(!installed){
            // Protect machine-wide binaries from ordinary user writes. Do not
            // alter any existing parent or non-empty unrelated directory.
            var acl=new DirectorySecurity();
            acl.SetAccessRuleProtection(true,false);
            var flags=InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit;
            foreach(string sid in new[]{"S-1-5-18","S-1-5-32-544","S-1-5-32-545","S-1-15-2-1","S-1-15-2-2"}){
                var rights=(sid=="S-1-5-18"||sid=="S-1-5-32-544")?FileSystemRights.FullControl:FileSystemRights.ReadAndExecute;
                acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid),rights,flags,PropagationFlags.None,AccessControlType.Allow));
            }
            acl.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null));
            if(!target.Exists)Directory.CreateDirectory(path,acl);
            target.Refresh();
            if(!target.Exists || !ComponentExists(path)||target.EnumerateFileSystemInfos().Any())return 24;
            target.SetAccessControl(acl);
        }
        return 0;
    }
    static int Main(string[] args){
        try{
            if(args.Length!=2 || (args[0]!="check"&&args[0]!="prepare"))return 21;
            return Check(args[1],args[0]=="prepare");
        }catch(ArgumentException){return 24;}catch(Exception){return 25;}
    }
}
