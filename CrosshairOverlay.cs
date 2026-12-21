using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace RustV3 {
// A small independent Windows surface. No game memory, injection or input hooks.
internal sealed class CrosshairOverlay:IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Bounds {public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] struct Origin {public int X,Y;}
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out Bounds rect);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Bounds rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window,ref Origin origin);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll",SetLastError=true)] static extern int SetWindowLong(IntPtr window,int index,int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr order,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    const int ExStyle=-20, ClickThrough=0x20,ToolWindow=0x80,NoActivate=0x08000000;
    const int Required=ClickThrough|ToolWindow|NoActivate;
    static readonly IntPtr Topmost=new IntPtr(-1);
    Window window;
    IntPtr handle,cached;
    int processId;
    bool accepted;
    readonly Stopwatch age=new Stopwatch();
    readonly SightView view=new SightView{Physical=true,IsHitTestVisible=false};
    internal static bool Down(int key) {return GetAsyncKeyState(key)<0;}
    internal static bool IsClient(int pid) {
        try {
            using(var process=Process.GetProcessById(pid))
                return String.Equals(process.ProcessName,"RustClient",StringComparison.OrdinalIgnoreCase);
        } catch(ArgumentException) {return false;}
          catch(InvalidOperationException) {return false;}
          catch(System.ComponentModel.Win32Exception) {return false;}
    }
    internal static Point Center(int left,int top,int width,int height,int dx,int dy) {
        return new Point(left+width/2+dx,top+height/2+dy);
    }
    internal bool Target(out Point center,CrosshairSet settings) {
        center=new Point();
        IntPtr active=GetForegroundWindow();
        if(active==IntPtr.Zero || IsIconic(active)) return false;
        int pid;GetWindowThreadProcessId(active,out pid);
        if(active!=cached || processId!=pid || age.ElapsedMilliseconds>=2000) {
            cached=active;processId=pid;accepted=pid>0 && IsClient(pid);age.Restart();
        }
        if(!accepted) return false;
        Bounds bounds;var origin=new Origin();
        if(!GetClientRect(active,out bounds) || bounds.Right<320 || bounds.Bottom<240 || !ClientToScreen(active,ref origin))
            return false;
        center=Center(origin.X,origin.Y,bounds.Right,bounds.Bottom,settings.X,settings.Y);
        return GetForegroundWindow()==active;
    }
    internal bool SafeWindow {get{return handle!=IntPtr.Zero && (GetWindowLong(handle,ExStyle)&Required)==Required;}}
    internal void Prepare() {
        if(window!=null) return;
        window=new Window{
            Width=176,Height=176,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=-30000,Top=-30000,
            Background=Brushes.Transparent,AllowsTransparency=true,ShowActivated=false,
            ShowInTaskbar=false,Topmost=true,Focusable=false,IsHitTestVisible=false,Content=view
        };
        handle=new WindowInteropHelper(window).EnsureHandle();
        SetWindowLong(handle,ExStyle,GetWindowLong(handle,ExStyle)|Required);
        if(!SafeWindow) throw new InvalidOperationException("Windows could not create a click-through overlay.");
    }
    internal void Present(Reticle design,Point point) {
        Prepare();
        if(view.Design!=design) {view.Design=design;view.InvalidateVisual();}
        bool opening=!window.IsVisible;
        if(opening) {
            window.Show();
            if(!SafeWindow) throw new InvalidOperationException("Crosshair input protection failed.");
        }
        Bounds bounds;
        if(!GetWindowRect(handle,out bounds)) throw new InvalidOperationException("Unable to position the crosshair.");
        int left=(int)point.X-(bounds.Right-bounds.Left)/2,top=(int)point.Y-(bounds.Bottom-bounds.Top)/2;
        if((opening || bounds.Left!=left || bounds.Top!=top) && !SetWindowPos(handle,Topmost,left,top,0,0,0x0011))
            throw new InvalidOperationException("Unable to position the crosshair.");
    }
    internal void Invalidate() {view.InvalidateVisual();}
    internal void Hide() {if(window!=null && window.IsVisible) window.Hide();}
    public void Dispose() {
        if(window!=null) {window.Content=null;window.Close();window=null;handle=IntPtr.Zero;}
    }
}
}
