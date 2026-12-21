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
    static readonly string[] dictFiles={"custom_emoji.dict.yaml","custom_phrase.txt"};
    sealed class Entry {
        public string Word{get;set;} public string Code{get;set;} public int Weight{get;set;}
        public string Key{get{return Word+"\t"+Code;}}
        public override string ToString(){return Key+"\t"+Weight;}
    }
    Entry ParseEntry(string line,bool fixedCode,bool validate=true){
        string[] parts=line.Split('\t');int weight=10000;
        if(parts.Length<2||parts.Length>3||parts.Length==3&&!int.TryParse(parts[2],out weight)||weight<1)
            throw new FormatException(L("请用制表符分隔词条、编码和正整数权重。","Use tab-separated text, code and positive integer weight."));
        string word=parts[0].Trim(),code=parts[1].Trim();
        if(validate&&(word.Length==0||word.Length>128||word.StartsWith("#")||word=="..."||word.Any(char.IsControl)||code=="ii"||code.Length>100||
            !Regex.IsMatch(code,fixedCode?"^[a-z]+$":"^[a-z]+( [a-z]+)*$")))
            throw new FormatException(L("请检查词条和编码。编码仅用小写字母，拼音音节间用空格。ii 已保留。","Check text and lowercase code. Separate pinyin syllables with spaces. ii is reserved."));
        return new Entry{Word=word,Code=code,Weight=weight};
    }
    List<Entry> ParseList(string source,bool fixedCode,bool validate){
        var rows=source.TrimStart('\ufeff').Replace("\r","").Split('\n');
        return rows.Skip(Array.FindIndex(rows,s=>s.Trim()=="...")+1).Where(s=>!string.IsNullOrWhiteSpace(s)&&!s.StartsWith("#")).Select(s=>ParseEntry(s,fixedCode,validate)).ToList();
    }
    static string Table(IEnumerable<Entry> entries){return string.Join("\n",entries)+"\n";}
    Map DictionaryFiles(string learned,string phrases){
        var files=new Map();
        if(learned!=null){
            string version="version: \""+DateTime.UtcNow.Ticks+"\"";
            files[dictFiles[0]]="# Rime dictionary\n# encoding: utf-8\n---\nname: custom_emoji\n"+version+"\nsort: by_weight\n...\n"+learned;
            files["luna_pinyin.extended.dict.yaml"]=Regex.Replace(Read(At("luna_pinyin.extended.dict.yaml")),"(?m)^version:.*$",version);
        }
        if(phrases!=null)files[dictFiles[1]]="# EIME · UTF-8\n"+phrases;
        return files;
    }
    Window Editor(Entry item,bool fixedCode,Action<Entry> commit){
        var word=Field(item==null?"":item.Word,double.NaN);
        var code=Field(item==null?"":item.Code,double.NaN);
        var weight=Field(item==null?(fixedCode?"10000":"20000"):item.Weight.ToString(),double.NaN);
        Window win=null;
        var ok=Btn("完成",()=>{
            try{
                var entry=ParseEntry(word.Text+"\t"+Regex.Replace(code.Text.Trim().ToLowerInvariant(),@"\s+"," ")+"\t"+weight.Text,fixedCode);
                commit(entry);win.Close();
            }catch(Exception e){MessageBox.Show(win,e.Message);}
        },2,"check");ok.IsDefault=true;
        win=Dialog(item==null?"添加词条":"编辑",Box(Stack(LabelOf(T("词条")),word,LabelOf(T(fixedCode?"快捷编码":"拼音编码")),code,LabelOf(T("权重")),weight,
            Line(new Border(),Row(Btn("取消",()=>win.Close()),ok)))));
        win.Loaded+=(s,e)=>word.Focus();return win;
    }
    ListView TableView(string[] headers,string[] properties,int[] widths){
        var grid=new GridView{AllowsColumnReorder=false};
        for(int i=0;i<headers.Length;i++)grid.Columns.Add(new GridViewColumn{Header=T(headers[i]),Width=widths[i],DisplayMemberBinding=new System.Windows.Data.Binding(properties[i])});
        var headerStyle=Templated(typeof(GridViewColumnHeader),headerTemplate);
        headerStyle.Setters.Add(new Setter(Control.BackgroundProperty,soft));
        headerStyle.Setters.Add(new Setter(Control.ForegroundProperty,ink));
        headerStyle.Setters.Add(new Setter(Control.HeightProperty,36.0));
        headerStyle.Setters.Add(new Setter(Control.BorderBrushProperty,edge));
        grid.ColumnHeaderContainerStyle=headerStyle;
        var list=new ListView{View=grid,BorderThickness=new Thickness(0),Background=paper,Foreground=ink,FontSize=15,SelectionMode=SelectionMode.Single};
        var style=Templated(typeof(ListViewItem),rowTemplate);style.Setters.Add(new Setter(Control.HeightProperty,46.0));
        list.ItemContainerStyle=style;
        VirtualizingPanel.SetIsVirtualizing(list,true);VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
        ScrollViewer.SetCanContentScroll(list,true);return list;
    }
    void DictionaryPage(){
        string revision=Revision(Snapshot());
        var sets=dictFiles.Select((name,i)=>ParseList(Read(At(name)),i==1,false)).ToArray();
        var orig=sets.Select(x=>Table(x)).ToArray();
        int kind=0,sort=0;string query="";
        var history=new List<Tuple<int,List<Entry>>>();
        Action draw=null;
        Action push=()=>{history.Add(Tuple.Create(kind,sets[kind].ToList()));if(history.Count>30)history.RemoveAt(0);unsaved=true;};
        draw=()=>{
            var list=TableView(new[]{"词条",kind==0?"拼音编码":"快捷编码","权重"},new[]{"Word","Code","Weight"},new[]{340,290,145});
            Action filter=()=>{
                string k=query.Trim().ToLowerInvariant();
                var data=sets[kind].Where(x=>x.Word.ToLowerInvariant().Contains(k)||x.Code.Contains(k)||x.Code.Replace(" ","").Contains(k));
                if(sort==1)data=data.OrderBy(x=>x.Code);
                if(sort==2)data=data.OrderByDescending(x=>x.Weight);
                list.ItemsSource=data.ToList();
            };
            var search=Field(query,200);search.TextChanged+=(s,e)=>{query=search.Text;filter();};
            search.ToolTip=T("搜索词条或编码");
            Action<Entry> edit=item=>Editor(item,kind==1,entry=>{
                if(sets[kind].Any(x=>x!=item&&x.Key==entry.Key))throw new Exception(T("词条与编码已存在。"));
                push();if(item==null){sets[kind].Insert(0,entry);query="";sort=0;}else sets[kind][sets[kind].IndexOf(item)]=entry;
                draw();
            }).ShowDialog();
            var modify=Btn("编辑",()=>edit((Entry)list.SelectedItem),0,"edit");
            var remove=Btn("删除",()=>{
                var item=(Entry)list.SelectedItem;
                if(item!=null&&Ask(T("删除")+" “"+item.Word+"”?")){push();sets[kind].Remove(item);draw();}
            },0,"del");
            modify.IsEnabled=remove.IsEnabled=false;
            list.SelectionChanged+=(s,e)=>modify.IsEnabled=remove.IsEnabled=list.SelectedItem!=null;
            list.MouseDoubleClick+=(s,e)=>{if(list.SelectedItem!=null)edit((Entry)list.SelectedItem);};
            Action<int> tab=n=>{kind=n;query="";draw();};
            var undo=Btn("撤销",()=>{var last=history.Last();kind=last.Item1;sets[kind]=last.Item2;history.RemoveAt(history.Count-1);unsaved=history.Any();draw();},0,"backup");
            undo.IsEnabled=history.Any();
            var save=Btn("保存并部署",async()=>{
                var changed=sets.Select((rows,i)=>Table(rows)==orig[i]?null:Table(rows)).ToArray();
                if(changed.Any(x=>x!=null))await SaveChanges(DictionaryFiles(changed[0],changed[1]),revision);
                unsaved=false;DictionaryPage();
            },2,"check");save.IsEnabled=unsaved;
            var import=Btn("导入",()=>{
                string text=OpenText("TSV / TXT / YAML|*.tsv;*.txt;*.yaml");if(text==null)return;
                var rows=ParseList(text,kind==1,true);
                if(rows.Count==0||!Ask(L("合并词条并更新重复项权重？","Merge entries and update duplicate weights?")+"  "+rows.Count))return;
                push();sets[kind]=sets[kind].Concat(rows).GroupBy(x=>x.Key).Select(g=>g.Last()).ToList();query="";draw();
            },0,"import");
            var tools=Line(Row(Btn(T("可学习词条")+"  "+sets[0].Count,()=>tab(0),kind==0?1:0),Btn(T("固定短语")+"  "+sets[1].Count,()=>tab(1),kind==1?1:0)),
                Row(import,Btn("导出",()=>SaveAs(kind==1?"phrases.tsv":"learned.tsv",Table(sets[kind])),0,"export"),Btn("添加词条",()=>edit(null),1,"add")));
            var info=kind==0?L("可学习词条随主词库一起编译。多音节用空格分隔，例如 shu ru fa。权重越大，初始排序通常越靠前。","Learnable entries join the main dictionary. Separate syllables with spaces, as in shu ru fa. Higher weights usually rank first."):
                L("固定短语适合邮箱、落款或常用句。输入完整的快捷编码后，短语会出现在候选中。","Use a short code for a signature, email address or sentence. Type the entire code to see the phrase.");
            var bar=Line(Row(Glyph("search",sub,17),search,Info(info),Choices(new[]{"词库顺序","编码顺序","权重从高到低"},sort,i=>{sort=i;filter();},140)),Row(modify,remove));
            filter();
            ShowPage(Frame(Stack(Heading(L("双击词条编辑，保存前可以撤销。","Double-click to edit. Undo changes before saving."),undo,save),tools),Box(Frame(bar,list))));
        };
        draw();
    }
}
}
