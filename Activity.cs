using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace RustV3 {
/// <summary>One human-readable failure, reused by the viewer, clipboard and on-disk report.</summary>
internal sealed class Issue {
    internal readonly string When,Level,Area,Reason,Next,Reference,Technical;
    internal Issue(string when,string level,string area,string reason,string next,string reference,string details) {
        When=when;Level=level;Area=area;Reason=reason;Next=next;Reference=reference;
        Technical="Reference  "+Reference+"    Build  "+details;
    }
    internal string Text {get{return When+"  ["+Level+"]  "+Area+Environment.NewLine+Reason+Environment.NewLine+
        "Next step  "+Next+Environment.NewLine+Technical;}}

    // Load only complete records written in this format. A truncated final write
    // must not hide earlier reports or prevent the next launch.
    internal static Issue Parse(string block) {
        var lines=block.Split(new[]{'\n'},4);
        if(lines.Length!=4 || !lines[2].StartsWith("Next step  ") ||
            !lines[3].Contains("\nException  ")) return null;
        var match=Regex.Match(lines[0],@"\A(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d UTC)  \[(ERROR|CRASH)\]  (.{1,140})\z");
        var header=Regex.Match(lines[3],@"\AReference  ([A-F0-9]{8}-[0-9]{3,})    Build  ");
        if(!match.Success || !header.Success) return null;
        return new Issue(match.Groups[1].Value,match.Groups[2].Value,match.Groups[3].Value,
            lines[1],lines[2].Substring("Next step  ".Length),header.Groups[1].Value,
            lines[3].Substring(header.Length).Replace("\n",Environment.NewLine));
    }
}

/// <summary>Local diagnostics. Callers pass fixed action names and typed values only.</summary>
/// <remarks>Never log paths, free-form input, account details, addresses, clipboard data
/// or exception messages. Formatted messages and Exception.ToString() can contain all of these.</remarks>
internal static class Activity {
    static readonly object Gate=new object();
    static readonly List<Issue> issues=new List<Issue>();
    static readonly Regex owned=new Regex(@"\A(?:(?:activity|errors)-\d{4}-\d{2}-\d{2}|crash-\d{8}-\d{6}-[a-f0-9]{32})\.log\z");
    internal const int Limit=30;
    internal static string Folder {get;private set;}
    internal static bool DiskProblem {get;private set;}
    internal static int Count {get;private set;}
    static string session;
    internal static Issue[] Recent() {lock(Gate) return issues.ToArray();}
    static string Day(DateTime time) {return time.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    internal static void Start(string folder) {
        lock(Gate) {
            Folder=folder;issues.Clear();Count=0;DiskProblem=false;
            session=Guid.NewGuid().ToString("N").Substring(0,8).ToUpperInvariant();
            if(folder==null) return;
            Log("Started "+Release.Number);
            try {
                var cutoff=DateTime.UtcNow.AddDays(-30);
                var files=Directory.EnumerateFiles(Folder,"*.log").Where(f=>owned.IsMatch(Path.GetFileName(f)))
                    .OrderByDescending(f=>f,StringComparer.Ordinal).ToArray();
                foreach(string file in files) {
                    try {
                        if(File.GetLastWriteTimeUtc(file)<cutoff) File.Delete(file);
                        else if(issues.Count<Limit && Path.GetFileName(file).StartsWith("errors-")) ReadTail(file);
                    } catch {DiskProblem=true;}
                }
            } catch {DiskProblem=true;}
        }
    }
    static void ReadTail(string file) {
        using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) {
            input.Position=Math.Max(0,input.Length-131072);
            using(var reader=new StreamReader(input,Encoding.UTF8)) {
                // Delimit both ends. Ignore partial records on either side of a
                // complete one, even if a process stopped halfway through a line.
                string text=reader.ReadToEnd().Replace("\r\n","\n");
                foreach(var block in text.Split(new[]{"\nBegin report\n"},StringSplitOptions.None).Skip(1).Reverse()) {
                    int end=block.IndexOf("\nEnd report\n",StringComparison.Ordinal);
                    if(end<0) continue;
                    var item=Issue.Parse(block.Substring(0,end));
                    if(item!=null) issues.Add(item);
                    if(issues.Count>=Limit) break;
                }
            }
        }
    }
    // Called with Gate held so concurrent UI, network and crash writers cannot
    // interleave lines or disagree on a reference number at midnight.
    static void Append(string name,string text) {
        try {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder,name),text+Environment.NewLine,Encoding.UTF8);
        } catch {DiskProblem=true;}
    }
    static void Line(DateTime now,string level,string text) {
        Append("activity-"+Day(now)+".log",now.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture)+
            " UTC  ["+level+"]  "+session+"  "+text.Replace('\r',' ').Replace('\n',' '));
    }
    internal static void Log(string text) {lock(Gate) if(Folder!=null) Line(DateTime.UtcNow,"INFO",text??"");}
    internal static void Warn(string text) {lock(Gate) if(Folder!=null) Line(DateTime.UtcNow,"WARN",text??"");}

    static string[] Explain(string area,Exception cause) {
        if(area=="Send to F1")
            return new[]{"The F1 command could not be confirmed.","Check the game console before retrying. Close menus and chat, then start with F1 closed."};
        if(area=="Read binds" || area=="Save bind" || area=="Undo bind")
            return new[]{"Rust key bindings could not be read or changed.","Close Rust, choose the correct client.cfg and reload keys. Keep your key backups."};
        if(area=="Rollback Windows preference" || area=="Restore Windows preference" || area=="Restore Steam options")
            return new[]{"A previous setting could not be restored.","Close Rust, review PC & Steam and retry Restore all. Keep your backups."};
        if(cause is UnauthorizedAccessException || cause is System.Security.SecurityException)
            return new[]{"Windows denied access.","Check folder permissions and Windows Protection History. Leave security features enabled."};
        if(cause is FileNotFoundException || cause is DirectoryNotFoundException)
            return new[]{"A required file or folder is missing.","Check the selected path. Keep all files from the same installation together."};
        if(area=="Read release" || area=="Install update" && cause is InvalidDataException)
            return new[]{"The update could not be verified.","Retry from Updates. Do not run an installer that failed verification."};
        if(area=="Crosshair overlay")
            return new[]{"The overlay stopped.","Use borderless mode, then enable the overlay again under Crosshair."};
        if(area=="Benchmark recovery" || area=="Benchmark rescue script")
            return new[]{"The benchmark could not complete its recovery.","Follow the recovery prompt in Benchmarks or close Rust and restore the pre-test backup."};
        if(area=="Benchmark" || area=="Frame log")
            return new[]{"The frame recording could not be completed or read.","Stop other FPS loggers and retry with a loaded scene. Use a completed CSV for imports."};
        if(area=="Wipe calendar" || cause is System.Net.WebException || cause is TimeoutException)
            return new[]{"The service did not return a usable response.","Check your connection and retry later. Check your PC clock if a schedule looks outdated."};
        if(area=="Load game settings" || area=="Apply" || area=="Boost")
            return new[]{"The game settings could not be read or changed.","Close Rust, check client.cfg under the app title and review your settings again."};
        if(area=="Read crosshair settings" || area=="Read saved profile" || area=="Reopen profile" || area=="Profile editor")
            return new[]{"The saved design or profile could not be used.","Keep a copy of the original file. Try another design or a fresh export."};
        if(cause is IOException)
            return new[]{"A file operation could not finish.","Check available disk space and close other programs using the file, then retry."};
        return new[]{"The operation stopped unexpectedly.","Reopen the app and retry. If it happens again, review and share this report."};
    }

    /// <summary>Correlate an activity line, a detailed error and an optional crash file.
    /// Expected cancellations stay in the activity stream. Diagnostics must never throw.</summary>
    internal static void Error(string area,Exception error,bool fatal=false) {
        if(error==null || Folder==null) return;
        try {
            if(!fatal && error is OperationCanceledException) {Log(area+" canceled");return;}
            var trace=new StringBuilder();var cause=error;
            for(int i=0;i<5 && error!=null;i++,error=error.InnerException) {
                cause=error;
                trace.AppendLine().Append(i==0?"Exception  ":"Caused by  ").Append(error.GetType().Name)
                    .Append("  0x").Append(error.HResult.ToString("X8"));
                int shown=0;
                foreach(var frame in new StackTrace(error,false).GetFrames() ?? new StackFrame[0]) {
                    var method=frame.GetMethod();
                    if(method==null || method.DeclaringType==null || method.DeclaringType.Assembly!=typeof(Activity).Assembly) continue;
                    trace.AppendLine().Append("    at ").Append(method.DeclaringType.Name).Append('.').Append(method.Name);
                    if(frame.GetILOffset()>=0) trace.Append("  IL+").Append(frame.GetILOffset());
                    if(++shown==8) break;
                }
            }
            var help=Explain(area,cause);
            lock(Gate) {
                if(Folder==null) return;
                var now=DateTime.UtcNow;
                var id=session+"-"+(++Count).ToString("D3",CultureInfo.InvariantCulture);
                var level=fatal?"CRASH":"ERROR";
                var item=new Issue(now.ToString("yyyy-MM-dd HH:mm:ss 'UTC'",CultureInfo.InvariantCulture),level,
                    area.Replace('\r',' ').Replace('\n',' '),help[0],help[1],id,Release.Number+trace.ToString());
                issues.Insert(0,item);
                if(issues.Count>Limit) issues.RemoveAt(Limit);
                Line(now,level,id+"  "+item.Area+"  "+cause.GetType().Name);
                // Start on a fresh block even after an interrupted previous write.
                Append("errors-"+Day(now)+".log",Environment.NewLine+"Begin report"+Environment.NewLine+item.Text+Environment.NewLine+"End report");
                if(fatal) Append("crash-"+now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N")+".log",item.Text);
            }
        } catch { /* Logging must not turn a recoverable failure into a crash. */ }
    }
}
internal static class Integrity {
    internal static string Hash(Stream stream) {
        using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }
}
}
