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
        set("FPS limit","fps.limit","0","0");
        return list;
    }
}

internal partial class Optimizer {
    bool newEngine,engineCompetitive;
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
        root.Children.Add(Pair(Label("New engine  /  Ferrite",23,true),tips,10));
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
        engineFps.Text=show("fps.limit","Unlimited");
        engineDistance.Text=show("graphics.drawdistance","1,500 m");
        engineFov.Text=engineCompetitive?show("graphics.fov","90°"):"Keep current";
        engineTexture.Text=show("graphicssettings.globaltexturemipmaplimit",engineCompetitive?"Very low":"Half");
        engineObjects.Text=show("mesh.quality",engineCompetitive?"Minimum":"Low");
    }
}
}
