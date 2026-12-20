using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Eime {
using Map = Dictionary<string,object>;
sealed partial class Studio : Form {
    const string Origin = "https://eime.local/";
    readonly WebView2 view = new WebView2();
    readonly string section;
    bool unsaved;
    readonly string home = AppDomain.CurrentDomain.BaseDirectory;
    readonly string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EIME");
    readonly string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EIME");
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 64000000 };
    static readonly Encoding Utf = new UTF8Encoding(false);
    static readonly string Version = typeof(Studio).Assembly.GetName().Version.ToString(3);
    [STAThread]
    static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#if PREVIEW
        if(args.Length==1 && args[0]=="/test-stats"){ProbeStats();return;}
#endif
        Application.Run(new Studio(args));
    }
    Studio(string[] args) {
        string arg = args.Length==0 ? "" : args[0];
        section = arg=="/dict" ? "dict" : arg=="/stats" ? "stats" : arg=="/expert" ? "expert" : arg=="/options" ? "options" : arg=="/backup" ? "backup" : arg=="/storage" ? "storage" : "home";
#if PREVIEW
        profile=Path.Combine(home,"..","preview","EIME");
        local=Path.Combine(home,"..","preview","local");
        ClientSize=new Size(1390,938);
        Opacity=0;
        ShowInTaskbar=false;
#else
        using(var g=CreateGraphics()) {
            var scale=g.DpiX/96f;
            var area=Screen.PrimaryScreen.WorkingArea;
            ClientSize=new Size(Math.Min(area.Width-48,(int)(1220*scale)), Math.Min(area.Height-78,(int)(825*scale)));
        }
#endif
        MinimumSize=new Size(880,640);
        StartPosition=FormStartPosition.CenterScreen;
        Text="EIME  ·  Enoogo IME";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Color.FromArgb(246,249,247);
        view.Dock=DockStyle.Fill;
        view.DefaultBackgroundColor=BackColor;
        Controls.Add(view);
        Shown+=Ready;
        FormClosing+=(s,e)=>{
            if(changing) {e.Cancel=true;return;}
            if(unsaved && e.CloseReason==CloseReason.UserClosing)
                e.Cancel=MessageBox.Show(this,"有尚未保存的词库或偏好修改。确认放弃并退出吗？",
                    "EIME",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes;
        };
    }
    async void Ready(object sender,EventArgs args) {
        try {
            Directory.CreateDirectory(profile);
            Directory.CreateDirectory(local);
#if !PREVIEW
            if (!File.Exists(At("build","default.yaml"))) await Deploy();
#endif
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(local,"WebView"));
            await view.EnsureCoreWebView2Async(env);
            var core=view.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.SetVirtualHostNameToFolderMapping("eime.local",Path.Combine(home,"ui"),CoreWebView2HostResourceAccessKind.DenyCors);
            core.NavigationStarting+=(s,e)=>{ e.Cancel=e.Uri!=Origin+"index.html"; };
            core.NewWindowRequested+=(s,e)=>{ e.Handled=true; };
            core.PermissionRequested+=(s,e)=>{e.State=CoreWebView2PermissionState.Deny;};
            core.DownloadStarting+=(s,e)=>{e.Cancel=true;};
            core.WebMessageReceived+=Message;
#if PREVIEW
            view.ZoomFactor=0.79;
            core.NavigationCompleted+=PreviewReady;
#endif
            core.Navigate(Origin+"index.html");
        } catch(Exception ex) {
#if PREVIEW
            Console.Error.WriteLine(ex);
#else
            MessageBox.Show("设置窗口无法启动。请检查 WebView2 运行时和 EIME 部署状态。\n"+ex.Message,"EIME",MessageBoxButtons.OK,MessageBoxIcon.Warning);
#endif
            Close();
        }
    }
    string At(params string[] relative) {return Path.Combine(profile,Path.Combine(relative));}
    static string Get(Map m,string k) {return m.ContainsKey(k) ? Convert.ToString(m[k]) : "";}
    async void Message(object sender,CoreWebView2WebMessageReceivedEventArgs e) {
        if(e.Source!=Origin+"index.html") return;
        int id=-1;
        try {
            var m=json.Deserialize<Map>(e.WebMessageAsJson);
            id=Convert.ToInt32(m["id"]);
            string op=Get(m,"op");
            var data=m["data"] as Map ?? new Map();
            var result=await Dispatch(op,data);
            if(!IsDisposed) view.CoreWebView2.PostWebMessageAsJson(json.Serialize(new{id=id,result=result}));
        } catch(Exception ex) {
            if(!IsDisposed) view.CoreWebView2.PostWebMessageAsJson(json.Serialize(new{id=id,error=ex.Message}));
        }
    }
    async Task<object> Dispatch(string op,Map data) {
        switch(op) {
        case "dirty": unsaved=Convert.ToBoolean(data["value"]);return true;
        case "load": return State();
        case "storage": return await ScanAsync();
        case "location": return AccessLocation(data);
        case "today": return await Task.Run(()=>Today());
        case "stats": return await Task.Run(()=>ReadStats());
        case "detail": return await Task.Run(()=>Detail(data));
        case "export": return Export(data);
        case "import": return Import();
        case "folder": Process.Start(new ProcessStartInfo("explorer.exe","\""+profile+"\"")); return true;
        case "server": Process.Start(Path.Combine(home,"EimeServer.exe"));return true;
        case "help": Process.Start("https://github.com/Enoogo/EIME#readme");return true;
        case "history": return History();
#if PREVIEW
        case "shot": return await Shot(Get(data,"name"));
        case "finish": BeginInvoke((Action)Close);return true;
#endif
        }
        if(changing) throw new Exception("另一项更改正在进行，请稍后重试。");
        changing=true;
        try {
            switch(op) {
              case "apply": return await Apply(data);
              case "restore": return await Restore(Get(data,"name"));
              case "rebuild": await Deploy();return State();
              case "review": return await ReviewSetting(data);
              case "clearReview": return ClearReview();
              case "legacy": return await ChooseLegacy();
              case "unlink":
                Atomic(At("stats","legacy.path"),"");
                return State();
              case "sync": await Deploy("/sync");return State();
              default: throw new InvalidOperationException("未知操作");
            }
        } finally {changing=false;}
    }
    object Import() {
        using(var pick=new OpenFileDialog{Filter="词库和偏好|*.txt;*.tsv;*.yaml;*.json|所有文件|*.*",RestoreDirectory=true}) {
            if(pick.ShowDialog(this)!=DialogResult.OK) return null;
            if(new FileInfo(pick.FileName).Length>8000000) throw new Exception("单次导入上限为 8 MB。");
            return new{name=Path.GetFileName(pick.FileName),source=File.ReadAllText(pick.FileName,new UTF8Encoding(false,true))};
        }
    }
    object Export(Map data) {
        string file=Get(data,"name");
        if(file!="phrases.tsv" && file!="learned.tsv" && file!="daily.csv" && file!="minutes.csv" && file!="eime-profile.json")
            throw new Exception("不支持的导出格式。");
        using(var save=new SaveFileDialog{FileName=file,OverwritePrompt=true,RestoreDirectory=true,Filter="数据文件|*"+Path.GetExtension(file)}) {
            if(save.ShowDialog(this)!=DialogResult.OK) return false;
            File.WriteAllText(save.FileName,Get(data,"source"),new UTF8Encoding(file.EndsWith(".csv")));
            return true;
        }
    }
}
}
