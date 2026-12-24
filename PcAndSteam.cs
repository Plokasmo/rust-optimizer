using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RustV3 {
internal partial class Optimizer {
    readonly MotionOptions motion=new MotionOptions();
    readonly Button[] winChanges=new Button[3];
    readonly TextBlock[] winStatus=new TextBlock[3],winNotes=new TextBlock[3];
    Button pcPower,pcPreset,copySteam,eyeOption,headOption,fullKey,editCommands;
    TextBlock hardwareNotes,motionNote,steamStats;
    WrapPanel previewFlags;
    Button copyOnly;
    WindowsOption[] options;
    string optionsFor;
    Func<string,string,bool> confirmChange;
    static readonly string[] optionTitles={"Enable Game Mode","Stop background recording","High performance GPU"};
    bool ConfirmChange(string title,string text) {
        bool accepted=MessageBox.Show(win,text,title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
        Activity.Log(accepted?"Change confirmed":"Change canceled");
        return accepted;
    }
    void TogglePowerPlan() {
        bool enable=!(armed || power.Pending);
        if(enable && !confirmChange("Use High performance during Rust?",
            "This changes the active Windows power plan for all apps while Rust and this optimizer are open.\n\nThe PC can run hotter, fans may get louder and laptops can lose battery faster. FPS may stay the same.\n\nThe optimizer restores your previous plan on normal exit. If it crashes, open the optimizer again to recover.\n\nEnable for this session?")) return;
        armed=enable;Activity.Log("Power plan armed="+armed);TryPower();
        if(page==2) RefreshHealth(false); else UpdatePcPage();
    }
    void UsePcPreset() {
        if(queued || comparing) return;
        tuning.ForHardware(cfg);
        inputCap.Text=tuning.CustomCap.ToString();
        Refresh();
        Flash("PC preset loaded in Auto commands. Review the settings before saving or launching. Windows stays unchanged.");
    }
    void BuildPcPage() {
        confirmChange=ConfirmChange;
        var parent=Get<StackPanel>("PcPage");
        BuildBatchBar(parent);
        var columns=Columns(parent,1,1.1);
        var left=new StackPanel{Margin=new Thickness(0,7,10,0)};columns.Children.Add(left);
        left.Children.Add(Pair(Label("Windows tuning",19,true),ActionButton("Refresh",()=>{DetectAccounts();UpdatePcPage();},"Flat"),3));
        left.Children.Add(Label(Release.Store?"Open these preferences in Windows Settings. You control each change there.":"Apply or undo one preference at a time."));
        for(int i=0;i<winChanges.Length;i++) {
            int index=i;
            var header=new StackPanel();
            header.Children.Add(Label(optionTitles[i],15,true));
            winStatus[i]=Label("",12);header.Children.Add(winStatus[i]);
            var action=Release.Store?ActionButton("Open",()=>{
                var pages=new[]{"gaming-gamemode","gaming-gamedvr","display-advancedgraphics"};
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:"+pages[index]){UseShellExecute=true});
            }):ActionButton("Apply",()=>ChangeWindows(index));
            action.MinWidth=75;action.VerticalAlignment=VerticalAlignment.Center;
            winChanges[i]=action;
            left.Children.Add(Rule());
            left.Children.Add(Pair(header,action,4));
            winNotes[i]=Label("");left.Children.Add(winNotes[i]);
            if(Release.Store) {
                winStatus[i].Visibility=Visibility.Collapsed;
                winNotes[i].Text=new[]{"Prioritize your game while playing.","Turning background capture off stops recent clips.","Pick RustClient.exe and choose the graphics adapter."}[i];
            }
        }
        left.Children.Add(Rule());
        pcPower=ActionButton("Toggle session power",TogglePowerPlan);pcPower.MinWidth=75;
        pcPower.IsEnabled=powerSwitch.IsEnabled;
        left.Children.Add(Pair(Label("High performance power plan",15,true),pcPower,4));
        left.Children.Add(Label("Only while Rust and this app run together. Can increase heat, battery drain and fan noise."));
        var right=Card(columns,2);
        pcPreset=ActionButton("Use PC preset",UsePcPreset);
        pcPreset.ToolTip="Reset Auto commands using GPU, RAM and refresh rate. Check the preview before launching.";
        right.Children.Add(Pair(Label("Steam launch options",19,true),pcPreset,6));
        hardwareNotes=Label("");right.Children.Add(hardwareNotes);
        steamStats=Label("",13,true);steamStats.Margin=new Thickness(0,5,0,6);right.Children.Add(steamStats);
        right.Children.Add(Label("A larger GC buffer uses more memory. A frame cap can limit peak FPS."));
        right.Children.Add(Rule());
        eyeOption=ActionButton("Toggle eye animations",()=>{motion.Eyes=!motion.Eyes;UpdatePcPage();});
        headOption=ActionButton("Toggle head smoothing",()=>{motion.Head=!motion.Head;UpdatePcPage();});
        fullKey=ActionButton("Change inertia spelling",()=>{motion.Qualified=!motion.Qualified;UpdatePcPage();});
        eyeOption.MinWidth=headOption.MinWidth=53;
        right.Children.Add(Pair(Label("Disable eye animations",14,true),eyeOption,6));
        right.Children.Add(Pair(Label("Head smoothing · 10",14,true),Strip(fullKey,headOption),5));
        motionNote=Label("");right.Children.Add(motionNote);
        previewFlags=new WrapPanel();
        var dark=new Border{Child=previewFlags,Background=ColorOf("141518"),CornerRadius=new CornerRadius(5),
            BorderBrush=ColorOf("393A3F"),BorderThickness=new Thickness(1),Margin=new Thickness(0,10,0,9),Padding=new Thickness(12,9,12,9)};
        right.Children.Add(dark);
        copySteam=ActionButton("Copy & open Steam",()=>{
            CopySteamFlags();
            try {System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("steam://gameproperties/252490"){UseShellExecute=true});}
            catch {Flash("Copied. Open Steam → Rust → Properties → General to paste the options.");}
        });
        copyOnly=ActionButton("Copy",CopySteamFlags);
        editCommands=ActionButton("Edit commands",()=>Navigate(1));
        editCommands.Margin=new Thickness(0,0,8,0);
        right.Children.Add(Pair(editCommands,Strip(copyOnly,copySteam),9));
        right.Children.Add(Label("Apply recommended saves this line to Steam."));
    }
    void CopySteamFlags() {
        Clipboard.SetText(PlayFlags(true));
        Flash("Copied. In Steam, go to Rust → Properties → General → Launch Options. Preserve other flags and remove duplicates.");
    }
    void PreviewSteamFlags(string flags) {
        previewFlags.Children.Clear();
        if(!flags.StartsWith("-")) {previewFlags.Children.Add(Label(flags));return;}
        var tokens=flags.Split(' ');
        for(int i=0;i<tokens.Length;i+=2) {
            var pair=Label(tokens[i]+" "+tokens[i+1]);
            pair.FontFamily=new FontFamily("Consolas");pair.Foreground=ColorOf("F3EEE9");
            pair.Margin=new Thickness(0,1,9,1);
            previewFlags.Children.Add(pair);
        }
    }
    Border Rule() {
        return new Border{Margin=new Thickness(0,9,0,9),Height=1,Background=ColorOf("3C3D42")};
    }
    void UpdatePcPage() {
        string path=store==null?"":store.FilePath;
        if(options==null || optionsFor!=path) {
            options=WindowsOption.Options(home,path);
            optionsFor=path;
        }
        for(int i=0;i<options.Length;i++) {
            var entry=options[i];var b=winChanges[i];var status=winStatus[i];
            b.IsEnabled=false;status.Foreground=Soft;
            if(entry==null) {
                status.Text="Unavailable";b.Content="N/A";
                winNotes[i].Text="Select a Rust installation with RustClient.exe to set its GPU preference.";
                continue;
            }
            winNotes[i].Text=entry.Warning;
            b.ToolTip=entry.Scope+"\n"+entry.Location;
            try {
                object currentValue=entry.Current();
                bool already=object.Equals(currentValue,entry.Desired(currentValue));
                bool backup=entry.HasBackup;
                status.Text=entry.Describe(currentValue)+(backup?"   /   Backup saved":"");
                b.Content=backup?"Undo":already?"Set":"Apply";b.IsEnabled=backup || !already;
                status.Foreground=already?ColorOf("8BDBB9"):Soft;
                Highlight(b,backup);
                System.Windows.Automation.AutomationProperties.SetName(b,b.Content+" "+optionTitles[i]);
            } catch(Exception e) {status.Text="Unavailable";b.Content="N/A";b.ToolTip=e.Message;}
        }
        pcPower.Content=power.Pending && !armed?"Restore":armed?active?"On":"Armed":"Off";Highlight(pcPower,armed);
        pcPreset.IsEnabled=store!=null && !queued;
        eyeOption.Content=motion.Eyes?"On":"Off";headOption.Content=motion.Head?"On":"Off";
        fullKey.Content=motion.Qualified?"Full name":"Short name";
        fullKey.ToolTip=motion.Qualified?"Using -client.headlerp_inertia False. Click for the short spelling.":"Using -headlerp_inertia 0. Click for the full Rust command.";
        fullKey.IsEnabled=motion.Head;
        Highlight(eyeOption,motion.Eyes);Highlight(headOption,motion.Head);
        motionNote.Text=motion.Head && !motion.Qualified?"Eyes and head motion may look different. If Rust ignores the short inertia flag, switch to Full name.":
            "These flags affect animation and camera feel. Rust may clamp the value. No FPS gain is assumed.";
        hardwareNotes.Text=hw.Gpu+"   /   "+(hw.Ram>0?hw.Ram+" GB RAM":"RAM unknown")+"   /   "+(display.Hz>1?display.Hz+" Hz":"Refresh unknown");
        var list=tuning.Plan(cfg,false,profile==3);
        var cap=list.FirstOrDefault(x=>x.Key=="fps.limit");
        var gc=list.FirstOrDefault(x=>x.Key=="gc.buffer");
        steamStats.Text="GC buffer  "+(gc==null?"unchanged":gc.Value+" MB")+"    ·    FPS  "+(cap==null?"unchanged":cap.Value=="0"?"unlimited":cap.Value);
        copyOnly.IsEnabled=copySteam.IsEnabled=Valid && CapValid;
        PreviewSteamFlags(!Valid?"Check the resolution on Game profile.":!CapValid?"Enter a frame cap from 30 to 240 in Auto commands.":PlayFlags(true));
        UpdateBatchBar();
    }
    void ChangeWindows(int index) {
        var entry=options[index];
        if(entry==null || comparing) return;
        try {
            object currentValue=entry.Current();
            bool undo=entry.HasBackup;
            object goal=undo?entry.Original():entry.Desired(currentValue);
            if(!undo && object.Equals(goal,currentValue)) return;
            string detail=entry.Name+"\n"+entry.Describe(currentValue)+"  →  "+entry.Describe(goal)+"\n\n"+entry.Scope+"\n\n"+
                (undo?"Restoring the previous value reverses this optimization.":entry.Warning+"\n\nThis change persists after the optimizer closes. Undo is available here.")+
                "\n\nChanges may take effect on the next game launch.\n\n"+(undo?"Restore the saved value?":"Apply this change?");
            if(!confirmChange(undo?"Undo Windows change":"Review Windows change",detail)) return;
            entry.Change(undo,currentValue);
            Activity.Log((undo?"Undo ":"Apply ")+entry.Name);
            Flash(undo?"Previous Windows preference restored.":"Windows preference saved. Restart the game to pick up the change.");
        } finally {UpdatePcPage();}
    }
}
}
