using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace RustV3 {
internal partial class Optimizer {
    int page;
    Tuning tuning;
    bool commandsOnly;
    readonly Button[] nav=new Button[8];
    readonly string[] pages={"Editor","CommandPage","HealthPage","BenchPage","PcPage","WipePage","SightPage","BindPage"};
    readonly List<Button> switches=new List<Button>();
    readonly Button[] caps=new Button[4];
    Button copyLive,applyCommands;
    TextBlock commandInfo,capStatus;
    TextBox inputCap;
    string PlayFlags(bool optimize) {
        return Flags()+(optimize?tuning.Startup(cfg,profile==3)+motion.Flags():"");
    }
    Button ActionButton(string caption,Action action,string style="Small") {
        var b=new Button{Content=caption,Style=(Style)win.Resources[style],Padding=new Thickness(13,8,13,8)};
        b.Click+=(s,e)=>{
            // Captions passed to the factory are fixed UI strings. Some controls later
            // display private server names, so never log their current content.
            Activity.Log("Action "+caption);
            Guard(action,caption);
        };
        return b;
    }
    TextBlock Label(string text,int size=13,bool bright=false) {
        return new TextBlock{Text=text,Foreground=bright?Brushes.White:Soft,FontSize=size>=17?size+2:size,
            FontFamily=size>=17?new FontFamily("Bahnschrift, Segoe UI"):win.FontFamily,
            FontWeight=bright?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    DockPanel Pair(UIElement left,UIElement right,int bottom=0) {
        var row=new DockPanel{Margin=new Thickness(0,0,0,bottom)};
        DockPanel.SetDock(right,Dock.Right);
        row.Children.Add(right);row.Children.Add(left);return row;
    }
    StackPanel Card(Panel parent,int col=0) {
        var content=new StackPanel();
        var box=new Border{Style=(Style)win.Resources["Card"],Child=content};
        Grid.SetColumn(box,col);parent.Children.Add(box);
        return content;
    }
    Grid Columns(Panel parent,double left=1,double right=1) {
        var g=new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(left,GridUnitType.Star)});
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(right,GridUnitType.Star)});
        parent.Children.Add(g);
        return g;
    }
    StackPanel Strip(params FrameworkElement[] controls) {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var c in controls) {
            if(row.Children.Count>0) c.Margin=new Thickness(8,0,0,0);
            row.Children.Add(c);
        }
        return row;
    }
    void InitPages() {
        var titles=new[]{"Game profile","Auto commands","System health","Benchmarks","PC & Steam","Wipe day","Crosshair","Binds"};
        for(int i=0;i<pages.Length;i++) {
            int target=i;
            var b=ActionButton(titles[i],()=>Navigate(target),"Flat");
            b.Margin=new Thickness(0,0,12,0);b.Padding=new Thickness(1,2,1,0);
            b.BorderThickness=new Thickness(0,0,0,3);
            Get<StackPanel>("MenuBar").Children.Add(b);nav[i]=b;
        }
        Get<ScrollViewer>("Viewport").SizeChanged+=(s,e)=>UpdatePlanSummary();
        BuildCommands();BuildHealth();BuildBench();BuildPcPage();BuildWipes();BuildSightPage();BuildBinds();
        BuildEnginePanel();ShowInterface();
        Navigate(0);
    }
    void UpdatePlanSummary() {
        var summary=T("PlanSummary");
        if(newEngine) {summary.Text="New engine   /   "+EngineName;summary.ToolTip=summary.Text;return;}
        var resolution=Valid?Width+" × "+Height:"Check resolution";
        string full=ProfileName+"   /   "+resolution;
        double room=Get<ScrollViewer>("Viewport").ActualWidth-Get<StackPanel>("MenuBar").ActualWidth-76;
        summary.Text=room<full.Length*7.7?resolution:full;
        summary.ToolTip=full;
    }
    void Navigate(int target) {
        if(newEngine && target!=0 && target!=6 && target!=7) target=0;
        if(!advancedView && AdvancedPage(target)) {advancedView=true;ShowInterface();}
        page=target;Activity.Log("Page "+pages[target]);
        for(int i=0;i<pages.Length;i++) {
            Get<StackPanel>(pages[i]).Visibility=i==page?Visibility.Visible:Visibility.Collapsed;
            nav[i].Foreground=i==page?Brushes.White:Soft;
            nav[i].BorderBrush=i==page?Red:Brushes.Transparent;
            System.Windows.Automation.AutomationProperties.SetItemStatus(nav[i],i==page?"Selected":"");
        }
        Get<ScrollViewer>("Viewport").ScrollToTop();
        if(page==2) RefreshHealth(true);else monitor.Stop();
        if(page==3) DiscoverLogs();
        if(page==5) OpenWipes();
        if(page==7) LoadBinds();
        if(page==6) SyncSight();
        else EndSightPreview();
        State();
    }
    void BuildCommands() {
        var parent=Get<StackPanel>("CommandPage");
        var reset=ActionButton("PC preset",UsePcPreset);
        var clear=ActionButton("Skip all",()=>{tuning.Preset(false);Refresh();});
        parent.Children.Add(Pair(Label("Rust loads these commands at startup. Skip keeps your saved value.",14),Strip(reset,clear),14));
        var columns=Columns(parent,1.3,1);
        var left=new StackPanel{Margin=new Thickness(0,0,14,0)};columns.Children.Add(left);
        foreach(var item in tuning.Items) {
            int index=switches.Count;
            var btn=ActionButton("Toggle command",()=>{var t=tuning.Items[index];t.Enabled=!t.Enabled;Activity.Log(t.Key+" enabled="+t.Enabled);Refresh();});
            btn.Width=78;btn.Padding=new Thickness(4,6,4,6);btn.VerticalAlignment=VerticalAlignment.Center;
            switches.Add(btn);
            var text=new StackPanel{Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};
            text.Children.Add(Label(item.Name,14,true));
            text.Children.Add(Label(item.Help));
            var row=Pair(text,btn);
            row.ToolTip=item.Key+" "+item.Value+(item.Restart?"   ·   Requires restart":"");
            row.MinHeight=42;
            left.Children.Add(row);
            if(index<tuning.Items.Count-1) left.Children.Add(new Border{Background=ColorOf("37383D"),Height=1,Margin=new Thickness(0,3,0,3)});
        }
        var cap=Card(columns,2);
        cap.Children.Add(Label("Frame rate limit",19,true));
        var modes=new UniformGrid{Rows=2,Columns=2,Margin=new Thickness(-4,8,-4,4)};
        var capsText=new[]{"Keep current","Display","Unlimited","Custom"};
        for(int i=0;i<4;i++) {
            int n=i;
            var b=ActionButton(capsText[i],()=>{if(profile==3) tuning.CompetitiveCap=n;else tuning.CapMode=n;Refresh();if(n==3){inputCap.Focus();inputCap.SelectAll();}});
            b.Margin=new Thickness(4);caps[i]=b;modes.Children.Add(b);
        }
        cap.Children.Add(modes);
        inputCap=new TextBox{Width=82,MaxLength=3,Text=tuning.CustomCap.ToString(),ToolTip="Custom cap from 30 to 240 FPS"};
        System.Windows.Automation.AutomationProperties.SetName(inputCap,"Frame rate limit in FPS");
        inputCap.TextChanged+=(s,e)=>{
            int n=Limit(inputCap.Text,240,0);
            if(n>=30) tuning.CustomCap=n;
            Refresh();
        };
        capStatus=Label("");
        cap.Children.Add(Pair(capStatus,inputCap));
        cap.Children.Add(Rule());
        cap.Children.Add(Label("Save commands",18,true));
        commandInfo=Label("");commandInfo.Margin=new Thickness(0,7,0,13);cap.Children.Add(commandInfo);
        applyCommands=ActionButton("Save auto commands",()=>ApplySelection(true),"Primary");cap.Children.Add(applyCommands);
        copyLive=ActionButton("Copy for F1",()=>{
            Clipboard.SetText(tuning.F1(cfg,profile==3));Flash("Copied live commands. Open F1 in Rust, paste and press Enter.");
        });
        copyLive.Margin=new Thickness(0,8,0,9);cap.Children.Add(copyLive);
        cap.Children.Add(Label("F1 skips CPU affinity and renderer consolidation. Both require a restart. Live console changes have no backup."));
    }
    int CurrentCap {get{return profile==3?tuning.CompetitiveCap:tuning.CapMode;}}
    bool CapValid { get {return newEngine || CurrentCap!=3 || Limit(inputCap.Text,240,0)>=30;} }
    void UpdateCommands() {
        if(tuning==null || applyCommands==null) return;
        var selected=tuning.Plan(cfg,false,profile==3);
        int changes=selected.Count(s=>s.Value!=cfg.Get(s.Key));
        int count=selected.Count;
        nav[1].Content="Auto commands ("+count+")";
        UpdatePlanSummary();
        Get<StackPanel>("CommandPage").IsEnabled=!queued;
        for(int i=0;i<switches.Count;i++) {
            var t=tuning.Items[i];var b=switches[i];
            b.IsEnabled=t.Available && cfg.Has(t.Key);
            b.Content=!cfg.Has(t.Key)?"Missing":!t.Available?"N/A":t.Enabled?"On":"Skip";
            Highlight(b,b.IsEnabled && t.Enabled);
            System.Windows.Automation.AutomationProperties.SetName(b,t.Name+", "+b.Content);
            b.ToolTip=t.Key+"     "+(cfg.Get(t.Key)??"missing")+"  →  "+t.Value;
        }
        for(int i=0;i<4;i++) {
            caps[i].IsEnabled=i==0 || (cfg.Has("fps.limit") && (i!=1 || tuning.DisplayCap>0));
            Highlight(caps[i],i==CurrentCap);
        }
        caps[1].Content=tuning.DisplayCap>0?"Display · "+tuning.DisplayCap:"Display";
        inputCap.Visibility=CurrentCap==3?Visibility.Visible:Visibility.Collapsed;
        capStatus.Text=CurrentCap==3?"Enter 30–240 FPS.":profile==3?"Competitive remembers its own limit mode.":"Saved cap   ·   "+(cfg.Get("fps.limit")=="0"?"Unlimited":cfg.Get("fps.limit")??"Unavailable");
        capStatus.Foreground=CapValid?Soft:Red;
        commandInfo.Text=count==0?"Select a command or frame limit to save.":count+" selected. "+(changes==0?"All match your saved settings.":changes+" will change in client.cfg.");
        applyCommands.Content=active?"Queue commands after exit":"Apply commands";
        applyCommands.IsEnabled=store!=null && count>0 && CapValid;
        copyLive.IsEnabled=tuning.F1(cfg,profile==3).Length>0 && CapValid;
    }
}
}
