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
    async void ArchiveDialog(bool restore){
        string path;
        if(restore){
            var d=new OpenFileDialog{Filter="EIME |*.zip"};
            if(d.ShowDialog(this)!=true||!Ask(L("仅导入可信的 EIME 备份。压缩包可能含可执行的 Lua 脚本。将替换所有现有数据，导入前会另存恢复包。继续吗？","Only restore trusted EIME backups. They may contain executable Lua scripts. All current data will be replaced after a recovery copy is saved. Continue?")))return;
            path=d.FileName;
        }else{
            var d=new SaveFileDialog{FileName="EIME-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip",Filter="EIME |*.zip"};
            if(d.ShowDialog(this)!=true)return;path=d.FileName;
        }
        string result=null;
        await Busy(async()=>{result=await Task.Run(()=>Transfer(path,restore));});
        if(restore){LoadLook();Navigate("backup");}
        MessageBox.Show(this,(restore?L("已恢复。导入前的备份","Restored. Previous data saved to"):L("已导出并校验。请妥善保管未加密的压缩包。","Export verified. Keep this unencrypted archive private."))+"\n"+result,"EIME");
    }
    async void ReviewToggle(){
        await Busy(()=>ReviewSetting(new Map{{"enabled",!Reviewing()}}));Navigate(pageId);
    }
    void DeleteBackup(string name){
        using(StoreLock())DeleteSnapshot(name);
    }
    void DeleteSnapshot(string name){
        if(!History().Contains(name))throw new IOException(name);
        string dir=At("backups",name);
        if(Link(dir)||Directory.GetDirectories(dir).Length>0||Directory.GetFiles(dir).Any(f=>Link(f)||!Files.Contains(Path.GetFileName(f))))throw new IOException(dir);
        foreach(string file in Directory.GetFiles(dir))File.Delete(file);
        Directory.Delete(dir);
    }
    void BackupPage(){
        Func<string,string,UIElement,UIElement> line=(name,help,actions)=>Line(Row(LabelOf(T(name),15),Info(help)),actions);
        var review=Reviewing();
        var legacy=Stack(line("导入 Rime-input-count",L("读取日汇总、分钟流水和月归档，旧文件保持原样。","Read daily totals, minutes and monthly archives without changing the originals."),Btn("选择目录",async()=>{await Busy(()=>ChooseLegacy());BackupPage();},1,"import")));
        legacy.Children.Add(line(L("恢复旧明细","Recover legacy details"),L("从旧项目 ZIP 导入 keylog 和 keylog_ts。按日核对，只补齐缺少的日期，不覆盖已有明细。","Restore keylog and keylog_ts from a legacy ZIP. Only missing days are added."),Btn("导入 ZIP",ChooseDetails,1,"import")));
        if(Read(At("stats","legacy.path")).Trim()!="")legacy.Children.Add(Btn("解除关联",()=>{if(Ask(L("保留已导入的汇总并停止读取旧明细？","Keep imported totals and disconnect legacy details?"))){Atomic(At("stats","legacy.path"),"");BackupPage();}}));
        var rows=Stack();var history=History();
        foreach(var name in history){
            var stamp=DateTime.ParseExact(name,"yyyyMMdd-HHmmss-fff",Inv);
            rows.Children.Add(Line(LabelOf(stamp.ToString("yyyy-MM-dd    HH:mm:ss.fff",Inv)),Row(
                Btn("恢复",async()=>{if(Ask(L("恢复所选配置？当前配置会先备份。","Restore this snapshot after backing up current settings?"))){await Busy(()=>Restore(name));BackupPage();}},0,"backup"),
                Btn("删除",()=>{if(Ask(L("永久删除这份配置备份？","Permanently delete this snapshot?")+"\n"+name,true)){DeleteBackup(name);BackupPage();}},0,"del"))));
        }
        var prefs=Row(Btn("导入",async()=>{
            var text=OpenText("EIME |*.json");if(text==null)return;
            var incoming=json.Deserialize<Map>(text);if(!incoming.ContainsKey("pageSize"))throw new InvalidDataException();
            var p=Preferences(true);foreach(var pair in incoming)p[pair.Key]=pair.Value;
            if(Ask(L("应用可信的偏好文件并部署？","Apply these trusted preferences and deploy?"))){await SaveChanges(Config(p),Revision(Snapshot()));BackupPage();}
        },0,"import"),Btn("导出",()=>SaveAs("eime-profile.json",json.Serialize(Preferences())),0,"export"));
        ShowPage(Frame(Heading(L("EIME 的配置、学习记录和统计保存在本机。","EIME stores settings, learning and statistics locally.")),Scroll(Stack(
            Box(line("全量数据包",L("包含词库、学习权重、统计、时间戳、选词明细、配置、备份、缓存和日志。ZIP 未加密，选词明细仍受 Windows 账户保护。外部旧目录仅保存关联。","Includes dictionaries, learning, statistics, timestamps, protected selections, settings, backups, cache and logs. ZIP is unencrypted. Selections remain tied to your Windows account. External folders are linked only."),
                Row(Btn("导入 ZIP",()=>ArchiveDialog(true),1,"import"),Btn("导出 ZIP",()=>ArchiveDialog(false),2,"export"))),soft),
            Box(Stack(LabelOf(T("迁移与维护"),18,primary,true),
                line("中文选词明细",L("仅保存符合条件的拼音与选词键，使用当前 Windows 账户保护。","Eligible pinyin and selection keys are protected by your Windows account."),Btn(review?"停止记录":"开启选词明细",ReviewToggle,1)),
                review?null:line("清除选词明细",L("保留统计数字与时间戳。","Keep counts and timestamps."),Btn("清除",()=>ClearReview(),0,"del")),
                line("同步用户词典",L("使用 Rime 本地同步目录合并学习记录。","Merge learned words using Rime local sync."),Btn("立即同步",async()=>{await Busy(()=>Deploy("/sync"));BackupPage();},0,"refresh")),
                line("重新部署",L("手动修改方案与 Lua 后重新编译并载入。","Rebuild after editing schemas and Lua."),Btn("重新部署",async()=>{await Busy(()=>Deploy());BackupPage();},0,"refresh")),
                line("输入偏好",L("仅导入或导出偏好，不包含词库和统计。","Preferences only. Excludes dictionaries and usage."),prefs))),
            Box(Fold("导入 Rime-input-count",legacy)),Box(Stack(Row(LabelOf(T("配置备份")+"   ·   "+history.Length,18,primary,true),Info(L("保存前自动备份词库和偏好，恢复时保留统计和学习记录。","Automatic snapshots of settings and dictionaries. Restoring keeps counters and learning."))),rows))))));
    }
}
}
