using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace RustV3 {
// Only app-owned event names and typed values belong here. Never persist free-form
// input, server addresses, Steam accounts, config contents or exception messages.
internal static class Activity {
    static readonly object Gate=new object();
    internal static string Folder {get;private set;}
    static string Stamp(string format) {return DateTime.UtcNow.ToString(format,CultureInfo.InvariantCulture);}
    internal static void Start(string folder) {
        Folder=folder;
        if(folder==null) return;
        Log("Started "+Release.Number);
        try {
            var cutoff=DateTime.UtcNow.AddDays(-30);
            foreach(string path in Directory.EnumerateFiles(Folder,"*.log")) {
                if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path),@"\A(?:activity-\d{4}-\d{2}-\d{2}|crash-\d{8}-\d{6}-[a-f0-9]{32})\.log\z") &&
                   File.GetLastWriteTimeUtc(path)<cutoff) File.Delete(path);
            }
        } catch { /* Diagnostics must never prevent startup. */ }
    }
    static void Append(string name,string line) {
        if(Folder==null) return;
        try {
            lock(Gate) {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(Path.Combine(Folder,name),Stamp("o")+"  "+line+Environment.NewLine,Encoding.UTF8);
            }
        } catch { }
    }
    internal static void Log(string text) {Append("activity-"+Stamp("yyyy-MM-dd")+".log",text);}
    internal static void Error(string area,Exception error,bool fatal=false) {
        if(Folder==null || error==null) return;
        try {
            var details=new StringBuilder((fatal?"CRASH ":"Error ")+area+"  "+Release.Number);
            for(int i=0;i<5 && error!=null;i++,error=error.InnerException) {
                details.Append("  ").Append(error.GetType().Name).Append(" 0x").Append(error.HResult.ToString("X8"));
                foreach(var frame in new StackTrace(error,false).GetFrames() ?? new StackFrame[0]) {
                    var method=frame.GetMethod();
                    if(method!=null && method.DeclaringType!=null && method.DeclaringType.Assembly==typeof(Activity).Assembly)
                        details.Append(" / ").Append(method.DeclaringType.Name).Append('.').Append(method.Name).Append('+').Append(frame.GetILOffset());
                }
            }
            Log(details.ToString());
            if(fatal) Append("crash-"+Stamp("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".log",details.ToString());
        } catch { }
    }
}
internal static class Integrity {
    internal static string Hash(Stream stream) {
        using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }
}
}
