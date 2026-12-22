using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RustV3 {
internal sealed class Score {
    public readonly int Index;
    public int Runs;
    public double Average,Low;
    // Weighted geometric mean of the per-pass averages. Equal percentage
    // gains in slow frames count more than gains in average FPS.
    public double Points { get {return Math.Pow(Average,.4)*Math.Pow(Low,.6);} }
    public Score(int index) {Index=index;}
    public void Add(Capture capture) {
        if(capture==null || !Valid(capture.Average) || !Valid(capture.Low) || capture.Low>capture.Average+.001)
            throw new InvalidDataException("Invalid FPS values in the frame log.");
        Average+=(capture.Average-Average)/(Runs+1);
        Low+=(capture.Low-Low)/(Runs+1);Runs++;
    }
    static bool Valid(double n) {return n>0 && n<=10000;}
}

/// <summary>One comparison across all four presets. Require the complete set of
/// passes before choosing a winner so a cancellation cannot bias the result.</summary>
internal sealed class Comparison {
    internal readonly Score[] Rows=Enumerable.Range(0,4).Select(i=>new Score(i)).ToArray();
    public int Seconds,Passes,Width,Height;
    public DateTime When=DateTime.Now;
    public string HardwareId,SettingsId;
    public Comparison(int seconds,int passes,int width,int height,string hardware,string settings) {
        if((seconds!=15 && seconds!=30 && seconds!=60) || passes<1 || passes>2 || width<1 || height<1)
            throw new InvalidDataException("Unexpected benchmark options.");
        Seconds=seconds;Passes=passes;Width=width;Height=height;HardwareId=hardware;SettingsId=settings;
    }
    public IEnumerable<Score> Ranked {get{return Rows.OrderByDescending(r=>r.Points).ThenByDescending(r=>r.Low).ThenByDescending(r=>r.Average).ThenBy(r=>r.Index==2?0:1);}}
    public bool Complete {get{return Rows.All(s=>s.Runs==Passes);}}
    public int Winner {get{if(!Complete) throw new InvalidOperationException("The comparison is incomplete.");return Ranked.First().Index;}}
    public bool CloseRace {get{return Complete && Ranked.First().Points<Ranked.Skip(1).First().Points*1.03;}}
    public int[] Order {get{return Passes==1?new[]{2,0,1,3}:new[]{2,0,1,3,3,1,0,2};}}
    public bool Matches(string hardware,string settings,int width,int height) {
        return Complete && HardwareId==hardware && SettingsId==settings && Width==width && Height==height;
    }
    public string[] Serialize() {
        if(!Complete) throw new InvalidOperationException("No winner until every profile has finished.");
        var inv=CultureInfo.InvariantCulture;
        return new[]{When.Ticks.ToString(),Seconds.ToString(),Passes.ToString(),Width.ToString(),Height.ToString(),HardwareId,SettingsId}
            .Concat(Rows.Select(r=>r.Average.ToString("R",inv)+"|"+r.Low.ToString("R",inv))).ToArray();
    }
    public static Comparison Read(string file) {
        if(!File.Exists(file)) return null;
        try {
            var a=File.ReadAllLines(file);
            if(a.Length!=11) return null;
            var result=new Comparison(int.Parse(a[1]),int.Parse(a[2]),int.Parse(a[3]),int.Parse(a[4]),a[5],a[6]);
            result.When=new DateTime(long.Parse(a[0]));
            for(int i=0;i<4;i++) {
                var parts=a[7+i].Split('|');
                var c=new Capture{Average=double.Parse(parts[0],CultureInfo.InvariantCulture),Low=double.Parse(parts[1],CultureInfo.InvariantCulture)};
                for(int n=0;n<result.Passes;n++) result.Rows[i].Add(c);
            }
            return result;
        } catch {return null;}
    }
    public string Csv() {
        return "Profile,AverageFPS,OnePercentLowFPS,Score,Passes,SecondsPerPass,Width,Height,Winner\r\n"+
            string.Join("\r\n",Ranked.Select(r=>string.Format(CultureInfo.InvariantCulture,
                "{0},{1:F2},{2:F2},{3:F2},{4},{5},{6},{7},{8}",Profiles.Names[r.Index],r.Average,r.Low,r.Points,Passes,Seconds,Width,Height,r.Index==Winner?"Yes":"No")))+"\r\n";
    }
}

// Temporary script names are generated locally. Never include a path or free text from a user in a command.
internal sealed class TrialFiles : IDisposable {
    readonly string folder;
    readonly string id="rov3"+Guid.NewGuid().ToString("N").Substring(0,16);
    readonly Dictionary<string,string> files=new Dictionary<string,string>();
    readonly List<Setting>[] plans=new List<Setting>[4];
    readonly List<Setting> original;
    public readonly string Rescue;
    public string Backup;
    public bool KeepRescue;
    public TrialFiles(Store store,Config cfg,bool dlss,bool native,Tuning tuning) {
        folder=Path.GetDirectoryName(store.FilePath);
        var allowed=new HashSet<string>(Profiles.Managed().Select(s=>s.Key));
        for(int i=0;i<4;i++) {
            var commands=tuning.Plan(cfg,true,i==3);
            if(!commands.Any(s=>s.Key=="fps.limit")) commands.Add(new Setting("FPS limit","fps.limit",cfg.Get("fps.limit")));
            plans[i]=Profiles.Create(i,dlss,native,commands).Where(s=>cfg.Has(s.Key)).ToList();
        }
        // Reset profile-only overrides between runs, including the reverse pass.
        original=plans.SelectMany(p=>p).GroupBy(s=>s.Key).Select(g=>new Setting(g.First().Name,g.Key,cfg.Get(g.Key))).ToList();
        foreach(var plan in plans) plan.AddRange(original.Where(s=>!plan.Any(p=>p.Key==s.Key)));
        if(!cfg.Has("graphics.drawdistance") || !cfg.Has("graphicssettings.shadowqualitypreset") || !cfg.Has("fps.limit"))
            throw new InvalidDataException("This config lacks core benchmark settings. Save your options in Rust and try again.");
        foreach(var s in original.Concat(plans.SelectMany(p=>p)))
            if(!allowed.Contains(s.Key) || s.Value==null || !Regex.IsMatch(s.Value,@"\A(?:True|False|-?\d+(?:\.\d+)?)\z",RegexOptions.IgnoreCase))
                throw new InvalidDataException("Unexpected value for "+s.Key+". No commands sent.");
        Rescue=id+"reset.cfg";
        try {
            Add(Rescue,"fps.stoplogging\r\n"+Lines(original,false));
            for(int i=0;i<4;i++) {
                Add(Start(i),Lines(plans[i],true)+"fps.startlogging\r\n");
                Add(Finish(i),Lines(plans[i],false));
            }
            Backup=store.Snapshot(original.Select(s=>s.Key),cfg);
        } catch {Dispose();throw;}
    }
    static string Lines(IEnumerable<Setting> plan,bool uncap) {
        return string.Concat(plan.Select(s=>s.Key+" \""+(uncap && s.Key=="fps.limit"?"0":s.Value)+"\"\r\n"));
    }
    public string Start(int profile) {return id+"run"+profile+".cfg";}
    public string Finish(int profile) {return id+"use"+profile+".cfg";}
    void Add(string name,string content) {
        using(var stream=new FileStream(Path.Combine(folder,name),FileMode.CreateNew,FileAccess.Write))
        using(var w=new StreamWriter(stream,new UTF8Encoding(false))) w.Write(content);
        files.Add(name,content);
    }
    public string Command(string name) {
        if(!files.ContainsKey(name) || File.ReadAllText(Path.Combine(folder,name))!=files[name])
            throw new IOException("Temporary test script changed. Comparison stopped.");
        return "global.exec "+name;
    }
    public void Dispose() {
        foreach(var pair in files) {
            if(KeepRescue && pair.Key==Rescue) continue;
            try {
                string path=Path.Combine(folder,pair.Key);
                if(File.Exists(path) && File.ReadAllText(path)==pair.Value) File.Delete(path);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }
}

internal sealed class LogWindow {
    readonly string directory;
    readonly Dictionary<string,string> before;
    static string Stamp(FileInfo info) {return info.Length+"|"+info.LastWriteTimeUtc.Ticks;}
    FileInfo[] Files() {return Directory.Exists(directory)?new DirectoryInfo(directory).GetFiles("*.csv"):new FileInfo[0];}
    public LogWindow(string path) {
        directory=path;
        before=Files().ToDictionary(f=>f.FullName,Stamp,StringComparer.OrdinalIgnoreCase);
    }
    public FileInfo NewLog() {
        var changed=Files().Where(f=>f.Length>0 && (!before.ContainsKey(f.FullName) || before[f.FullName]!=Stamp(f))).ToArray();
        if(changed.Length>1) throw new InvalidDataException("More than one CSV changed during this pass. Stop other loggers and retry.");
        return changed.FirstOrDefault();
    }
    public async Task<Capture> Wait(int seconds,Func<int,Task> wait) {
        string previous="";
        for(int i=0;i<36;i++) {
            await wait(400);
            var f=NewLog();
            if(f==null) continue;
            string stamp=f.FullName+Stamp(f);
            if(stamp==previous) {
                try {return await Task.Run(()=>Capture.Read(f.FullName,seconds));}
                catch(IOException) {if(i==35) throw;}
            }
            previous=stamp;
        }
        throw new IOException("No complete new frame log in Rust\\Diagnostics. Check F1 and fps.startlogging, then retry.");
    }
}

internal interface ITestClient {
    Task Command(string command);
    Task Wait(int ms);
    void Check();
}
internal static class ComparisonRunner {
    public static async Task Run(Comparison result,TrialFiles files,ITestClient client,string logs,bool useWinner,
        Action<int,string> progress) {
        var order=result.Order;
        for(int i=0;i<order.Length;i++) {
            int index=order[i];
            string phase=(i+1)+" / "+order.Length+"    "+Profiles.Names[index];
            client.Check();
            progress(index,phase+"   ·   Setting graphics");
            var log=new LogWindow(logs);
            files.KeepRescue=true;
            await client.Command(files.Command(files.Start(index)));
            // Five-second logger countdown, plus warm-up and a margin for the stop command.
            for(int t=result.Seconds+17;t>0;t--) {
                progress(index,phase+"   ·   "+(t>result.Seconds+2?"Warm-up":t>2?"Sampling":"Finishing")+"   ·   "+t+" s left");
                await client.Wait(1000);
            }
            await client.Command("fps.stoplogging");
            progress(index,phase+"   ·   Reading frame times");
            var capture=await log.Wait(result.Seconds,client.Wait);
            client.Check();
            result.Rows[index].Add(capture);
            progress(-1,phase+"   ·   Recorded");
        }
        client.Check();
        progress(-1,useWinner?"Selecting "+Profiles.Names[result.Winner]:"Restoring the starting settings");
        await client.Command(files.Command(useWinner?files.Finish(result.Winner):files.Rescue));
        await client.Wait(950);
        files.KeepRescue=false;
    }
}
}
