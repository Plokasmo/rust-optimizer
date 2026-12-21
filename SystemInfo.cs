using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace RustV3 {
internal class Game {
    public const string Relative = @"cfg\client.cfg";
    public static bool Running() {
        foreach (string exe in new[]{"RustClient","Rust","RustClient_EAC"}) {
            var processes=Process.GetProcessesByName(exe);
            foreach(var p in processes) p.Dispose();
            if (processes.Length!=0) return true;
        }
        return false;
    }
    public static string RegistryString(string key,string name) {
        try { return (Registry.GetValue(key,name,"") as string ?? "").Trim(); }
        catch {return "";}
    }
    public static IEnumerable<string> SteamFolders() {
        return new[]{
            RegistryString(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath"),
            RegistryString(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam")
        }.Where(p=>!String.IsNullOrEmpty(p) && Path.IsPathRooted(p)).Distinct(StringComparer.OrdinalIgnoreCase);
    }
    public static string SteamExe() {
        return SteamFolders().Select(p=>Path.Combine(p,"steam.exe")).FirstOrDefault(File.Exists);
    }
    public static string Locate(string saved) {
        if (File.Exists(saved)) return saved;
        var dirs = SteamFolders().ToList();
        foreach(var root in dirs.ToArray()) {
            try {
                string vdf=File.ReadAllText(Path.Combine(root,@"steamapps\libraryfolders.vdf"));
                foreach(Match m in Regex.Matches(vdf,"\"path\"\\s*\"([^\"]+)\"",RegexOptions.IgnoreCase))
                    dirs.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
        foreach(string d in dirs) {
            var file=Path.Combine(d,@"steamapps\common\Rust",Relative);
            if(File.Exists(file)) return Path.GetFullPath(file);
        }
        return "";
    }
    public static bool Plugin(string config,string pattern) {
        if(!File.Exists(config)) return false;
        try {
            var dir=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(config)),@"RustClient_Data\Plugins\x86_64");
            return Directory.Exists(dir) && Directory.EnumerateFiles(dir,pattern).Any();
        } catch {return false;}
    }
    public static string Flags(int width,int height,bool borderless=false) {
        if(width<640 || width>16384 || height<480 || height>8640)
            throw new ArgumentException("Enter a width from 640 to 16384 and a height from 480 to 8640.");
        return "-screen-width "+width+" -screen-height "+height+" -screen-fullscreen 1 -window-mode "+(borderless?"borderless":"exclusive");
    }
}

internal class Hardware {
    internal string Cpu="Unknown CPU", Gpu="Unknown GPU";
    internal int Ram, Vram, Threads;
    internal long PhysicalMB;
    internal bool Rtx {get {return Regex.IsMatch(Gpu,@"\bRTX\b",RegexOptions.IgnoreCase);}}
    public bool CanDlss(string config,Config cfg) {
        return Rtx && cfg.Has("graphics.dlss") && Game.Plugin(config,"nvngx_dlss.dll");
    }
    public string Fsr(string path,Config cfg) {
        if (cfg.Keys.Any(k=>Regex.IsMatch(k,@"(^|\.)fsr\d*($|[._])",RegexOptions.IgnoreCase)))
            return "FSR setting found · verify Quality in Rust";
        if (Game.Plugin(path,"*fsr*.dll") || Game.Plugin(path,"*fidelityfx*.dll"))
            return "FSR library only · check Rust";
        return String.IsNullOrEmpty(path) ? "FSR · config needed" : "FSR · no game setting found";
    }
    public int Suggest(int pixels,out string why) {
        if (Ram==0 || Threads==0 || Gpu=="Unknown GPU") {
            why="Partial scan. Start here and check frame times in Rust."; return 2;
        }
        if (Ram<16 || Threads<8 || (Vram>0 && Vram<5) || (Vram==0 && !Rtx)) {
            why="Lower detail reduces pressure on memory and the CPU."; return 0;
        }
        if(pixels>3800000 && Vram<8) {
            why="Lower detail leaves room for the higher pixel count."; return 0;
        }
        bool fast=Regex.IsMatch(Gpu,@"RTX\s*(30[89]|40[789]|50[789])0|RX\s*(69\d\d|7[89]\d\d|9070)",RegexOptions.IgnoreCase);
        bool topEnd=Regex.IsMatch(Gpu,@"RTX\s*(4090|50[89]0)|RX\s*7900\s*XTX",RegexOptions.IgnoreCase);
        if(pixels>5500000 && !topEnd) {
            why="At high resolutions, fewer reflections ease GPU load."; return 2;
        }
        if(fast && Ram>=24 && Threads>=12 && Vram>=(pixels>4000000?16:10) && pixels<=8300000) {
            why="Enough memory for full textures and longer views. Check FPS in busy areas."; return 1;
        }
        why="Moderate shadows and detail leave room for busy servers."; return 2;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In,Out] ulong[] data);
    [DllImport("kernel32.dll")] static extern bool GetPhysicallyInstalledSystemMemory(out ulong kb);
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid guid,out IntPtr factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Enumerate(IntPtr self,uint index,out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetDescription(IntPtr self,out Description desc);
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct Description {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string Name;
        public uint Vendor,Device,SubSys,Revision;
        public UIntPtr Dedicated, System,Shared; public long Luid;
    }
    static Delegate Method(IntPtr obj,int slot,Type type) {
        return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size),type);
    }
    void DetectGpu() {
        IntPtr f;
        var iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        if(CreateDXGIFactory1(ref iid,out f)<0) return;
        try {
            var next=(Enumerate)Method(f,7,typeof(Enumerate));
            ulong best=0;
            for(uint i=0;i<32;i++) {
                IntPtr a;
                if(next(f,i,out a)<0) break;
                try {
                    Description d;
                    var read=(GetDescription)Method(a,8,typeof(GetDescription));
                    if(read(a,out d)<0 || d.Vendor==0x1414) continue;
                    if(Gpu=="Unknown GPU" || d.Dedicated.ToUInt64()>best) {
                        best=d.Dedicated.ToUInt64(); Gpu=d.Name.Trim();
                        Vram=(int)Math.Round(best/1073741824.0);
                    }
                } finally { Marshal.Release(a); }
            }
        } finally {Marshal.Release(f);}
    }
    public static Hardware Scan() {
        var hw=new Hardware();
        string cpu=Game.RegistryString(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString");
        if(cpu.Length>0) hw.Cpu=Regex.Replace(cpu,@"\s+"," ");
        hw.Threads=Environment.ProcessorCount;
        var mem=new ulong[8]; mem[0]=64;
        ulong kb;
        if(GetPhysicallyInstalledSystemMemory(out kb) && kb>0) hw.Ram=(int)Math.Round(kb/1048576.0);
        if(GlobalMemoryStatusEx(mem)) {
            hw.PhysicalMB=(long)(mem[1]/1048576);
            if(hw.Ram==0) hw.Ram=(int)Math.Round(mem[1]/1073741824.0);
        }
        try {hw.DetectGpu();} catch (Exception) {}
        return hw;
    }
}

internal class Display {
    [StructLayout(LayoutKind.Explicit,Size=220)]
    struct Mode {
        [FieldOffset(68)] public ushort Size;
        [FieldOffset(168)] public int Bits;
        [FieldOffset(172)] public int Width;
        [FieldOffset(176)] public int Height;
        [FieldOffset(184)] public int Hz;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string device, int number,ref Mode mode);
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags,ref uint paths,[Out] byte[] path,ref uint modes,[Out] byte[] mode,IntPtr topology);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo([In,Out] byte[] data);
    public int Width,Height,Hz,NativeW,NativeH;
    public HashSet<string> Modes=new HashSet<string>();
    public string Current {get{return Width+" × "+Height+(Hz>1?"  /  "+Hz+" Hz":"");}}
    public bool Supported(int w,int h) {return Modes.Contains(w+"x"+h);}
    // Match the source positioned at (0,0) to its target's preferred mode.
    void Preferred() {
        uint p,m;
        if(GetDisplayConfigBufferSizes(2,out p,out m)!=0) return;
        byte[] paths=new byte[p*72], modes=new byte[m*64];
        if(QueryDisplayConfig(2,ref p,paths,ref m,modes,IntPtr.Zero)!=0) return;
        for(int i=0;i<p;i++) {
            int idx=BitConverter.ToInt32(paths,i*72+12);
            if(idx<0 || idx>=m || BitConverter.ToInt32(modes,idx*64+28)!=0 || BitConverter.ToInt32(modes,idx*64+32)!=0) continue;
            var target=new byte[80]; target[0]=3; target[4]=80;
            Array.Copy(paths,i*72+20,target,8,12);
            if(DisplayConfigGetDeviceInfo(target)!=0) continue;
            int w=BitConverter.ToInt32(target,20),h=BitConverter.ToInt32(target,24);
            if(w>0 && h>0) {NativeW=w; NativeH=h; return;}
        }
    }
    public static Display Scan() {
        var d=new Display();
        var mode=new Mode{Size=220};
        if(EnumDisplaySettings(null,-1,ref mode)) {
            d.Width=mode.Width; d.Height=mode.Height; d.Hz=mode.Hz;
        }
        for(int n=0;n<4096 && EnumDisplaySettings(null,n,ref mode);n++)
            if(mode.Bits==32) d.Modes.Add(mode.Width+"x"+mode.Height);
        try {d.Preferred();} catch (Exception) {}
        if(d.NativeW==0) {d.NativeW=d.Width;d.NativeH=d.Height;}
        return d;
    }
}
}
