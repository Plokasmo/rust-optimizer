using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace RustV3 {
internal partial class Optimizer {
    Window Dialog(string title,string note,out StackPanel list,string confirm=null,Action<Button> configure=null) {
        var dialog=new Window {Owner=win,Title=title,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=650,Height=Math.Min(635,win.ActualHeight),MinWidth=480,MinHeight=300,
            Background=ColorOf("18191D"),Foreground=Brushes.White,FontFamily=win.FontFamily,FontSize=14,
            ShowInTaskbar=false};
        var dock=new DockPanel{Margin=new Thickness(22)};
        var header=new TextBlock{Text=title,FontSize=22,FontWeight=FontWeights.Bold,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=title};
        var desc=new TextBlock{Text=note,Foreground=Soft,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,15)};
        DockPanel.SetDock(header,Dock.Top);DockPanel.SetDock(desc,Dock.Top);dock.Children.Add(header);dock.Children.Add(desc);
        var done=new Button{Content="Close",Style=(Style)win.Resources[typeof(Button)],HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,15,0,0),IsCancel=true};
        FrameworkElement footer=done;
        if(confirm!=null) {
            done.Content="Cancel";
            var accept=ActionButton(confirm,()=>dialog.DialogResult=true,"Primary");
            if(configure!=null) configure(accept);
            footer=Strip(done,accept);
            footer.Margin=done.Margin;
            done.Margin=new Thickness(0);
            footer.HorizontalAlignment=HorizontalAlignment.Right;
            dialog.Loaded+=(s,e)=>done.Focus();
        }
        DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);
        list=new StackPanel();
        dock.Children.Add(new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=list});
        dialog.Closed+=(s,e)=>Activity.Log("Dialog "+(dialog.DialogResult==true?"confirmed":"closed"));
        dialog.Content=dock;return dialog;
    }
    Button Choice(StackPanel list,Window d,string text,Action act,[System.Runtime.CompilerServices.CallerMemberName] string caller="") {
        var b=new Button{Style=(Style)win.Resources[typeof(Button)],Content=text,HorizontalContentAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,5,6)};
        b.Click+=(s,e)=>{Activity.Log("Choice in "+caller);d.Close();Guard(act,caller);};
        list.Children.Add(b);
        return b;
    }
    void ShowModes() {
        StackPanel list;
        var d=Dialog("Fullscreen sizes","Select a size or enter any custom dimensions in the main window. An asterisk marks a size Windows did not list.",out list);
        var common=new[]{"1440x1080","1280x960","1600x1200","1024x768","1920x1440","1920x1080","2560x1440","1280x720","3840x2160"};
        var pairs=display.Modes.Union(common).Select(s=>s.Split('x')).Select(a=>new {W=int.Parse(a[0]),H=int.Parse(a[1])})
            .Where(a=>a.W>=640 && a.H>=480).OrderBy(a=>a.W*3==a.H*4?0:a.W*9==a.H*16?1:2).ThenByDescending(a=>a.W);
        foreach(var size in pairs) {
            var w=size.W;var h=size.H;
            var label=w*3==h*4?"4:3 stretched":w*9==h*16?"16:9":"Other";
            Choice(list,d,w+" × "+h+"     /     "+label+(display.Supported(w,h)?"":"   *"),()=>{customW=w;customH=h;SetMode(2);});
        }
        d.ShowDialog();
    }
    void Restore() {
        var backups=store.Backups();
        StackPanel list;
        var d=Dialog("Restore changes",backups.Length==0?"Your first change will create a backup here.":active?
            "Close Rust to restore. Backups are specific to this installation.":"Undo the settings changed by one save. For several changes, start with the newest. A restore makes a backup too. Older snapshots restore all managed graphics settings.",out list);
        foreach(string backup in backups) {
            string path=backup;
            int count=File.Exists(path+".keys")?File.ReadAllLines(path+".keys").Length:-1;
            string label=count<0?"Restore old graphics snapshot":"Undo "+count+(count==1?" change":" changes");
            if(path.EndsWith("-test.cfg")) label="Restore pre-test settings";
            Choice(list,d,File.GetLastWriteTime(path).ToString("yyyy-MM-dd   HH:mm:ss")+"     /     "+label,()=>{
                if(Game.Running()) {Alert("Close Rust before restoring.");return;}
                if(MessageBox.Show(win,"Restore settings from this backup? Your selected profile and command switches will stay as they are. Use Launch only to play with the restored values.","Confirm restore",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)
                    Write(null,path,null);
            });
        }
        d.ShowDialog();
    }
    void Review() {
        StackPanel list;
        var plan=queued?pending:Plan();
        int count=plan.Count(v=>cfg.Has(v.Key) && cfg.Get(v.Key)!=v.Value);
        string info=store==null?"Preview only. Select the game's client.cfg to compare.":count+" settings differ from disk. Missing keys are skipped. Hover a row for its console variable.";
        info+="\n"+(newEngine?"Rust keeps its own resolution.":Valid?"Launch separately at "+Width+" × "+Height+".":"Enter a valid launch size.")+" "+(active?"Rust is running. Queued settings use the file after exit.":"");
        var d=Dialog(newEngine?"New engine  /  "+EngineName:queued && commandsOnly?"Auto commands":ProfileName+"  /  Graphics and commands",info,out list);
        ReviewRow(list,"Setting","On disk","Profile",null,true);
        foreach(var v in plan)
            ReviewRow(list,v.Name,Value(v.Key,cfg.Get(v.Key)),store!=null && !cfg.Has(v.Key)?"Skipped":Value(v.Key,v.Value),v.Key,cfg.Get(v.Key)!=v.Value);
        d.ShowDialog();
    }
    static string Value(string key,string raw) {
        if(raw==null) return "—";
        if(key=="graphics.renderscale" && raw=="1") return "100%";
        int n;
        if(Int32.TryParse(raw,out n)) {
            if(key=="fps.limit") return n==0?"Unlimited":n+" FPS";
            if(key=="graphicssettings.shadowqualitypreset" && n>=0 && n<=3) return new[]{"Low","Medium","High","Max"}[n];
            if(key=="graphicssettings.globaltexturemipmaplimit" && n>=0 && n<=3) return new[]{"Full","Half","Quarter","Eighth"}[n];
            if(key=="graphics.vsyncmode" && n>=0 && n<=2) return new[]{"Off","VSync","Frame Pacing"}[n];
            if(key=="graphics.giquality" && n>=0 && n<=2) return new[]{"Low","Medium","High"}[n];
            if((key=="graphics.upscaling" && n==-1) || (key=="effects.antialiasing" && n==0)) return "Off";
            if(key=="graphics.dlss" && n==-1) return "Off";
            if(key=="graphics.dlss" && n==2) return "Max Quality";
        }
        return raw=="False"?"Off":raw=="True"?"On":raw;
    }
    void ReviewRow(StackPanel list,string label,string current,string value,string key,bool changed) {
        var grid=new Grid{Background=ColorOf(list.Children.Count%2==0?"232429":"1E1F23"),ToolTip=key};
        foreach(double width in new[]{2.1,1,1.15}) grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(width,GridUnitType.Star)});
        int i=0;
        foreach(string s in new[]{label,current,value}) {
            var t=new TextBlock{Text=s,Margin=new Thickness(10,7,5,7),TextTrimming=TextTrimming.CharacterEllipsis,
                Foreground=key==null || (i==2 && changed)?Red:i==0?Brushes.White:Soft};
            Grid.SetColumn(t,i++);grid.Children.Add(t);
        }
        list.Children.Add(grid);
    }
}
}
