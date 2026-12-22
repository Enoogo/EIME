using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.Web.Script.Serialization;
namespace Eime {
using Map=Dictionary<string,object>;
using Series=SortedDictionary<string,long[]>;
sealed partial class Studio {
    static void Require(bool ok,string test){
        if(!ok)throw new Exception(test);
        Console.WriteLine("OK "+test);
    }
    static void ProbeStats() {
        var src=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","stats-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(src,"input_count_raw"));
        Directory.CreateDirectory(Path.Combine(src,"keylog"));
        File.WriteAllText(Path.Combine(src,"input_count.txt"),
            "day=20241130 day_words=88 day_keys=160\nday=20240231 day_words=100 day_keys=100\n");
        File.WriteAllText(Path.Combine(src,"input_count_raw","202411.txt"),"e=202411302359 w=2 k=7\ninvalid\n");
        File.WriteAllText(Path.Combine(src,"input_count_raw.txt"),"e=202412010000 w=5 k=11\ne=202412010001 w=2 k=3\n");
        File.WriteAllText(Path.Combine(src,"input_count_raw.tmp"),"e=202412010000 w=3 k=4\ne=202412010061 w=4 k=6\n");
        Directory.CreateDirectory(Path.Combine(src,"keylog_ts"));
        File.WriteAllText(Path.Combine(src,"keylog_ts","20241201.txt"),"000012345\n000112345\n");
        File.WriteAllText(Path.Combine(src,"keylog","20241201.txt"),"0000\tsample-1\n0001\tsample-2\n");
        var files=Directory.GetFiles(src,"*",SearchOption.AllDirectories).ToDictionary(k=>k,File.ReadAllText);
        var d=new Series();var m=new Series();
        Legacy(src,d,m);
        Require(m.Count==3&&d.Count==2,"three valid minutes and two days");
        Require(d["20241130"][0]==88&&d["20241130"][1]==160,"day summary priority");
        Require(m["202412010000"][0]==8&&m["202412010000"][1]==15,"tmp merged with single file");
        Require(d["20241201"][0]==10&&d["20241201"][1]==18,"missing day fallback and invalid dates");
        Require(Serialize(d).Contains("20241201 10 18"),"snapshot serialization");
        var studio=new Studio(new string[0]);
        studio.TestAt(src);
        Require(files.All(x=>File.ReadAllText(x.Key)==x.Value),"legacy sources unchanged");
        studio.Close();
    }
    void TestAt(string src){
        var path=At("stats","legacy.path");
        var prior=Read(path);
        Atomic(path,src);
        var request=new Map{{"d1","20241201"},{"d2","20241201"},{"m1",0},{"m2",0},{"action","keys"}};
        string result=json.Serialize(Detail(request));
        Require(result.Contains("sample-1")&&!result.Contains("sample-2"),"local detail range");
        request["action"]="times";
        result=json.Serialize(Detail(request));
        Require(result.Contains("00:00:12.345")&&!result.Contains("00:01:12.345"),"legacy timestamps isolated");
        Atomic(path,prior);
        string marker=Path.Combine(home,"..","review-sample.txt");
        if(File.Exists(marker)) {
            var log=File.ReadAllLines(File.ReadAllText(marker));
            var plain=String.Concat(log.Select(l=>ReviewLine(l.Substring(13))));
            Require(plain.Contains("nihao\tSpace")&&plain.Contains("ceshi\t1")&&!plain.Contains("cancel")&&!plain.Contains("ii")&&!plain.Contains("你好")&&!plain.Contains("hspn")&&!plain.Contains("木"),"Only pinyin selections in the desktop reader");
            Require(plain.Contains("yi\tSpace")&&!plain.Contains("phhhzz")&&!plain.Contains("钇"),"Filtered selection keeps only pinyin and the selection key");
        }
        string now=DateTime.Now.ToString("yyyyMMdd");
        var counter=At("stats",now.Substring(0,6)+".counts");
        var old=Read(counter);
        Atomic(counter,now+"1044 5 11 1\n"+now+"1044 7 12 0\n");
        var stats=json.Deserialize<Map>(json.Serialize(Today()));
        Require(Convert.ToInt32(stats["words"])==12&&Convert.ToInt32(stats["keys"])==22,"today and query rollback");
        Atomic(counter,old);
        var disk=ScanUsage();
        Require(disk.groups.Count==19 && disk.program>0 && disk.user>0,"storage categories");
        Require(disk.groups.Single(b=>b.id=="phrase").size==new FileInfo(At("custom_phrase.txt")).Length,"phrase size");
        Require(disk.groups.Single(b=>b.id=="times").size==Directory.GetFiles(At("stats"),"*.times").Sum(name=>new FileInfo(name).Length),"timestamps size");
        Require(disk.userAllocated>0 && disk.programAllocated>0,"allocated byte counts");
        Require(disk.userAllocated==disk.groups.Where(b=>b.id!="program").Sum(b=>b.allocated),"disk allocation accounting");
        Require(disk.user==disk.groups.Where(b=>b.id!="program").Sum(b=>b.size),"storage accounting");
        bool denied=false;
        try{AccessLocation(new Map{{"id","untrusted"},{"action","open"}});}catch(Exception){denied=true;}
        Require(denied,"unknown paths rejected");
        var original=Snapshot();
        Require(Revision(original)==Revision(Snapshot()),"stable revision");
        var invalid=new Map{{"revision","stale"},{"files",new Map{{"settings.yaml","view: minute"}}}};
        bool stale=false;
        try { Apply(invalid).GetAwaiter().GetResult(); } catch(Exception){stale=true;}
        Require(stale&&Revision(Snapshot())==Revision(original),"write conflict detection");
        var request2=new Map{{"revision",Revision(original)},{"files",new Map{{"settings.yaml","view: minute\nkeylog_timestamp: true\n"}}}};
        Apply(request2).GetAwaiter().GetResult();
        Require(Read(At("settings.yaml")).Contains("view: minute"),"chart options applied without deployment");
        Atomic(At("settings.yaml"),original["settings.yaml"]);
    }
}
}
