using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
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
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle,StringBuilder path,uint size,uint flags);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool DeviceIoControl(SafeFileHandle handle,uint code,byte[] data,int size,IntPtr output,int length,out int n,IntPtr overlapped);
    static string Physical(string dir){
        if(!Directory.Exists(dir))return dir;
        using(var h=CreateFileW(dir,0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero)){
            var path=new StringBuilder(1024);
            uint n=GetFinalPathNameByHandleW(h,path,1024,0);
            if(n==0||n>=1024)throw new IOException(dir);
            return Regex.Replace(path.ToString(),@"^\\\\\?\\","");
        }
    }
    static void Junction(string source,string dest){
        if(Directory.Exists(source)||File.Exists(source))throw new IOException(source);
        Directory.CreateDirectory(source);
        try{
            var target=Encoding.Unicode.GetBytes(@"\??\"+dest);
            var label=Encoding.Unicode.GetBytes(dest);
            byte[] data;
            using(var stream=new MemoryStream()){
                using(var writer=new BinaryWriter(stream)){
                    writer.Write(0xa0000003u);
                    writer.Write((ushort)(12+target.Length+label.Length));writer.Write(0u);
                    writer.Write((ushort)target.Length);writer.Write((ushort)(target.Length+2));writer.Write((ushort)label.Length);
                    writer.Write(target);writer.Write((ushort)0);writer.Write(label);writer.Write((ushort)0);
                }
                data=stream.ToArray();
            }
            using(var handle=CreateFileW(source,0x40000000,0,IntPtr.Zero,3,0x02200000,IntPtr.Zero)){
                int n;
                if(!DeviceIoControl(handle,0x900a4,data,data.Length,IntPtr.Zero,0,out n,IntPtr.Zero))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
        }catch{Directory.Delete(source);throw;}
    }
    static void CopyChecked(string dir,string target){
        Directory.CreateDirectory(target);
        foreach(var file in Directory.GetFiles(dir)){
            if(Link(file))throw new IOException(file);
            if(Same(Path.GetFileName(file),LocationMarker))continue;
            string dest=Path.Combine(target,Path.GetFileName(file));
            File.Copy(file,dest);
            if(HashFile(file)!=HashFile(dest))throw new IOException(file);
        }
        foreach(var child in Directory.GetDirectories(dir)){
            string dest=Path.Combine(target,Path.GetFileName(child));
            if(!Link(child))CopyChecked(child,dest);
            else if(Managed(child))Junction(dest,Physical(child));
            else throw new IOException(child);
        }
    }
    void MoveStore(string source,string target){
        string parent=Path.GetDirectoryName(target);
        if(!Directory.Exists(parent)||!Same(parent,Physical(parent))||new DriveInfo(Path.GetPathRoot(target)).DriveType!=DriveType.Fixed||
            Directory.Exists(target)||File.Exists(target)||target.Length>155||Below(target,home))
            throw new IOException(L("请选择本地固定磁盘上的其他目录，目标子目录必须尚不存在。","Choose another folder on a fixed drive. The destination must be new."));
        foreach(string root in Roots().Values.Concat(new[]{RecoveryFolder()})){
            if(Below(target,root)||Below(target,Physical(root)))throw new IOException(target);
            if(Directory.Exists(root))foreach(string child in Directory.GetDirectories(root))
                if(Link(child)&&Below(target,Physical(child)))throw new IOException(target);
        }
        Directory.CreateDirectory(source);
        if(Link(source)&&!Managed(source))throw new IOException(source);
        var prior=source+".previous-"+Guid.NewGuid().ToString("N").Substring(0,8);
        CopyChecked(source,target);
        Atomic(Path.Combine(target,LocationMarker),Path.GetFullPath(source));
        Directory.Move(source,prior);
        try{Junction(source,target);}
        catch{Directory.Move(prior,source);throw;}
        if(Link(prior))Directory.Delete(prior);
        else{
            // Clean only the verified source copy. Never recurse into junctions.
            foreach(string child in Directory.GetDirectories(prior))if(Link(child))Directory.Delete(child);
            RemoveTemp(prior);
        }
    }
    async void Relocate(string path){
        using(var pick=new System.Windows.Forms.FolderBrowserDialog{Description=L("选择保存位置，将在其中创建独立子目录。","Choose a parent folder for the new storage directory.")}){
            if(pick.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
            var name=Same(path,local)?"EIME-Local":Same(path,profile)?"EIME":"EIME-"+Path.GetFileName(path);
            var target=Path.Combine(pick.SelectedPath,name);
            if(!Ask(L("暂停输入并迁移整个目录？同一路径下的分类一起移动。请保持新位置可用。","Pause input and move the whole directory? Categories sharing the same path move together. Keep the destination available.")+
                "\n\n"+Physical(path)+"\n→ "+target))return;
            await Busy(()=>Task.Run(()=>{using(StoreLock())Offline(()=>Maintenance(()=>MoveStore(path,target),false));}));DiskPage();
        }
    }
    static string SizeText(long value){
        double v=value;int i=0;while(v>=1024&&i<4){v/=1024;++i;}
        return v.ToString("0.##")+" "+new[]{"B","KB","MB","GB","TB"}[i];
    }
    void ChangeInstallation(){
        if(!Ask(L("程序目录需要重新注册输入组件。请选择下载的同版本 EIME 官方安装包，在安装向导中选择新目录。","Moving the program requires re-registering input components. Select your official installer and choose the new folder in the wizard.")))return;
        var d=new OpenFileDialog{Filter="EIME|EIME-"+Version+"-Windows-x64-Setup.exe"};
        if(d.ShowDialog(this)==true&&Path.GetFileName(d.FileName)=="EIME-"+Version+"-Windows-x64-Setup.exe")Process.Start(d.FileName);
    }
    async void DiskPage(){
        int token=epoch;
        ShowPage(LabelOf(T("正在扫描…")));
        var report=(DiskReport)await ScanAsync();if(epoch!=token)return;
        var search=Field("",210);
        string[] cats={"全部","词库与方案","输入记录","备份与同步","缓存与日志","程序文件"};
        int kind=0,order=0,basis=0;
        var body=Stack();var totals=Stack();
        ComboBox categoryPicker=null;
        Action render=null;render=()=>{
            totals.Children.Clear();body.Children.Clear();
            Func<Bucket,long> size=b=>basis==1?b.allocated:b.size;
            totals.Children.Add(Columns(Stack(LabelOf(T("个人数据"),14,sub),LabelOf(SizeText(basis==1?report.userAllocated:report.user),26,primary,true)),
                Stack(LabelOf(T("当前版本程序"),14,sub),LabelOf(SizeText(basis==1?report.programAllocated:report.program),26,ink,true)),
                Stack(LabelOf(report.scanned+"   ·   "+report.files+" "+T("个文件"),13,sub),Choices(new[]{"文件大小","磁盘占用"},basis,i=>{basis=i;render();},170))));
            var bar=new Grid{Height=12,Margin=Pad(4,10)};
            foreach(var i in Enumerable.Range(1,4)){
                var group=report.groups.Where(b=>b.group==cats[i]);
                bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(group.Sum(b=>size(b)),GridUnitType.Star)});
                var part=new Border{Background=ColorOf(accents[i]),ToolTip=T(cats[i])+" · "+SizeText(group.Sum(b=>size(b)))};
                Grid.SetColumn(part,i-1);bar.Children.Add(part);
            }
            totals.Children.Add(bar);
            var legend=new WrapPanel();
            for(int i=1;i<=4;i++){
                int category=i;
                legend.Children.Add(Tap(LabelOf("● "+T(cats[i])+"   "+SizeText(report.groups.Where(b=>b.group==cats[category]).Sum(b=>size(b))),13,dark?Mix(ColorOf(accents[i]),Brushes.White,.6):ColorOf(accents[i]),true),()=>{
                    kind=kind==category?0:category;categoryPicker.SelectedIndex=kind;
                },null,5));
            }
            totals.Children.Add(legend);
            if(report.skipped+report.unavailable>0)totals.Children.Add(LabelOf(L("无法完整读取的项目 ","Unreadable items ")+(report.skipped+report.unavailable),13,sub));
            var groups=report.groups.Where(b=>(kind==0||b.group==cats[kind])&&
                (T(b.title)+T(b.group)+b.location.path+string.Concat(b.largest.Select(f=>f.path))).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0);
            if(order==0)groups=groups.OrderByDescending(size);
            Func<DiskItem,UIElement> buttons=item=>Row(Btn("",()=>AccessLocation(new Map{{"action","copy"},{"id",item.id}}),0,"copy"),
                Btn("",()=>AccessLocation(new Map{{"action","open"},{"id",item.id}}),0,"folder"));
            foreach(var bucket in groups){
                var loc=bucket.location;
                var details=Stack();
                var exp=Fold(T(bucket.title)+"   ·   "+bucket.count,details);
                exp.Expanded+=(s,e)=>{
                    if(details.Children.Count>0)return;
                    foreach(var file in bucket.largest)details.Children.Add(Line(LabelOf(file.path,12,sub),Row(LabelOf(SizeText(basis==0?file.size:file.allocated),13),buttons(file))));
                };
                var path=loc.file?Path.GetDirectoryName(loc.path):loc.path;
                var label=LabelOf(Physical(path)+(loc.file?"\\"+Path.GetFileName(loc.path):""),12,sub);
                label.ToolTip=label.Text;
                Action move=bucket.id=="program"?(Action)ChangeInstallation:()=>Relocate(path);
                body.Children.Add(Line(Stack(exp,label),Row(Info(T(bucket.description)),LabelOf(SizeText(size(bucket)),15,primary,true),buttons(loc),Btn("更改位置",move,1)),8));
            }
        };
        search.TextChanged+=(s,e)=>render();
        var tools=Line(Row(Glyph("search"),search),Row(categoryPicker=Choices(cats,kind,i=>{kind=i;render();}),Choices(new[]{"按大小排列","按分类排列"},order,i=>{order=i;render();})));
        var folders=Stack();
        foreach(var root in Roots().Values){
            var paths=new List<string>{root};
            if(Directory.Exists(root))paths.AddRange(Directory.GetDirectories(root).Where(x=>!Link(x)||Managed(x)));
            foreach(var folder in paths){
                string label=Physical(folder);
#if PREVIEW
                label=label.Replace(profile,@"C:\Users\Demo\AppData\Roaming\EIME").Replace(local,@"C:\Users\Demo\AppData\Local\EIME").Replace(Logs(),@"C:\Temp\rime.eime");
#endif
                folders.Children.Add(Line(LabelOf(label,13),Btn("更改位置",()=>Relocate(folder),1)));
            }
        }
        render();
        ShowPage(Frame(Heading(L("选择文件夹后会创建专用子目录。共享同一路径的项目一起迁移。展开分类可查看最大的 20 个文件。磁盘占用按系统返回的已分配字节计算。","A dedicated folder is created under the selected location. Items sharing a folder move together. Expand a category for its 20 largest files. Disk usage counts allocated bytes."),Btn("重新扫描",DiskPage,1,"refresh")),
            Scroll(Stack(Box(totals),Box(Fold("所有数据目录",folders)),tools,Box(body)))));
    }
}
}
