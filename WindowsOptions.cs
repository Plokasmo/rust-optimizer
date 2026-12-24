using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace RustV3 {
// Only the three fixed current-user settings below can be changed. Backups never supply a key path.
internal sealed class WindowsOption {
    public readonly string Name,Warning,Scope,Location;
    public readonly bool Gpu;
    readonly string file;
    readonly Func<object> read;
    readonly Action<object> write;
    readonly int target;
    internal WindowsOption(string folder,string name,string warning,string scope,string location,bool gpu,int goal,Func<object> reader,Action<object> writer) {
        Name=name;Warning=warning;Scope=scope;Location=location;Gpu=gpu;target=goal;read=reader;write=writer;
        using(var sha=SHA256.Create())
            file=Path.Combine(folder,"Windows",BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(location.ToUpperInvariant()))).Replace("-","")+".undo");
    }
#if STORE
    public static WindowsOption[] Options(string home,string cfg) {return new WindowsOption[0];}
#else
    static WindowsOption ForKey(string home,string name,string warning,string scope,string path,string field,bool gpu,int goal) {
        var kind=gpu?RegistryValueKind.String:RegistryValueKind.DWord;
        return new WindowsOption(home,name,warning,scope,@"HKCU\"+path+@"\"+field,gpu,goal,()=>{
            using(var key=Registry.CurrentUser.OpenSubKey(path,false)) {
                if(key==null) return null;
                object value=key.GetValue(field,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                if(value!=null && key.GetValueKind(field)!=kind) throw new InvalidDataException("Windows uses a different value type. Leave this setting unchanged.");
                return value;
            }
        },value=>{
            using(var key=Registry.CurrentUser.CreateSubKey(path)) {
                if(key==null) throw new UnauthorizedAccessException("Windows denied access.");
                if(value==null) key.DeleteValue(field,false);else key.SetValue(field,value,kind);
                key.Flush();
            }
        });
    }
    public static WindowsOption[] Options(string home,string cfg) {
        WindowsOption gpu=null;
        if(!string.IsNullOrEmpty(cfg)) {
            var dir=Path.GetDirectoryName(Path.GetFullPath(cfg));
            if(string.Equals(Path.GetFileName(dir),"cfg",StringComparison.OrdinalIgnoreCase)) {
                var exe=Path.Combine(Path.GetDirectoryName(dir),"RustClient.exe");
                if(File.Exists(exe))
                    gpu=ForKey(home,"High performance GPU","Prefers the faster GPU for Rust. Can increase fan noise, heat and battery drain. A single-GPU PC may see no change.",
                        "RustClient.exe only. Restart Rust to use the preference.",@"Software\Microsoft\DirectX\UserGpuPreferences",exe,true,2);
            }
        }
        return new[]{
            ForKey(home,"Enable Game Mode","Prioritizes gaming. Apps running in the background, including streaming software, may get fewer resources.",
                "All games on your Windows account.",@"Software\Microsoft\GameBar","AutoGameModeEnabled",false,1),
            ForKey(home,"Stop background recording","Turns off Xbox’s rolling capture. You lose the ability to save a clip of the last few moments.",
                "All games on your Windows account. Manual recording stays available.",@"Software\Microsoft\Windows\CurrentVersion\GameDVR","HistoricalCaptureEnabled",false,0),
            gpu
        };
    }
#endif
    public bool HasBackup {get{return File.Exists(file);}}
    static readonly Regex GpuToken=new Regex(@"(^|;)(\s*GpuPreference\s*=\s*)([0-2])(?=\s*(;|$))",RegexOptions.IgnoreCase);
    public static string TuneGpu(string text) {
        text=text??"";
        var matches=GpuToken.Matches(text);
        if(matches.Count>1 || matches.Count==0 && Regex.IsMatch(text,@"(^|;)\s*GpuPreference\s*=",RegexOptions.IgnoreCase))
            throw new InvalidDataException("Unrecognized GPU preference. Check Windows Graphics settings.");
        if(matches.Count==1) {
            var digit=matches[0].Groups[3];
            return text.Substring(0,digit.Index)+"2"+text.Substring(digit.Index+1);
        }
        return text+(text.Length>0 && !text.EndsWith(";")?";":"")+"GpuPreference=2;";
    }
    object Validate(object value) {
        if(value==null) return null;
        if(Gpu) {
            string s=value as string;
            if(s==null || s.Length>16384 || s.Any(char.IsControl)) throw new InvalidDataException("Unexpected GPU preference.");
        } else if(!(value is int) || (int)value<0 || (int)value>1) throw new InvalidDataException("Unexpected Windows switch value.");
        return value;
    }
    public object Current() {return Validate(read());}
    public object Desired(object current) {return Gpu?(object)TuneGpu((string)current):target;}
    public string Describe(object value) {
        if(value==null) return "Windows default";
        if(!Gpu) return (int)value==1?"On":"Off";
        var match=GpuToken.Match((string)value);
        return !match.Success?"Windows default":new[]{"Let Windows decide","Power saving","High performance"}[int.Parse(match.Groups[3].Value)];
    }
    string Pack(object value) {
        if(value==null) return "-";
        return Gpu?"s"+Convert.ToBase64String(Encoding.UTF8.GetBytes((string)value)):"i"+value;
    }
    object Unpack(string data) {
        if(data=="-") return null;
        if(Gpu && data.StartsWith("s")) return Validate(new UTF8Encoding(false,true).GetString(Convert.FromBase64String(data.Substring(1))));
        if(!Gpu && (data=="i0" || data=="i1")) return data=="i1"?1:0;
        throw new InvalidDataException("Invalid Windows backup. Nothing changed.");
    }
    string Digest(string body) {
        using(var sha=SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(Location.ToUpperInvariant()+"\n"+body)));
    }
    void Snapshot(object original) {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string body=Pack(original);
        string temporary=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllLines(temporary,new[]{body,Digest(body)});
            File.Move(temporary,file);
        } finally {if(File.Exists(temporary)) File.Delete(temporary);}
        if(!object.Equals(Original(),original)) throw new IOException("Backup verification failed.");
    }
    public object Original() {
        var lines=File.ReadAllLines(file);
        if(lines.Length!=2 || Digest(lines[0])!=lines[1]) throw new InvalidDataException("Windows backup is damaged. Nothing changed.");
        return Unpack(lines[0]);
    }
    public void Change(bool undo,object reviewed) {
        var before=Current();
        if(!object.Equals(before,reviewed)) throw new IOException("The setting changed during review. Check it again.");
        object next;
        if(undo) {
            next=Original();
            if(object.Equals(before,next)) {File.Delete(file);return;}
            if(!object.Equals(before,Desired(next))) throw new IOException("The Windows preference changed outside this app. Your later edits have been preserved.");
        } else {
            if(HasBackup) throw new IOException("Undo the previous change first.");
            next=Desired(before);
            if(object.Equals(before,next)) return;
            Snapshot(before);
        }
        try {
            if(!object.Equals(Current(),before)) throw new IOException("Windows updated the setting. Try again.");
            write(next);
            if(!object.Equals(Current(),next)) throw new IOException("Windows did not keep the new value. The backup is available for Undo.");
        } catch {
            if(!undo && object.Equals(Current(),before)) File.Delete(file);
            throw;
        }
        if(undo) File.Delete(file);
    }
}
}
