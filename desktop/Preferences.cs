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
    object[][] Groups(){return json.Deserialize<object[][]>(Resource("preferences.json"));}
    Map Preferences(bool reset=false){
        var p=new Map();
        foreach(var group in Groups())foreach(object[] f in (object[])group[1])p[(string)f[0]]=f[2];
        if(!reset&&!string.IsNullOrWhiteSpace(Read(At("preferences.json"))))foreach(var x in json.Deserialize<Map>(Read(At("preferences.json"))))p[x.Key]=x.Value;
        p.Remove("strokeTab"); // Retired in 1.3.5. Do not re-export an old switch.
        p["count"]=Read(At("counting.txt")).Trim()!="off";
        p["timestamp"]=!Regex.IsMatch(Read(At("settings.yaml")),@"(?m)^keylog_timestamp:\s*false");
        return p;
    }
    string[] Tokens(object v){return Regex.Split(v.ToString().Trim(),@"[，,\s]+").Where(x=>x!="").Distinct().ToArray();}
    string Yaml(Map data,Map extra,string name){
        if(extra.ContainsKey(name))foreach(var kv in (Map)extra[name])data[kv.Key]=kv.Value;
        return "patch:\n"+string.Concat(data.Select(kv=>"  "+json.Serialize(kv.Key)+": "+json.Serialize(kv.Value)+"\n"));
    }
    Map Config(Map p){
        p.Remove("strokeTab");
        var groups=Groups();
        foreach(var group in groups)foreach(object[] f in (object[])group[1]){
            var key=f[0].ToString();object v=p[key],opt=f.Length>3?f[3]:null;
            if(v==null||v.GetType()!=f[2].GetType()||
                v is int&&((int)v<(int)((object[])opt)[0]||(int)v>(int)((object[])opt)[1])||
                v is string&&(v.ToString().Length>(opt is string?32000:128)||
                opt is object[]&&!((object[])opt).Contains(v)||opt is Map&&!((Map)opt).ContainsKey(v.ToString()))||
                key.ToLowerInvariant().EndsWith("font")&&string.IsNullOrWhiteSpace((string)v))
                throw new ArgumentException(T((string)f[1])+L(" 的值无效"," is invalid"));
        }
        if((int)p["max_width"]!=0&&(int)p["max_width"]<(int)p["min_width"])throw new ArgumentException(T("最大宽度不能小于最小宽度。"));
        var extra=json.Deserialize<Map>((string)p["extra"]);
        if(extra==null||extra.Any(kv=>!new[]{"luna","weasel","default"}.Contains(kv.Key)||!(kv.Value is Map)))throw new ArgumentException(T("请检查追加补丁的 JSON 格式。"));
        var schemas=Tokens("luna_pinyin_simp,"+p["schemas"]);
        if(schemas.Any(x=>!Regex.IsMatch(x,@"^[a-zA-Z0-9_-]+$")))throw new ArgumentException("Schema ID");
        var cfg=new Map{{"menu/page_size",p["pageSize"]},{"schema_list",schemas.Select(s=>new{schema=s}).ToArray()},
            {"switcher",new{hotkeys=new[]{p["hotkey"]}}},{"ascii_composer/switch_key",new{Shift_L=p["left"],Shift_R=p["right"]}}};
        if((bool)p["brackets"])cfg["key_binder/bindings/+"]=new[]{new{when="paging",accept="bracketleft",send="Page_Up"},new{when="has_menu",accept="bracketright",send="Page_Down"}};
        var luna=new Map{{"translator/dictionary","luna_pinyin.extended"},{"translator/user_dict","luna_pinyin"},
            {"engine/translators/+",new[]{"lua_translator@*eime_count"}},{"punctuator/digit_separators",""},{"eime/digit",p["digit"]},
            {"translator/enable_user_dict",p["learn"]},{"translator/enable_sentence",p["sentence"]},{"translator/enable_completion",p["completion"]},
            {"custom_phrase/enable_completion",p["phraseCompletion"]},{"custom_phrase/initial_quality",p["quality"]}};
        var switches=new List<Map>();
        foreach(var row in new[]{"ascii_mode ascii 中文 西文","full_shape full 半角 全角","zh_simp simple 漢字 汉字","ascii_punct punct 。， ．，"}){
            string[] a=row.Split(' ');
            switches.Add(new Map{{"name",a[0]},{"reset",(bool)p[a[1]]?1:0},{"states",a.Skip(2).ToArray()}});
        }
        luna["switches"]=switches;
        var algebra=((object[])groups[5][1]).Cast<object[]>().Select(f=>(string)f[0]).Where(k=>(bool)p[k]).ToList();
        bool custom=algebra.Count!=0;
        foreach(var pair in new[]{"short abbreviation","correction spelling_correction","keys key_correction"}){
            var parts=pair.Split(' ');if((bool)p[parts[0]])algebra.Add(parts[1]);else custom=true;
        }
        if(custom)luna["speller/algebra"]=algebra.Count==0?(object)new string[0]:new{__patch=algebra.Select(k=>"pinyin:/"+k).ToArray()};
        var apps=new Dictionary<string,Map>();
        foreach(string category in new[]{"englishApps","inlineApps"})foreach(var app in Tokens(p[category]).Select(x=>x.ToLowerInvariant())){
            if(!Regex.IsMatch(app,@"^[\w.\-]+\.exe$"))throw new ArgumentException(app);
            if(!apps.ContainsKey(app))apps[app]=new Map();
            apps[app][category=="englishApps"?"ascii_mode":"inline_preedit"]=true;
        }
        var w=new Map{{"app_options",apps},{"global_ascii",p["global"]},{"show_notifications",p["notify"]},{"show_notifications_time",p["notice"]}};
        foreach(var pair in ("color_scheme:theme font_point:fontSize font_face:font horizontal:horizontal label_font_face:labelFont label_font_point:labelSize label_format:labelFormat "+
            "comment_font_face:commentFont comment_font_point:commentSize inline_preedit:inline hover_type:hover paging_on_scroll:scroll vertical_auto_reverse:reverse "+
            "vertical_text:vertical vertical_text_left_to_right:ltr vertical_text_with_wrap:wrap fullscreen:fullscreen preedit_type:preedit display_tray_icon:tray mark_text:mark candidate_abbreviate_length:abbrev").Split(' ')){
            var parts=pair.Split(':');w["style/"+parts[0]]=p[parts[1]];
        }
        foreach(object[] f in (object[])groups[6][1])w["style/layout/"+f[0]]=p[(string)f[0]];
        return new Map{{"default.custom.yaml",Yaml(cfg,extra,"default")},{"luna_pinyin_simp.custom.yaml",Yaml(luna,extra,"luna")},
            {"weasel.custom.yaml",Yaml(w,extra,"weasel")},{"preferences.json",json.Serialize(p)},{"counting.txt",(bool)p["count"]?"on":"off"},
            {"settings.yaml",Setting(Read(At("settings.yaml")),"keylog_timestamp",p["timestamp"])}};
    }
    static string Setting(string text,string name,object value){
        string line=name+": "+value.ToString().ToLowerInvariant();
        var pattern=new Regex("(?m)^"+Regex.Escape(name)+":.*$");
        return pattern.IsMatch(text)?pattern.Replace(text,line):text.TrimEnd()+"\n"+line+"\n";
    }
    async Task SaveChanges(Map files,string revision){
        await Busy(()=>Apply(new Map{{"files",files},{"revision",revision}}));
        unsaved=false;
    }
    void Options(bool advanced,Map values=null,string original=null){
        string revision=original??Revision(Snapshot());
        var p=values??Preferences();var all=Groups();
        var groups=advanced?all.Skip(4):all.Take(4);
        var body=Stack();var sample=Stack();
        var save=Btn("保存并部署",async()=>{await SaveChanges(Config(p),revision);Options(advanced);},2,"check");
        save.IsEnabled=unsaved;
        Action refresh=()=>{
            sample.Children.Clear();
            if(!(p["pageSize"] is int&&p["fontSize"] is int&&p["labelSize"] is int&&p["candidate_spacing"] is int))return;
            bool horizontal=(bool)p["horizontal"];
            var list=horizontal?Row():Stack();
            var palette=new Dictionary<string,string>{{"google","#3975ce"},{"google_plus","#dd4b39"},{"aqua","#047df5"},{"azure","#2462a5"},{"ink","#252525"},{"android","#7bac51"},{"youtube","#ce2828"}};
            var theme=Get(p,"theme");var tone=palette.ContainsKey(theme)?ColorOf(palette[theme]):primary;
            for(int i=0;i<Math.Min(5,(int)p["pageSize"]);i++){
                var word=LabelOf(new[]{"你好","你号","拟好","你","尼"}[i],Math.Max(6,Math.Min(72,(int)p["fontSize"]))*1.33,i==0?Brushes.White:ink);
                if(Get(p,"font").Trim()!="")word.FontFamily=new FontFamily(Get(p,"font"));
                var item=Box(Row(LabelOf(Get(p,"labelFormat").Replace("%s",(i+1).ToString()),Math.Max(1,Math.Min(72,(int)p["labelSize"]))*1.33,i==0?Brushes.White:sub),word),i==0?tone:Brushes.Transparent,3);
                item.CornerRadius=new CornerRadius(p["round_corner"] is int?Math.Max(0,Math.Min(60,(int)p["round_corner"])):4);
                int gap=Math.Min(60,Math.Max(0,(int)p["candidate_spacing"]));
                item.Margin=Pad(horizontal?gap/2:1,horizontal?1:gap/2);list.Children.Add(item);
            }
            sample.Children.Add(new Viewbox{StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Child=Stack(LabelOf("ni hao",16,sub),list)});
            sample.Children.Add(LabelOf(theme+"   ·   "+p["pageSize"],13,sub));
        };
        foreach(var group in groups){
            var panel=Stack();
            foreach(object[] f in (object[])group[1]){
                string key=(string)f[0],label=T((string)f[1]);var v=p[key];var opt=f.Length>3?f[3]:null;
                var name=Row(LabelOf(label),f.Length>4?Info((string)f[4]):null);
                Action<object> change=x=>{p[key]=x;unsaved=true;save.IsEnabled=true;refresh();};
                UIElement widget;
                if(v is bool)widget=Toggle("",(bool)v,b=>change(b));
                else if(v is string&&(opt is object[]||opt is Map)){
                    var keys=opt is Map?((Map)opt).Keys.ToArray():((object[])opt).Cast<string>().ToArray();
                    widget=Choices(keys.Select(k=>opt is Map?(string)((Map)opt)[k]:k),Array.IndexOf(keys,v),i=>change(keys[i]),175);
                }else{
                    var box=Field(v.ToString(),opt is string?double.NaN:v is int?90:175,opt is string);
                    if(opt is string)box.Height=key=="extra"?165:68;
                    box.TextChanged+=(s,e)=>{int n;change(f[2] is int&&int.TryParse(box.Text,out n)?(object)n:box.Text);};
                    widget=box;
                }
                panel.Children.Add(opt is string?(UIElement)Stack(name,widget):Line(name,widget));
            }
            body.Children.Add(Box(advanced?(UIElement)Fold((string)group[0],panel,group==all[4]):Stack(LabelOf(T((string)group[0]),18,primary,true),panel)));
        }
        if(advanced)body.Children.Add(Btn("打开用户文件夹",()=>Process.Start(profile),1,"folder"));
        var aside=Stack(Box(Stack(Row(LabelOf(T("候选窗预览"),17,ink,true),Info(L("示意预览，实际效果以部署后的候选窗为准。","Sample only. Deploy to see the final candidate window."))),sample,
            Btn(advanced?"返回输入偏好":"更多设置",()=>Navigate(advanced?"options":"expert"),1,"right"))));
        aside.Width=265;aside.VerticalAlignment=VerticalAlignment.Top;
        refresh();
        var reset=Btn("恢复本页默认",()=>{
            var defaults=Preferences(true);
            foreach(var g in groups)foreach(object[] f in (object[])g[1])p[(string)f[0]]=defaults[(string)f[0]];
            unsaved=true;Options(advanced,p,revision);
        });
        ShowPage(Frame(Heading(advanced?L("调整拼音规则、布局与扩展方案。每次部署前自动备份。","Configure learning, layout and schemas. Changes are backed up before deployment."):L("选择输入方式、候选窗口与快捷键。","Choose input behavior, candidate window and shortcuts."),reset,save),Line(Scroll(body),aside)));
    }
}
}
