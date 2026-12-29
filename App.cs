using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Reflection;
using System.Collections.Generic;
using Microsoft.Win32;

namespace RustV3 {
/// <summary>Owns the WPF window and shared state. Each feature page extends this
/// class, while file edits, measurements and recovery live in separate types.</summary>
internal partial class Optimizer {
    internal readonly Window win;
    readonly string home;
    readonly DispatcherTimer timer=new DispatcherTimer();
    Hardware hw;
    Display display;
    Config cfg=new Config("");
    Store store;
    string configPath="", error="", message="";
    bool active,queued,editing;
    int profile=2,aspect,upscale,recommended;
    DateTime? finished;
    DateTime resetMessage;
    int customW=1440,customH=1080;
    List<Setting> pending;
    readonly Button[] tabs=new Button[4];
    readonly string[] symbols={
        "M2,18 A11,11 0 1 1 22,18 M12,14 L18,7 M10,15 A2,2 0 1 0 14,15 A2,2 0 1 0 10,15 M4,12 H6 M12,4 V6",
        "M2,8 L7,2 H17 L22,8 L12,22Z M2,8 H22 M7,2 L9,8 L12,22 L15,8 L17,2",
        "M2,5 H7 M12,5 H22 M2,12 H14 M19,12 H22 M2,19 H5 M10,19 H22 M7,3 H12 V7 H7Z M14,10 H19 V14 H14Z M5,17 H10 V21 H5Z",
        "M3,12 A9,9 0 1 0 21,12 A9,9 0 1 0 3,12 M12,0 V7 M12,17 V24 M0,12 H7 M17,12 H24 M11,12 H13"};
    T Get<T>(string name) where T:FrameworkElement {return (T)win.FindName(name);}
    TextBlock T(string name) {return Get<TextBlock>(name);}
    Button B(string name) {return Get<Button>(name);}
    TextBox W {get{return Get<TextBox>("WidthPx");}}
    TextBox H {get{return Get<TextBox>("HeightPx");}}
    Brush ColorOf(string hex) {return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));}
    Brush Red {get{return (Brush)win.Resources["Red"];}}
    Brush Soft {get{return (Brush)win.Resources["Soft"];}}
    void On(string name,Action action) {B(name).Click+=(s,e)=>{Activity.Log("Button "+name);Guard(action,name);};}
    void Guard(Action action,string area="Action") {
        try {action();} catch(Exception e) {Activity.Error(area,e);UpdateErrorButton();Alert(e.Message);}
    }
    void Alert(string msg) {Activity.Log("Warning shown");MessageBox.Show(win,msg,win.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
    [STAThread] public static void Main() {
        try {
            bool created;
            // Share the lock and data folder so V2 and V3 cannot write the same backups concurrently.
            using(var mutex=new System.Threading.Mutex(true,@"Local\RustOptimizerV2-Session",out created)) {
            if(!created) { MessageBox.Show("Rust Optimizer is already open. Check the taskbar.",Release.Title);return; }
            string data=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if(Release.Store) data=StoreDataFolder(data);
            Activity.Start(Path.Combine(data,"Rust Optimizer Logs"));
            AppDomain.CurrentDomain.UnhandledException+=(s,e)=>Activity.Error("Background thread",e.ExceptionObject as Exception,true);
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException+=(s,e)=>Activity.Error("Background task",e.Exception);
            var app=new Application();
            app.DispatcherUnhandledException+=(s,e)=>{
                Activity.Error("Window",e.Exception,true);
                e.Handled=true;
                MessageBox.Show("RUST OPTIMIZER needs to close. Reopen it and choose Errors to check the crash report.",Release.Title);
                app.Shutdown(1);
            };
            var instance=new Optimizer(Path.Combine(data,"RustOptimizerV2"));
            instance.win.Loaded+=instance.CheckOnOpen;
#if STORE
            app.Run(instance.win);
#else
            bool ending=false;
            app.SessionEnding+=(s,e)=>ending=true;
            int result=app.Run(instance.win);
            // Never open a deferred installer during logoff, shutdown or crash recovery.
            if(result==0 && !ending) instance.FinishUpdate();
#endif
            Activity.Log("Closed");
            }
        } catch(Exception e) {
            Activity.Error("Startup",e,true);
            MessageBox.Show("RUST OPTIMIZER couldn't start. Check the files in "+Activity.Folder+"\n\n"+e.Message,Release.Title);
        }
    }
    readonly Func<bool> running;
    readonly Action<ProcessStartInfo> launchSteam;
    internal Optimizer(string root,Func<bool> gameState=null,Action<ProcessStartInfo> steamAction=null) {
        running=gameState ?? Game.Running;
        launchSteam=steamAction ?? (info=>Process.Start(info));
        home=root;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
            win=(Window)XamlReader.Load(stream);
        win.Title=Release.Title;
        On("Guide",QuickStart);
        On("MyProfiles",ManageProfiles);
        On("ActiveProfile",ManageProfiles);
        On("Logs",OpenLogs);
        On("Errors",OpenIssues);
        UpdateErrorButton();
        On("Updates",UpdatesMenu);
#if !STORE
        On("InstallStatus",UpdatesMenu);
        RefreshInstallStatus();
        On("GetUpdate",InstallUpdate);
        On("Later",()=>PrepareUpdate(true));
        On("Stay",DismissUpdate);
#endif
        if(Release.Store) B("Updates").ToolTip="Open Microsoft Store updates";
        win.PreviewKeyDown+=(s,e)=>{
            if(comparing || savingPc || installing) return;
            if(!newEngine && e.Key==Key.P && Keyboard.Modifiers==ModifierKeys.Control && !queued) {
                e.Handled=true;Guard(ManageProfiles,"Profile editor");return;
            }
            if(e.Key==Key.E && Keyboard.Modifiers==ModifierKeys.Control) {
                e.Handled=true;Guard(OpenIssues,"Errors");return;
            }
            if(e.Key==Key.F1 || (e.Key==Key.L && Keyboard.Modifiers==ModifierKeys.Control)) {
                e.Handled=true;
                B(e.Key==Key.F1?"Guide":"Logs").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        };
        TextBox changed=null;
        win.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((s,e)=>{
            var edit=e.OriginalSource as TextBox;
            if(edit!=null && edit.IsKeyboardFocused && !edit.IsReadOnly) changed=edit;
        }),true);
        win.AddHandler(TextBox.LostKeyboardFocusEvent,new KeyboardFocusChangedEventHandler((s,e)=>{
            if(changed==null || e.OriginalSource!=changed) return;
            string field=changed==W || changed==H?"Resolution":changed==inputCap?"FPS limit":
                changed==joinAddress || changed==serverIp?"Server address":changed==joinWhen?"Join time":"Filter";
            Activity.Log("Edited "+field);changed=null;
        }),true);
        double scale=Math.Min(1,Math.Min((SystemParameters.WorkArea.Width-12)/win.MinWidth,(SystemParameters.WorkArea.Height-12)/win.MinHeight));
        if(scale>0 && scale<1) {
            win.MinWidth*=scale;win.MinHeight*=scale;
            ((FrameworkElement)win.Content).LayoutTransform=new ScaleTransform(scale,scale);
        }
        win.Height=Math.Min(win.Height,SystemParameters.WorkArea.Height-12);
        win.Width=Math.Min(win.Width,SystemParameters.WorkArea.Width-12);
        Get<Image>("Scene").Source=Scene.Draw();
        On("Minimize",()=>win.WindowState=WindowState.Minimized);
        On("Maximize",Maximize);
        On("CloseApp",win.Close);
        Get<Grid>("Header").MouseLeftButtonDown+=(s,e)=>{
            if(e.ClickCount==2) Maximize();
            else if(e.ButtonState==MouseButtonState.Pressed) win.DragMove();
        };
        win.Closing+=(s,e)=>{
            if(bindSending!=null) {bindSending.Cancel();e.Cancel=true;return;}
            if(savingPc || installing) {e.Cancel=true;return;}
            if(comparing) {stopTest.Cancel();e.Cancel=true;return;}
            if(joinCancel!=null) {
                if(joinSending) {joinCancel.Cancel();e.Cancel=true;return;}
                if(MessageBox.Show(win,"Closing cancels your automatic server join. Close anyway?","Join scheduled",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes) {e.Cancel=true;return;}
                joinCancel.Cancel();
            }
            if(queued && MessageBox.Show(win,"Closing the optimizer cancels your queued profile. Close anyway?","Profile waiting",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes) {e.Cancel=true;return;}
            timer.Stop();monitor.Stop();
            try {power.End();} catch(Exception ex) {Activity.Error("Restore power",ex);Alert("Check your Windows power plan. "+ex.Message);}
            Save();
        };
        BuildTabs();
        On("Browse",Browse);
        On("Native",()=>SetMode(0)); On("Stretch",()=>SetMode(1)); On("Custom",()=>SetMode(2));
        On("Auto",()=>SetUpscale(0));On("Off",()=>SetUpscale(1));On("Keep",()=>SetUpscale(2));
        On("Modes",ShowModes);
        On("Scan",Rescan);
        On("Use",()=>Select(recommended));
        On("Simple",()=>SetInterface(false));
        On("Advanced",()=>SetInterface(true));
        On("SimpleNative",()=>SetMode(0));
        On("SimpleStretch",()=>SetMode(1));
        On("SimpleUse",()=>Select(recommended));
        On("CopyFlags",()=>{Clipboard.SetText(Flags());Flash("Copied launch options. Paste into Steam → Rust → Properties → Launch Options.");});
        On("Review",Review);
        On("Apply",Apply);
        On("Restore",Restore);
        On("Launch",()=>Launch(false));
        On("Boost",()=>Launch(true));
        W.TextChanged+=Edited; H.TextChanged+=Edited;
        Load();
        Scan();
        LoadConfig();
        if(savedTuning==null && store!=null) tuning.ForHardware(cfg);
        active=running();
        InitPages();
        SetMode(aspect);
        if(!newEngine && !File.Exists(Prefs)) Select(recommended);
        timer.Interval=TimeSpan.FromSeconds(2);
        timer.Tick+=(s,e)=>Guard(Tick,queued?"Apply":"Background refresh");
        timer.Start();
    }
    void Maximize() {win.WindowState=win.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    string Prefs {get{return Path.Combine(home,"preferences.txt");}}
    void Save() {
        try {
            Directory.CreateDirectory(home);
            var lines=new[]{configPath,profile.ToString()}.Concat(ControlSettings()).Concat(new[]{lastServer,wipeRegion,wipeView,custom==null?"":custom.Id});
            if(custom!=null && priorSettings!=null) lines=lines.Concat(priorSettings);
            File.WriteAllLines(Prefs,lines.Concat(new[]{"engineCaps="+competitiveLimit+","+balancedLimit,
                engineCompetitive?"engine=competitive":"engine=balanced",advancedPreference?"view=advanced":"view=simple"}));
            Activity.Log("Preferences saved");
        } catch(Exception e) {Activity.Error("Preferences",e);Flash("Could not save your app preferences. "+e.Message);}
    }
    string savedTuning;
    void Load() {
        try {
            if(!File.Exists(Prefs)) return;
            var lines=File.ReadAllLines(Prefs);
            if(lines.Length<6) return;
            advancedView=lines.Last()=="view=advanced";
            engineCompetitive=lines.Length>12 && lines[lines.Length-2]=="engine=competitive";
            if(lines.Length>=15 && lines[lines.Length-3].StartsWith("engineCaps=",StringComparison.Ordinal)) {
                var limits=lines[lines.Length-3].Substring("engineCaps=".Length).Split(',');
                if(limits.Length==2) {
                    competitiveLimit=NewEngine.ReadCap(limits[0],0);
                    balancedLimit=NewEngine.ReadCap(limits[1],-1);
                }
            }
            if(lines.Length>=9) {
                var previous=ServerTarget.Parse(lines[8]);
                if(previous!=null) lastServer=previous.Endpoint;
            }
            if(lines.Length>=10 && WipeBoard.Regions.ContainsKey(lines[9])) wipeRegion=lines[9];
            if(lines.Length>=11 && WipeViews.Contains(lines[10])) wipeView=lines[10];
            if(Path.GetFileName(lines[0]).Equals("client.cfg",StringComparison.OrdinalIgnoreCase)) configPath=lines[0];
            profile=Limit(lines[1],3,2);
            ReadControls(lines.Skip(2).Take(6).ToArray());
            if(lines.Length>=12 && lines[11]!="") {
                if(lines.Length>=18) priorSettings=lines.Skip(12).Take(6).ToArray();
                try {
                    custom=ProfileFile.Open(ProfileFile.LocalPath(home,lines[11]));
                    custom.Id=lines[11];profile=custom.Preset;
                } catch(Exception e) {
                    Activity.Error("Reopen profile",e);
                    if(priorSettings!=null) ReadControls(priorSettings);
                    priorSettings=null;
                }
            }
        } catch(Exception e) {Activity.Error("Read preferences",e);}
    }
    static int Limit(string value,int max,int fallback) {
        int n;return Int32.TryParse(value,out n)&&n>=0&&n<=max?n:fallback;
    }
    void Browse() {
        var dlg=new OpenFileDialog{Title="Select Rust's cfg\\client.cfg",Filter="Rust configuration (client.cfg)|client.cfg",FileName="client.cfg"};
        if(dlg.ShowDialog(win)==true) {configPath=dlg.FileName;LoadConfig();Refresh();Save();}
    }
    void LoadConfig() {
        store=null; error="";cfg=new Config("");
        try {
            configPath=Game.Locate(configPath);
            if(!File.Exists(configPath)) {Activity.Log("Game settings missing");error="Run Rust once and close it. Choose Find Rust settings above and open Rust’s cfg\\client.cfg.";return;}
            var st=new Store(configPath,home);
            cfg=st.Read();
            if(!cfg.Has("graphics.drawdistance")) throw new IOException("No graphics settings found. Select Rust's client.cfg.");
            store=st;
            Activity.Log("Game settings loaded");
        } catch(Exception e) {Activity.Error("Load game settings",e);error=e.Message;}
        finally {DetectUpscaling();CheckEngine();}
    }
    void DetectUpscaling() {
        supportsDlss=hw.CanDlss(configPath,cfg);
        fsrStatus=hw.Fsr(configPath,cfg);
    }
    void BuildTabs() {
        var labels=new[]{"Lighter shadows and fewer particles","Full textures and richer lighting","Distant detail with fewer reflections","Low detail · 1,500 m · 90° FOV"};
        for(int i=0;i<tabs.Length;i++) {
            int n=i;
            var tab=ActionButton("Choose profile",()=>Select(n));
            tab.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            tab.ToolTip=Profiles.Notes[i];tab.Padding=new Thickness(15,9,13,9);
            tab.Margin=new Thickness(0,0,0,3);
            var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(symbols[i]),StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=24,Height=24,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
            var names=new StackPanel();
            names.Children.Add(Label(Profiles.Names[i],18,true));
            names.Children.Add(Label(labels[i]));
            var content=Strip(icon,names);
            names.Margin=new Thickness(16,0,0,0);
            tab.Content=content;tabs[i]=tab;
            Get<UniformGrid>("Tabs").Children.Add(tab);
        }
    }
    void Select(int index) {
        profile=index;custom=null;Activity.Log("Profile "+Profiles.Names[index]);message="";
        if(priorSettings!=null) {
            ReadControls(priorSettings);priorSettings=null;
            tuning.Decode(savedTuning);inputCap.Text=tuning.CustomCap.ToString();
            SetMode(aspect);
        } else Refresh();
    }
    void SetUpscale(int index) {upscale=index;Activity.Log("Upscaling "+index);message="";Refresh();}
    void Highlight(Button b,bool selected) {
        System.Windows.Automation.AutomationProperties.SetItemStatus(b,selected?"Selected":"");
        b.BorderBrush=selected?Red:ColorOf("505054");
        b.Background=selected?(Brush)win.Resources["Active"]:ColorOf("1A1A1D");
        b.Foreground=selected?ColorOf("FF846D"):ColorOf("F5F5F6");
    }
    async void Rescan() {
        var scan=B("Scan");
        scan.IsEnabled=false;scan.Content="Scanning…";
        try {
            await Dispatcher.Yield(DispatcherPriority.Background);
            if(queued || comparing || savingPc) return;
            Scan();LoadConfig();SetMode(aspect);
            if(store!=null) Flash("Hardware and display information updated.");
        } catch(Exception e) {Activity.Error("Scan",e);Alert("Hardware scan failed. "+e.Message);}
        finally {scan.Content="Scan again";scan.IsEnabled=true;}
    }
    void Scan() {
        var hardware=Hardware.Scan();
        display=Display.Scan();hw=hardware;
        Activity.Log("Hardware scan completed");
        string previous=tuning==null?savedTuning:tuning.Encode();
        tuning=new Tuning(hw,display.Hz);
        if(previous!=null) tuning.Decode(previous);
        ShowHardware();
    }
    void ShowHardware() {
        Get<UniformGrid>("HardwareRows").Children.Clear();
        Row("GPU",hw.Gpu);
        Row("CPU",hw.Cpu);
        Row("Memory",(hw.Ram>0?hw.Ram+" GB RAM":"RAM unknown")+"  /  "+(hw.Vram>0?hw.Vram+" GB VRAM":"VRAM unknown"));
        Row("Display",display.Width>0?display.Current:"Unknown display");
        B("Native").Content=display.NativeW*9==display.NativeH*16?"16:9  Native":"Native";
        B("Launch").ToolTip=Game.SteamExe()==null?"Steam not detected. Use Copy launch options.":"Play with the current saved settings and selected resolution. No config edits.";
        B("Native").ToolTip=display.NativeW+" × "+display.NativeH+"  •  Primary display";
    }
    void Row(string key,string value) {
        var d=new StackPanel{Margin=new Thickness(0,0,13,0)};
        d.Children.Add(new TextBlock{Text=key.ToUpperInvariant(),Style=(Style)win.Resources["Kicker"]});
        var spec=Label(key=="CPU" && value.EndsWith(" Processor")?value.Substring(0,value.Length-10):value,14,true);
        spec.ToolTip=value;
        spec.Margin=new Thickness(0,4,0,0);
        d.Children.Add(spec);
        Get<UniformGrid>("HardwareRows").Children.Add(d);
    }
    void SetMode(int n) {
        aspect=n;
        int w=display.NativeW,h=display.NativeH;
        if(n==1) {
            var sizes=display.Modes.Select(s=>s.Split('x')).Select(a=>new[]{int.Parse(a[0]),int.Parse(a[1])})
                .Where(a=>a[0]*3==a[1]*4 && a[1]<=h && a[0]>=1024).OrderByDescending(a=>a[1]).FirstOrDefault();
            w=sizes==null?1440:sizes[0];h=sizes==null?1080:sizes[1];
        }
        if(n==2) {w=customW;h=customH;}
        editing=true;W.Text=w.ToString();H.Text=h.ToString();editing=false;
        Activity.Log("Resolution "+w+"x"+h);
        message="";Refresh();
        if(n==2) {W.Focus(); W.SelectAll();}
    }
    void Edited(object sender,TextChangedEventArgs e) {
        if(editing || hw==null) return;
        aspect=2; message="";
        if(Valid) {customW=Width;customH=Height;}
        Refresh();
    }
    int Width {get{return Limit(W.Text,16384,0);}}
    int Height {get{return Limit(H.Text,8640,0);}}
    bool Valid {get{return Width>=640 && Height>=480;}}
    string Flags() {return Game.Flags(Width,Height,sights!=null && sights.Borderless);}
    bool supportsDlss;
    string fsrStatus;
    bool Dlss {get{return upscale==0 && supportsDlss;}}
    List<Setting> Plan() {
        if(newEngine) return NewEngine.Plan(engineCompetitive,EngineCap);
        bool dlss=Dlss;
        var plan=Profiles.Create(profile,dlss,upscale!=2 && !dlss,tuning.Plan(cfg,false,profile==3));
        if(custom!=null) custom.Adjust(plan);
        return plan;
    }
    void Refresh() {
        
        T("ConfigLabel").Text=store==null?"Find Rust settings   ›":"Rust settings found   ·   Change file";
        B("Browse").ToolTip=store==null?"Select cfg\\client.cfg":configPath+"\nClick to change";
        if(newEngine) {RefreshEngine();State();return;}
        B("ActiveProfile").Visibility=custom==null?Visibility.Collapsed:Visibility.Visible;
        if(custom!=null) {
            T("CustomName").Text=custom.Name+"   ✓";
            T("CustomInfo").Text=custom.Base+" base  ·  "+(custom.Notes==""?"Custom profile":custom.Notes.Replace('\r',' ').Replace('\n',' '));
            B("ActiveProfile").ToolTip=custom.Notes==""?"Edit profile":custom.Notes;
            System.Windows.Automation.AutomationProperties.SetName(B("ActiveProfile"),custom.Name+", selected. Edit profile");
        }
        for(int i=0;i<tabs.Length;i++) {
            bool selected=custom==null && i==profile;
            var tab=tabs[i];
            tab.Padding=custom==null?new Thickness(15,9,13,9):new Thickness(15,5,13,5);
            tab.Background=selected?(Brush)win.Resources["Active"]:(Brush)win.Resources["Panel"];
            tab.BorderBrush=selected?Red:Brushes.Transparent;
            var content=(StackPanel)tab.Content;
            ((System.Windows.Shapes.Path)content.Children[0]).Stroke=selected?Red:Soft;
            var title=(TextBlock)((StackPanel)content.Children[1]).Children[0];
            title.Text=Profiles.Names[i]+(selected?"   ✓":"");
            title.Foreground=selected?ColorOf("FF947C"):Brushes.White;
            System.Windows.Automation.AutomationProperties.SetName(tab,Profiles.Names[i]+(selected?", selected":""));
        }
        int j=0;foreach(string b in new[]{"Native","Stretch","Custom"}) Highlight(B(b),aspect==j++);
        j=0;foreach(string b in new[]{"Auto","Off","Keep"}) Highlight(B(b),upscale==j++);
        bool listed=display.Supported(Width,Height);
        bool stretch=Valid && Width*3==Height*4;
        string ratio=stretch?"4:3":(Width*9==Height*16?"16:9":"Custom");
        T("ModeInfo").Text=!Valid?"Width must be 640–16384 px and height 480–8640 px.":ratio+(sights!=null && sights.Borderless?"  ·  Borderless  ·  May use the desktop resolution":listed?"  ·  Listed by Windows  ·  Fullscreen":"  ·  Unlisted mode. Rust may fall back to another size.");
        T("ModeInfo").Foreground=listed && Valid?Soft:ColorOf("FFBF77");
        T("ScaleInfo").Text=!Valid?"Correct both dimensions to enable launch.":stretch?"Launch here for 4:3. Enable GPU scaling and select "+(hw.Rtx?"Full-screen in NVIDIA Control Panel.":hw.Gpu.Contains("Radeon")?"Full panel in AMD Software.":"Full panel (AMD) or Full-screen (NVIDIA)."):
            "Save this size in PC & Steam to use it every time you play.";
        string dlss=upscale==2?"Keep saved DLSS and DLAA":upscale==1?"DLSS and DLAA off":
            supportsDlss?"DLSS Max Quality":hw.Rtx?"DLSS support unconfirmed":"DLSS requires an RTX GPU";
        T("DlssInfo").Text="100% render scale  ·  "+dlss;
        T("FsrInfo").Text=fsrStatus;
        string reason;
        recommended=hw.Suggest(Width*Height,out reason);
        bool measured=report!=null && report.Matches(HardwareId,SettingsId,Width,Height);
        if(measured) {
            recommended=report.Winner;
            var winner=report.Rows[recommended];
            reason="Measured "+winner.Average.ToString("0.0")+" FPS average and "+winner.Low.ToString("0.0")+" FPS for the 1% low.";
        }
        T("Rec").Text=(measured?"Test winner · ":"Suggested · ")+Profiles.Names[recommended];
        T("Reason").Text=reason; T("Reason").ToolTip="Estimate based on the largest dedicated GPU, CPU threads, memory and pixel count. No FPS benchmark.";
        if(measured) T("Reason").ToolTip="Result from "+report.When.ToString("g")+" at the same window size and selected settings.";
        B("Use").Content=measured?"Use winner":"Use suggestion"; B("Use").Visibility=custom==null && recommended==profile?Visibility.Collapsed:Visibility.Visible;
        B("CopyFlags").IsEnabled=Valid;
        UpdateSimple(measured,reason,dlss,stretch,listed);
        State();
    }
    void State() {
        UpdateErrorButton();
        Get<StackPanel>("ViewMode").IsEnabled=!comparing && !savingPc && !installing;
        Get<Border>("GameActions").Visibility=advancedView || page==0 || queued?Visibility.Visible:Visibility.Collapsed;
        B("Errors").IsEnabled=!comparing && !installing;
        B("Guide").IsEnabled=B("Updates").IsEnabled=!comparing && !installing;
        B("MyProfiles").IsEnabled=B("ActiveProfile").IsEnabled=!comparing && !queued && !installing;
        if(comparing) {
            foreach(var name in new[]{"Browse","Review","Restore","Apply","Boost","Launch"}) B(name).IsEnabled=false;
            T("NoteLead").Text="Benchmark running";
            T("Note").Text="Keep Rust in front. Alt+Tab interrupts the test. No result is selected until every pass finishes.";
            return;
        }
        B("Review").IsEnabled=true;
        UpdateCommands();
        if(page==4) UpdatePcPage();
        if(page==7) {
            if(bindSource!=configPath || bindLive!=active) LoadBinds();
            else BindState();
        }
        Get<System.Windows.Shapes.Ellipse>("StateDot").Fill=ColorOf(active?"FFB95C":"77D9AE");
        T("GameStatus").Text=active?"Rust running":"Rust closed";
        Get<StackPanel>("Editor").IsEnabled=!queued;B("Browse").IsEnabled=!queued;
        B("Apply").IsEnabled=store!=null && CapValid || queued;
        B("Launch").IsEnabled=!active && !queued && (newEngine || Valid) && Game.SteamExe()!=null;
        B("Boost").IsEnabled=B("Launch").IsEnabled && store!=null && CapValid;
        B("Boost").Visibility=active || queued?Visibility.Collapsed:Visibility.Visible;
        B("Launch").Visibility=page==3 && !manualBench?Visibility.Collapsed:B("Boost").Visibility;
        B("Apply").Style=(Style)win.Resources[active||queued?"Primary":(object)typeof(Button)];
        B("Boost").Background=page==0?ColorOf("BC351F"):ColorOf("2C2E33");
        B("Boost").BorderBrush=page==0?ColorOf("ED5941"):ColorOf("42444B");
        B("Restore").IsEnabled=store!=null && !queued;
        B("Apply").Content=queued?"Cancel queue":active?"Queue after exit":advancedView?"Apply game settings":"Save settings";
        string lead="",body="";bool warn=false;
        if(queued) {lead=commandsOnly?"Commands queued":newEngine || custom==null?ProfileName+" queued":"Custom profile queued";body="Keep the optimizer open. Changes will be saved after Rust exits and loaded on the next launch.";warn=true;}
        else if(page==5) {lead="Wipe day";body="Wipe times use your PC clock. Check update delays with the server owner. A join request cannot reserve a slot.";}
        else if(page==6) {lead="Crosshair";body="Keep the optimizer open. For overlay visibility, use borderless mode. Check your server’s rules before playing.";}
        else if(page==7) {lead="Binds";body=newEngine?"Hover Loot uses the front side button by default. Review the current binding before saving.":advancedView?"Use the buttons in Binds for shortcuts. Apply game settings only changes your graphics and auto commands.":"Review what the key currently does before saving a shortcut. Advanced mode includes the F1 terminal.";}
        else if(store==null) {lead="Find Rust";body=error;warn=true;}
        else if(!CapValid) {lead="Check auto commands";body="Enter a cap between 30 and 240 FPS or pick another limit.";warn=true;}
        else if(active) {lead="Rust is running";body="Choose Queue after exit and leave the optimizer open. Your changes will load the next time Rust starts.";warn=true;}
        else if(!newEngine && !Valid) {lead="Check resolution";body="Enter a valid width and height in Game profile before launching Rust.";warn=true;}
        else if(page==0) {
            int changes=Plan().Count(s=>cfg.Has(s.Key) && cfg.Get(s.Key)!=s.Value);
            lead=changes==0?"Up to date":changes==1?"1 pending change":changes+" changes";
            body=changes==0?"The selected profile and commands match client.cfg.":"Review changes before saving. A backup is created automatically.";
        } else if(page==1) {lead="Auto commands";body="Use Apply commands to keep your current graphics. Apply game settings saves both.";}
        else if(page==2) {lead="System health";body="These readings cover the whole PC. Use Benchmarks to measure Rust’s frame rate.";}
        else if(page==3) {lead="1% low";body="This shows how smoothly Rust runs during the slowest 1% of frames. Higher is better.";}
        else {lead="PC & Steam";body="Apply recommended opens a review. Restore all covers Windows and Steam. Use Backups for game settings.";}
        if(!queued && message!="") {lead="";body=message;warn=false;}
        T("NoteLead").Text=lead;T("Note").Text=body;
        T("NoteLead").Foreground=ColorOf(warn?"FFBF77":"F2EDE9");
        Get<Border>("Notice").Background=ColorOf(warn?"30251D":"222225");
        UpdateTestButtons();
    }
    void Flash(string msg) {message=msg;resetMessage=DateTime.UtcNow.AddSeconds(9);State();}
    // Rust can still be flushing client.cfg as its window disappears. Wait for
    // three seconds after exit before handing the saved selection to Store.
    void Tick() {
        if(comparing || savingPc) return;
        UpdateErrorButton();
        if(page==5) WipeTick();
        if(message!="" && DateTime.UtcNow>=resetMessage) {message="";State();}
        bool now=running();
        if(active!=now) {
            active=now;Activity.Log(active?"Rust opened":"Rust closed");message="";finished=null;
            if(!queued && !active) LoadConfig();
            Refresh();
        }
        if(active!=powerObserved) TryPower();
        if(page==2 && win.WindowState!=WindowState.Minimized) RefreshHealth(false);
        if(page==3 && win.WindowState!=WindowState.Minimized) DiscoverLogs();
        if(!queued || active || !win.IsEnabled) return;
        if(!finished.HasValue) {finished=DateTime.UtcNow;return;}
        if((DateTime.UtcNow-finished.Value).TotalSeconds<3) return;
        queued=false;finished=null;
        Write(pending,null,null);
    }
    void Apply() { ApplySelection(false); }
    /// <summary>Freeze the selection for an immediate or queued write.
    /// Calling this again while queued cancels the pending edit.</summary>
    void ApplySelection(bool only) {
        if(queued) {Activity.Log("Queue canceled");queued=false;pending=null;commandsOnly=false;finished=null;LoadConfig();Refresh();Flash("Queue canceled. No settings written.");return;}
        if(store==null || !CapValid) return;
        commandsOnly=only;
        active=running();message="";State();
        var selection=only && !newEngine?tuning.Plan(cfg,false,profile==3):Plan();
        Save();
        if(active) {
            pending=selection;queued=true;Activity.Log("Queued settings");finished=null;State();
        } else Write(selection,null,cfg);
    }
    void Write(List<Setting> plan,string restore,Config reviewed) {
        string result;
        try {
            if(NewEngine.Installed(configPath)!=newEngine) throw new IOException("Rust changed engine. Review the refreshed settings before saving.");
            var count=store.Apply(plan,restore,running,reviewed);
            Activity.Log((restore!=null?"Restored":commandsOnly?"Commands":newEngine?"Applied new engine "+EngineName:"Applied "+Profiles.Names[profile])+" changes="+count);
            result=count==0?"Settings already match.":(restore!=null?"Backup restored.":commandsOnly?"Commands saved.":ProfileName+" applied.")+" "+count+" settings saved with a backup.";
        } finally {commandsOnly=false;pending=null;LoadConfig();active=running();message="";Refresh();}
        Flash(result+" Choose Launch only to play with the saved settings.");
    }
    void Launch(bool optimize) {
        if(running()) {active=true;State();return;}
        if(queued || (!newEngine && !Valid) || optimize && (store==null || !CapValid)) return;
        if(NewEngine.Installed(configPath)!=newEngine) {LoadConfig();Refresh();Flash("Rust changed engine. Review your selection and launch again.");return;}
        if(!newEngine && !display.Supported(Width,Height) && MessageBox.Show(win,"Windows did not list this size. Rust may choose a different resolution. Launch anyway?","Unlisted resolution",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes) return;
        string exe=Game.SteamExe();
        if(exe==null) {Alert("Steam not found. Copy the launch options to Steam manually.");return;}
        var args=LaunchArguments(optimize);
        Save();
        if(optimize) Write(Plan(),null,cfg);
        if(running() || optimize && store==null) return;
        launchSteam(new ProcessStartInfo(exe,"-applaunch 252490"+args){UseShellExecute=false});
        Activity.Log("Requested Steam launch "+(newEngine?"new engine":Width+"x"+Height));
        Flash((optimize?"Settings ready. ":"")+"Launch requested through Steam"+(newEngine?"":" at "+Width+" × "+Height)+". Confirm any prompt in Steam.");
    }
}
}
