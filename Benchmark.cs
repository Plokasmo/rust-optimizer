using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace RustV3 {
internal sealed class Capture {
    public double Average,Low,FrameMs,Ping=-1,Duration;
    public int Count,Skipped;
    public double[] Peaks;
    public string Name,Source;
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static string[] Fields(string line,char delim) {
        if(!line.Contains("\"")) return line.Split(delim);
        var values=new List<string>();var b=new StringBuilder();bool quoted=false;
        foreach(char ch in line) {
            if(ch=='"') quoted=!quoted;
            else if(ch==delim && !quoted) {values.Add(b.ToString());b.Clear();}
            else b.Append(ch);
        }
        values.Add(b.ToString());return values.ToArray();
    }
    static bool Number(string field,char delimiter,out double value) {
        string s=field.Trim().TrimEnd('m','s','M','S',' ');
        if(delimiter!=',') s=s.Replace(',','.');
        return double.TryParse(s,NumberStyles.Float,Inv,out value) && !double.IsNaN(value) && !double.IsInfinity(value);
    }
    /// <summary>Compute FPS from elapsed frame time in milliseconds. The 1% low
    /// uses the mean duration of the slowest 1% of frames, rounded up to a whole
    /// frame. Inverting each frame first would give fast frames too much weight.</summary>
    public static Capture Parse(TextReader reader,string label,int secondsToKeep=0) {
        char sep=',';
        int index=-1,pingIndex=-1;
        string heading="";
        bool fps=false,seconds=false;
        for(int i=0;i<16 && index<0;i++) {
            var line=reader.ReadLine(); if(line==null) break;
            if(line.Length>65536) throw new InvalidDataException("This CSV has an unusually long header.");
            sep=new[]{';','\t',','}.OrderByDescending(d=>line.Count(ch=>ch==d)).First();
            var fields=Fields(line,sep);
            var labels=fields.Select(s=>Regex.Replace(s.ToLowerInvariant(),"[^a-z0-9]","")).ToArray();
            const string frameHeader=@"^(?:raw|total|client|cpu)?(?:frametime|frameduration|deltatime|unscaleddeltatime|msbetweenpresents|timeperframe|msperframe|framems)(?:in)?(?<unit>ms|s|secs?|seconds?|milliseconds?)?$";
            index=Array.FindIndex(labels,s=>Regex.IsMatch(s,frameHeader));
            if(index<0) {
                index=Array.FindIndex(labels,s=>s=="fps" || s=="framespersecond" || s=="clientfps" || s=="framerate");
                fps=index>=0;
            }
            if(index>=0) {
                heading=fields[index].Trim();
                seconds=Regex.Match(labels[index],frameHeader).Groups["unit"].Value.StartsWith("s",StringComparison.Ordinal);
                pingIndex=Array.FindIndex(labels,s=>s=="ping" || s=="pingms" || s=="latencyms");
            }
        }
        if(index<0) throw new InvalidDataException("No frame-time or FPS column found. Pick a Rust FPS log with a header.");
        var frames=new List<double>();
        int skipped=0,pings=0;double sum=0;
        var pingSamples=secondsToKeep>0 && pingIndex>=0?new List<double>():null;
        string row;
        while((row=reader.ReadLine())!=null) {
            if(String.IsNullOrWhiteSpace(row)) continue;
            if(row.Length>65536 || frames.Count+skipped>=2000000) throw new InvalidDataException("Use a shorter capture.");
            var fields=Fields(row,sep);
            double f;
            if(fields.Length<=index || !Number(fields[index],sep,out f) || f<=0) {skipped++;continue;}
            if(fps) f=1000/f;else if(seconds) f*=1000;
            if(f>600000 || f<0.001) {skipped++;continue;}
            frames.Add(f);
            double p;
            if(pingIndex>=0 && fields.Length>pingIndex && Number(fields[pingIndex],sep,out p) && p>=0 && p<60000) {
                sum+=p;pings++;
            } else p=-1;
            if(pingSamples!=null) pingSamples.Add(p);
        }
        if(frames.Count<100 || skipped>frames.Count/4) throw new InvalidDataException("Too few valid frames. Record at least 100 frames and stop logging before import.");
        if(secondsToKeep>0) {
            double elapsed=frames.Sum();
            if(elapsed<(secondsToKeep+7)*1000 || elapsed>(secondsToKeep+24)*1000 || skipped>frames.Count*.02)
                throw new InvalidDataException("Unexpected recording length or missing frames. Repeat the test in a loaded scene.");
            // Work back from the end. Discard console opening and keep a fixed window after warm-up.
            int end=frames.Count; double tail=0;
            while(end>0 && tail<2000) tail+=frames[--end];
            int begin=end;double duration=0;
            while(begin>0 && duration<secondsToKeep*1000) duration+=frames[--begin];
            if(end-begin<100 || duration<secondsToKeep*1000 || elapsed-tail-duration<4000)
                throw new InvalidDataException("Insufficient stable frames after warm-up. Retry after the scene has loaded.");
            frames.RemoveRange(end,frames.Count-end);frames.RemoveRange(0,begin);
            sum=0;pings=0;
            if(pingSamples!=null) for(int i=begin;i<end;i++) if(pingSamples[i]>=0) {sum+=pingSamples[i];pings++;}
        }
        var result=new Capture{Name=label,Count=frames.Count,Skipped=skipped,Source=heading};
        if(pings>0) result.Ping=sum/pings;
        result.Peaks=new double[100];
        // Keep only the slowest 1% in a min-heap. Frame order stays intact for the chart.
        var slow=new double[(frames.Count+99)/100];
        double total=0;int tiny=0;
        for(int i=0;i<frames.Count;i++) {
            double ms=frames[i];total+=ms;if(ms<0.1) tiny++;
            int bin=i*100/frames.Count;
            result.Peaks[bin]=Math.Max(result.Peaks[bin],ms);
            if(ms<=slow[0]) continue;
            int pos=0;
            while(pos*2+1<slow.Length) {
                int child=pos*2+1;
                if(child+1<slow.Length && slow[child+1]<slow[child]) child++;
                if(slow[child]>=ms) break;
                slow[pos]=slow[child];pos=child;
            }
            slow[pos]=ms;
        }
        if(tiny>frames.Count/2) throw new InvalidDataException("Frame units are unclear. Use a Frame Time (ms), Frame Time (s) or FPS header.");
        result.FrameMs=total/frames.Count;result.Average=1000/result.FrameMs;
        result.Duration=total/1000;result.Low=1000/slow.Average();
        return result;
    }
    public static Capture Read(string path,int secondsToKeep=0) {
        using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
            if(file.Length>128*1024*1024) throw new InvalidDataException("Capture exceeds 128 MB. Try a shorter run.");
            using(var reader=new StreamReader(file)) return Parse(reader,Path.GetFileName(path),secondsToKeep);
        }
    }
    public string SaveBaseline() {return Average.ToString("R",Inv)+"|"+Low.ToString("R",Inv)+"|"+Name;}
    public static Capture Baseline(string data) {
        var p=data.Split('|');double avg,low;
        if(p.Length!=3 || !Number(p[0],',',out avg) || !Number(p[1],',',out low) || avg<=0 || low<=0) return null;
        return new Capture{Average=avg,Low=low,Name=p[2]};
    }
    public static string Delta(double a,double b) {
        return ((a/b-1)*100).ToString("+0.0;-0.0;0.0")+"%";
    }
    public static FileInfo Latest(string folder) {
        if(String.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
        return new DirectoryInfo(folder).EnumerateFiles("*.csv").Where(x=>x.Length>0).OrderByDescending(x=>x.LastWriteTimeUtc).FirstOrDefault();
    }
}
internal partial class Optimizer {
    Capture current,baseline;
    string lastLog="";
    bool reading;
    TextBlock captureInfo,benchAdvice,comparison,graphLabel;
    readonly TextBlock[] benchStats=new TextBlock[4];
    Button pin,clearBaseline,latest,browseLog;
    Grid plot;
    string Diagnostics {
        get {return store==null?"":Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(store.FilePath)),"Diagnostics");}
    }
    string BaselineFile {get{return Path.Combine(home,"fps-baseline.txt");}}
    void BuildBench() {
        var parent=BuildComparison(Get<StackPanel>("BenchPage"));
        if(File.Exists(BaselineFile)) try {baseline=Capture.Baseline(File.ReadAllText(BaselineFile));} catch {}
        var start=ActionButton("Copy start",()=>CopyLogCommand("fps.startlogging"));
        var stop=ActionButton("Copy stop",()=>CopyLogCommand("fps.stoplogging"));
        parent.Children.Add(Pair(Label("Record a run in Rust",19,true),Strip(start,stop),6));
        parent.Children.Add(Label("Paste the start command in F1. Wait five seconds, play the same route for 60 seconds, then paste the stop command in F1. New CSVs in Rust’s Diagnostics folder load here automatically."));
        var metricsGrid=new UniformGrid{Rows=1,Margin=new Thickness(-5,15,-5,14)};
        parent.Children.Add(metricsGrid);
        var names=new[]{"AVERAGE FPS","1% LOW FPS","AVG FRAME TIME","AVG PING"};
        for(int i=0;i<4;i++) {
            var c=Card(metricsGrid);
            ((Border)c.Parent).Margin=new Thickness(5,0,5,0);
            c.Children.Add(new TextBlock{Text=names[i],Style=(Style)win.Resources["Kicker"]});
            benchStats[i]=Label("—",23,true);c.Children.Add(benchStats[i]);
        }
        var card=Card(parent);
        latest=ActionButton("Load latest",()=>{lastLog="";DiscoverLogs(true);});
        browseLog=ActionButton("Import CSV",()=>{
            var picker=new OpenFileDialog{Title="Choose a Rust frame log",Filter="CSV files|*.csv"};
            if(Directory.Exists(Diagnostics)) picker.InitialDirectory=Diagnostics;
            if(picker.ShowDialog(win)==true) ImportLog(picker.FileName);
        });
        captureInfo=Label("Waiting for your first recording.",14,true);
        card.Children.Add(Pair(captureInfo,Strip(latest,browseLog)));
        plot=new Grid{Height=78,Background=ColorOf("141518"),Margin=new Thickness(0,12,0,7),ClipToBounds=true};
        card.Children.Add(plot);
        graphLabel=Label("");card.Children.Add(graphLabel);
        card.Children.Add(new Border{Style=(Style)win.Resources["Rule"]});
        pin=ActionButton("Set baseline",()=>{
            if(current==null) return;
            Directory.CreateDirectory(home);File.WriteAllText(BaselineFile,current.SaveBaseline());
            baseline=current;ShowCapture();
        });
        clearBaseline=ActionButton("Clear",()=>{File.Delete(BaselineFile);baseline=null;ShowCapture();},"Flat");
        comparison=Label("",14,true);
        card.Children.Add(Pair(comparison,Strip(pin,clearBaseline)));
        benchAdvice=Label("");benchAdvice.Margin=new Thickness(0,6,0,0);card.Children.Add(benchAdvice);
        ShowCapture();
    }
    void CopyLogCommand(string cmd) {
        Clipboard.SetText(cmd);
        Flash("Copied "+cmd+". Open F1 in Rust, paste and press Enter.");
    }
    void DiscoverLogs(bool explicitRequest=false) {
        if(reading || comparing || !manualBench) return;
        try {
            var latestFile=Capture.Latest(Diagnostics);
            if(latestFile==null) {
                if(explicitRequest) Flash("No CSV found in Rust’s Diagnostics folder. Stop logging first or choose Import CSV.");
                return;
            }
            string stamp=latestFile.FullName+"|"+latestFile.LastWriteTimeUtc.Ticks+"|"+latestFile.Length;
            if(stamp==lastLog) return;
            if(!explicitRequest && (DateTime.UtcNow-latestFile.LastWriteTimeUtc).TotalSeconds<1.5) return;
            lastLog=stamp;
            ImportLog(latestFile.FullName);
        } catch(Exception ex) {if(explicitRequest) Flash(ex.Message);}
    }
    async void ImportLog(string path) {
        if(reading) return;
        reading=true;pin.IsEnabled=latest.IsEnabled=browseLog.IsEnabled=false;
        captureInfo.Text="Reading "+Path.GetFileName(path)+"…";
        try {
            current=await Task.Run(()=>Capture.Read(path));Activity.Log("Imported frame log");
            ShowCapture();
        } catch(Exception e) {
            current=null;ShowCapture();
            Activity.Error("Frame log",e);captureInfo.Text="Could not read log. "+e.Message;
        } finally {reading=false;latest.IsEnabled=browseLog.IsEnabled=true;}
    }
    void ShowCapture() {
        var c=current;
        plot.Children.Clear();
        pin.IsEnabled=c!=null;clearBaseline.IsEnabled=baseline!=null;
        foreach(var stat in benchStats) stat.Text="—";
        comparison.Text=baseline==null?"Save one run to compare the next.":"Baseline   /   "+baseline.Average.ToString("0.#")+" FPS   ·   "+baseline.Low.ToString("0.#")+" low";
        comparison.ToolTip=baseline==null?null:baseline.Name;
        if(c==null) {
            var empty=Label("Your frame-time chart will appear here.");
            empty.HorizontalAlignment=HorizontalAlignment.Center;plot.Children.Add(empty);
            graphLabel.Text="Each bar shows the slowest frame in 1% of the run. Lower is better.";
            benchAdvice.Text="Keep the server, route and settings consistent. Change one option between runs.";return;
        }
        benchStats[0].Text=c.Average.ToString("0.0");benchStats[1].Text=c.Low.ToString("0.0");
        benchStats[2].Text=c.FrameMs.ToString("0.00")+" ms";
        benchStats[3].Text=c.Ping<0?"—":c.Ping.ToString("0.#")+" ms";
        captureInfo.Text=c.Name+"   /   "+c.Count+" frames   ·   "+c.Duration.ToString("0.#")+" s";
        captureInfo.ToolTip=c.Source+"   /   "+c.Skipped+" rows skipped";
        var bars=new UniformGrid{Rows=1,Columns=100};
        double max=c.Peaks.Max();
        foreach(var peak in c.Peaks)
            bars.Children.Add(new Border{Background=peak>c.FrameMs*2?Red:ColorOf("89909D"),Height=Math.Max(2,75*peak/max),
                Margin=new Thickness(1,0,1,0),VerticalAlignment=VerticalAlignment.Bottom,ToolTip=peak.ToString("0.00")+" ms"});
        plot.Children.Add(bars);
        graphLabel.Text="Peak frame time by segment   ·   Worst "+max.ToString("0.0")+" ms   ·   Red marks more than twice the average.";
        if(baseline!=null) comparison.Text="vs baseline   /   FPS "+Capture.Delta(c.Average,baseline.Average)+"    ·    1% low "+Capture.Delta(c.Low,baseline.Low);
        benchAdvice.Text=c.Duration<30?"Short capture. Use at least 30 seconds for a steadier comparison.":c.Low<c.Average*.6?
            "Large frame-time spikes. Retest after loading finishes, then check memory pressure and particle detail.":
            "Compare the average and the 1% low on the same route. A higher low means smoother slow frames.";
    }
}
}
