using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Diagnostics;

namespace RustV3 {
// Standard foreground keyboard input only. Benchmark, join and explicitly
// reviewed player commands have separate validation paths.
internal sealed class RustConsole : ITestClient,IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Rect {public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct Input {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort key;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint flags;
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window,int cmd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] input,int size);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint key,uint mode);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out Rect bounds);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder buffer,ref uint length);
    readonly IntPtr window;
    readonly uint pid;
    readonly CancellationToken cancel;
    readonly string oldText;
    uint owned;
    public int Width,Height;
    public bool InConsole;
    public bool Focused {get {return GetForegroundWindow()==window;}}
    static bool Down(int key) {return (GetAsyncKeyState(key)&0x8000)!=0;}
    static string ImagePath(int id) {
        IntPtr handle=OpenProcess(0x1000,false,id);
        if(handle==IntPtr.Zero) return "";
        try {
            var text=new StringBuilder(2048);uint length=2048;
            return QueryFullProcessImageName(handle,0,text,ref length)?Path.GetFullPath(text.ToString()):"";
        } finally {CloseHandle(handle);}
    }
    public static bool SafeLine(string line) {
        return Regex.IsMatch(line,@"\A(?:fps\.stoplogging|global\.exec rov3[a-f0-9]{16}(?:run[0-3]|use[0-3]|reset)\.cfg)\z");
    }
    internal static bool ConsoleBind(string line) {
        return Regex.IsMatch(line,@"\A[ \t]*bind[ \t]+f1[ \t]+(""?)((?:client\.)?consoletoggle(?:;combatlog)?)\1[ \t]*\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    public RustConsole(string cfg,CancellationToken cancel) {
        this.cancel=cancel;
        var folder=Path.GetDirectoryName(cfg);
        string keys=Path.Combine(folder,"keys.cfg");
        if(File.Exists(keys)) {
            var bind=File.ReadLines(keys).LastOrDefault(s=>Regex.IsMatch(s,@"^\s*bind\s+f1\s",RegexOptions.IgnoreCase));
            if(bind!=null && !ConsoleBind(bind))
                throw new IOException("Rust's console must be bound to F1 for automatic input.");
        }
        var target=Path.GetFullPath(Path.Combine(folder,@"..\RustClient.exe"));
        foreach(var p in Process.GetProcessesByName("RustClient")) {
            using(p) {
                if(!string.Equals(ImagePath(p.Id),target,StringComparison.OrdinalIgnoreCase) || p.MainWindowHandle==IntPtr.Zero) continue;
                pid=(uint)p.Id;window=p.MainWindowHandle;
            }
        }
        if(window==IntPtr.Zero) throw new IOException("Load a scene in the matching Steam installation of Rust first. Both apps must run as the same Windows user.");
        if(Clipboard.ContainsText()) oldText=Clipboard.GetText();
        else if(Clipboard.ContainsFileDropList() || Clipboard.ContainsImage() || Clipboard.ContainsAudio())
            throw new IOException("Clipboard contains files or media. Finish pasting, then copy plain text before testing.");
    }
    public async Task Focus() {
        if(IsIconic(window)) {
            ShowWindowAsync(window,9);await Task.Delay(350,cancel);
        }
        SetForegroundWindow(window);
        for(int i=0;i<60 && GetForegroundWindow()!=window;i++) await Task.Delay(100,cancel);
        await Wait(1900);
        Rect size;
        if(!GetClientRect(window,out size) || size.Right<320 || size.Bottom<240)
            throw new IOException("Cannot determine the current Rust window size.");
        Width=size.Right;Height=size.Bottom;
    }
    public void Check() {
        cancel.ThrowIfCancellationRequested();
        uint currentPid;
        if(GetForegroundWindow()!=window || GetWindowThreadProcessId(window,out currentPid)==0 || currentPid!=pid || IsIconic(window))
            throw new OperationCanceledException("Rust lost focus. Input stopped.");
        if(Down(27)) throw new OperationCanceledException("Stopped with Escape.");
        if(Width!=0) {
            Rect size;
            if(!GetClientRect(window,out size) || size.Right!=Width || size.Bottom!=Height)
                throw new OperationCanceledException("Resolution changed. Test again at one size.");
        }
    }
    public async Task Wait(int ms) {
        var clock=Stopwatch.StartNew();
        int left;
        while((left=ms-(int)clock.ElapsedMilliseconds)>0) {
            Check();
            await Task.Delay(Math.Min(left,100),cancel);
        }
        Check();
    }
    static Input Key(ushort code,bool up) {
        return new Input{type=1,key=code,scan=(ushort)MapVirtualKey(code,0),flags=up?2u:0u};
    }
    void Press(ushort key,bool ctrl=false) {
        Check();
        if(Down(16) || Down(17) || Down(18) || Down(91) || Down(92) || Down(key))
            throw new OperationCanceledException("Keyboard input detected. Leave the keys released while testing.");
        var keys=ctrl?new[]{Key(17,false),Key(key,false),Key(key,true),Key(17,true)}:new[]{Key(key,false),Key(key,true)};
        if(SendInput((uint)keys.Length,keys,40)!=keys.Length)
            throw new IOException("Rust did not accept the console shortcut. Test stopped.");
    }
    void SetClip(string value) {
        Check();Clipboard.SetText(value);owned=GetClipboardSequenceNumber();
    }
    public Task Command(string command) {
        if(!SafeLine(command)) throw new InvalidDataException("Unsupported benchmark command.");
        return Submit(command,null);
    }
    public Task Connect(JoinPlan plan) {
        Check();
        return Submit("client.connect "+plan.Target.Endpoint,plan);
    }
    public Task PlayerCommand(BindLine reviewed) {
        var command=BindLine.Parse(reviewed.Line);
        return Submit(command.Line,null,true);
    }
    async Task Submit(string command,JoinPlan join,bool keepOpen=false) {
        Press(112);InConsole=true;
        await Wait(670);
        if(join!=null) await JoinPlan.WaitUntil(join.Due.AddMilliseconds(-800),cancel);
        SetClip(command);
        if(Clipboard.GetText()!=command) throw new IOException("Clipboard is busy.");
        Press(86,true); // paste
        await Wait(300);
        Press(65,true); // select the line
        await Wait(200);
        SetClip("rov3");
        Press(67,true); // read back the line before submitting it
        await Wait(300);
        if(join!=null) {
            await JoinPlan.WaitUntil(join.Due,cancel);
            join.Check(DateTime.UtcNow,true);
        }
        if(Clipboard.GetText()!=command)
            throw new IOException("Rust could not confirm the command line. Check that F1 opens an empty console and that no menus are open.");
        owned=GetClipboardSequenceNumber();
        Press(13);
        if(keepOpen) return; // The player reads the game's response in F1.
        await Wait(1250);
        Press(112);InConsole=false;
        await Wait(450);
    }
    public void Dispose() {
        try {
            if(owned!=0 && GetClipboardSequenceNumber()==owned) {
                if(oldText==null) Clipboard.Clear(); else Clipboard.SetText(oldText);
            }
        } catch(ExternalException) {}
    }
}
}
