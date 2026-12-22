using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace RustV3 {
internal partial class Optimizer {
    bool comparing,manualBench,repeatPass,useWinner=true;
    int sampleSeconds=30,testingIndex=-1;
    Comparison report,present;
    CancellationTokenSource stopTest;
    string statusText="",rescueLine="";
    Button autoTab,logTab,runTest,repeat,applyWinner,exportScores,rescue;
    readonly Button[] timeButtons=new Button[3];
    StackPanel autoPanel,singlePanel,rows;
    TextBlock comparisonTitle,comparisonNote,testStatus,estimate,testTip,resultsHeader;
    string ReportFile {get{return Path.Combine(home,"comparison.txt");}}
    const string PresetVersion="timed-v4|";
    static readonly string[] TimedKeys=Profiles.Managed().Select(s=>s.Key).Where(k=>k!="fps.limit").ToArray();
    static readonly HashSet<string> CommonGraphics=new HashSet<string>(Profiles.Create(0,false,false).Select(s=>s.Key));
    string HardwareId {get{return hw.Gpu+"|"+hw.Vram+"|"+hw.Cpu+"|"+hw.Ram;}}
    string SettingsId {
        get {
            // All timed passes are uncapped. The first three inherit FOV and other
            // Competitive-only keys, so a change to those saved values matters.
            var live=tuning.Plan(cfg,true).ToDictionary(s=>s.Key,s=>s.Value);
            var values=TimedKeys.Select(key=>{
                if(!cfg.Has(key)) return "-";
                if(CommonGraphics.Contains(key)) return "*";
                if(upscale!=2 && (key=="graphics.dlss" || key=="graphics.dlaa")) return "*";
                string value;
                return live.TryGetValue(key,out value)?"set="+value:cfg.Get(key);
            });
            return PresetVersion+configPath.ToLowerInvariant()+"|"+(upscale==2?"keep":Dlss?"dlss":"native")+"|"+string.Join(",",values);
        }
    }
    StackPanel BuildComparison(StackPanel parent) {
        report=Comparison.Read(ReportFile);present=report;
        autoTab=ActionButton("Auto test",()=>BenchMode(false));
        logTab=ActionButton("Frame log",()=>BenchMode(true));
        comparisonTitle=Label("Compare all four profiles",20,true);
        parent.Children.Add(Pair(comparisonTitle,Strip(autoTab,logTab),12));
        autoPanel=new StackPanel();
        singlePanel=new StackPanel{Visibility=Visibility.Collapsed};
        parent.Children.Add(autoPanel);parent.Children.Add(singlePanel);
        var columns=Columns(autoPanel,1.52,1);
        var main=new StackPanel{Margin=new Thickness(0,6,16,0)};columns.Children.Add(main);
        exportScores=ActionButton("Export CSV",ExportReport,"Flat");
        resultsHeader=Label("",18,true);
        main.Children.Add(Pair(resultsHeader,exportScores,5));
        rows=new StackPanel();main.Children.Add(rows);
        comparisonNote=Label("");comparisonNote.Margin=new Thickness(0,11,0,0);main.Children.Add(comparisonNote);
        var options=Card(columns,2);
        options.Children.Add(Label("Sample per profile",17,true));
        var durations=new UniformGrid{Rows=1,Margin=new Thickness(-3,9,-3,9)};
        foreach(int s in new[]{15,30,60}) {
            int seconds=s;
            var button=ActionButton(seconds+" s",()=>{sampleSeconds=seconds;UpdateTestButtons();});
            button.Margin=new Thickness(3,0,3,0);timeButtons[durations.Children.Count]=button;durations.Children.Add(button);
        }
        options.Children.Add(durations);
        repeat=ActionButton("Toggle repeat",()=>{repeatPass=!repeatPass;UpdateTestButtons();});
        applyWinner=ActionButton("Toggle apply winner",()=>{useWinner=!useWinner;UpdateTestButtons();});
        repeat.MinWidth=61;applyWinner.MinWidth=61;
        options.Children.Add(Pair(Label("Repeat in reverse order",14,true),repeat,7));
        options.Children.Add(Pair(Label("Use winner in Rust",14,true),applyWinner,8));
        estimate=Label("");options.Children.Add(estimate);
        runTest=ActionButton("Start or stop benchmark",StartOrStop,"Primary");runTest.Margin=new Thickness(0,11,0,9);
        options.Children.Add(runTest);
        testTip=Label("");options.Children.Add(testTip);
        var bottom=Card(autoPanel);
        ((Border)bottom.Parent).Margin=new Thickness(0,13,0,0);
        ((Border)bottom.Parent).Padding=new Thickness(17,12,17,12);
        testStatus=Label("",13,true);
        rescue=ActionButton("Copy recovery command",()=>{
            Clipboard.SetText(rescueLine);Flash("In Rust, open an empty F1 console and paste the recovery command. Or close Rust and use Backups.");
        });
        bottom.Children.Add(Pair(testStatus,rescue));
        Highlight(autoTab,true);Highlight(logTab,false);
        DrawTable();UpdateTestButtons();
        return singlePanel;
    }
    void BenchMode(bool manual) {
        if(comparing) return;
        manualBench=manual;
        comparisonTitle.Text=manual?"Frame-time analysis":"Compare all four profiles";
        Highlight(autoTab,!manual);Highlight(logTab,manual);
        autoPanel.Visibility=manual?Visibility.Collapsed:Visibility.Visible;
        singlePanel.Visibility=manual?Visibility.Visible:Visibility.Collapsed;
        if(manual) DiscoverLogs();
        State();
    }
    void ExportReport() {
        if(present==null || !present.Complete) return;
        var choose=new SaveFileDialog{Title="Export profile results",FileName="Rust "+present.When.ToString("yyyy-MM-dd HH-mm")+".csv",Filter="CSV files|*.csv"};
        if(choose.ShowDialog(win)==true) File.WriteAllText(choose.FileName,present.Csv());
    }
    void UpdateTestButtons() {
        if(runTest==null) return;
        autoTab.IsEnabled=logTab.IsEnabled=!comparing;
        for(int i=0;i<timeButtons.Length;i++) {
            timeButtons[i].IsEnabled=!comparing;
            Highlight(timeButtons[i],sampleSeconds==new[]{15,30,60}[i]);
        }
        repeat.IsEnabled=applyWinner.IsEnabled=!comparing;
        repeat.Content=repeatPass?"On":"Off";applyWinner.Content=useWinner?"On":"Off";
        Highlight(repeat,repeatPass);Highlight(applyWinner,useWinner);
        int minutes=(int)Math.Ceiling((sampleSeconds+25)*(repeatPass?8:4)/60.0);
        estimate.Text="About "+minutes+" min with warm-up. "+(useWinner?"Uses the winner live and selects it in the app.":"Selects the winner in the app and restores saved graphics in Rust.");
        runTest.Content=comparing?"Stop test":active?"Test all 4 profiles":"Launch Rust";
        runTest.IsEnabled=comparing || (!queued && store!=null && CapValid && (active || B("Launch").IsEnabled));
        testTip.Text=store==null?"Select Rust’s client.cfg under the app title.":queued?"Finish or cancel the queued change first.":!CapValid?"Fix your FPS cap under Auto commands.":active?"Close menus, chat and F1 first. Alt+Tab stops the test.":"Load a scene in Rust, then return here to start the test.";
        exportScores.IsEnabled=!comparing && present!=null && present.Complete;
        rescue.Visibility=String.IsNullOrEmpty(rescueLine)?Visibility.Collapsed:Visibility.Visible;
        testStatus.Text=statusText!=""?statusText:"The test saves a backup, uses F1 and temporarily replaces clipboard text. FPS runs uncapped at the current game resolution. Only use scenes where automation is allowed.";
        testStatus.Foreground=rescueLine.Length>0?ColorOf("FFC07B"):comparing?Red:Brushes.White;
    }
    void DrawTable() {
        rows.Children.Clear();
        bool done=present!=null && present.Complete;
        resultsHeader.Text=present==null?"No benchmark recorded":done?"Profile results":comparing?"Recording profiles":"Incomplete test";
        if(done && !present.SettingsId.StartsWith(PresetVersion)) resultsHeader.Text="Previous presets · Retest for current results";
        exportScores.Visibility=done?Visibility.Visible:Visibility.Collapsed;
        if(present==null) {
            rows.Children.Add(Label("Run the first test to see average FPS and 1% lows for each profile.",14));
            rows.Children.Add(Rule());
            rows.Children.Add(Label("Choose a repeatable scene",15,true));
            rows.Children.Add(Label("Face a busy base or treeline. A menu won’t reflect gameplay.",14));
            rows.Children.Add(Rule());
            rows.Children.Add(Label("Keep the view still",15,true));
            rows.Children.Add(Label("Once Rust comes back into focus, let the test finish without moving the mouse or pressing any keys.",14));
            rows.Children.Add(Rule());
            comparisonNote.Text="The score gives 60% weight to 1% lows and 40% to average FPS. All four profiles must finish to pick a winner.";
            return;
        }
        double max=present.Ranked.First().Points;
        AddScoreRow(null,false,0);
        var values=done?present.Ranked:present.Rows.AsEnumerable();
        foreach(var value in values) AddScoreRow(value,done && value.Index==present.Winner,max);
        if(done) {
            var top=present.Ranked.First();
            comparisonNote.Text=present.When.ToString("dd MMM  HH:mm")+"   ·   "+present.Width+" × "+present.Height+"   ·   "+present.Passes+" × "+present.Seconds+" s each\n"+
                Profiles.Names[top.Index]+" leads. "+(present.CloseRace?"Less than 3% apart. Try two passes.":"Score weights 1% lows at 60% and average FPS at 40%.");
        } else comparisonNote.Text="Higher is better. The score weights 1% lows at 60% and average FPS at 40%. Only complete comparisons pick a winner.";
    }
    void AddScoreRow(Score score,bool winner,double max) {
        bool heading=score==null;
        var grid=new Grid{Height=heading?28:43};
        foreach(double w in new[]{1.85,1.0,1.0,.76}) grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)});
        bool sampled=!heading && score.Runs>0;
        bool currentRow=!heading && score.Index==testingIndex;
        var values=heading?new[]{"PROFILE","AVG FPS","1% LOW","SCORE"}:
            new[]{Profiles.Names[score.Index]+(winner?"  ✓":currentRow?"  •":""),sampled?score.Average.ToString("0.0"):"—",sampled?score.Low.ToString("0.0"):"—",sampled?score.Points.ToString("0.0"):"—"};
        for(int i=0;i<4;i++) {
            var item=Label(values[i],heading?12:15,!heading);
            if(!heading && i>0) item.FontFamily=new FontFamily("Consolas");
            if(i!=0) item.HorizontalAlignment=HorizontalAlignment.Right;
            if(winner || currentRow) item.Foreground=Red;
            Grid.SetColumn(item,i);grid.Children.Add(item);
        }
        rows.Children.Add(grid);
        if(heading) return;
        var line=new Border{Height=4,Background=ColorOf("3A3A41"),CornerRadius=new CornerRadius(2)};
        line.Child=new Border{Background=winner || currentRow?Red:ColorOf("92939B"),RenderTransform=new ScaleTransform(sampled && max>0?score.Points/max:0,1)};
        rows.Children.Add(line);
    }
    void Progress(int index,string message) {
        if(index!=testingIndex) {testingIndex=index;DrawTable();}
        statusText=message;testStatus.Text=message;
    }
    void LockComparison(bool busy) {
        comparing=busy;
        foreach(var b in nav) b.IsEnabled=!busy;
        UpdateTestButtons();State();
    }
    async void StartOrStop() {
        if(comparing) {stopTest.Cancel();return;}
        if(queued || store==null || !CapValid) return;
        if(!running()) {Guard(()=>Launch(false),"Launch");return;}
        TrialFiles files=null;
        RustConsole client=null;
        bool completed=false;
        rescueLine="";statusText="Preparing Rust…";
        stopTest=new CancellationTokenSource();
        LockComparison(true);
        Exception failure=null;
        try {
        try {
            cfg=store.Read();
            DetectUpscaling();
            client=new RustConsole(store.FilePath,stopTest.Token);
            files=new TrialFiles(store,cfg,Dlss,upscale!=2 && !Dlss,tuning);
            await client.Focus();
            present=new Comparison(sampleSeconds,repeatPass?2:1,client.Width,client.Height,HardwareId,SettingsId);
            DrawTable();
            await ComparisonRunner.Run(present,files,client,Diagnostics,useWinner,Progress);
            completed=true;
            report=present;
            custom=null;priorSettings=null;profile=report.Winner;
            Activity.Log("Benchmark winner "+Profiles.Names[profile]+" applied live="+useWinner);
            statusText=Profiles.Names[profile]+" selected. "+(useWinner?"Winner sent to Rust.":"Saved graphics sent back to Rust.")+" Use Apply game settings after exit for a persistent profile.";
            Save();
            File.WriteAllLines(ReportFile,report.Serialize());
            System.Media.SystemSounds.Asterisk.Play();
        } catch(Exception e) {Activity.Error("Benchmark",e);failure=e;}
        if(failure!=null) {
            statusText="Stopped. "+failure.Message;
            if(!(failure is OperationCanceledException) && files!=null && files.KeepRescue && client!=null && client.Focused && !client.InConsole) {
                try {
                    await client.Command(files.Command(files.Rescue));
                    files.KeepRescue=false;
                    statusText+=" Recovery sent to Rust.";
                } catch(Exception recovery) {Activity.Error("Benchmark recovery",recovery);}
            }
            if(files!=null && files.KeepRescue) {
                try {rescueLine=files.Command(files.Rescue);} catch(Exception rescueError) {Activity.Error("Benchmark rescue script",rescueError);rescueLine="";}
                statusText+=" "+(rescueLine.Length>0?"Run recovery in F1 to stop logging and restore, or use Backups after exit.":"Close Rust and restore the pre-test backup.");
            }
            if(completed)
                statusText="Results are on screen. Could not save the comparison. "+failure.Message;
        }
        } finally {
            if(client!=null) client.Dispose();
            if(files!=null) files.Dispose();
            stopTest.Dispose();stopTest=null;
            active=running();testingIndex=-1;
            LockComparison(false);
            DrawTable();Refresh();
            if(client!=null && client.Focused) win.Activate();
        }
    }
}
}
