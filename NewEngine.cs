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
    // Start from the low settings shared with Rust's supplied safe mode.
    // No benchmark, custom-profile or Unity startup flags flow into this list.
    internal static List<Setting> Plan(bool competitive) {
        var list=Profiles.Create(3,false,true).Where(s=>s.Key!="player.footikdistance" &&
            s.Key!="graphics.advancedweather" && (competitive || s.Key!="graphics.fov")).ToList();
        Action<string,string,string,string> set=(name,key,low,balanced)=>{
            string value=competitive?low:balanced;
            var old=list.Find(s=>s.Key==key);
            if(old==null) list.Add(new Setting(name,key,value));else old.Value=value;
        };
        set("Texture detail","graphicssettings.globaltexturemipmaplimit","3","1");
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
        set("VSync mode","graphics.vsyncmode","0","0");
        set("Debris limit","effects.maxgibs","0","0");
        set("FPS limit","fps.limit","0","0");
        return list;
    }
}

internal partial class Optimizer {
    bool newEngine,engineCompetitive;
    Button engineLow,engineBalanced;
    TextBlock engineDetail,engineCount,engineDistance,engineTexture,engineObjects,engineFov,engineScale,engineFps;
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
        root.Children.Add(Pair(Label("New engine",23,true),Label("Steam beta   /   new-engine",13),13));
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
        engineScale=EngineRow(right,"Render scale");
        engineFps=EngineRow(right,"FPS limit");
        right.Children.Add(Rule());
        right.Children.Add(Label("Rust keeps your screen size. Review changes shows each setting before you save.",14));
    }
    TextBlock EngineRow(StackPanel panel,string name) {
        var value=Label("",14,true);panel.Children.Add(Pair(Label(name,14),value,7));return value;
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
    void RefreshEngine() {
        Highlight(engineLow,engineCompetitive);Highlight(engineBalanced,!engineCompetitive);
        ((TextBlock)((StackPanel)engineLow.Content).Children[0]).Text="Competitive"+(engineCompetitive?"   ✓":"");
        ((TextBlock)((StackPanel)engineBalanced.Content).Children[0]).Text="Balanced"+(engineCompetitive?"":"   ✓");
        var plan=Plan();
        int count=plan.Count(x=>cfg.Has(x.Key) && x.Value!=cfg.Get(x.Key));
        engineCount.Text=count+(count==1?" change":" changes");
        engineDetail.Text=engineCompetitive?"Keep a wide view for spotting players. Shadows, foliage, particles and reflections use the lowest detail in this preset.":
            "Keep objects clearer at a distance. Shadows, reflections and post-processing stay low to favor frame rate.";
        Func<string,string,string> show=(key,text)=>cfg.Has(key)?text:"Unavailable";
        engineScale.Text=show("graphics.renderscale","100%");
        engineFps.Text=show("fps.limit","Unlimited");
        engineDistance.Text=show("graphics.drawdistance","1,500 m");
        engineFov.Text=engineCompetitive?show("graphics.fov","90°"):"Keep current";
        engineTexture.Text=show("graphicssettings.globaltexturemipmaplimit",engineCompetitive?"Very low":"Half");
        engineObjects.Text=show("mesh.quality",engineCompetitive?"Minimum":"Low");
    }
}
}
