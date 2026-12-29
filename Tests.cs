using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RustV3 {
internal partial class Optimizer {
    void CheckEngineSteam() {
        string file=Path.Combine(home,"ferrite.vdf");
        const string keep="-monitor 2 -tag \"my path\" +connect example.test:28015";
        const string original=keep+" -high -maxMem=4096 -cpuCount 4 -force-d3d11 -gc.buffer 2048 -window-mode exclusive -fps.limit 75";
        string source=new SteamConfig(Tests.Vdf).WithFlags(original);
        File.WriteAllText(file,source,SteamConfig.Utf8);
        var fake=new SteamAccount(home,file,"12345");
        findAccounts=()=>new[]{fake};
        DetectAccounts();
        client=new SteamClient(null,null){Open=()=>false,Playing=()=>false,Request=s=>{throw new Exception("Test must not start Steam");}};
        new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
        var d=EngineSteamDialog();
        var panel=(DockPanel)d.Content;
        var content=(StackPanel)panel.Children.OfType<ScrollViewer>().Single().Content;
        var controls=(StackPanel)content.Children[1];
        var input=controls.Children.OfType<TextBox>().Single();
        var buttons=controls.Children.OfType<Button>().ToArray();
        d.Content=null;
        var box=new Border{Child=panel,Background=d.Background};
        System.Windows.Documents.TextElement.SetForeground(box,Brushes.White);
        System.Windows.Documents.TextElement.SetFontFamily(box,d.FontFamily);
        System.Windows.Documents.TextElement.SetFontSize(box,14);
        RenderUi(box,"obj/Engine-steam.png",634,592);
        input.Text="25";buttons[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Tests.Check(EngineCap==141,"Ferrite invalid custom FPS leaves the selected cap intact");
        input.Text="120";buttons[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        balancedLimit=-1;Load();
        Tests.Check(EngineCap==120 && EngineFlags.EndsWith("+fps.limit 120") && competitiveLimit==0,"Ferrite remembers a custom cap for Balanced only");
        buttons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Tests.Check(EngineCap==0 && engineFps.Text=="Unlimited","Ferrite supports uncapped Balanced");
        buttons[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        d.Close();
        display.Hz=240;
        Tests.Check(EngineCap==237 && EngineFlags.EndsWith("+fps.limit 237"),"Ferrite dynamic cap follows a new display");
        display.Hz=144;
        string expected=keep+" "+EngineFlags;
        Tests.Check(SteamConfig.MissingStartup(keep+" +FPS.LIMIT \"141\" +effects.maxgibs 0",EngineFlags)=="+graphics.vsyncmode 2" &&
            SteamConfig.MissingStartup(expected,EngineFlags)=="","Ferrite skips matching commands, including quoted values");
        foreach(string flags in new[]{original,"+fps.limit 141 +fps.limit 141","+fps.limit=60"}) {
            bool blocked=false;
            try {SteamConfig.MissingStartup(flags,EngineFlags);} catch(IOException) {blocked=true;}
            Tests.Check(blocked,"Ferrite conflicting or repeated limits require review");
        }
        bool confirmed=false;
        string review="",warning="";
        batchWarning=s=>warning=s;
        confirmBatch=(undo,details)=>{review=details;return confirmed;};
        RunBatch(false,true);
        Tests.Check(review.Contains(original) && review.Contains(expected) && !review.Contains("Windows") &&
            fake.Read().Flags==original && !fake.Saved && !armed,"Ferrite review and cancel preserve original launch options and PC settings");
        confirmed=true;RunBatch(false,true);
        Tests.Check(warning=="" && fake.Saved && fake.Read().Flags==expected && !armed &&
            LaunchArguments(true)=="" && LaunchArguments(false)=="","Ferrite saves a reviewed Steam line without duplicate flags or PC tuning");
        engineLow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        bool conflict=false;
        try {LaunchArguments(true);} catch(IOException) {conflict=true;}
        Tests.Check(conflict && LaunchArguments(false)=="","Ferrite profile switch protects the previous Steam cap and allows Launch only");
        RunBatch(false,true);
        Tests.Check(fake.Read().Flags==keep+" "+EngineFlags && EngineFlags.EndsWith("+fps.limit 0"),"Ferrite replaces the saved profile without stacking commands");
        RunBatch(true,true);
        Tests.Check(warning=="" && !fake.Saved && SteamConfig.Utf8.GetString(File.ReadAllBytes(file))==source && !armed,
            "Ferrite Steam restore returns the entire original file including legacy flags");
        engineBalanced.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        File.Delete(file);
        account=null;accounts=null;findAccounts=()=>new SteamAccount[0];
    }
    internal void CheckNewEngine(string fixture,UpdatePackage release) {
        timer.Stop();
        var original=File.ReadAllBytes(fixture);
        var prefs=File.ReadAllBytes(Prefs);
        string runtime=Path.Combine(home,@"bin\win-x64\RustNative.dll");
        string defaults=Path.Combine(home,@"data\streaming\default_graphics.cfg");
        Directory.CreateDirectory(Path.GetDirectoryName(runtime));
        Directory.CreateDirectory(Path.GetDirectoryName(defaults));
        try {
            var low=NewEngine.Plan(true);
            var balanced=NewEngine.Plan(false,141);
            Tests.Check(NewEngine.MonitorCap(144)==141 && NewEngine.MonitorCap(240)==237 &&
                NewEngine.MonitorCap(360)==240 && NewEngine.MonitorCap(0)==0 && NewEngine.MonitorCap(30)==0 &&
                NewEngine.ReadCap("241",-1)==-1 && NewEngine.ReadCap("29",0)==0 && NewEngine.ReadCap("120 +connect",0)==0,
                "Ferrite refresh cap, fallback and preferences use bounded numbers");
            Tests.Check(low.Select(s=>s.Key).Distinct().Count()==low.Count &&
                low.Single(s=>s.Key=="graphics.fov").Value=="90" && low.Single(s=>s.Key=="graphics.drawdistance").Value=="1500" &&
                low.Single(s=>s.Key=="mesh.quality").Value=="0" && low.Single(s=>s.Key=="effects.maxgibs").Value=="0",
                "New engine Competitive keeps sightlines and strips detail");
            Tests.Check(balanced.All(s=>s.Key!="graphics.fov") && balanced.Single(s=>s.Key=="mesh.quality").Value=="35" &&
                new[]{low,balanced}.All(p=>p.Single(s=>s.Key=="graphics.renderscale").Value=="1" &&
                p.Single(s=>s.Key=="fps.limit").Value==(p==low?"0":"141")),"New engine Balanced keeps full scale, low detail and current FOV");
            foreach(var preset in new[]{low,balanced}) {
                var values=preset.ToDictionary(s=>s.Key,s=>s.Value);
                Tests.Check(values["fps.limitinmenu"]=="True" && values["fps.menulimit"]=="60" &&
                    values["fps.limitinbackground"]=="True" && values["fps.backgroundlimit"]=="20",
                    "Ferrite idle limits are independent from gameplay");
                Tests.Check(values["graphics.vsyncmode"]=="2" && !values.ContainsKey("graphics.vsync") &&
                    !values.ContainsKey("fps.frame_timing") && values["graphics.giquality"]=="0" &&
                    values["graphics.volumetric_clouds"]=="0" && values["graphicssettings.shadowqualitypreset"]=="0" &&
                    values["graphics.hlod"]=="True" && values["graphics.shadowcascades"]=="1" && values["graphics.shadowdistance"]=="50" &&
                    values["water.quality"]=="0" && values["water.reflections"]=="0",
                    "Ferrite "+(preset==low?"Competitive":"Balanced")+" uses Frame Pacing and low world detail");
                Tests.Check(values["effects.antialiasing"]=="0" && values["graphics.upscaling"]=="-1" &&
                    values["graphics.dynamicrenderscale"]=="False" && values["graphics.renderscale"]=="1" &&
                    new[]{"ao","sharpen","vignet","lensdirt","motionblur"}.All(k=>values["effects."+k]=="False"),
                    "Ferrite "+(preset==low?"Competitive":"Balanced")+" keeps full resolution and disables post-processing");
            }
            Tests.Check(Enumerable.Range(0,4).All(i=>Profiles.Create(i,false,true).Any(s=>s.Key=="graphics.vsync" && s.Value=="0")
                && !Profiles.Create(i,false,true).Any(s=>s.Key=="graphics.vsyncmode" || s.Key=="graphics.giquality")),
                "Ferrite settings stay out of all Unity presets");
            File.WriteAllText(runtime,"fixture");
            Tests.Check(!NewEngine.Installed(fixture),"New engine requires both runtime and data markers");
            File.WriteAllText(defaults,"fixture");
            string sample=String.Join("\n",low.Select(s=>s.Key+" \""+(s.Value=="False"?"True":s.Value=="True"?"False":"5")+"\""))+
                "\ngraphics.vsync \"1\"\nfps.frame_timing \"False\"\nuntouched.value \"original\"\n";
            File.WriteAllText(fixture,sample);
            hw=new Hardware{Cpu="AMD Ryzen 5 7600",Gpu="NVIDIA GeForce RTX 4060",Ram=16,PhysicalMB=16000,Vram=8,Threads=12};
            display=new Display{Width=1920,Height=1080,NativeW=1920,NativeH=1080,Hz=144};
            display.Modes.Add("1920x1080");
            ShowHardware();SetInterface(true);
            LoadConfig();Refresh();
            findAccounts=()=>new SteamAccount[0];
            engineLow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Tests.Check(engineSync.Text=="Frame Pacing" && engineLighting.Text=="Low" && engineAA.Text=="Off" &&
                engineScale.Text=="100%" && Value("graphics.vsyncmode","0")=="Off" && Value("graphics.vsyncmode","1")=="VSync" &&
                Value("graphics.vsyncmode","7")=="7","Ferrite preview explains the selected modes and preserves unknown values");
            RenderTest("obj/Engine-small.png",910,720);
            RenderTest("obj/Docs-engine.png",1060,800);
            var keysFile=Path.Combine(home,"cfg","keys.cfg");
            File.WriteAllText(keysFile,"bind h +hoverloot\nbind mouse0 +attack\nbind f1 consoletoggle\n");
            try {
                RunPreview("bind mouse4 hoverloot");
                RenderTest("obj/Docs-hover.png",1060,800,7);
                Tests.Check(pendingBind.Line=="bind mouse4 +hoverloot" && bindSave.IsEnabled && bindTips.Visibility==Visibility.Visible &&
                    terminalPanel.Visibility==Visibility.Collapsed,"Hover Loot works on new engine with a simple preview");
            } finally {File.Delete(keysFile);Navigate(0);}
            Tests.Check(newEngine && !advancedView && profile>=0 && ProfileName=="Competitive" && nav.Count(n=>n.Visibility==Visibility.Visible)==3 &&
                Get<Grid>("RegularPanel").Visibility==Visibility.Collapsed &&
                LaunchArguments(true)==" +graphics.vsyncmode 2 +effects.maxgibs 0 +fps.limit 0" && LaunchArguments(false)=="",
                "Ferrite Competitive adds only supported plus commands on Optimize and play");
            Tests.Check(File.ReadAllText(fixture)==sample && File.ReadAllLines(Prefs).Contains("engine=competitive"),"New engine selection is local");
            if(Game.SteamExe()!=null) {
                Launch(false);
                Tests.Check(Tests.Arguments=="-applaunch 252490" && File.ReadAllText(fixture)==sample,"Ferrite Launch only does not touch the config or append commands");
                Launch(true);
                Tests.Check(Tests.Arguments=="-applaunch 252490 "+EngineFlags,"Ferrite simulated Steam launch uses the exact preview");
            } else Apply();
            Tests.Check(low.All(s=>cfg.Get(s.Key)==s.Value) && cfg.Get("untouched.value")=="original","New engine changes apply to the temporary copy only");
            var snapshot=store.Backups().First();
            Write(null,snapshot,null);
            Tests.Check(File.ReadAllText(fixture)==sample,"New engine restores all edited fields including engine-only settings");
            engineBalanced.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Tests.Check(ProfileName=="Balanced" && !Plan().Any(s=>s.Key=="graphics.fov") && engineFps.Text=="141 FPS" &&
                EngineFlags.EndsWith("+fps.limit 141"),"Ferrite Balanced selection drives the actual plan and launch flags");
            CheckEngineSteam();
            Apply();
            Tests.Check(balanced.All(s=>cfg.Get(s.Key)==s.Value) && cfg.Get("graphics.vsync")=="1" &&
                cfg.Get("fps.frame_timing")=="False" && cfg.Get("graphics.fov")=="5","Ferrite Balanced preserves Unity sync, F8 overlay and field of view");
            Write(null,store.Backups().First(),null);
            Tests.Check(File.ReadAllText(fixture)==sample,"Ferrite Balanced restores the original file");
            File.WriteAllText(fixture,"graphics.drawdistance \"1000\"\ngraphics.vsync \"1\"\n");
            LoadConfig();Refresh();Apply();
            Tests.Check(engineSync.Text=="Unavailable" && engineLighting.Text=="Unavailable" && EngineFlags=="" && LaunchArguments(true)=="" &&
                File.ReadAllText(fixture)=="graphics.drawdistance \"1500\"\ngraphics.vsync \"1\"\n",
                "Ferrite skips missing beta keys without adding them or changing Unity sync");
            File.WriteAllText(fixture,sample);
            File.Delete(runtime);LoadConfig();Refresh();
            Tests.Check(!newEngine && advancedView && nav.All(n=>n.Visibility==Visibility.Visible),"New engine returns to the previous Unity interface");
            active=true;
            available=release;ShowUpdateOffer();
            RenderTest("obj/Update-offer.png",910,800);
            Tests.Check(!UpdateBusy && Get<Border>("UpdateOffer").Visibility==Visibility.Visible &&
                T("OfferTitle").Text.Contains(release.Version.ToString()) && T("OfferTitle").Text.Contains("Running "+Release.Number),"Update available while Rust is active without a game restart");
            B("Stay").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Tests.Check(available==release && Get<Border>("UpdateOffer").Visibility==Visibility.Collapsed && !installing,
                "Update dismissal keeps this version running without downloading");
            queued=true;Tests.Check(UpdateBusy && !DownloadBusy,"Update protects queued settings but permits staging");
            string demo=Path.Combine(home,"sample-update.bin");
            File.WriteAllText(demo,"abc",new UTF8Encoding(false));
            try {
                preparedInstaller=demo;
                PrepareUpdate(true);
                Tests.Check(openOnExit && !installing && queued && active && B("Later").Visibility==Visibility.Collapsed,
                    "Update on exit keeps the game, optimizer and queued work active");
                RenderTest("obj/Update-exit.png",910,800);
                int calls=0;
                release.OpenVerified(demo,x=>{if(x.FileName==demo && x.UseShellExecute) calls++;});
                File.WriteAllText(demo,"xyz",new UTF8Encoding(false));
                bool rejected=false;
                try {release.OpenVerified(demo,x=>calls++);} catch(InvalidDataException) {rejected=true;}
                Tests.Check(rejected && calls==1,"Update verifies file again on exit and blocks a modified installer");
                B("Stay").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Tests.Check(!openOnExit && preparedInstaller==null && !File.Exists(demo) && queued,"Update cancellation removes staged file without canceling the graphics queue");
            } finally {File.Delete(demo);}
            queued=false;
            available=null;ShowUpdateOffer();
            Tests.Check(Get<Border>("UpdateOffer").Visibility==Visibility.Collapsed,"Update banner hidden on current version");
        } finally {
            File.Delete(runtime);File.Delete(defaults);
            File.WriteAllBytes(fixture,original);File.WriteAllBytes(Prefs,prefs);
        }
    }
    internal void Exercise(string file) {
        timer.Stop();
        Navigate(3);
        Tests.Check(resultsHeader.Text=="No benchmark recorded" && exportScores.Visibility==Visibility.Collapsed &&
            comparisonNote.Text.Contains("60%"),"first benchmark explains scoring and hides unavailable export");
        Tests.Check(active && runTest.IsEnabled && (string)runTest.Content=="Test all 4 profiles","single-click benchmark is available with Rust open");
        LockComparison(true);
        Tests.Check(!B("Apply").IsEnabled && !nav[0].IsEnabled && !B("Browse").IsEnabled && !B("Restore").IsEnabled,"live run locks config and launch controls");
        LockComparison(false);
        Tests.Check(B("Review").IsEnabled && nav[0].IsEnabled,"unlock controls after a test");
        BenchMode(true);Tests.Check(singlePanel.IsVisible || singlePanel.Visibility==Visibility.Visible,"manual frame-log mode preserved");
        BenchMode(false);Navigate(0);
        Tests.Check(store!=null && store.FilePath==file,"test fixture loaded");
        var handle=new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
        System.Windows.Controls.StackPanel rows;
        var dialog=Dialog("Review","Test",out rows);
        ReviewRow(rows,"Draw distance","900","2500","graphics.drawdistance",true);
        Choice(rows,dialog,"Test size",()=>{});
        Tests.Check(handle!=IntPtr.Zero && rows.Children.Count==2,"window initialization and dialog controls");
        dialog.Close();
        ExerciseServers(file);
        ExerciseWipes();
        Select(3);
        SetMode(1);
        Console.WriteLine("4:3 suggested "+Width+" x "+Height+". In display list: "+display.Supported(Width,Height));
        Tests.Check(Width*3==Height*4,"4:3 preset");
        SetMode(0);
        Tests.Check(Width==display.NativeW && Height==display.NativeH,"native preset");
        W.Text="1440";H.Text="1080";
        Tests.Check(aspect==2 && Flags()=="-screen-width 1440 -screen-height 1080 -screen-fullscreen 1 -window-mode exclusive","custom launch options");
        Tests.Check(T("ScaleInfo").Text.Contains("GPU scaling") && T("Rec").Text.StartsWith("Suggested"),"4:3 guidance and estimated recommendation are visible");
        SetUpscale(2);
        Tests.Check(Plan().All(v=>v.Key!="graphics.dlss" && v.Key!="graphics.dlaa") &&
            Plan().Single(v=>v.Key=="graphics.renderscale").Value=="1" && T("DlssInfo").Text.Contains("100%"),"Keep current preserves DLSS and DLAA with full render scale");
        SetUpscale(0);
        var original=File.ReadAllText(file);
        Apply();
        Tests.Check(queued && !B("Launch").IsEnabled && File.ReadAllText(file)==original,"queue leaves running game alone");
        Apply();
        Tests.Check(!queued && File.ReadAllText(file)==original,"queue cancellation");
        Apply();
        Tests.FakeRunning=false;
        Tick();
        Tests.Check(queued && File.ReadAllText(file)==original,"delay for game exit");
        finished=DateTime.UtcNow.AddSeconds(-5);
        Tick();
        Tests.Check(!queued && store.Read().Get("graphics.drawdistance")=="1500" && store.Read().Get("graphics.fov")=="90","Competitive visibility settings apply after exit");
        Write(null,store.Backups().First(),null);
        Tests.Check(File.ReadAllText(file)==original,"undo queued profile");
        original+="effects.maxgibs \"120\"\ngraphics.hlod \"False\"\nfps.limitinmenu \"False\"\nfps.limitinbackground \"False\"\nfps.limit \"120\"\n";
        File.WriteAllText(file,original);
        LoadConfig();
        Tests.FakeRunning=true;Tick();
        ApplySelection(true);
        Tests.Check(commandsOnly && queued && File.ReadAllText(file)==original,"queue commands independently");
        Tests.FakeRunning=false;Tick();finished=DateTime.UtcNow.AddSeconds(-5);Tick();
        W.Text="1";
        Tests.Check(!B("Launch").IsEnabled && !B("CopyFlags").IsEnabled && T("NoteLead").Text=="Check resolution" &&
            T("ModeInfo").Text.Contains("640"),"invalid resolution has a local error and clear recovery");
        W.Text="1440";
        Tests.Check(T("NoteLead").Text.StartsWith(Plan().Count(s=>cfg.Has(s.Key) && cfg.Get(s.Key)!=s.Value).ToString()),"pending count matches settings review");
        Tests.Check(cfg.Get("graphics.drawdistance")=="1750" && cfg.Get("effects.maxgibs")=="0" && cfg.Get("fps.limitinmenu")=="True","commands leave graphics alone");
        Tests.Check(CurrentCap==2 && PlayFlags(true).Contains("-fps.limit 0") && cfg.Get("fps.limit")=="0","Competitive defaults to uncapped game and Steam settings");
        string recent=store.Backups().First();
        File.WriteAllText(file,File.ReadAllText(file).Replace("1750","1900"));
        Write(null,recent,null);
        Tests.Check(File.ReadAllText(file)==original.Replace("1750","1900"),"restore only settings touched by command batch");
        tuning.CapMode=1;Select(2);
        Tests.Check(CurrentCap==1 && Plan().All(x=>x.Key!="graphics.advancedweather"),"Balanced retains its cap mode and weather setting");
        Select(3);
        Tests.Check(CurrentCap==2 && Plan().Single(x=>x.Key=="graphics.renderscale").Value=="1","Competitive Auto uses full render scale without DLSS");
        SetUpscale(1);
        Tests.Check(Plan().Single(x=>x.Key=="graphics.renderscale").Value=="1","Off keeps full resolution even for Competitive");
        SetUpscale(0);
        tuning.CompetitiveCap=3;inputCap.Text="912";
        Tests.Check(!B("Apply").IsEnabled && !B("Boost").IsEnabled && !applyCommands.IsEnabled,"reject invalid cap");
        inputCap.Text="165";SetMode(0);
        Tests.Check(PlayFlags(true).EndsWith(" -effects.maxgibs 0 -fps.limit 165"+Tests.Requested) && PlayFlags(false)==Flags(),"automatic launch flags isolated from plain launch");
        Navigate(4);
        Tests.Check(string.Join(" ",previewFlags.Children.Cast<System.Windows.Controls.TextBlock>().Select(t=>t.Text))==PlayFlags(true) && copySteam.IsEnabled,"Steam preview matches the optimized launch");
        var savedOptions=options;
        object reg=null;int writes=0,questions=0;
        options=new[]{new WindowsOption(home,"test","Warning example","All apps","tempsetting",false,1,()=>reg,v=>{writes++;reg=v;}),null,null};
        confirmChange=(title,body)=>{questions++;return false;};
        ChangeWindows(0);TogglePowerPlan();
        Tests.Check(questions==2 && !armed && writes==0 && !options[0].HasBackup,"cancelled Windows and power warnings make no changes");
        confirmChange=(title,body)=>body.Contains("Warning example") && body.Contains("All apps");
        ChangeWindows(0);
        Tests.Check(writes==1 && (int)reg==1 && (string)winChanges[0].Content=="Undo","reviewed change enables undo");
        confirmChange=(title,body)=>true;ChangeWindows(0);
        Tests.Check(writes==2 && reg==null && !options[0].HasBackup,"restore Windows default through UI");
        ExerciseBatch(file);
        confirmChange=ConfirmChange;options=savedOptions;Navigate(0);
        if(Game.SteamExe()!=null && display.Supported(Width,Height)) {
            Launch(true);
            Tests.Check(Tests.Arguments=="-applaunch 252490 "+PlayFlags(true) && cfg.Get("graphics.drawdistance")=="1500" && cfg.Get("fps.limit")=="165","one-click save before simulated Steam launch");
            string after=File.ReadAllText(file);
            Launch(false);
            Tests.Check(Tests.Arguments=="-applaunch 252490 "+Flags() && File.ReadAllText(file)==after,"Launch only skips writes and overrides");
            Tests.FakeRunning=true;Tests.Arguments=null;
            Launch(true);
            Tests.Check(Tests.Arguments==null,"no second launch while running");
            Tests.FakeRunning=false;
        }
        motion.Qualified=true;Save();
        var savedMotion=new MotionOptions();savedMotion.Decode(File.ReadAllLines(Prefs)[7]);
        Tests.Check(savedMotion.Qualified && savedMotion.Flags().EndsWith("-client.headlerp_inertia False"),"remember inertia flag spelling");
        var saved=new Tuning(hw,display.Hz);
        saved.Decode(File.ReadAllLines(Prefs)[6]);
        Tests.Check(saved.CompetitiveCap==3 && saved.CustomCap==165 && saved.CapMode==(saved.DisplayCap>0?1:0),"remember separate Competitive cap mode");
        var old=recommended;
        int best=old==3?0:3;
        present=report=new Comparison(30,1,Width,Height,HardwareId,SettingsId);
        foreach(var row in report.Rows) row.Add(new Capture{Average=row.Index==best?120:95,Low=85});
        Refresh();DrawTable();
        Tests.Check(recommended==best && T("Reason").Text.Contains("Measured") && T("Rec").Text.StartsWith("Test winner"),"measured profile supersedes estimates");
        active=true;message="";statusText="Simulated data for UI checks only.";
        RenderTest("Test-layout.png",910,830,3);
        Tests.Check(exportScores.IsEnabled && this.rows.Children.Count==9,"complete comparison renders the four bars and enables export");
        tuning.Preset(false);Refresh();
        Tests.Check(recommended==old && !T("Reason").Text.Contains("Measured"),"changed settings invalidate measured recommendation");
    }
    internal void RenderCalendar(WipeBoard calendar,string region) {
        board=calendar;lastFetch=DateTime.UtcNow;
        SelectRegion(region);
        DisplayFeedStatus();
        viewFilter.SelectedItem=ByRank;
        var matches=VisibleServers(DateTime.UtcNow,"").ToArray();
        Tests.Check(matches.Length>0 && matches.All(x=>region=="" || x.Region==region),"live regional feed "+region);
        SelectWipe(matches[0]);
        RenderTest("Wipe-preview.png",1060,854,5);
        SelectRegion("");
        foreach(var mode in new[]{Favorites,Recent}) {
            viewFilter.SelectedItem=mode;
            Console.WriteLine(mode+" · local addresses "+savedServers.Length+" · listed wipes "+countdowns.Count);
        }
    }
    void ExerciseWipes() {
        var original=confirmChange;
        var now=DateTime.UtcNow;
        var utc=now.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
        var first=now.AddMinutes(48).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
        var second=now.AddDays(1).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
        string entry=@"{""n"":""Harbor | Weekly"",""rg"":""EU"",""c"":""DE"",""p"":320,""mp"":500,""rank"":2,
            ""ip"":""192.0.2.2"",""pt"":28015,""wipes"":[{""t"":""FIRST"",""k"":""map""}],""src"":""user""}".Replace("FIRST",first);
        string later=entry.Replace(first,second).Replace("Harbor | Weekly","Quarry | Vanilla").Replace("DE","US")
            .Replace("EU","NA").Replace("192.0.2.2","192.0.2.3").Replace("user","detected").Replace("320","110").Replace("\"rank\":2","\"rank\":1");
        var json="{\"fetchedAt\":\""+utc+"\",\"data\":["+string.Join(",",new[]{later,entry,entry.Replace(first,utc).Replace("192.0.2.2","192.0.2.4"),
            entry.Replace("192.0.2.2","127.0.0.1"),entry.Replace("192.0.2.2","10.0.0.1"),entry.Replace("192.0.2.2","192.0.2.5;quit"),
            entry.Replace("192.0.2.2","https://192.0.2.6"),entry.Replace("28015","0")})+"]}";
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json))) board=WipeBoard.Read(stream,now);
        var events=VisibleServers(now,"").ToArray();
        Tests.Check(board.Servers.Count==3 && events.Length==2 && events[0].Declared && events[0].Region=="EU" && events[1].Region=="NA" && !events[1].Declared &&
            events[0].Utc.Kind==DateTimeKind.Utc,"wipe feed orders by UTC and rejects past, private, missing-port and unsafe addresses");
        bool stale=false;
        try {using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json))) WipeBoard.Read(stream,now.AddHours(2));}
        catch(InvalidDataException){stale=true;}
        Tests.Check(stale,"reject stale wipe feed");
        var oldJson=json.Replace(utc,now.AddDays(-3).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"));
        string upcoming=@"{""name"":""Harbor"",""region"":""Europe"",""country"":""DE"",""connect"":""steam://connect/192.0.2.2:28015"",
            ""players"":27,""max_players"":200,""rank"":22,""next_wipe"":""FIRST"",""next_wipe_kind"":""map"",""schedule_source"":""owner-declared""}".Replace("FIRST",first);
        string page=@"{""as_of"":""NOW"",""wipes"":[".Replace("NOW",utc);
        string byTime=page+string.Join(",",new[]{upcoming,upcoming.Replace("192.0.2.2","10.0.0.4"),upcoming.Replace(":28015",":28016;quit"),
            upcoming.Replace("steam://connect/","https://"),upcoming.Replace(first,utc).Replace("192.0.2.2","192.0.2.9")})+"]}";
        string byPlayers=page+upcoming+","+upcoming.Replace("192.0.2.2","192.0.2.3").Replace("Europe","North America").Replace(first,second)+"]}";
        Func<string,Stream> bytes=s=>new MemoryStream(Encoding.UTF8.GetBytes(s));
        int calls=0;
        var full=WipeBoard.Download(url=>{calls++;return bytes(json);});
        Tests.Check(calls==1 && !full.Partial,"a fresh directory avoids fallback API calls");
        var partial=WipeBoard.Download(url=>bytes(url.EndsWith("servers")?oldJson:url.EndsWith("time")?byTime:byPlayers));
        Tests.Check(partial.Partial && partial.Servers.Count==2 && partial.Servers[events[0].Target.Endpoint].Declared &&
            partial.Servers[events[0].Target.Endpoint].Utc==events[0].Utc && partial.Servers[events[1].Target.Endpoint].Region=="NA",
            "wipe fallback merges global schedules and rejects unsafe, duplicate or expired endpoints");
        var onePage=WipeBoard.Download(url=>bytes(url.EndsWith("servers")?oldJson:url.EndsWith("time")?byTime:"{}"));
        Tests.Check(onePage.Servers.Count==1,"wipe fallback still works with a single good response");
        bool none=false;
        try {WipeBoard.Download(url=>bytes(url.EndsWith("servers")?oldJson:byTime.Replace(utc,now.AddDays(-3).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"))));}
        catch(InvalidDataException) {none=true;}
        Tests.Check(none,"wipe fallback rejects outdated response timestamps");
        lastFetch=DateTime.UtcNow;
        Navigate(5);SelectWipe(events[0]);
        var initial=board;
        board=partial;DisplayFeedStatus();
        board=onePage;SelectWipe(events[1]);DisplayFeedStatus();
        Tests.Check(joinAddress.Text==events[1].Target.Endpoint && joinWhen.Text=="" && !armJoin.IsEnabled,
            "calendar refresh clears a removed server's auto-filled time but keeps its address");
        SelectWipe(events[1]);joinWhen.Text=events[0].Local;DisplayFeedStatus();
        Tests.Check(joinWhen.Text==events[0].Local && armJoin.IsEnabled,"calendar refresh leaves manually entered join times intact");
        board=partial;SelectWipe(events[0]);DisplayFeedStatus();
        Tests.Check(feedStatus.Text.Contains("Partial") && !joinHint.Text.Contains(" online"),"warn users about partial wipe results and avoid claiming live player counts");
        board=initial;DisplayFeedStatus();
        Tests.Check(joinAddress.Text=="192.0.2.2:28015" && joinWhen.Text==events[0].Local &&
            !reloadWipes.IsEnabled && wipeRows.Children.Count==2,"calendar selects the exact game port and local time with refresh cooldown");
        RenderTest("Wipe-day.png",1060,854,5);
        RenderTest("Wipe-small.png",910,830,5);
        foreach(var combo in new[]{regionFilter,viewFilter}) {
            var popup=(System.Windows.Controls.Primitives.Popup)combo.Template.FindName("PART_Popup",combo);
            var menu=(FrameworkElement)popup.Child;
            RenderUi(menu,combo==viewFilter?"Wipe-views.png":"Wipe-regions.png",164,320);
            Tests.Check(!combo.IsDropDownOpen && combo.ItemContainerGenerator.ContainerFromIndex(combo.Items.Count-1)!=null,
                "dropdown renders all "+combo.Items.Count+" choices without expanding the main layout");
        }
        foreach(var code in WipeBoard.Regions.Keys.Where(k=>k!="")) {
            events[0].Region=code;
            regionFilter.SelectedItem=WipeBoard.Regions[code];
            Tests.Check(wipeRegion==code && countdowns.Count==(code=="NA"?2:1) && countdowns.Keys.All(w=>w.Region==code) &&
                !reloadWipes.IsEnabled && !regionFilter.IsDropDownOpen,"regional wipe dropdown and cooldown "+code);
        }
        events[0].Region="EU";
        findWipe.Text="QUARRY";
        Tests.Check(countdowns.Count==0 && joinAddress.Text=="192.0.2.2:28015","regional search keeps confirmed target independent of filters");
        SelectRegion("NA");
        Tests.Check(countdowns.Count==1 && countdowns.Keys.Single().Country=="US","changing region keeps the search");
        viewFilter.SelectedItem=ByRank;
        Save();SelectRegion("");viewFilter.SelectedItem=ByTime;Load();
        Tests.Check(wipeRegion=="NA" && wipeView==ByRank,"remember region and wipe view in local preferences");
        viewFilter.SelectedItem=ByRank;
        SelectRegion("");
        Tests.Check(board.Servers.Count==3 && !fetching && !feedFailed,"switch back to the cached worldwide calendar");
        findWipe.Text="QUARRY";
        Tests.Check(countdowns.Count==1 && countdowns.Keys.Single().Country=="US","case-insensitive server filter");
        findWipe.Clear();
        Tests.Check(VisibleServers(now,"").First()==events[1],"most popular uses Wipe Board rank");
        viewFilter.SelectedItem=ByPop;
        Tests.Check(VisibleServers(now,"").First()==events[0],"pop orders by current players");
        var savedPath=Path.Combine(Path.GetDirectoryName(store.FilePath),"favorites.cfg");
        File.WriteAllText(savedPath,@"{""FavoriteServers"":[{""Address"":""192.0.2.3:28015""},{""Address"":""192.0.2.9:28015""}],
           ""HistoryServers"":[{""Address"":""192.0.2.2:28015"",""Timestamp"":120},{""Address"":""192.0.2.3:28015"",""Timestamp"":230}]}");
        viewFilter.SelectedItem=Favorites;
        Tests.Check(wipeRows.Children.Count==2 && countdowns.Count==1 && countdowns.ContainsKey(events[1]),"favorites include saved servers without a wipe");
        ((Button)wipeRows.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Tests.Check(joinAddress.Text=="192.0.2.9:28015" && joinWhen.Text=="" && joinNow.IsEnabled && !armJoin.IsEnabled,"unlisted favorite has no invented join time");
        SelectRegion("NA");
        Tests.Check(wipeRows.Children.Count==1,"region and favorites filters work together");
        SelectRegion("");
        viewFilter.SelectedItem=Recent;
        Tests.Check(VisibleServers(now,"").SequenceEqual(new[]{events[1],events[0]}),"last played sorts by Rust timestamp and includes favorites");
        var loaded=board;board=null;DrawWipes();
        Tests.Check(wipeRows.Children.Count==2 && countdowns.Count==0,"saved servers are available offline");
        board=loaded;File.Delete(savedPath);
        viewFilter.SelectedItem=ByTime;
        Tests.Check(VisibleServers(now,"").First()==events[0],"next wipe sorts earliest first");
        var a=new LinkScore(0);a.AddPass(new[]{10,10,10,10,10,10,-1,10},8);
        var b=new LinkScore(0);b.AddPass(Enumerable.Repeat(18,8).ToArray(),8);
        checks["192.0.2.2:28015"]=a;checks["192.0.2.3:28015"]=b;
        PickBest();
        Tests.Check(joinAddress.Text=="192.0.2.3:28015" && joinWhen.Text==events[1].Local,"prefer a loss-free checked server and select its own wipe time");
        joinAddress.Text="192.0.2.30:28015";
        Tests.Check(joinWhen.Text=="" && !armJoin.IsEnabled && joinNow.IsEnabled,"custom address does not inherit another server’s wipe time");
        Tests.FakeRunning=false;Tests.Arguments=null;
        confirmChange=(title,body)=>false;
        StartJoin(false);
        Tests.Check(Tests.Arguments==null && pendingJoin==null,"declining a join makes no launch request");
        if(Game.SteamExe()!=null) {
            confirmChange=(title,body)=>body.Contains("192.0.2.30:28015");
            StartJoin(false);
            Tests.Check(Tests.Arguments=="-applaunch 252490 +connect 192.0.2.30:28015" && joinCancel==null,
                "simulated Steam join uses one numeric endpoint and releases the timer");
            var oldContext=System.Threading.SynchronizationContext.Current;
            System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(win.Dispatcher));
            try {
                Tests.Arguments=null;
                joinWhen.Text=DateTime.Now.AddMinutes(2).ToString("yyyy-MM-dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
                StartJoin(true);
                Tests.Check(joinCancel!=null && !joinFields.IsEnabled && Tests.Arguments==null,"arming fixes the selected target without launching early");
                armJoin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                WaitForTimer();
                Tests.Check(Tests.Arguments==null && joinCancel==null && joinFields.IsEnabled,"Cancel join disarms the real countdown");
                selectedWipe=events[0];
                selectedWipe.Utc=DateTime.UtcNow.AddSeconds(1.5);
                SelectWipe(selectedWipe);
                confirmChange=(title,body)=>body.Contains("192.0.2.2:28015");
                var due=selectedWipe.Utc;
                StartJoin(true);
                Tests.Check(pendingJoin!=null && Tests.Arguments==null,"schedule holds until the exact UTC wipe time");
                WaitForTimer();
                Tests.Check(DateTime.UtcNow>=due && Tests.Arguments=="-applaunch 252490 +connect 192.0.2.2:28015" &&
                    joinCancel==null && pendingJoin==null,"timed Steam join fires at the selected wipe and disarms");
            } finally {System.Threading.SynchronizationContext.SetSynchronizationContext(oldContext);}
        }
        Tests.FakeRunning=true;Tests.Arguments=null;confirmChange=original;
        Navigate(0);
    }
    void WaitForTimer() {
        var frame=new System.Windows.Threading.DispatcherFrame();
        var stop=DateTime.UtcNow.AddSeconds(6);
        var poll=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
        poll.Tick+=(s,e)=>{if(joinCancel==null || DateTime.UtcNow>=stop) frame.Continue=false;};
        poll.Start();
        try {System.Windows.Threading.Dispatcher.PushFrame(frame);}
        finally {poll.Stop();}
    }
    void ExerciseServers(string file) {
        var path=Path.Combine(Path.GetDirectoryName(file),"favorites.cfg");
        Tests.Check(serverIp.Text==ServerTarget.Default,"existing preferences retain Cloudflare until a target is selected");
        File.WriteAllText(path,"{bad json");
        var d=ServerDialog();
        var dock=(DockPanel)d.Content;
        var list=(StackPanel)dock.Children.OfType<ScrollViewer>().Single().Content;
        Tests.Check(list.Children.OfType<TextBlock>().Single().Text.Contains("Could not read") && list.Children.OfType<Button>().Count()==1,
            "unreadable server list keeps manual entry and explicit general connection option");
        d.Close();
        const string data=@"{""FavoriteServers"":[{""Endpoint"":""eu.example.test"",""Address"":""192.0.2.1:28015"",""Timestamp"":100}],
            ""HistoryServers"":[null,{""Endpoint"":""192.0.2.1:28015""},{""Value"":""192.0.2.2:28015"",""Timestamp"":101},
            {""Endpoint"":""us.example.test"",""Address"":""192.0.2.3:28020"",""Timestamp"":102},{""Endpoint"":""unresolved.test""}]}";
        File.WriteAllText(path,data);
        d=ServerDialog();
        dock=(DockPanel)d.Content;
        list=(StackPanel)dock.Children.OfType<ScrollViewer>().Single().Content;
        var items=list.Children.OfType<Button>().ToArray();
        var filter=dock.Children.OfType<DockPanel>().Single().Children.OfType<TextBox>().Single();
        Tests.Check(items.Length==4 && items[0].ToolTip.ToString().Contains("Favorite") && items[0].ToolTip.ToString().Contains("eu.example.test")
            && items[1].ToolTip.ToString().Contains("192.0.2.3:28020"),"favorites first, recent Rust servers sorted newest first, duplicates and unresolved names skipped");
        RenderUi(dock,"Server-picker.png",650,520);
        filter.Text="US.EXAMPLE";
        Tests.Check(items[0].Visibility==Visibility.Collapsed && items[1].Visibility==Visibility.Visible &&
            items[2].Visibility==Visibility.Collapsed,"filter Rust servers by hostname");
        filter.Text="192.0.2.2";
        Tests.Check(items[2].Visibility==Visibility.Visible && items[1].Visibility==Visibility.Collapsed,"filter Rust servers by IP");
        items[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Tests.Check(serverIp.Text=="192.0.2.2:28015" && File.ReadAllText(path)==data && lastServer==ServerTarget.Default,
            "picker fills the target without editing Rust history or confirming a test");
        lastServer=serverIp.Text;Save();lastServer=ServerTarget.Default;Load();
        Tests.Check(lastServer=="192.0.2.2:28015","remember the last confirmed benchmark target in local preferences");
        File.Delete(path);
    }
    void ExerciseBatch(string cfgFile) {
        var oldAccount=account;var oldList=accounts;var oldClient=client;var oldConfirm=confirmBatch;
        var original=File.ReadAllText(cfgFile);
        var file=Path.Combine(home,"ui.vdf");
        File.WriteAllText(file,Tests.Vdf);
        account=new SteamAccount(home,file,"9876");accounts=new[]{account};
        var requests=new List<string>();
        client=new SteamClient(null,null){Open=()=>false,Playing=()=>false,Request=requests.Add};
        int questions=0;string contents=null;
        string notice="";batchWarning=s=>notice=s;
        confirmBatch=(undo,details)=>{questions++;contents=details;return false;};
        UpdatePcPage();
        Tests.Check(applyPc.IsEnabled && !restorePc.IsEnabled,"Apply recommended ready before the first change");
        RunBatch(false);
        Tests.Check(questions==1 && contents.Contains("Warning example") && contents.Contains(PlayFlags(true)) &&
            !account.Saved && !options[0].HasBackup && SteamConfig.Utf8.GetString(File.ReadAllBytes(file))==Tests.Vdf && !armed,"one warning shows exact Steam flags and cancellation leaves both untouched");
        var warning=BatchDialog(false,contents);
        var buttons=(System.Windows.Controls.StackPanel)((System.Windows.Controls.DockPanel)warning.Content).Children[2];
        Tests.Check(buttons.Children.Count==2 && ((System.Windows.Controls.Button)buttons.Children[0]).IsCancel &&
            (string)((System.Windows.Controls.Button)buttons.Children[1]).Content=="Apply & save","warning has dedicated cancel and save controls");
        warning.Close();
        string mockExe=Path.Combine(home,"RustClient.exe");
        File.WriteAllText(mockExe,"");
        var actual=WindowsOption.Options(home,cfgFile);
        File.Delete(mockExe);
        var fake=actual.Where(x=>x!=null).Select(x=>new WindowsOption(home,x.Name,x.Warning,x.Scope,"demo"+x.Name,
            x.Gpu,x.Gpu?2:x.Name.Contains("recording")?0:1,()=>null,v=>{throw new Exception("Preview only");})).ToArray();
        var review=new Recommended(false,fake,true,account,PlayFlags(true),new SteamClient(null,null){Open=()=>true,Playing=()=>false},()=>false);
        Tests.Check(review.Summary.Contains("Game Mode") && review.Summary.Contains("Xbox background recording") &&
            review.Summary.Contains("Rust GPU preference") && review.Summary.Contains("High performance") &&
            review.Summary.Contains("battery drain") && review.Summary.Contains("unsynced progress"),"review covers all recommended changes and interruption risks");
        var view=BatchDialog(false,review.Summary);
        var panel=(System.Windows.Controls.DockPanel)view.Content;
        var box=new System.Windows.Controls.Border{Background=view.Background};
        view.Content=null;
        box.Child=panel;
        System.Windows.Documents.TextElement.SetForeground(box,Brushes.White);
        System.Windows.Documents.TextElement.SetFontFamily(box,view.FontFamily);
        System.Windows.Documents.TextElement.SetFontSize(box,14);
        RenderUi(box,"PC-review.png",724,694);
        view.Close();
        confirmBatch=(undo,details)=>{questions++;return true;};
        RunBatch(false);
        Tests.Check(notice.Contains("GPU preference unavailable"),"unavailable GPU reported after applying supported preferences");
        Tests.Check(questions==2 && restorePc.IsEnabled && account.Saved && options[0].HasBackup && armed==powerSwitch.IsEnabled &&
            account.Read().Flags==PlayFlags(true) && File.ReadAllText(cfgFile)==original,"one confirmation applies batch without touching game config");
        Tests.Check(LaunchArguments(true)=="" && LaunchArguments(false)=="","saved options are not passed twice");
        motion.Head=false;bool stale=false;
        try {LaunchArguments(true);}catch(IOException){stale=true;}
        motion.Head=true;
        Tests.Check(stale,"changed launch selections request a new review");
        confirmBatch=(undo,details)=>false;RunBatch(true);
        Tests.Check(account.Saved && options[0].HasBackup,"cancel Restore all retains the applied settings");
        confirmBatch=(undo,details)=>undo;RunBatch(true);
        Tests.Check(!armed && !account.Saved && !options[0].HasBackup && SteamConfig.Utf8.GetString(File.ReadAllBytes(file))==Tests.Vdf &&
            !restorePc.IsEnabled && requests.Count==0,"Restore all from UI restores original values and leaves closed Steam closed");
        var savedEthernet=ethernet;
        int calls=0;
        ethernet=new EthernetTuning(home,(id,selection,undo)=>{calls++;return 0;});
        var change=new EthernetTuning.Change(Guid.NewGuid(),3);
        ethernet.Commit(change,false);
        UpdatePcPage();
        confirmBatch=(undo,details)=>{contents=details;return false;};
        RunBatch(true);
        Tests.Check(restorePc.IsEnabled && contents.Contains(ReconnectWarning) && contents.Contains("Energy Efficient Ethernet") &&
            ethernet.Pending && calls==1,"Restore all reviews Ethernet independently and cancel keeps its backup");
        RunBatch(false);
        Tests.Check(!contents.Contains(ReconnectWarning) && calls==1,"Apply recommended excludes adapter tuning");
        ethernet.Commit(ethernet.Read(),true);
        ethernet=savedEthernet;
        File.Delete(file);
        account=oldAccount;accounts=oldList;client=oldClient;confirmBatch=oldConfirm;batchWarning=Alert;
    }
    internal void CheckProfiles(string fixture) {
        timer.Stop();
        var originalControls=ControlSettings();
        new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
        W.Text="12";
        bool invalidSize=false,invalidCap=false;
        try {new ProfileEditor(this).Read();} catch(InvalidDataException){invalidSize=true;}
        SetMode(0);
        tuning.CapMode=3;inputCap.Text="2";
        try {new ProfileEditor(this).Read();} catch(InvalidDataException){invalidCap=true;}
        tuning.Decode(originalControls[4]);inputCap.Text=tuning.CustomCap.ToString();
        var savedConfig=cfg;
        var originalId=SettingsId;
        cfg=new Config("graphics.drawdistance \"1000\"\neffects.ao \"True\"\ngraphics.fov \"80\"\n");
        bool sameId=SettingsId==originalId;
        cfg=new Config("graphics.drawdistance \"1000\"\neffects.ao \"True\"\ngraphics.fov \"88\"\n");
        bool fovChanged=SettingsId!=originalId;
        cfg=savedConfig;
        Tests.Check(invalidSize && invalidCap,"new profiles never substitute previous values for unfinished size or frame limit fields");
        Tests.Check(sameId && fovChanged,"comparison matches ignore overwritten values and account for inherited FOV");
        var editor=new ProfileEditor(this);
        editor.name.Text="Solo • night";
        editor.notes.Text="For busy wipes\r\nKeep distant players visible.  Łódź • 水";
        editor.basis.SelectedIndex=3;
        editor.displayMode.SelectedIndex=1;editor.scaling.SelectedIndex=1;editor.cap.SelectedIndex=2;
        editor.graphics["graphics.drawdistance"].SelectedIndex=Array.IndexOf(GraphicChoice.ByKey["graphics.drawdistance"].Values,"1800")+2;
        editor.graphics["graphics.fov"].SelectedIndex=Array.IndexOf(GraphicChoice.ByKey["graphics.fov"].Values,"85")+2;
        editor.graphics["effects.ao"].SelectedIndex=1;
        editor.Show(1);
        var displayEditor=editor.scroll.Content;
        editor.SaveDraft(false);
        Tests.Check(editor.scroll.Content==displayEditor,"profile editor keeps the active tab when saving changes");
        string json=Path.Combine(home,"share.json");
        var draft=editor.Read();
        draft.WriteFile(json,false);
        var copy=ProfileFile.Open(json);
        var content=File.ReadAllText(json);
        Tests.Check(copy.Name==draft.Name && copy.Notes==draft.Notes && copy.Id==null && copy.Preset==3 &&
            copy.Motion==draft.Motion && copy.Commands.SequenceEqual(draft.Commands) && copy.Graphics.SequenceEqual(draft.Graphics),
            "profile round trip preserves settings and multiline Unicode notes");
        Tests.Check(!content.Contains(draft.Id) && !content.Contains("client.cfg") && !content.Contains("lastServer") &&
            !content.Contains("SteamAccount") && !content.Contains("RustOptimizerV2"),"profile export omits identities, game paths, server history and account data");
        int skipped;
        var before=File.ReadAllText(fixture);
        editor.Preview(copy);
        editor.changedOnly.IsChecked=true;
        Tests.Check(editor.graphics.Values.Count(c=>((System.Windows.Controls.DockPanel)c.Parent).Visibility==Visibility.Visible)==3,
            "profile changes filter shows just the imported overrides");
        editor.changedOnly.IsChecked=false;
        Tests.Check(editor.name.Text!=draft.Name && ProfileFile.List(home,out skipped).Count==1 && File.ReadAllText(fixture)==before && custom==null,
            "profile import is a preview and handles duplicate names");
        editor.name.Text="Raid night";editor.SaveDraft(false);
        Tests.Check(ProfileFile.List(home,out skipped).Count==2,"profile import saves a new independent file");
        var raid=editor.Read();
        editor.Duplicate();editor.name.Text="Raid day";editor.basis.SelectedIndex=2;editor.SaveDraft(false);
        editor.name.Text="Daytime";editor.SaveDraft(false);
        Tests.Check(ProfileFile.List(home,out skipped).Count==3 && editor.Read().Changes()["graphics.fov"]=="85",
            "profile duplicate, preset switch and rename preserve overrides");
        editor.RemoveSaved();editor.Load(raid,"Your saved settings. Select this profile to review the changes before applying.");
        RenderUi((FrameworkElement)editor.Dialog.Content,"Profiles.png",932,696);
        editor.Show(1);RenderUi((FrameworkElement)editor.Dialog.Content,"Profile-display.png",790,540);
        editor.Show(2);RenderUi((FrameworkElement)editor.Dialog.Content,"Profile-commands.png",932,696);
        editor.SaveDraft(true);
        Tests.Check(custom!=null && ProfileName=="Raid night" && aspect==1 && upscale==1 && CurrentCap==2 && File.ReadAllText(fixture)==before,
            "profile selection changes only the preview");
        var plan=Plan();
        Tests.Check(plan.Single(s=>s.Key=="graphics.drawdistance").Value=="1800" && plan.Single(s=>s.Key=="graphics.fov").Value=="85" &&
            !plan.Any(s=>s.Key=="effects.ao") && plan.Single(s=>s.Key=="graphics.renderscale").Value=="1",
            "custom profile changes, keep-current overrides and render-scale lock");
        RenderTest("Profile-active.png",1060,854);
        var reopened=new Optimizer(home,()=>false);
        reopened.timer.Stop();
        Tests.Check(reopened.ProfileName==ProfileName && reopened.aspect==1 && reopened.Plan().Any(s=>s.Key=="graphics.fov" && s.Value=="85"),
            "profile selection persists across sessions");
        reopened.Select(3);
        Tests.Check(reopened.custom==null && reopened.ControlSettings().SequenceEqual(originalControls),
            "profile switch after restart restores original display and command preferences");
        var limited=new Tuning(new Hardware{Ram=8},0);
        var portable=new ProfileFile{Name="Shared",Base=Profiles.Names[0],FpsMode=1,Commands=new[]{"gc.buffer","graphics.reflexmode","effects.maxgibs"}};
        portable.Validate();portable.SetTuning(limited);
        Tests.Check(limited.CapMode==0 && limited.Startup(new Config("gc.buffer \"256\"\ngraphics.reflexmode \"0\"\neffects.maxgibs \"20\"\nfps.limit \"120\"\n"))==" -effects.maxgibs 0",
            "profile skips unsupported GPU, RAM and refresh settings on another PC");
        var st=new Store(fixture,home);
        st.Apply(plan,null,()=>false,cfg);
        Tests.Check(st.Read().Get("graphics.drawdistance")=="1800" && st.Read().Get("effects.ao")==cfg.Get("effects.ao"),"profile file applies through the backed-up store");
        st.Apply(null,st.Backups().First(),()=>false);
        Tests.Check(File.ReadAllText(fixture)==before,"profile restore leaves the original config intact");
        Select(3);
        Tests.Check(ControlSettings().SequenceEqual(originalControls),"profile selection leaves the original display and command preferences intact");
        Tests.Check(custom==null && Plan().Single(s=>s.Key=="graphics.fov").Value=="90" && Plan().Single(s=>s.Key=="graphics.drawdistance").Value=="1500",
            "custom profile never edits Competitive defaults");
        foreach(var test in new[]{content.Replace("graphics.fov=85","graphics.fov=999"),content.Replace("graphics.fov=85","graphics.renderscale=0.1"),
            content.Replace("graphics.fov=85","global.exec=evil"),content.Replace("graphics.fov=85","graphics.drawdistance=1500"),
            content.Replace("graphics.fov=85","graphics.fov=85;quit"),content.Replace("graphics.fov=85","graphics.fov=85\\nexec"),
            content.Insert(content.IndexOf('{')+1,"\"Id\":\"../../hijack\","),content.Insert(content.IndexOf('{')+1,"\"Name\":\"Repeated\","),
            "not a profile",new string('x',32769)}) {
            File.WriteAllText(json,test);bool refused=false;
            try {ProfileFile.Open(json);} catch(InvalidDataException) {refused=true;}
            Tests.Check(refused,"profile rejects malformed, unsafe or oversized imports");
        }
        bool bad=false;
        try {copy.Commands=new[]{"+quit"};copy.Validate();} catch(InvalidDataException){bad=true;}
        Tests.Check(bad,"profile rejects arbitrary launch commands");
        bad=false;try {ProfileFile.LocalPath(home,"../other");} catch(InvalidDataException){bad=true;}
        Tests.Check(bad,"profile prevents path traversal");
        File.Delete(json);
        string broken=ProfileFile.LocalPath(home,Guid.NewGuid().ToString("N"));
        File.WriteAllText(broken,"{");
        Tests.Check(ProfileFile.List(home,out skipped).Count==2 && skipped==1,"profile library isolates damaged files");
        foreach(var path in Directory.GetFiles(ProfileFile.Folder(home))) File.Delete(path);
    }
    internal void CheckSightPage() {
        RenderTest("Crosshair.png",1060,854,6);
        SightTab(true);RenderTest("Crosshair-advanced.png",910,830,6);SightTab(false);
        Tests.Check(sights.Valid() && !sights.Enabled && sights.AimMode==0 && sights.Aim==2 && !sightClock.IsEnabled,
            "crosshair defaults to preview with right mouse hold and no global polling");
        ToggleSight();FlushSight();
        Tests.Check(CrosshairSet.Load(SightFile).Enabled && (string)sightEnable.Content=="Disable overlay","overlay opt-in survives a restart");
        sightInput.Paused=true;ToggleSight();
        Tests.Check(!sights.Enabled && !sightInput.Paused && !sightClock.IsEnabled,"overlay can be disabled while paused");
        var input=new SightInput();
        var down=new HashSet<int>();
        Func<bool> show=()=>input.Sample(sights,down.Contains,false);
        bool normal=show();down.Add(2);
        Tests.Check(normal && !show() && !show(),"aim hold hides the crosshair for the entire press");
        down.Clear();Tests.Check(show(),"aim release brings the crosshair back");
        aimMode.SelectedIndex=1;BindSight(0,5);
        show();down.Add(5);bool first=show();bool held=show();down.Clear();
        Tests.Check(!first && !held && !show(),"toggle aim stays hidden after releasing a rebound mouse button");
        down.Add(5);Tests.Check(show(),"toggle aim switches back on second press");
        down.Clear();show();down.Add(5);show();input.Unfocus();down.Clear();
        Tests.Check(show(),"aim latch clears when Rust loses focus");
        aimMode.SelectedIndex=2;down.Add(5);Tests.Check(show(),"aim hiding can be disabled");
        BindSight(1,sights.Next);
        Tests.Check(sights.Toggle==119 && sights.KeysValid(),"crosshair key conflicts leave old shortcut intact");
        down.Clear();show();down.Add(119);
        Tests.Check(!show() && !show(),"crosshair visibility shortcut latches only once per press");
        down.Clear();show();down.Add(119);Tests.Check(show(),"crosshair toggle restores visibility");
        down.Clear();down.Add(sights.Next);show();show();
        Tests.Check(sights.Index==1,"preset cycle only advances one step for a held key");
        input.Unfocus();show();Tests.Check(sights.Index==1,"preset cycle ignores held keys on focus return");
        down.Clear();
        for(int i=0;i<CrosshairSet.Standard;i++) {
            PickSight(i);var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()) sights.Current.Draw(dc,new Point(80,80),1);
            var bitmap=new RenderTargetBitmap(160,160,96,96,PixelFormats.Pbgra32);
            bitmap.Render(visual);var pixels=new byte[160*160*4];bitmap.CopyPixels(pixels,640,0);
            Tests.Check(pixels.Any(b=>b!=0) && !visual.ContentBounds.IsEmpty && new Rect(0,0,160,160).Contains(visual.ContentBounds),
                "crosshair renders "+sights.Current.Name);
        }
        PickSight(2);sightHex.Text="#12ABEF";sightSliders[1].Value=11;
        sightName.Text="Scout";SaveSightCopy();sightSliders[1].Value=9;
        sightName.Text="Scout";SaveSightCopy();
        Tests.Check(sights.Designs.Count==13 && sights.Designs[2].Gap==11 && sights.Current.Gap==9 && sights.Current.Hex=="12ABEF",
            "crosshair copy is independent and duplicate names are rejected");
        sightName.Text="Scout 2";SaveSightCopy();
        sights.OnlySaved=true;sights.Step(1);
        Tests.Check(sights.Current.Name=="Scout","preset cycle wraps within saved designs");
        sights.Step(-1);Tests.Check(sights.Current.Name=="Scout 2","preset cycle wraps backwards");
        BindSight(1,0);sightSliders[6].Value=7;FlushSight();
        var restored=CrosshairSet.Load(SightFile);
        Tests.Check(restored.Valid() && restored.Current.Name=="Scout 2" && restored.Toggle==0 && restored.X==7 && restored.OnlySaved,
            "crosshair settings survive restart including a disabled shortcut");
        sightWindow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Tests.Check(Flags().EndsWith("-window-mode borderless") && PlayFlags(true).Contains("-window-mode borderless"),
            "borderless is opt-in and applies to both launch paths");
        sights.Remove();sights.Step(1);sights.Remove();
        Tests.Check(sights.Index==2 && !sights.OnlySaved,"crosshair delete returns to its source preset");
        var drawing=Reticle.Default(0);
        drawing.Name="Compass";drawing.Shape=12;drawing.Pixels=PixelPad.Empty;drawing.Weight=1;
        var pad=new PixelPad(drawing,()=>{});
        Tests.Check(!drawing.Valid,"crosshair pixel editor rejects a blank drawing");
        pad.MirrorX=pad.MirrorY=true;
        pad.Stroke(8,8,true,true);pad.Stroke(12,8,true,false);
        Tests.Check(drawing.Valid && drawing.Pixels.Count(b=>b=='1')==20,"crosshair pixel editor mirrors both axes and fills skipped drag positions");
        pad.Stroke(8,8,false,true);
        Tests.Check(drawing.Pixels.Count(b=>b=='1')==16,"crosshair eraser respects symmetry");
        pad.Undo();pad.Stroke(8,8,true,true);pad.Stroke(8,12,true,false);pad.Stroke(15,15,true,true);
        var pattern=drawing.Pixels;pad.Clear();pad.Undo();
        Tests.Check(pattern==drawing.Pixels && pattern[480]=='1',"crosshair undo restores a cleared drawing including the center");
        new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
        var dialog=PixelDialog(drawing.Copy());
        RenderUi((FrameworkElement)dialog.Content,"Crosshair-pixels.png",666,550);
        dialog.Close();
        sights.Add(drawing.Name,drawing);SyncSight();MarkSight();FlushSight();
        Tests.Check(CrosshairSet.Load(SightFile).Current.Pixels==pattern && sightSliders[2].Maximum==3 && !sightSliders[0].IsEnabled,
            "crosshair custom pixels save, reopen and show pixel-specific controls");
        sights.Reset();sights.Remove();SyncSight();
        Tests.Check(sights.Index==0 && sights.Valid() && sightSliders[2].Maximum==8,"crosshair reset and delete work for freehand designs");
        Tests.Check(CrosshairOverlay.Center(-1920,200,1920,1080,7,-4)==new Point(-953,736),"overlay centers on the game client on a second monitor");
        using(var probe=new CrosshairOverlay()) {
            probe.Prepare();
            Tests.Check(probe.SafeWindow,"overlay creates a click-through non-activating Windows surface");
            probe.Present(sights.Current,new Point(-30000,-30000));
            Tests.Check(probe.SafeWindow,"overlay still passes input through when shown offscreen");
            probe.Hide();
            probe.Present(sights.Current,new Point(-30000,-30000));
            Tests.Check(probe.SafeWindow,"overlay remains click-through after hiding for ADS and reappearing");
            probe.Hide();
        }
        FlushSight();File.Delete(SightFile);sights=new CrosshairSet();SyncSight();Refresh();
    }
    internal void RenderTest(string file,int width,int height,int target=0,int preset=-1) {
        timer.Stop();
        if(preset>=0) Select(preset);
        Navigate(target);
        if(target==2) {
            System.Threading.Thread.Sleep(1250);
            RefreshHealth(false);
            Console.WriteLine("System health CPU "+metrics[0].Text+" / GPU "+metrics[1].Text+" / RAM "+metrics[2].Text+" / drive "+metrics[3].Text);
        }
        RenderUi((FrameworkElement)win.Content,file,width,height);
        Console.WriteLine("Config detected {0}, scan {1} / {2} GB / {3} GB RAM / {4} / native {5}x{6} / {7} sizes. Suggest {8}",store!=null,hw.Gpu,hw.Vram,hw.Ram,display.Current,display.NativeW,display.NativeH,display.Modes.Count,Profiles.Names[recommended]);
        Console.WriteLine("Editor height "+Get<System.Windows.Controls.StackPanel>("Editor").ActualHeight);
    }
    static void RenderUi(FrameworkElement body,string file,int width,int height) {
        body.Measure(new Size(width,height));
        body.Arrange(new Rect(0,0,width,height));
        body.UpdateLayout();
        var surface=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        surface.Render(body);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(surface));
        using(var stream=File.Create(file)) png.Save(stream);
    }
}
internal static partial class Tests {
    internal const string Requested=" -player.eye_blinking False -player.eye_movement False -client.headlerp 10 -headlerp_inertia 0";
    internal static string Arguments;
    static int checks=0;
    internal static bool FakeRunning=true;
    static void CheckLinkBenchmark(string root) {
        Guid id=Guid.NewGuid();
        int state=3;
        var server=ServerTarget.Parse(" client.connect 192.0.2.30:28015 ");
        Check(server!=null && server.Endpoint=="192.0.2.30:28015" && server.Address.ToString()=="192.0.2.30" &&
            ServerTarget.Parse("CONNECT 192.0.2.30:65535").Address.Equals(server.Address) &&
            ServerTarget.Parse("192.0.2.30").Address.Equals(server.Address),"parse Rust connect, IP:port and IPv4 as the same ICMP host");
        Check(new[]{null,"","example.test","::1","127.0.0.1","0.0.0.0","255.255.255.255","224.1.1.1","192.0.2.256",
            "192.0.2.01","192.0.1","192.0.2.1:0","192.0.2.1:65536","192.0.2.1:","192.0.2.1;exit","connect 192.0.2.1 192.0.2.2"}
            .All(s=>ServerTarget.Parse(s)==null),"reject malformed addresses, multiple targets, loopback and non-unicast server IPs");
        var plan=new LinkBenchmark(id,3,state,server);
        var order=new List<int>();
        var winner=plan.Run(bits=>{state=bits;order.Add(bits);},()=>{
            if(state==0) return Enumerable.Range(0,25).Select(n=>n==2?-1:3).ToArray();
            if(state==2) return Enumerable.Range(0,25).Select(n=>n%2==0?4:12).ToArray();
            return Enumerable.Repeat(state==3?24:13,25).ToArray();
        },msg=>{});
        Check(order.SequenceEqual(new[]{3,2,0,1,1,0,2,3,1}) && state==winner.Bits,"test every Ethernet combination twice in reverse order and apply winner");
        Check(winner.Bits==1 && winner.Average==13 && plan.Rows.All(r=>r.Sent==50) &&
            plan.Rows.Single(r=>r.Bits==2).Jitter==8 && plan.Rows.Single(r=>r.Bits==0).Missed==2,
            "loss outranks ping and jitter breaks a low-ping tie");
        for(int start=0;start<4;start++) {
            var all=new LinkBenchmark(id,3,start,server);
            Check(all.Rows.First().Bits==start && all.Rows.Select(r=>r.Bits).Distinct().Count()==4,
                "include initially disabled switches at baseline "+start);
        }
        var one=new LinkBenchmark(id,2,0,server);
        int pass=0;
        var close=one.Run(bits=>state=bits,()=>Enumerable.Repeat(++pass==1?11:10,25).ToArray(),msg=>{});
        Check(close.Bits==0 && one.Rows.Length==2 && one.Rows.All(r=>r.Jitter==0) && state==0,
            "one supported Ethernet switch tests both states and keeps baseline for sub-ms differences");
        bool invalid=false;
        try {new LinkBenchmark(id,3,0,server).Run(bits=>state=bits,()=>Enumerable.Repeat(-1,25).ToArray(),msg=>{});}
        catch(IOException){invalid=true;}
        Check(invalid,"blocked ICMP cannot produce an Ethernet winner");
        int current=3;
        var adapter=new EthernetTuning(root,(key,mask,target)=>{
            current=(current&~mask)|(target<0?0:target);
            return 0;
        });
        string status="";
        bool stopped=false;
        try {adapter.Benchmark(plan,msg=>status=msg,new System.Threading.CancellationToken(true));}
        catch(OperationCanceledException) {stopped=true;}
        Check(stopped && status.Contains("192.0.2.30") && !status.Contains("28015") && !adapter.Pending,
            "Ethernet preflight uses the chosen IP and honors cancellation before pings and adapter changes");
        adapter.Commit(new EthernetTuning.Change(id,1),false);
        var first=adapter.FirstState(new LinkBenchmark(id,3,current,server),adapter.Read());
        current=1;
        adapter.SaveWinner(first,current);
        Check(adapter.Read().Original==2 && adapter.Read().Mask==2,"retesting preserves the pre-tuning Ethernet baseline");
        adapter.Commit(adapter.Read(),true);
        Check(current==3 && !adapter.Pending,"undo after automatic retest returns to original driver settings");
        current=1;
        adapter.Commit(new EthernetTuning.Change(id,1),false);
        first=adapter.FirstState(new LinkBenchmark(id,3,0,server),adapter.Read());
        current=2;
        adapter.SaveWinner(first,current);
        adapter.Commit(adapter.Read(),true);
        Check(current==1 && !adapter.Pending,"restore can turn one switch on and the other off");
        var path=Path.Combine(root,"ethernet.undo");
        File.WriteAllLines(path,new[]{id.ToString("D"),"3"});
        Check(adapter.Read().Original==3,"existing two-line Ethernet backups still work");
        adapter.SaveWinner(adapter.Read(),3);
        Check(!adapter.Pending,"no leftover backup when the original settings win");
    }
    static void CheckEthernet(string root) {
        var id=Guid.NewGuid();
        int state=3;
        var adapter=new EthernetTuning(root,(key,mask,target)=>{
            if(key!=id) throw new Exception("Wrong adapter");
            if(mask==0) return 112+state;
            state=(state&~mask)|(target<0?0:target);
            return 0;
        });
        Check(adapter.Probe(id)==3 && !adapter.Pending && state==3,"Ethernet capability check is read-only");
        var selected=new EthernetTuning.Change(id,1);
        adapter.Commit(selected,false);
        Check(state==2 && adapter.Read().Mask==1 && adapter.Read().Id==id,"only selected Ethernet settings change");
        var cancel=new EthernetTuning(root,(key,mask,undo)=>{throw new System.ComponentModel.Win32Exception(1223);});
        bool stopped=false;
        try {cancel.Commit(cancel.Read(),true);} catch(OperationCanceledException){stopped=true;}
        Check(stopped && cancel.Pending && state==2,"canceling admin approval for restore keeps recovery available");
        adapter.Commit(adapter.Read(),true);
        Check(state==3 && !adapter.Pending,"restore original adapter values after reopening");
        stopped=false;
        try {cancel.Commit(selected,false);}catch(OperationCanceledException){stopped=true;}
        Check(stopped && !adapter.Pending,"canceled admin prompt leaves no new adapter backup");
        var failure=new EthernetTuning(root,(key,mask,undo)=>11);
        stopped=false;
        try {failure.Commit(selected,false);}catch(IOException){stopped=true;}
        Check(stopped && !adapter.Pending,"changed or unsupported Ethernet setting stops before write");
        failure=new EthernetTuning(root,(key,mask,undo)=>14);
        stopped=false;
        try {failure.Commit(selected,false);}catch(IOException){stopped=true;}
        Check(stopped && adapter.Pending,"uncertain adapter writes preserve a restore point");
        adapter.Commit(adapter.Read(),true);
        stopped=false;
        try {new EthernetTuning.Change(id,4);} catch(InvalidDataException){stopped=true;}
        Check(stopped,"unknown Ethernet setting blocked");
        Check(HealthMonitor.LinkSummary(new List<long>{1,5,3}).Contains("3 ms jitter") &&
            HealthMonitor.LinkSummary(new List<long>()).Contains("No replies") &&
            !HealthMonitor.LinkSummary(new List<long>{2}).Contains("jitter"),"gateway jitter needs two or more replies");
    }
    internal const string Vdf="\uFEFF\"UserLocalConfigStore\"\r\n{\r\n\"apps\" { \"252490\" { \"LaunchOptions\" \"ignore\" } }\r\n"+
        "\"Software\" { \"Valve\" { \"Steam\" { \"apps\" {\r\n\"42\" { \"LaunchOptions\" \"other game\" }\r\n"+
        "\"252490\"\r\n\t{\r\n\t\t\"LastPlayed\" \"321\" // { }\r\n\t}\r\n} } } }\r\n}\r\n";
    static void CheckBatch(string root) {
        var doc=new SteamConfig(Vdf);
        string flags=Game.Flags(1440,1080)+Requested;
        string previous="-novid -tag \"my path\\folder\" -SCREEN-WIDTH 1920 +client.headlerp_inertia False -player.eye_blinking True";
        string combined="-novid -tag \"my path\\folder\" "+flags;
        Check(doc.Found && doc.Flags==null && new SteamConfig(doc.WithFlags(flags)).WithFlags(null)==Vdf,"absent launch key restored with BOM, comments and line endings intact");
        Check(new SteamConfig(doc.WithFlags(previous)).Flags==previous,"Steam escapes and quoted paths round trip");
        Check(SteamConfig.Merge(previous,flags)==combined && SteamConfig.Merge(combined,flags)==combined,"preserve unrelated flags and replace aliases without duplicates");
        Check(SteamConfig.Merge(Requested.Trim(),flags)==flags,"the four pre-existing animation flags merge once");
        bool bad=false;
        try {new SteamConfig(Vdf.Replace("\"LastPlayed\"","\"LaunchOptions\" \"1\" \"launchoptions\""));} catch(InvalidDataException){bad=true;}
        Check(bad,"ambiguous launch entries rejected");
        bad=false;try {SteamConfig.Merge("wrapper %command%",flags);}catch(InvalidDataException){bad=true;}
        Check(bad,"Steam command wrappers are not rewritten");
        string config=Path.Combine(root,@"userdata\1234\config\localconfig.vdf");
        Directory.CreateDirectory(Path.GetDirectoryName(config));
        string start=doc.WithFlags(previous);
        File.WriteAllText(config,start);
        var account=SteamAccount.Find(root,Path.Combine(root,"steam.exe")).Single();
        Check(account.Id=="1234" && account.Read().Flags==previous,"auto-detect Rust account in a Steam folder");
        bool open=true,playing=false,game=false,armed=false,deny=false;
        var calls=new List<string>();
        var client=new SteamClient(null,null){Open=()=>open,Playing=()=>playing,Wait=ms=>Task.FromResult(0),
            Request=arg=>{calls.Add(arg);open=arg=="-silent";}};
        object reg=null,record=1,gpu="GpuPreference=1;AutoHDREnable=1;";
        var options=new[]{
            new WindowsOption(root,"Game Mode","risk","all","batch1",false,1,()=>reg,v=>reg=v),
            new WindowsOption(root,"Recording","risk","all","batch2",false,0,()=>record,v=>{if(deny) throw new IOException("Access denied");record=v;}),
            new WindowsOption(root,"GPU","risk","app","batch3",true,2,()=>gpu,v=>gpu=v)};
        Func<bool,string,Recommended> plan=(undo,f)=>new Recommended(undo,options,true,account,f,client,()=>game);
        var job=plan(false,flags);
        Check(job.Summary.Contains("exit and reopen") && job.Summary.Contains(combined) && job.Summary.Contains("1234"),"warning includes Steam restart, account and final merged launch line");
        playing=true;bad=false;
        try {job.Run(()=>armed=true).GetAwaiter().GetResult();}catch(IOException){bad=true;}
        Check(bad && !armed && calls.Count==0 && !options[0].HasBackup,"another Steam game blocks shutdown and changes");
        playing=false;game=true;bad=false;
        try {job.Run(()=>armed=true).GetAwaiter().GetResult();}catch(IOException){bad=true;}
        Check(bad && calls.Count==0 && !armed,"Rust opening during review blocks the batch");
        game=false;
        var request=client.Request;
        client.Request=arg=>calls.Add(arg);bad=false;
        try {job.Run(()=>armed=true).GetAwaiter().GetResult();}catch(IOException){bad=true;}
        Check(bad && calls.SequenceEqual(new[]{"-shutdown"}) && reg==null && !account.Saved,"shutdown timeout leaves all settings unchanged");
        client.Request=request;calls.Clear();
        deny=true;bad=false;
        try {job.Run(()=>armed=true).GetAwaiter().GetResult();}catch(IOException){bad=true;}
        Check(bad && open && reg==null && !armed && !account.Saved && options.All(x=>!x.HasBackup),"failed Windows write rolls back and reopens Steam");
        deny=false;calls.Clear();
        File.WriteAllText(config,doc.WithFlags("changed during review"));bad=false;
        try {job.Run(()=>armed=true).GetAwaiter().GetResult();}catch(IOException){bad=true;}
        Check(bad && open && reg==null && account.Read().Flags=="changed during review","Steam changes during review are preserved");
        start=start.Replace("321","654");File.WriteAllText(config,start);calls.Clear();
        job.Run(()=>armed=true).GetAwaiter().GetResult();
        Check(armed && (int)reg==1 && (int)record==0 && (string)gpu=="GpuPreference=2;AutoHDREnable=1;" &&
            calls.SequenceEqual(new[]{"-shutdown","-silent"}) && open && account.Saved && account.Read().Flags==combined,
            "simulated normal Steam restart and all three Windows recommendations");
        Check(SteamConfig.Utf8.GetString(File.ReadAllBytes(config))==new SteamConfig(start).WithFlags(combined),"only Rust launch field changed, including a concurrent play time update");
        plan(false,flags).Run(()=>{}).GetAwaiter().GetResult();
        Check(calls.Count==2,"reapplying unchanged options does not restart Steam");
        plan(false,Game.Flags(1920,1080)+Requested).Run(()=>{}).GetAwaiter().GetResult();
        Check(account.Read().Flags.Contains("-screen-width 1920") && calls.Count==4,"reapply saves a new resolution");
        account=SteamAccount.Find(root,Path.Combine(root,"steam.exe")).Single();
        plan(true,null).Run(()=>armed=false).GetAwaiter().GetResult();
        Check(!armed && reg==null && (int)record==1 && (string)gpu=="GpuPreference=1;AutoHDREnable=1;" && !account.Saved &&
            options.All(x=>!x.HasBackup) && SteamConfig.Utf8.GetString(File.ReadAllBytes(config))==start,"Restore all after reapply uses the very first Windows and Steam values");
        open=false;calls.Clear();
        int checksOpen=0;
        job=plan(false,flags);
        client.Open=()=>++checksOpen==3;
        bad=false;
        try {job.Run(()=>armed=true).GetAwaiter().GetResult();}catch(IOException){bad=true;}
        client.Open=()=>open;
        Check(bad && !account.Saved && !armed && !options.Any(p=>p.HasBackup) && reg==null && (int)record==1 &&
            account.Read().Flags==previous,"Steam opening just before file replacement rolls back registry changes and pending backups");
        options[1].Change(false,1);
        plan(false,flags).Run(()=>{}).GetAwaiter().GetResult();
        File.WriteAllText(config,doc.WithFlags("-manual"));
        job=plan(true,null);
        job.Run(()=>{}).GetAwaiter().GetResult();
        Check(job.Skips.Contains("Steam") && account.Read().Flags=="-manual" && account.Saved && calls.Count==0 &&
            reg==null && (int)record==1,"restore protects later Steam edits and still restores Windows");
        File.WriteAllText(config,new SteamConfig(start).WithFlags(combined));
        plan(true,null).Run(()=>{}).GetAwaiter().GetResult();
        File.Delete(config);
        foreach(var real in SteamAccount.Find(root,Game.SteamExe())) {
            var source=real.Read();
            var changed=new SteamConfig(source.WithFlags(flags));
            Check(changed.Found && changed.Flags.Contains(flags),"installed Steam layout recognized in memory only");
        }
    }
    static void CheckPcOptions(string root) {
        var opts=new MotionOptions();
        Check(opts.Flags()==Requested,"exact requested Steam options enabled");
        opts.Head=false;Check(opts.Flags()==" -player.eye_blinking False -player.eye_movement False","toggle eye and head arguments independently");
        opts.Eyes=false;opts.Decode("1 -unexpected");Check(opts.Flags()=="","reject invalid launch preferences");
        var cfg=new Config("effects.maxgibs \"150\"\nfps.limit \"120\"\ngraphics.reflexmode \"0\"\nsystem.auto_cpu_affinity \"False\"\ngc.buffer \"256\"");
        var t=new Tuning(new Hardware{Gpu="AMD Radeon RX 7800 XT",Ram=32,PhysicalMB=31912},240);
        t.ForHardware(cfg);
        Check(t.Startup(cfg)==" -effects.maxgibs 0 -gc.buffer 3989 -fps.limit 240","32 GB Radeon preset uses detected RAM and 240 Hz");
        t=new Tuning(new Hardware{Gpu="NVIDIA GeForce RTX 4070",Ram=16,PhysicalMB=15644},165);
        t.ForHardware(cfg);
        Check(t.Startup(cfg)==" -effects.maxgibs 0 -graphics.reflexmode 1 -fps.limit 165","16 GB RTX preset avoids automatic GC increase");
        t.ForHardware(new Config("graphics.reflexmode \"2\""));
        Check(t.Startup(cfg).Contains("reflex")==false,"keep existing Reflex Boost");
        t=new Tuning(new Hardware(),0);t.ForHardware(cfg);
        Check(t.Startup(cfg)==" -effects.maxgibs 0","unknown hardware skips unverified cap and RAM changes");
        Check(WindowsOption.TuneGpu("AutoHDREnable=1;GpuPreference=1;SwapEffectUpgradeEnable=1;")=="AutoHDREnable=1;GpuPreference=2;SwapEffectUpgradeEnable=1;","retain GPU features outside the preference");
        Check(WindowsOption.TuneGpu(null)=="GpuPreference=2;" && WindowsOption.TuneGpu("Other=4")=="Other=4;GpuPreference=2;","new GPU rule preserves existing data");
        bool bad=false;try {WindowsOption.TuneGpu("GpuPreference=6;");} catch(InvalidDataException){bad=true;}
        Check(bad,"unsupported GPU format blocked");
        object val=1;
        var pref=new WindowsOption(root,"capture","risk","all","setting1",false,0,()=>val,v=>val=v);
        pref.Change(false,1);
        Check(pref.HasBackup && (int)pref.Original()==1 && (int)val==0,"capture preference backed up before disabling");
        pref.Change(true,0);
        Check((int)val==1 && !pref.HasBackup,"capture restored exactly");
        val=null;
        pref.Change(false,null);pref.Change(true,0);
        Check(val==null && !pref.HasBackup,"missing registry value restored as absent");
        val="GpuPreference=0;AutoHDREnable=1;";
        var gpu=new WindowsOption(root,"gpu","risk","app","setting2",true,2,()=>val,v=>val=v);
        gpu.Change(false,val);
        var remembered=new WindowsOption(root,"gpu","risk","app","setting2",true,2,()=>val,v=>val=v);
        Check(remembered.HasBackup && (string)val=="GpuPreference=2;AutoHDREnable=1;","GPU setting can be undone after restart");
        val="GpuPreference=2;AutoHDREnable=0;";
        bad=false;try {remembered.Change(true,val);}catch(IOException){bad=true;}
        Check(bad && ((string)val).EndsWith("Enable=0;"),"undo preserves changes made in Windows");
        val="GpuPreference=2;AutoHDREnable=1;";remembered.Change(true,val);
        Check((string)val=="GpuPreference=0;AutoHDREnable=1;","exact GPU value restored");
        val=1;bad=false;
        try {pref.Change(false,0);}catch(IOException){bad=true;}
        Check(bad && !pref.HasBackup,"stale review cannot overwrite later changes");
        var denied=new WindowsOption(root,"mode","risk","all","setting3",false,0,()=>val,v=>{throw new UnauthorizedAccessException();});
        bad=false;try {denied.Change(false,1);}catch(UnauthorizedAccessException){bad=true;}
        Check(bad && !denied.HasBackup && (int)val==1,"access denied leaves no false backup");
    }
    internal sealed class SimClient : ITestClient {
        internal List<int> indices=new List<int>();
        internal string last="";
        internal string Logs;
        internal bool fail;
        internal int stops;
        public void Check() {}
        public Task Wait(int ms) {
            if(fail && ms==1000) throw new OperationCanceledException("Simulated focus loss");
            return Task.FromResult(0);
        }
        public Task Command(string command) {
            if(!RustConsole.SafeLine(command)) throw new Exception("Unexpected command");
            last=command;
            if(command.Contains("run")) indices.Add(int.Parse(command.Substring(command.Length-5,1)));
            if(command=="fps.stoplogging") {
                var name=Path.Combine(Logs,"frame"+(++stops)+".csv");
                int idx=indices.Last();
                // 5 seconds of bad warm-up and a 2 second tail. Performance averages fastest
                // but periodic long frames make Competitive the winner on smoothness.
                var b=new StringBuilder("Frame Time (ms),Ping\n");
                for(int i=0;i<100;i++) b.AppendLine("50,900");
                int elapsed=0;
                for(int i=0;elapsed<22000;i++) {
                    int frame=idx==0?(i%50==0?50:6):idx==1?14:idx==2?11:9;
                    b.AppendLine(frame+",20");elapsed+=frame;
                }
                for(int i=0;i<40;i++) b.AppendLine("50,900");
                File.WriteAllText(name,b.ToString());
            }
            return Task.FromResult(0);
        }
    }
    static void CheckComparison(string root) {
        string folder=Path.Combine(root,"trial");
        string logs=Path.Combine(folder,"Diagnostics");
        Directory.CreateDirectory(logs);
        string path=Path.Combine(folder,"client.cfg");
        string data="graphics.drawdistance \"1650\"\ngraphicssettings.shadowqualitypreset \"1\"\ngraphics.fov \"78\"\neffects.maxgibs \"150\"\nfps.limit \"120\"\n"+
            "graphics.advancedweather \"True\"\ngraphics.volumetric_clouds \"2\"\ngraphics.renderscale \"0.5\"\n";
        File.WriteAllText(path,data);
        var store=new Store(path,root);
        var cfg=store.Read();
        var tun=new Tuning(new Hardware(),144);
        var result=new Comparison(15,2,1920,1080,"device","options");
        var sim=new SimClient{Logs=logs};
        Action<int,string> say=(i,s)=>{};
        bool denied=false;try {int never=result.Winner;}catch(InvalidOperationException){denied=true;}
        Check(denied,"incomplete comparison cannot pick a winner");
        Check(!RustConsole.SafeLine("global.exec client.cfg") && !RustConsole.SafeLine("fps.stoplogging;quit"),"only generated benchmark commands allowed");
        using(var suite=new TrialFiles(store,cfg,false,true,tun)) {
            Check(File.ReadAllText(suite.Backup)==data && File.Exists(suite.Backup+".keys"),"pre-test backup verified");
            var start=new Config(File.ReadAllText(Path.Combine(folder,suite.Start(0))));
            var finish=new Config(File.ReadAllText(Path.Combine(folder,suite.Finish(3))));
            Check(start.Get("fps.limit")=="0" && finish.Get("fps.limit")=="0" && start.Get("graphics.fov")=="78" &&
                finish.Get("graphics.fov")=="90" && finish.Get("graphics.drawdistance")=="1500","Competitive winner uses 90 FOV, 1500 m and unlimited FPS");
            Check(Enumerable.Range(0,4).All(i=>new[]{suite.Start(i),suite.Finish(i)}.All(name=>
                new Config(File.ReadAllText(Path.Combine(folder,name))).Get("graphics.renderscale")=="1")),"all benchmark and winner scripts replace half scale with 100%");
            var other=new Config(File.ReadAllText(Path.Combine(folder,suite.Finish(1))));
            Check(other.Get("fps.limit")=="120" && other.Get("graphics.advancedweather")=="True" && other.Get("graphics.volumetric_clouds")=="2" &&
                !other.Has("graphics.renderscalesampling") && !finish.Has("graphics.renderscalesampling") && finish.Get("graphics.advancedweather")=="False",
                "benchmark resets Competitive overrides between profiles");
            var rescue=new Config(File.ReadAllText(Path.Combine(folder,suite.Rescue)));
            Check(cfg.Keys.All(k=>rescue.Get(k)==cfg.Get(k)),"benchmark recovery includes every Competitive-only setting");
            Check(start.Get("effects.maxgibs")=="0" && !start.Has("system.auto_cpu_affinity"),"include only live command preferences");
            ComparisonRunner.Run(result,suite,sim,logs,true,say).GetAwaiter().GetResult();
            Check(sim.indices.SequenceEqual(new[]{2,0,1,3,3,1,0,2}) && sim.stops==8,"complete four-profile run and reverse pass");
            Check(result.Complete && result.Winner==3 && result.Rows[0].Average>result.Rows[3].Average,"smoother winner beats higher average with stutter");
            Check(Math.Abs(result.Rows[3].Low-1000.0/9)<.001,"exclude slow warm-up and console frames");
            Check(sim.last==suite.Command(suite.Finish(result.Winner)) && !suite.KeepRescue,"apply winner after all results");
            Check(!result.Matches("device","options",1280,720) && !result.Matches("other","options",1920,1080),"changed hardware and size invalidate result");
            string save=Path.Combine(folder,"result.txt");File.WriteAllLines(save,result.Serialize());
            var report=Comparison.Read(save);
            Check(report.Winner==3 && report.Rows[0].Runs==2 && report.Csv().Contains("Competitive,111.11,111.11"),"save, reload and export every profile");
            File.Delete(save);
            var single=new Comparison(15,1,1920,1080,"device","options");
            ComparisonRunner.Run(single,suite,sim,logs,false,say).GetAwaiter().GetResult();
            Check(single.Complete && sim.last==suite.Command(suite.Rescue),"restore saved settings when live winner is off");
        }
        Check(File.ReadAllText(path)==data && Directory.GetFiles(folder,"rov3*.cfg").Length==0,"no client.cfg writes or left-over scripts on success");
        var watch=new LogWindow(logs);
        Check(watch.NewLog()==null,"ignore old frame logs");
        bool timeout=false;
        try {watch.Wait(15,sim.Wait).GetAwaiter().GetResult();}catch(IOException){timeout=true;}
        Check(timeout,"missing frame log fails without a score");
        File.WriteAllText(Path.Combine(logs,"a.csv"),"a");File.WriteAllText(Path.Combine(logs,"b.csv"),"b");
        denied=false;try {watch.NewLog();}catch(InvalidDataException){denied=true;}
        Check(denied,"ambiguous logs rejected");
        denied=false;
        try {Capture.Parse(new StringReader("FrameTimeMs\n"+string.Concat(Enumerable.Repeat("20\n",300))),"short",15);}catch(InvalidDataException){denied=true;}
        Check(denied,"short sample rejected");
        using(var cut=new TrialFiles(store,cfg,false,false,tun)) {
            sim.fail=true;bool stopped=false;
            try {ComparisonRunner.Run(new Comparison(15,1,1920,1080,"device","options"),cut,sim,logs,true,say).GetAwaiter().GetResult();}catch(OperationCanceledException){stopped=true;}
            Check(stopped && cut.KeepRescue,"focus loss interrupts and retains recovery");
            string reset=Path.Combine(folder,cut.Rescue);
            Check(File.ReadAllText(reset).StartsWith("fps.stoplogging") && new Config(File.ReadAllText(reset)).Get("fps.limit")=="120","recovery stops logging and restores original cap");
            File.AppendAllText(reset,"unexpected");
            denied=false;try {cut.Command(cut.Rescue);}catch(IOException){denied=true;}
            Check(denied,"altered script refused");
            File.Delete(reset);
        }
        foreach(string log in Directory.GetFiles(logs,"*.csv")) File.Delete(log);
        foreach(string file in store.Backups()) {File.Delete(file);File.Delete(file+".keys");}
        File.Delete(path);
    }
    static void CheckJoinPlan() {
        var now=DateTime.UtcNow;
        var plan=new JoinPlan(ServerTarget.ForJoin("client.connect 192.0.2.4:28015"),now,false);
        bool late=false,changed=false;
        try {plan.Check(now.AddSeconds(6),false);} catch(IOException){late=true;}
        try {plan.Check(now,true);} catch(IOException){changed=true;}
        Check(late && changed && ServerTarget.ForJoin("192.0.2.2")==null && ServerTarget.ForJoin("192.0.2.2:1 +quit")==null
            && !RustConsole.SafeLine("client.connect 192.0.2.2:28015"),"skip stale or changed sessions and isolate joining from benchmark console commands");
        Check(JoinPlan.ParseLocal("2027-01-07 20:00",TimeZoneInfo.FindSystemTimeZoneById("Central European Standard Time"))==
            new DateTime(2027,1,7,19,0,0,DateTimeKind.Utc),"Warsaw winter wipe times convert to UTC");
        bool ambiguous=false;
        try {JoinPlan.ParseLocal("2027-10-31 02:10",TimeZoneInfo.FindSystemTimeZoneById("Central European Standard Time"));}
        catch(ArgumentException) {ambiguous=true;}
        Check(ambiguous,"ambiguous daylight saving times require correction");
        Check(JoinPlan.WaitUntil(now.AddHours(1),new System.Threading.CancellationToken(true)).IsCanceled,"cancel pending scheduled join before launch");
    }
    static void CheckCommands() {
        var cfg=new Config("effects.maxgibs \"150\"\nfps.limit \"144\"\ngraphics.hlod \"True\"\ngraphics.reflexmode \"0\"\nsystem.auto_cpu_affinity \"False\"\ngc.buffer \"256\"");
        var t=new Tuning(new Hardware{Gpu="AMD Radeon RX 7800 XT",Ram=32,PhysicalMB=31912},360);
        var extra=new Config("graphics.collapserenderers \"False\"\ngraphics.maxqueuedframes \"2\"");
        Check(t.Plan(extra).Single().Key=="graphics.collapserenderers" && t.F1(extra)=="","renderer grouping requires restart, one-frame queue is opt-in");
        Check(t.Plan(cfg).Count==2 && t.Plan(cfg)[0].Value=="0","skip unknown commands and cap debris");
        Check(t.DisplayCap==240 && Tuning.BufferBudget(64,64000)==4096 && Tuning.BufferBudget(8,7900)==0 && Tuning.BufferBudget(16,15700)==1962,"bound RAM and refresh-based caps");
        foreach(var item in t.Items) item.Enabled=true;
        Check(t.F1(extra)=="meta.exec \"graphics.maxqueuedframes 1\"","optional one-frame queue is bounded");
        t.CapMode=1;
        Check(t.Plan(cfg).All(x=>x.Key!="graphics.reflexmode") && t.Plan(cfg).Any(x=>x.Key=="system.auto_cpu_affinity"),"RTX requirement and optional CPU selection");
        Check(t.F1(cfg)=="meta.exec \"effects.maxgibs 0\" \"graphics.hlod True\" \"gc.buffer 3989\" \"fps.limit 240\"","live command batch excludes restart changes");
        var rtx=new Tuning(new Hardware{Gpu="NVIDIA GeForce RTX 4070",Ram=32,PhysicalMB=31912},240);
        rtx.Decode(t.Encode());
        Check(rtx.Plan(cfg).Any(x=>x.Key=="graphics.reflexmode" && x.Value=="1"),"Reflex on detected RTX");
        t.Preset(false);Check(t.F1(cfg)=="" && t.Startup(cfg)=="" && !t.Plan(cfg).Any(),"skip all commands");
        t.Decode("effects.maxgibs|3|123 -custom");Check(!t.Plan(cfg).Any(),"reject malformed saved cap");
        t.CapMode=2;Check(t.Startup(cfg)==" -fps.limit 0","unlimited cap");
        t.Preset(true);Check(t.Startup(cfg)==" -effects.maxgibs 0","recommended startup");
    }
    static void CheckPower(string root) {
        Guid start=Guid.NewGuid(),actual=start;int writes=0;
        var power=new PowerSession(root,()=>actual,g=>{actual=g;writes++;});
        power.Begin();power.Begin();
        Check(power.Pending && actual==PowerSession.High && writes==1,"temporary plan applied once in simulation");
        power.End();
        Check(!power.Pending && actual==start,"restore simulated power plan");
        power.Begin();var manual=Guid.NewGuid();actual=manual;
        power.End();Check(!power.Pending && actual==manual,"respect manual plan change");
        power.Begin();
        new PowerSession(root,()=>actual,g=>actual=g).End();
        Check(!power.Pending && actual==manual,"recover simulated power plan after interruption");
        var denied=new PowerSession(root,()=>actual,g=>{throw new UnauthorizedAccessException();});
        try {denied.Begin();} catch(UnauthorizedAccessException) {}
        Check(!denied.Pending && actual==manual,"failed plan request leaves system alone");
    }
    static void CheckBench(string root) {
        string csv="Frame Time (ms),FPS,Ping\n"+string.Concat(Enumerable.Repeat("10,100,20\n",990))+string.Concat(Enumerable.Repeat("50,20,40\n",10));
        var run=Capture.Parse(new StringReader(csv),"Sample");
        Check(Math.Abs(run.Average-1000/10.4)<.001 && run.Low==20 && Math.Abs(run.Ping-20.2)<.001,"frame-weighted throughput, slowest 1% and ping");
        Check(run.Peaks.Length==100 && run.Peaks.Last()==50 && run.Count==1000 && run.Duration==10.4,"frame chart, duration and count");
        var restored=Capture.Baseline(run.SaveBaseline());
        Check(restored.Average==run.Average && restored.Low==run.Low && Capture.Delta(90,100).Contains("-10"),"local baseline and percent delta");
        string path=Path.Combine(root,"test-capture.csv");
        File.WriteAllText(path,"\"Time\";\"FrameTime\";\"Ping (ms)\"\n"+string.Concat(Enumerable.Repeat("1;12,5;28\n",120)));
        var other=Capture.Read(path);
        Check(other.Average==80 && other.Ping==28 && Capture.Latest(root).FullName==path,"Polish decimal commas and log discovery");
        File.Delete(path);
        var simple=Capture.Parse(new StringReader("FPS\n"+string.Concat(Enumerable.Repeat("50\n",110))),"FPS");
        Check(simple.Low==50 && simple.Average==50 && simple.Ping<0,"FPS only fallback");
        var seconds=Capture.Parse(new StringReader("frame time (s)\n"+string.Concat(Enumerable.Repeat("0.02\n",110))),"s");
        Check(seconds.Average==50,"frame duration in seconds");
        foreach(var label in new[]{"Time per frame (s)","Frame time (in s)","Frame duration (in s)"}) {
            var sample=Capture.Parse(new StringReader(label+"\n"+string.Concat(Enumerable.Repeat("0.02\n",110))),"seconds");
            Check(sample.Average==50,"frame window uses seconds for "+label);
        }
        var random=new Random(6);
        var values=Enumerable.Range(0,10003).Select(i=>random.Next(1,111)).ToArray();
        var large=Capture.Parse(new StringReader("FrameTimeMs\n"+string.Join("\n",values)),"large");
        Check(Math.Abs(large.Low-1000/values.OrderByDescending(x=>x).Take(101).Average())<.000001 && large.Count==values.Length,
            "large log 1% lows match a sorted reference with 10,003 frames");
        bool bad=false;
        try {Capture.Parse(new StringReader("other data\nabc\n"),"bad");} catch(InvalidDataException) {bad=true;}
        Check(bad,"reject unrecognized CSV");
    }
    internal static void Check(bool success,string msg) {
        if(!success) throw new Exception(msg);
        checks++;Console.WriteLine("PASS  "+msg);
    }
    static UpdatePackage CheckUpdatesAndLogs(string root) {
        string current=Release.Number;
        Check(DesktopInstall.Describe(true,current,current).Label=="Installed","installer matches the running path, MSI version and executable");
        Check(DesktopInstall.Describe(false,null).Label=="Portable","extracted ZIP without Windows installation");
        var portableStatus=DesktopInstall.Describe(false,"3.5.2","3.5.2","3.5.2");
        Check(portableStatus.Label=="Portable" && portableStatus.Detail.Contains("3.5.2") && portableStatus.Detail.Contains("more than one"),
            "portable copy distinguishes an installed version and duplicate records");
        Check(DesktopInstall.Describe(false,null,current).Label=="Check install" &&
            DesktopInstall.Describe(true,current).Label=="Check install" &&
            DesktopInstall.Describe(true,current,"3.5.2").Label=="Check install" &&
            DesktopInstall.Describe(true,"3.5.2","3.5.2").Label=="Check install",
            "installer cannot claim success with missing or mismatched files or registration");
        string hash="ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        string json=@"{""tag_name"":""v3.10.0"",""draft"":false,""prerelease"":false,""assets"":[{""name"":""RustOptimizer.msi"",""size"":3,""digest"":""sha256:"+hash+
            @""",""browser_download_url"":""https://github.com/Plokasmo/rust-optimizer/releases/download/v3.10.0/RustOptimizer.msi""}]}";
        Func<string,Stream> bytes=s=>new MemoryStream(Encoding.UTF8.GetBytes(s));
        Func<string,UpdatePackage> read=s=>UpdatePackage.Read(bytes(s),new Version("3.9.9"));
        var upgrade=read(json);
        Check(upgrade.Version.ToString()=="3.10.0" && read(json.Replace("3.10.0","3.9.9"))==null && read(json.Replace("3.10.0","3.1.1"))==null,"updater compares numeric versions and ignores old and current releases");
        upgrade.Verify(bytes("abc"));
        foreach(var value in new[]{"bad","ab","abcd"}) {
            bool blocked=false;
            try {upgrade.Verify(bytes(value));} catch(InvalidDataException) {blocked=true;}
            Check(blocked,"installer verification refuses wrong content or size "+value.Length);
        }
        foreach(var bad in new[]{json.Replace("false","true"),json.Replace("3.10.0","3.10.0-beta"),json.Replace("Plokasmo","Other"),
            json.Replace("https://","http://"),json.Replace("sha256:",""),json.Replace("msi","exe"),json.Replace(":3,",":33554433,")}) {
            bool blocked=false;
            try {read(bad);} catch(InvalidDataException) {blocked=true;}
            Check(blocked,"updater fails closed on untrusted or incomplete release");
        }
        Check(UpdatePackage.AssetRedirect(new Uri("https://release-assets.githubusercontent.com/download")) &&
              !UpdatePackage.AssetRedirect(new Uri("http://release-assets.githubusercontent.com/download")) &&
              !UpdatePackage.AssetRedirect(new Uri("https://release-assets.githubusercontent.com.example.org/download")) &&
              !UpdatePackage.AssetRedirect(new Uri("https://foo@objects.githubusercontent.com/")),"installer restricts redirects to GitHub asset hosts over HTTPS");
        using(var file=File.OpenRead(@"obj\Ethernet.ps1")) Check(Integrity.Hash(file)==Release.HelperHash,"Ethernet helper matches compiled integrity pin");
        var sample=Path.Combine(root,"attachment-test.txt");
        try {
            File.WriteAllText(sample,"Test attachment");
            Task.Run(()=>UpdatePackage.SaveAttachment(sample,UpdatePackage.Project+"/releases/download/v3.5.0/SHA256SUMS.txt")).GetAwaiter().GetResult();
            Check(File.ReadAllText(sample)=="Test attachment","Windows Attachment Services accepts downloads from the updater's background task");
        } finally {File.Delete(sample);}
        var folder=Path.Combine(root,"logs");
        Directory.CreateDirectory(folder);
        string old=Path.Combine(folder,"activity-2020-01-01.log");
        string other=Path.Combine(folder,"other.log");
        foreach(string file in new[]{old,other}) {File.WriteAllText(file,"");File.SetLastWriteTimeUtc(file,DateTime.UtcNow.AddDays(-40));}
        try {
            Activity.Start(folder);
            Activity.Log("Test click");
            try {throw new IOException("private account details");} catch(Exception e) {Activity.Error("Test crash",e,true);}
            var log=File.ReadAllText(Directory.GetFiles(folder,"activity-*.log").Single());
            var crash=File.ReadAllText(Directory.GetFiles(folder,"crash-*.log").Single());
            Check(log.Contains("Test click") && log.Contains("CRASH") && crash.Contains("IOException") && crash.Contains("CheckUpdatesAndLogs") &&
                !(log+crash).Contains("private account details") && !(log+crash).Contains(root),"log folder includes activity and crash context without raw paths or exception messages");
            Check(!File.Exists(old) && File.Exists(other),"log folder retention only expires the app's own files");
        } finally {
            Activity.Start(null);
            foreach(var file in Directory.GetFiles(folder)) File.Delete(file);
            Directory.Delete(folder);
        }
        return upgrade;
    }
    [STAThread] public static int Main(string[] args) {
        try {
            if(args.Length>0 && args[0]=="-WipeFeed") {
                var region=args.Length==2?args[1]:"";
                var calendar=WipeBoard.Download();
                Check(calendar.Servers.Count>0 && calendar.Servers.Values.All(e=>e.Target.Endpoint.Contains(":")),"live public wipe directory, "+calendar.Servers.Count+" servers");
                new Application();
                new Optimizer(Path.Combine(Path.GetTempPath(),"rov3-preview-"+Guid.NewGuid().ToString("N")),()=>false).RenderCalendar(calendar,region);
                return 0;
            }
            string root=Path.Combine(Path.GetTempPath(),"rov3-tests-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var sampleUpdate=CheckUpdatesAndLogs(root);
            CheckDiagnostics(root);
            CheckBindings(root);
            CheckSightFiles(root);
            CheckJoinPlan();CheckCommands();CheckPower(root);CheckBench(root);CheckComparison(root);CheckPcOptions(root);CheckBatch(root);CheckEthernet(root);CheckLinkBenchmark(root);
            string real=Game.Locate("");
            var app=new Application();
            var preview=new Optimizer(root);
            var version=typeof(Optimizer).Assembly.GetName().Version;
            Check(version.ToString(3)==Release.Number && preview.win.Title=="RUST OPTIMIZER" && preview.win.FindName("VersionTag")==null,
                "stable window title with internal assembly version "+version);
            Check(new[]{"Guide","Errors","Updates","Simple","Advanced"}.All(n=>((Button)preview.win.FindName(n)).IsEnabled),"help, errors, mode selector and updates available on the home page");
            var status=(Button)preview.win.FindName("InstallStatus");
            Check(status.Visibility==Visibility.Visible && (string)status.Content!="Installed" && !String.IsNullOrEmpty((string)status.ToolTip),
                "desktop header distinguishes the test executable from an installed app");
            preview.RenderTest("Preview.png",1060,854);
            preview.CheckSightPage();
            preview.RenderTest("Commands.png",1060,854,1);
            preview.RenderTest("System.png",1060,854,2);
            preview.RenderTest("Bench.png",1060,854,3);
            preview.RenderTest("PC-Steam.png",1060,854,4);
            preview.RenderTest("PC-compact.png",910,830,4);
            preview.RenderTest("Small.png",910,645);
            preview.RenderTest("Competitive.png",1060,854,0,3);
            string fixture=Path.Combine(root,"cfg","client.cfg");
            Directory.CreateDirectory(Path.GetDirectoryName(fixture));
            var st=new Store(fixture,root);
            const string sample="unknown.key \"Do not edit\"\r\n  graphics.drawdistance  \"1750\"  // test\n\teffects.ao \"True\"\r\ngraphics.fov \"80\"\n";
            File.WriteAllText(fixture,sample,new UTF8Encoding(true));
            var orig=File.ReadAllBytes(fixture);
            var plan=Profiles.Create(3,false,true);
            var minimum=plan.ToDictionary(x=>x.Key,x=>x.Value);
            Check(minimum["graphics.aggressiveshadowlod"]=="True" && minimum["graphics.aggressiveshadowlodwearable"]=="True" &&
                minimum["player.footikdistance"]=="5" && Enumerable.Range(0,4).All(i=>Profiles.Create(i,false,true)
                .Any(x=>x.Key=="graphics.dynamicrenderscale" && x.Value=="False")),"reduce distant shadows and foot animation work while locking full render scale");
            Check(minimum["graphics.drawdistance"]=="1500" && minimum["graphics.fov"]=="90" && minimum["graphicssettings.globaltexturemipmaplimit"]=="2" &&
                minimum["graphics.renderscale"]=="1" && minimum["graphics.shadowlights"]=="1","competitive render scale, sightlines, shadows and textures");
            Check(new[]{"mesh.quality","tree.quality","terrain.quality","particle.quality","graphics.volumetric_clouds","effects.antialiasing","graphicssettings.anisotropicfiltering"}
                .All(k=>minimum[k]=="0") && minimum["effects.sharpen"]=="False","competitive strips cosmetic detail");
            Check(Enumerable.Range(0,3).All(i=>Profiles.Create(i,false,true).All(s=>s.Key!="graphics.advancedweather" && s.Key!="graphics.fov")),"other profiles keep their original rendering choices");
            Check(Enumerable.Range(0,4).All(i=>new[]{Profiles.Create(i,false,true),Profiles.Create(i,false,false),Profiles.Create(i,true,false)}
                .All(p=>p.Single(s=>s.Key=="graphics.renderscale").Value=="1" && p.All(s=>s.Key!="graphics.renderscalesampling"))),
                "every profile sets full render scale across native, Keep current and DLSS modes");
            var legacy=new Tuning(new Hardware(),144);
            legacy.Decode("effects.maxgibs|1|120");
            Check(legacy.CompetitiveCap==2 && legacy.CapMode==1,"old preferences retain the original limit outside Competitive");
            bool blocked=false;
            try {st.Apply(plan,null,()=>true);} catch(IOException) {blocked=true;}
            Check(blocked && orig.SequenceEqual(File.ReadAllBytes(fixture)),"running guard");
            int calls=0;blocked=false;
            try {st.Apply(plan,null,()=>++calls==2);} catch(IOException) {blocked=true;}
            Check(blocked && orig.SequenceEqual(File.ReadAllBytes(fixture)),"game startup race guard");
            var reviewed=st.Read();
            File.WriteAllText(fixture,sample.Replace("1750","1800"),new UTF8Encoding(true));
            blocked=false;try {st.Apply(plan,null,()=>false,reviewed);} catch(IOException) {blocked=true;}
            Check(blocked,"external edits detected");
            File.WriteAllBytes(fixture,orig);
            Check(st.Apply(plan,null,()=>false)==3,"skip absent keys");
            Check(File.ReadAllText(fixture)==sample.Replace("1750","1500").Replace("True","False").Replace("80","90"),"comments, spacing, mixed endings and other keys preserved");
            Check(st.Apply(plan,null,()=>false)==0,"idempotent save");
            string backup=st.Backups().First();
            Check(File.ReadAllBytes(backup).SequenceEqual(orig),"exact backup");
            st.Apply(null,backup,()=>false);
            Check(File.ReadAllBytes(fixture).SequenceEqual(orig),"restore including BOM");
            string detailed=sample+"graphics.volumetric_clouds \"3\"\ngraphics.renderscalesampling \"4\"\ngraphics.advancedweather \"True\"\ngraphics.renderscale \"0.5\"\nfps.limit \"144\"\n";
            File.WriteAllText(fixture,detailed);
            var settings=new Tuning(new Hardware(),144);
            settings.Items.Single(t=>t.Key=="graphics.volumetric_clouds").Enabled=true;
            var combined=Profiles.Create(3,false,true,settings.Plan(st.Read(),false,true));
            Check(combined.Count(x=>x.Key=="graphics.volumetric_clouds")==1,"cloud command and Competitive profile merge once");
            st.Apply(combined,null,()=>false);
            Check(st.Read().Get("graphics.renderscalesampling")=="4" && st.Read().Get("graphics.renderscale")=="1" && st.Read().Get("fps.limit")=="0","Competitive applies 100% scale and unlimited FPS without changing the sampling filter");
            st.Apply(null,st.Backups().First(),()=>false);
            Check(File.ReadAllText(fixture)==detailed,"restore original graphics, clouds and frame limit exactly");
            st.Apply(new List<Setting>{new Setting("Old sampling filter","graphics.renderscalesampling","0")},null,()=>false);
            st.Apply(null,st.Backups().First(),()=>false);
            Check(File.ReadAllText(fixture)==detailed,"legacy Competitive backups can still restore the sampling filter");
            string plugin=Path.Combine(root,@"RustClient_Data\Plugins\x86_64");
            Directory.CreateDirectory(plugin);
            var fake=new Hardware{Gpu="NVIDIA GeForce RTX 4070"};
            var dlss=new Config("graphics.dlss \"-1\"");
            Check(!fake.CanDlss(fixture,dlss),"DLL missing");
            File.WriteAllText(Path.Combine(plugin,"nvngx_dlss.dll"),"");
            Check(fake.CanDlss(fixture,dlss) && !fake.CanDlss(fixture,new Config("")),"RTX plus game check");
            fake.Gpu="AMD Radeon RX 7800 XT";
            Check(!fake.CanDlss(fixture,dlss),"non RTX fallback");
            Check(fake.Fsr(fixture,new Config("graphics.fsr \"1\"")).Contains("found"),"FSR setting check");
            string why;
            fake.Ram=32;fake.Threads=12;fake.Vram=16;
            Check(fake.Suggest(3840*2160,out why)==2 && fake.Suggest(1920*1080,out why)==1,"pixel count affects scan");
            fake.Ram=8;
            Check(fake.Suggest(1920*1080,out why)==0,"memory pressure affects scan");
            fake.Ram=32;fake.Gpu="NVIDIA GeForce RTX 4070";
            Check(fake.Suggest(2560*1440,out why)==1,"RTX recommendation");
            for(int i=0;i<4;i++) {
                var changes=Profiles.Create(i,true,false);
                Check(changes.Single(s=>s.Key=="graphics.dlss").Value=="2","quality upscaling for "+Profiles.Names[i]);
                if(real.Length>0) {
                    File.Copy(real,fixture,true);
                    var before=st.Read();
                    if(i==0) {
                        var testTuning=new Tuning(new Hardware{Gpu="AMD Radeon RX 7800 XT",Ram=32,PhysicalMB=31912},240);
                        using(var scripts=new TrialFiles(st,before,false,true,testTuning)) {
                            var all=Enumerable.Range(0,4).Select(k=>File.ReadAllText(Path.Combine(Path.GetDirectoryName(fixture),scripts.Start(k)))).ToArray();
                            Check(all.Distinct().Count()==4 && all.All(s=>s.EndsWith("fps.startlogging\r\n") && s.Contains("effects.maxgibs") && s.Contains("graphicssettings.shadowqualitypreset")),"four distinct timed scripts from an installed config copy");
                        }
                    }
                    var missing=changes.Where(s=>!before.Has(s.Key)).ToArray();
                    Console.WriteLine("Not exposed in local config: "+string.Join(", ",missing.Select(s=>s.Key)));
                    st.Apply(changes,null,()=>false);
                    var after=st.Read();
                    Check(changes.All(s=>!before.Has(s.Key) || after.Get(s.Key)==s.Value) && before.Keys.Except(changes.Select(s=>s.Key)).All(k=>before.Get(k)==after.Get(k)),"local config copy "+Profiles.Names[i]);
                }
            }
            if(NewEngine.Installed(real)) {
                foreach(bool low in new[]{true,false}) {
                    File.Copy(real,fixture,true);
                    byte[] copy=File.ReadAllBytes(fixture);
                    var before=st.Read();
                    var enginePlan=NewEngine.Plan(low,low?0:NewEngine.MonitorCap(Display.Scan().Hz));
                    string startup=NewEngine.Startup(before,enginePlan);
                    int count=st.Apply(enginePlan,null,()=>false,before);
                    var after=st.Read();
                    Console.WriteLine("Ferrite config copy, {0} changes, startup {1}",count,startup);
                    Check(enginePlan.All(s=>!before.Has(s.Key) || after.Get(s.Key)==s.Value) &&
                        before.Keys.SequenceEqual(after.Keys) && SteamConfig.MissingStartup(startup,startup)=="",
                        "Ferrite installed config copy and launch profile agree for "+(low?"Competitive":"Balanced"));
                    if(count>0) st.Apply(null,st.Backups().First(),()=>false);
                    Check(File.ReadAllBytes(fixture).SequenceEqual(copy),"Ferrite installed config copy restores byte for byte");
                }
            }
            File.WriteAllText(fixture,sample);
            File.WriteAllLines(Path.Combine(root,"preferences.txt"),new[]{fixture,"2","0","1440","1080","0"});
            new Optimizer(root,()=>false,p=>Arguments=p.Arguments).CheckNewEngine(fixture,sampleUpdate);
            var profileUi=new Optimizer(root,()=>false);
            profileUi.CheckDiagnosticsPage(fixture);
            profileUi.CheckProfiles(fixture);
            File.WriteAllLines(Path.Combine(root,"preferences.txt"),new[]{fixture,"2","0","1440","1080","0"});
            var ui=new Optimizer(root,()=>FakeRunning,p=>Arguments=p.Arguments);
            ui.Exercise(fixture);
            foreach(var path in st.Backups()) {File.Delete(path);File.Delete(path+".keys");}
            var keyBackups=Path.Combine(root,"Key backups");
            if(Directory.Exists(keyBackups)) foreach(var path in Directory.GetFiles(keyBackups,"*.bak",SearchOption.AllDirectories)) File.Delete(path);
            File.Delete(fixture);
            File.Delete(Path.Combine(plugin,"nvngx_dlss.dll"));
            File.Delete(Path.Combine(root,"preferences.txt"));
            foreach(var dir in Directory.GetDirectories(root,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length))
                Directory.Delete(dir);
            Directory.Delete(root);
            Console.WriteLine(checks+" passed.");
            return 0;
        } catch(Exception e) {Console.WriteLine(e);return 1;}
    }
}
}
