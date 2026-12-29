using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RustV3 {
/// <summary>Identify the selected installation, never a global Steam preference.
/// The new engine writes the same cfg files but has a different runtime layout.</summary>
internal static class NewEngine {
    internal static bool Installed(string config) {
        if(string.IsNullOrEmpty(config)) return false;
        string folder=Path.GetDirectoryName(config);
        if(string.IsNullOrEmpty(folder)) return false;
        string root=Path.GetDirectoryName(folder);
        return !string.IsNullOrEmpty(root) && File.Exists(Path.Combine(root,@"bin\win-x64\RustNative.dll"))
            && File.Exists(Path.Combine(root,@"data\streaming\default_graphics.cfg"));
    }
    // Keep an automatic cap relative to the current display after a rescan.
    internal static int MonitorCap(int hz) {return hz>=33?Math.Min(hz-3,240):0;}
    internal static int ReadCap(string text,int fallback) {
        int value;
        return int.TryParse(text,out value) && (value==-1 || value==0 || value>=30 && value<=240)?value:fallback;
    }
    // Start from the low settings shared with Rust's supplied safe mode.
    // No benchmark, custom-profile or Unity startup flags flow into this list.
    internal static List<Setting> Plan(bool competitive,int cap=0) {
        // Ferrite's Screen menu uses graphics.vsyncmode. Leave the legacy
        // Unity sync interval alone, even when both keys exist in client.cfg.
        var list=Profiles.Create(3,false,true).Where(s=>s.Key!="player.footikdistance" &&
            s.Key!="graphics.advancedweather" && s.Key!="graphics.vsync" &&
            (competitive || s.Key!="graphics.fov")).ToList();
        Action<string,string,string,string> set=(name,key,low,balanced)=>{
            string value=competitive?low:balanced;
            var old=list.Find(s=>s.Key==key);
            if(old==null) list.Add(new Setting(name,key,value));else old.Value=value;
        };
        set("Texture detail","graphicssettings.globaltexturemipmaplimit","3","1");
        // The shipping data/streaming/safemode_client.cfg also sets these.
        // Some client builds omit the shadow controls from client.cfg entirely.
        set("Distant object groups","graphics.hlod","True","True");
        set("Shadow cascades","graphics.shadowcascades","1","1");
        set("Shadow distance","graphics.shadowdistance","50","50");
        set("Shadow lights","graphics.shadowlights","0","0");
        set("Shadow mode","graphics.shadowmode","1","1");
        set("Shadow quality","graphics.shadowquality","0","0");
        set("Grass shadows","graphics.grassshadows","False","False");
        set("Particle ray budget","graphicssettings.particleraycastbudget","4","16");
        set("Item preview quality","ui.inventoryplayerquality","0","0");
        set("Object detail","mesh.quality","0","35");
        set("Terrain detail","terrain.quality","0","15");
        set("Tree detail","tree.quality","0","25");
        set("Tree meshes","tree.meshes","10","20");
        set("Grass detail","grass.quality","0","10");
        set("Particles","particle.quality","0","10");
        set("Anisotropic filtering","graphics.af","1","4");
        set("Filtering mode","graphicssettings.anisotropicfiltering","0","1");
        set("Level of detail bias","graphics.lodbias","0.5","0.7");
        set("Planar reflections","reflection.planarreflections","False","False");
        set("Subsurface scattering","sss.enabled","False","False");
        set("Upscaling","graphics.upscaling","-1","-1");
        // STELIC's Ferrite walkthrough (6:33 and 7:48, linked in GUIDE.md).
        // Keep native scale in both presets. Upscaling tests are opt-in in Rust.
        set("VSync mode","graphics.vsyncmode","2","2");
        set("Global illumination","graphics.giquality","0","0");
        set("Debris limit","effects.maxgibs","0","0");
        set("FPS limit","fps.limit",cap.ToString(),cap.ToString());
        set("Limit menu FPS","fps.limitinmenu","True","True");
        set("Menu FPS","fps.menulimit","60","60");
        set("Limit background FPS","fps.limitinbackground","True","True");
        set("Background FPS","fps.backgroundlimit","20","20");
        return list;
    }
    // Ferrite accepts +console.variable value. Only use values generated here,
    // and only for keys the installed client has written to its settings.
    internal static string Startup(Config cfg,IEnumerable<Setting> plan) {
        return string.Join(" ",plan.Where(s=>(s.Key=="fps.limit" || s.Key=="effects.maxgibs" ||
            s.Key=="graphics.vsyncmode") && cfg.Has(s.Key)).Select(s=>"+"+s.Key+" "+s.Value));
    }
}

internal partial class Optimizer {
    bool newEngine,engineCompetitive;
    // -1 follows the display, 0 is unlimited. Each profile remembers its own choice.
    int competitiveLimit=0,balancedLimit=-1;
    int EngineLimit {get{return engineCompetitive?competitiveLimit:balancedLimit;}}
    int EngineCap {get{return EngineLimit==-1?NewEngine.MonitorCap(display.Hz):EngineLimit;}}
    string EngineFlags {get{return NewEngine.Startup(cfg,Plan());}}
    Button engineLow,engineBalanced;
    TextBlock engineDetail,engineCount,engineDistance,engineTexture,engineObjects,engineFov,engineScale,engineFps;
    TextBlock engineSync,engineLighting,engineAA;
    string EngineName {get{return engineCompetitive?"Competitive":"Balanced";}}
    void CheckEngine() {
        bool detected=NewEngine.Installed(configPath);
        if(newEngine==detected) return;
        newEngine=detected;
        Activity.Log(newEngine?"New engine detected":"Standard engine selected");
        if(engineLow==null) return;
        ShowInterface();
        Navigate(0);
    }
    void BuildEnginePanel() {
        var root=Get<StackPanel>("EnginePanel");
        var tips=ActionButton("Screen tips",QuickStart);
        tips.Padding=new Thickness(12,5,12,5);
        var steam=ActionButton("Steam startup",ShowEngineSteam);
        steam.Padding=tips.Padding;
        steam.ToolTip="Set a frame cap for this profile, copy launch options or save them to Steam.";
        root.Children.Add(Pair(Label("New engine  /  Ferrite",23,true),Strip(tips,steam),10));
        var columns=Columns(root,1.05,1);
        var left=Card(columns);
        var right=Card(columns,2);
        left.Children.Add(Label("Choose a profile",17,true));
        engineLow=EngineChoice(left,true,"Competitive","Minimum detail for maximum FPS");
        engineBalanced=EngineChoice(left,false,"Balanced","Low detail with clearer textures and objects");
        engineDetail=Label("",14);engineDetail.Margin=new Thickness(0,14,0,0);left.Children.Add(engineDetail);
        right.Children.Add(Pair(Label("In this profile",17,true),engineCount=Label(""),12));
        engineDistance=EngineRow(right,"Draw distance");
        engineFov=EngineRow(right,"Field of view");
        engineTexture=EngineRow(right,"Texture detail");
        engineObjects=EngineRow(right,"Object detail");
        engineLighting=EngineRow(right,"Global illumination");
        engineAA=EngineRow(right,"Anti-aliasing");
        engineScale=EngineRow(right,"Render scale");
        engineSync=EngineRow(right,"VSync mode");
        engineFps=EngineRow(right,"FPS limit");
    }
    TextBlock EngineRow(StackPanel panel,string name) {
        var value=Label("",14,true);panel.Children.Add(Pair(Label(name,14),value,3));return value;
    }
    Button EngineChoice(StackPanel panel,bool low,string name,string note) {
        var button=ActionButton(name,()=>{engineCompetitive=low;message="";Refresh();Save();});
        button.Margin=new Thickness(0,12,0,0);button.Padding=new Thickness(14,11,14,11);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var body=new StackPanel();
        body.Children.Add(Label(name,18,true));body.Children.Add(Label(note,13));button.Content=body;
        System.Windows.Automation.AutomationProperties.SetName(button,name);
        panel.Children.Add(button);
        return button;
    }
    void ShowEngineSteam() {
        DetectAccounts();
        EngineSteamDialog().ShowDialog();
    }
    Window EngineSteamDialog() {
        StackPanel list;
        var dialog=Dialog("Steam startup  /  "+EngineName,
            "Optimize & play uses these commands once. Save to Steam if you also want them when you start Rust from your library.",out list);
        int monitor=NewEngine.MonitorCap(display.Hz);
        var hint=Label("",14);
        var preview=Label("",15,true);
        preview.FontFamily=new FontFamily("Consolas");
        var custom=new TextBox{Width=64,MaxLength=3,Text=EngineLimit>0?EngineLimit.ToString():"120",
            Style=(Style)win.Resources[typeof(TextBox)],VerticalContentAlignment=VerticalAlignment.Center};
        System.Windows.Automation.AutomationProperties.SetName(custom,"Custom FPS limit");
        Action refresh=null;
        Action<int> select=limit=>{
            if(engineCompetitive) competitiveLimit=limit;else balancedLimit=limit;
            message="";Refresh();Save();refresh();
        };
        var max=ActionButton("Uncapped",()=>select(0));
        var pace=ActionButton(monitor>0?"Paced  ·  "+monitor+" FPS":"Paced",()=>select(-1));
        var use=ActionButton("Set FPS",()=>{
            int limit=NewEngine.ReadCap(custom.Text,0);
            if(limit<30) {hint.Text="Enter a whole number from 30 to 240.";custom.Focus();custom.SelectAll();return;}
            select(limit);
        });
        var status=Label("",14);
        var next=ActionButton("Switch account",()=>{
            account=accounts[(Array.IndexOf(accounts,account)+1)%accounts.Length];refresh();
        });
        var copy=ActionButton("Copy",()=>{Clipboard.SetText(EngineFlags);status.Text="Copied. Paste into Rust → Properties → Launch Options in Steam.";});
        var restore=ActionButton("Restore Steam",()=>{dialog.Close();RunBatch(true,true);});
        var save=ActionButton("Save to Steam…",()=>{dialog.Close();RunBatch(false,true);},"Primary");
        list.Children.Add(Pair(Label("Gameplay FPS",17,true),hint,10));
        list.Children.Add(Strip(max,pace,custom,use));
        string target=monitor==0?"No usable refresh rate detected. Paced falls back to uncapped.":
            display.Hz>243?"Your screen runs at "+display.Hz+" Hz. Paced stops at 240 FPS. Choose Uncapped to go higher.":
            "Paced targets 3 FPS below your display’s "+display.Hz+" Hz refresh rate.";
        var help=Label(target+" If FPS often drops below the target, set a lower cap you can hold. Each profile remembers its own limit.",14);
        help.Margin=new Thickness(0,10,8,0);list.Children.Add(help);
        list.Children.Add(Rule());
        list.Children.Add(Pair(Label("Launch options",17,true),copy,8));
        list.Children.Add(new Border{Background=ColorOf("101114"),Child=preview,Padding=new Thickness(12)});
        list.Children.Add(Pair(status,next,6));
        list.Children.Add(Label("Both Rust branches share these options. Saving may restart Steam. You can review the changes first.",14));
        var actions=Strip(restore,save);actions.Margin=new Thickness(0,12,0,0);list.Children.Add(actions);
        refresh=()=>{
            bool fps=cfg.Has("fps.limit");
            hint.Text=fps?Value("fps.limit",EngineCap.ToString()):"Unavailable in client.cfg";
            max.IsEnabled=custom.IsEnabled=use.IsEnabled=fps;
            pace.IsEnabled=fps && monitor>0;
            Highlight(max,EngineLimit==0 || EngineLimit==-1 && monitor==0);
            Highlight(pace,EngineLimit==-1 && monitor>0);Highlight(use,EngineLimit>0);
            string flags=EngineFlags;
            preview.Text=flags==""?"No supported startup commands found in client.cfg.":flags;
            copy.IsEnabled=flags!="";
            next.Visibility=accounts.Length>1?Visibility.Visible:Visibility.Collapsed;
            bool ready=account!=null && !active && !queued && !comparing && !savingPc;
            status.Text=account==null?"Run Rust once in Steam, then reopen this panel.":!ready?"Close Rust before saving or restoring.":
                "Steam account "+account.Id+(account.Saved?"   ·   Original backed up":"");
            status.Margin=new Thickness(0,10,0,6);
            restore.IsEnabled=ready && account.Saved;
            save.IsEnabled=ready && copy.IsEnabled && store!=null;
        };
        refresh();
        return dialog;
    }
    void RefreshEngine() {
        Highlight(engineLow,engineCompetitive);Highlight(engineBalanced,!engineCompetitive);
        ((TextBlock)((StackPanel)engineLow.Content).Children[0]).Text="Competitive"+(engineCompetitive?"   ✓":"");
        ((TextBlock)((StackPanel)engineBalanced.Content).Children[0]).Text="Balanced"+(engineCompetitive?"":"   ✓");
        var plan=Plan();
        int count=plan.Count(x=>cfg.Has(x.Key) && x.Value!=cfg.Get(x.Key));
        engineCount.Text=count+(count==1?" change":" changes");
        engineDetail.Text=engineCompetitive?"Spot players at a distance. Shadows and clouds stay low. Water reflections and post-processing are off.":
            "Keep trees and distant objects clearer. Shadows stay low and post-processing stays off.";
        Func<string,string,string> show=(key,text)=>cfg.Has(key)?text:"Unavailable";
        Func<string,string> target=key=>show(key,Value(key,plan.Single(s=>s.Key==key).Value));
        engineSync.Text=target("graphics.vsyncmode");
        engineLighting.Text=target("graphics.giquality");
        engineAA.Text=target("effects.antialiasing");
        engineScale.Text=target("graphics.renderscale");
        engineFps.Text=target("fps.limit");
        engineDistance.Text=show("graphics.drawdistance","1,500 m");
        engineFov.Text=engineCompetitive?show("graphics.fov","90°"):"Keep current";
        engineTexture.Text=show("graphicssettings.globaltexturemipmaplimit",engineCompetitive?"Very low":"Half");
        engineObjects.Text=show("mesh.quality",engineCompetitive?"Minimum":"Low");
    }
}
}
