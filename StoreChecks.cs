using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RustV3 {
// Only the Store test executable contains this fixture. It neither launches
// Steam nor writes to any real game files. All listing images use sample data.
internal static class StoreChecks {
    static int checks;
    internal static void Verify(bool ok,string label) {
        if(!ok) throw new Exception(label);
        checks++;Console.WriteLine("PASS  Store "+label);
    }
    [STAThread] public static int Main() {
        try {
            new Application();
            var root=Path.Combine("obj","store","fixture-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string config=Path.GetFullPath(Path.Combine(root,"client.cfg"));
            string sample="graphics.drawdistance \"1000\"\ngraphics.fov \"80\"\nmesh.quality \"30\"\ngraphics.dlss \"-1\"\n"+
                "graphics.renderscale \"1\"\ngraphics.vsync \"True\"\neffects.maxgibs \"20\"\ngraphics.hlod \"False\"\nfps.limit \"120\"";
            File.WriteAllText(config,sample);
            var keys=Path.Combine(root,"keys.cfg");
            const string shortcuts="bind f1 consoletoggle\nbind b +gestures\nbind mouse0 +attack\n";
            File.WriteAllText(keys,shortcuts);
            var prefs=Path.Combine(root,"preferences.txt");
            File.WriteAllLines(prefs,new[]{config,"2","0","1440","1080","0"});
            var ui=new Optimizer(Path.GetFullPath(root),()=>false,p=>{throw new Exception("Unexpected launch");});
            ui.CheckStoreBuild(config);
            Verify(File.ReadAllText(config)==sample && File.ReadAllText(keys)==shortcuts,"previews leave game files unchanged");
            Verify(File.ReadAllLines(prefs).Last()=="view=advanced","remembers mode");
            File.Delete(keys);File.Delete(config);File.Delete(prefs);
            if(!Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root);
            Console.WriteLine(checks+" Store checks passed.");
            return 0;
        } catch(Exception e) {Console.WriteLine(e);return 1;}
    }
}

internal partial class Optimizer {
    static void WriteImage(Visual visual,string file,int width,int height,int dpi) {
        var bitmap=new RenderTargetBitmap(width,height,dpi,dpi,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var stream=File.Create(Path.Combine("obj","store",file+".png"))) png.Save(stream);
    }
    void CaptureListing(int target,string file) {
        Navigate(target);
        var view=(FrameworkElement)win.Content;
        view.Measure(new Size(1160,840));view.Arrange(new Rect(0,0,1160,840));view.UpdateLayout();
        var viewport=Get<ScrollViewer>("Viewport");
        StoreChecks.Verify(nav[target].ActualWidth>0 && viewport.ScrollableWidth==0 && viewport.ScrollableHeight<=3,file+" fits the listing frame");
        WriteImage(view,file,1450,1050,120);
    }
    internal void CheckStoreBuild(string cfgPath) {
        timer.Stop();
        StoreChecks.Verify(Release.Store && Release.HelperHash=="" && typeof(Optimizer).Assembly.GetType("RustV3.UpdatePackage")==null,"no desktop updater or external helper");
        StoreChecks.Verify(store!=null && configPath==cfgPath && !advancedView && !sights.Enabled,"starts in Simple with overlay off");
        StoreChecks.Verify(WindowsOption.Options(home,cfgPath).Length==0 && tuneEthernet.Visibility==Visibility.Collapsed &&
            (string)autoNetwork.Content=="Test ping","no direct registry preferences or adapter writes");
        StoreChecks.Verify(((string)B("Updates").ToolTip).Contains("Microsoft Store"),"updates open the Store");
        StoreChecks.Verify(B("InstallStatus").Visibility==Visibility.Collapsed && typeof(Optimizer).Assembly.GetType("RustV3.DesktopInstall")==null,
            "no desktop installation detection in the Store edition");
        var assets=(System.Windows.Shapes.Path[])Get<Grid>("Header").Children.OfType<StackPanel>().First().Children
            .OfType<Viewbox>().SelectMany(v=>((Canvas)v.Child).Children.OfType<System.Windows.Shapes.Path>()).ToArray();
        StoreChecks.Verify(assets.Length==3,"logo uses the application artwork");
        foreach(int size in new[]{44,50,150,300,310}) {
            var logo=new DrawingVisual();
            using(var canvas=logo.RenderOpen()) {
                canvas.PushTransform(new ScaleTransform(size/64.0,size/64.0));
                foreach(var part in assets) canvas.DrawGeometry(part.Fill,null,part.Data);
                canvas.Pop();
            }
            WriteImage(logo,"Logo"+size,size,size,96);
        }
        var wide=new DrawingVisual();
        using(var tile=wide.RenderOpen()) {
            tile.DrawRectangle(ColorOf("17181B"),null,new Rect(0,0,310,150));
            tile.PushTransform(new TranslateTransform(107,27));
            tile.PushTransform(new ScaleTransform(1.5,1.5));
            foreach(var part in assets) tile.DrawGeometry(part.Fill,null,part.Data);
            tile.Pop();tile.Pop();
        }
        WriteImage(wide,"WideLogo",310,150,96);
        hw=new Hardware{Cpu="AMD Ryzen 5 7600",Gpu="NVIDIA GeForce RTX 4060",Ram=16,PhysicalMB=16000,Vram=8,Threads=12};
        display=new Display{Width=1920,Height=1080,NativeW=1920,NativeH=1080,Hz=144};
        display.Modes.Add("1920x1080");
        tuning=new Tuning(hw,display.Hz);tuning.ForHardware(cfg);
        ShowHardware();DetectUpscaling();SetMode(0);Select(2);
        CaptureListing(0,"01-Play");
        CaptureListing(7,"02-Binds");
        StoreChecks.Verify(bindTips.Visibility==Visibility.Visible && bindSave.IsEnabled && bindPreview.Text.Contains("Craft bandages"),"guided bind editor");
        CaptureListing(6,"03-Crosshair");
        SetInterface(true);
        CaptureListing(0,"04-Advanced");
        StoreChecks.Verify(nav.All(button=>button.Visibility==Visibility.Visible) && !sights.Enabled,"all eight advanced tools available");
        Navigate(4);
        StoreChecks.Verify(options.Length==0 && winChanges.All(b=>(string)b.Content=="Open"),"Windows preferences open in Settings");
        Navigate(7);
        StoreChecks.Verify(terminalPanel.Visibility==Visibility.Visible && pendingBind.Line=="bind h craft.add -2072273936 1","F1 preview is available without sending input");
        StoreChecks.Verify(Activity.Count==0,"no error reports during setup");
    }
}
}
