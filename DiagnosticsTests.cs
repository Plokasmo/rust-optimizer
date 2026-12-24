using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace RustV3 {
internal static partial class Tests {
    // All files in this suite live under the unique temporary test directory.
    static void CheckDiagnostics(string root) {
        string folder=Path.Combine(root,"reports");
        Directory.CreateDirectory(folder);
        string previous=Path.Combine(folder,"errors-2021-01-01.log");
        string keep=Path.Combine(folder,"errors-my-notes.log");
        foreach(string name in new[]{previous,keep}) {
            File.WriteAllText(name,"old");File.SetLastWriteTimeUtc(name,DateTime.UtcNow.AddDays(-40));
        }
        try {
            Activity.Start(folder);
            Check(!File.Exists(previous) && File.Exists(keep),"log cleanup expires only the app's dated error files");
            Activity.Log("Test start");Activity.Warn("Calendar fallback");
            Activity.Error("Canceled check",new OperationCanceledException());
            Check(Activity.Count==0 && Activity.Recent().Length==0,"diagnostics keep cancellations and warnings out of Errors");
            const string privateText="Sensitive: 192.0.2.10:28015 / Steam user / test-password";
            var nested=new IOException(privateText,new UnauthorizedAccessException(root));
            Activity.Error("Save crosshair settings",nested);
            var first=Activity.Recent().Single();
            Check(first.Level=="ERROR" && first.Reason.Contains("denied") && first.Next.Contains("permissions") &&
                first.Technical.Contains("Caused by  UnauthorizedAccessException") && first.Technical.Contains("0x"),
                "diagnostic report includes a remedy, error code and inner cause");
            var activity=File.ReadAllText(Directory.GetFiles(folder,"activity-*.log").Single());
            var errors=Directory.GetFiles(folder,"errors-*.log").Single(f=>f!=keep);
            var copy=File.ReadAllText(errors);
            var reference=first.Reference;
            Check(activity.Contains("[WARN]") && activity.Contains("[ERROR]") && reference.Length>=12 && activity.Contains(reference)
                && copy.Contains(reference) && !copy.Contains("Test start"),"diagnostic reference connects separate activity and error logs");
            Check(!(copy+activity+first.Text).Contains(root) && !(copy+activity+first.Text).Contains(privateText),
                "diagnostic files and copyable report exclude raw outer and inner exception messages");
            Activity.Error("Window",new InvalidOperationException(privateText),true);
            var crash=Activity.Recent().First();
            Check(crash.Level=="CRASH" && File.ReadAllText(Directory.GetFiles(folder,"crash-*.log").Single()).Trim()==crash.Text,
                "crash details match the report shown in the viewer");
            Activity.Start(folder);
            var restored=Activity.Recent();
            Check(Activity.Count==0 && restored.Length==2 && restored[0].Text==crash.Text && restored[1].Text==first.Text,
                "diagnostic history reopens newest first with a fresh session count");
            Check(restored[1].Reference==reference && Issue.Parse(copy.Replace("\r","").Split(new[]{"Begin report\n"},StringSplitOptions.None)[1]
                .Replace(reference,"broken"))==null,"diagnostic reader rejects malformed reference numbers");
            File.AppendAllText(errors,"broken partial write");
            Activity.Error("Benchmark recovery",new IOException());
            Activity.Start(folder);
            Check(Activity.Recent().Length==3 && Activity.Recent()[0].Next.Contains("pre-test"),
                "diagnostics recover after a truncated report without losing later reports");
            Parallel.For(0,40,i=>Activity.Error("Worker "+i,new InvalidOperationException(privateText)));
            var before=Activity.Recent().Select(i=>i.Text).ToArray();
            Check(Activity.Count==40 && before.Length==Activity.Limit && Activity.Recent().Select(i=>i.Reference).Distinct().Count()==Activity.Limit,
                "concurrent failures have unique references and a bounded viewer history");
            Activity.Start(folder);
            Check(Activity.Recent().Select(i=>i.Text).SequenceEqual(before),"concurrent reports remain complete after reopening");
            Activity.Start(keep);
            Activity.Error("Storage test",nested);
            Check(Activity.DiskProblem && Activity.Recent().Length==1 && File.ReadAllText(keep)=="old",
                "diagnostics stay in memory if the log folder cannot be written");
        } finally {
            Activity.Start(null);
            foreach(string file in Directory.GetFiles(folder)) File.Delete(file);
            Directory.Delete(folder);
        }
    }

    static void CheckSightFiles(string root) {
        string file=Path.Combine(root,"test-designs.json");
        var set=new CrosshairSet();
        try {
            for(int i=0;i<32;i++) {
                var reticle=Reticle.Default(0);reticle.Shape=12;reticle.Weight=3;reticle.Pixels=new string('1',961);
                set.Add("Reticle "+i,reticle);
            }
            set.Save(file);
            Check(CrosshairSet.Load(file).Designs.Count==44,"saved pixel designs round-trip at the 32-design limit");
            bool blocked=false;
            try {set.Add("Extra");} catch(InvalidDataException) {blocked=true;}
            Check(blocked && set.Designs.Count==44,"saved crosshair limit preserves all existing designs");
            var bytes=File.ReadAllBytes(file);
            foreach(string invalid in new[]{null,"",new string('1',962),new string('0',961),new string('1',960)+"x"}) {
                set.Current.Pixels=invalid;blocked=false;
                try {set.Save(file);} catch(InvalidDataException) {blocked=true;}
                Check(blocked && File.ReadAllBytes(file).SequenceEqual(bytes),"invalid custom pixels cannot replace a working design file");
            }
            var restored=CrosshairSet.Load(file);
            restored.Aim=restored.Next;
            Check(!restored.Valid(),"saved crosshair shortcuts reject duplicate aim and cycle buttons");
            restored.Next=0;restored.Aim=999;
            Check(!restored.Valid(),"saved crosshair shortcuts reject unknown key codes");
            File.WriteAllBytes(file,new byte[65537]);blocked=false;
            try {CrosshairSet.Load(file);} catch(InvalidDataException) {blocked=true;}
            Check(blocked,"saved crosshairs reject oversized files before parsing");
        } finally {if(File.Exists(file)) File.Delete(file);}
    }
}

internal partial class Optimizer {
    // Generate the README images from the real controls using only a test config
    // and fixed demonstration hardware. Never publish the normal local previews.
    internal void CheckDiagnosticsPage(string fixture) {
        timer.Stop();
        new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
        string folder=Path.Combine(home,"demo-logs");
        try {
            Activity.Start(folder);
            var empty=BuildIssues();
            var emptyBody=(FrameworkElement)empty.Content;
            RenderUi(emptyBody,"obj/Errors-empty.png",660,550);
            Tests.Check(Activity.Recent().Length==0 && emptyBody.ActualWidth>0,"error viewer opens without past failures");
            empty.Close();
            Activity.Error("Window",new InvalidOperationException("fixture"),true);
            Activity.Error("Save crosshair settings",new UnauthorizedAccessException("fixture"));
            UpdateErrorButton();
            var dialog=BuildIssues();
            var dock=(DockPanel)dialog.Content;
            RenderUi(dock,"obj/Errors.png",720,665);
            var top=(DockPanel)dock.Children[2];
            var box=(ComboBox)((StackPanel)top.Children[0]).Children[0];
            var count=(TextBlock)top.Children[1];
            Tests.Check(count.Text=="2 reports" && (string)B("Errors").Content=="Errors  2",
                "error viewer shows current session count and reported failures");
            box.SelectedIndex=2;
            Tests.Check(count.Text=="1 report","error viewer filters crashes");
            box.SelectedIndex=1;
            Tests.Check(count.Text=="1 report","error viewer filters nonfatal errors");
            var row=new StackPanel();
            IssueRow(row,Activity.Recent().First());
            var card=(StackPanel)((Border)row.Children[0]).Child;
            var details=card.Children.OfType<TextBox>().Single();
            var actions=card.Children.OfType<DockPanel>().Last();
            var expand=((StackPanel)actions.Children[0]).Children.OfType<Button>().First();
            expand.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Tests.Check(details.Visibility==Visibility.Visible && details.IsReadOnly && details.Text.Contains("UnauthorizedAccessException")
                && !details.Text.Contains("fixture"),"error details expand with only sanitized technical information");
            expand.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Tests.Check(details.Visibility==Visibility.Collapsed && (string)expand.Content=="Details","error details collapse again");
            dialog.Close();
        } finally {
            Activity.Start(null);
            foreach(var path in Directory.GetFiles(folder)) File.Delete(path);
            Directory.Delete(folder);
        }
        var actualHardware=hw;var actualDisplay=display;var previous=tuning;var previousCfg=cfg;
        try {
            hw=new Hardware{Cpu="AMD Ryzen 5 7600",Gpu="NVIDIA GeForce RTX 4060",Ram=16,PhysicalMB=16000,Vram=8,Threads=12};
            display=new Display{Width=1920,Height=1080,NativeW=1920,NativeH=1080,Hz=144};
            display.Modes.Add("1920x1080");
            cfg=new Config("graphics.drawdistance \"1000\"\ngraphics.fov \"80\"\nmesh.quality \"30\"\ngraphics.dlss \"-1\"\n"+
                "graphics.renderscale \"1\"\ngraphics.vsync \"1\"\neffects.maxgibs \"20\"\ngraphics.hlod \"False\"\nfps.limit \"120\"");
            tuning=new Tuning(hw,display.Hz);tuning.ForHardware(cfg);
            ShowHardware();DetectUpscaling();SetMode(0);
            Tests.Check(!advancedView && nav.Count(b=>b.Visibility==Visibility.Visible)==4 &&
                Get<Border>("SimplePanel").Visibility==Visibility.Visible,"Simple defaults to four tabs on legacy preferences");
            string original=File.ReadAllText(fixture);
            RenderTest("obj/Docs-simple.png",1060,764,0,2);
            Tests.Check(nav.Where(b=>b.Visibility==Visibility.Visible).Select(b=>(string)b.Content)
                .SequenceEqual(new[]{"Play","Wipe day","Crosshair","Binds"}),"Simple shows only the four core tabs in order");
            var before=ControlSettings();
            SetInterface(true);
            Tests.Check(advancedView && nav.All(b=>b.Visibility==Visibility.Visible) && before.SequenceEqual(ControlSettings()),
                "Advanced reveals eight pages without changing the controls");
            Tests.Check(File.ReadAllLines(Prefs).Last()=="view=advanced","Advanced choice persists outside profile settings");
            Navigate(1);
            SetInterface(false);
            Tests.Check(!advancedView && page==0 && File.ReadAllLines(Prefs).Last()=="view=simple" &&
                File.ReadAllText(fixture)==original,"Simple returns to Play without applying settings");
            SetMode(1);var stretched=ControlSettings();
            SetInterface(true);SetInterface(false);
            Tests.Check(aspect==1 && stretched.SequenceEqual(ControlSettings()),"switching modes preserves stretched resolution");
            SetMode(0);
            Navigate(7);
            Tests.Check(terminalPanel.Visibility==Visibility.Collapsed && bindTips.Visibility==Visibility.Visible &&
                Get<Border>("GameActions").Visibility==Visibility.Collapsed,"Simple Binds hides terminal and unrelated game actions");
            SetInterface(true);
            Tests.Check(page==7 && terminalPanel.Visibility==Visibility.Visible && bindTips.Visibility==Visibility.Collapsed,
                "Advanced reveals the F1 terminal on the current page");
            RunPreview("bind h ping");
            SetInterface(false);
            Tests.Check(pendingBind.Recipe!=null && !bindPreview.Text.Contains("ping"),"Simple replaces terminal-only previews without sending them");
            SetInterface(true);PickBind(0);Navigate(0);
            W.Text="12";SetInterface(false);
            Tests.Check(advancedView && page==0,"switching cannot hide an invalid custom width");
            SetMode(0);
            RenderTest("obj/Docs-profile.png",1060,854,0,2);
            RenderTest("obj/Docs-crosshair.png",1060,854,6);
            CheckBindsPage(fixture);
            Tests.Check(nav.Length==8 && nav.All(b=>b.ActualWidth>0) && !sights.Enabled,"documentation previews render eight tabs without enabling the overlay");
        } finally {
            hw=actualHardware;display=actualDisplay;tuning=previous;cfg=previousCfg;
            ShowHardware();DetectUpscaling();SetMode(0);Navigate(0);
        }
    }
}
}
