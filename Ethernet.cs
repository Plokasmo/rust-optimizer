using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace RustV3 {
internal sealed partial class EthernetTuning {
    internal const int Interrupts=1,Energy=2;
    readonly string file;
    readonly Func<Guid,int,int,int> run;
    public EthernetTuning(string home,Func<Guid,int,int,int> command=null) {
        file=Path.Combine(home,"ethernet.undo");
        run=command??RunWindows;
    }
    public bool Pending {get{return File.Exists(file);}}
    internal sealed class Change {
        public readonly Guid Id;
        public readonly int Mask,Original;
        public Change(Guid id,int mask):this(id,mask,mask) {}
        public Change(Guid id,int mask,int original) {
            if(id==Guid.Empty || mask<1 || mask>3 || (original&mask)!=original) throw new InvalidDataException("Invalid Ethernet selection.");
            Id=id;Mask=mask;Original=original;
        }
        public string Description {
            get {
                var card=NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n=>string.Equals(n.Id.Trim('{','}'),Id.ToString(),StringComparison.OrdinalIgnoreCase));
                return (card==null?"Ethernet "+Id:card.Description)+
                    ((Mask&Interrupts)!=0?"\nInterrupt Moderation → "+((Original&Interrupts)!=0?"On":"Off"):"")+
                    ((Mask&Energy)!=0?"\nEnergy Efficient Ethernet → "+((Original&Energy)!=0?"On":"Off"):"");
            }
        }
    }
    static Process StartHelper(Guid id,int mask,int target,Guid session) {
#if STORE
        throw new NotSupportedException("The Store edition only measures connectivity.");
#else
        if(id==Guid.Empty || mask<0 || mask>3 || target< -1 || target>3) throw new ArgumentException("Invalid adapter or selection.");
        string script=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Ethernet.ps1");
        // The helper is an inspectable, fixed file. Keep a read lock from verification
        // through process exit. Never override Windows script or execution policies.
        var info=new ProcessStartInfo {
            FileName=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            WorkingDirectory=Environment.SystemDirectory,UseShellExecute=true,
            Arguments="-NoLogo -NoProfile -NonInteractive -File \""+script+"\" -AdapterId "+id.ToString("D")+
                " -Selection "+mask+" -Target "+(target<0?4:target)+" -SessionId "+session.ToString("D")
        };
        if(mask!=0) info.Verb="runas";
        if(!File.Exists(script)) throw new IOException("Ethernet.ps1 is missing. Reinstall RUST OPTIMIZER to use Ethernet tuning.");
        var source=File.OpenRead(script);
        try {
            if(Integrity.Hash(source)!=Release.HelperHash) throw new IOException("The Ethernet helper does not match this build. Reinstall before using Ethernet tuning.");
            Activity.Log(mask==0?"Inspect Ethernet":"Request Ethernet approval mask="+mask);
            var process=Process.Start(info);
            if(process==null) throw new IOException("Windows could not start the Ethernet settings helper.");
            process.Exited+=(s,e)=>source.Dispose();
            process.EnableRaisingEvents=true;
            return process;
        } catch {source.Dispose();throw;}
#endif
    }
    static int RunWindows(Guid id,int mask,int target) {
        using(var process=StartHelper(id,mask,target,Guid.Empty)) {
            if(mask==0 && !process.WaitForExit(30000)) throw new IOException("The adapter check timed out. No changes were made.");
            process.WaitForExit();
            return process.ExitCode;
        }
    }
    static IOException Failure(int code) {
        switch(code) {
            case 1:return new IOException("Windows could not run Ethernet.ps1. Check your organization’s PowerShell policy. The other tools are still available.");
            case 10:return new IOException("Physical Ethernet adapter unavailable. Reconnect it and try again.");
            case 11:return new IOException("Driver settings changed or are unsupported. Review the adapter again.");
            case 12:return new IOException("Close Rust before changing the Ethernet adapter.");
            case 14:return new IOException("The driver could not finish the change. Check the Ethernet connection and use Restore Ethernet. A Windows restart may be needed.");
            default:return new IOException("Windows could not access the Ethernet driver. Check NetAdapter support and permissions.");
        }
    }
    public int Probe(Guid id) {int supported;return Probe(id,out supported);}
    public int Probe(Guid id,out int supported) {
        int result=run(id,0,0);
        if(result<100 || result>115) throw Failure(result);
        supported=(result-100)>>2;
        int enabled=(result-100)&3;
        if((enabled&supported)!=enabled) throw Failure(11);
        return enabled;
    }
    public Change Read() {
        Guid id;int mask;
        var lines=File.ReadAllLines(file);
        if((lines.Length!=2 && lines.Length!=3) || !Guid.TryParseExact(lines[0],"D",out id) || !int.TryParse(lines[1],out mask))
            throw new InvalidDataException("Ethernet backup is unreadable. Check the adapter’s advanced properties in Windows.");
        return new Change(id,mask,lines.Length==2?mask:int.Parse(lines[2]));
    }
    void SaveBackup(Change change,bool replace) {
        if(change==null) {File.Delete(file);return;}
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(stream)) {
                writer.WriteLine(change.Id.ToString("D"));
                writer.WriteLine(change.Mask);
                writer.WriteLine(change.Original);
                writer.Flush();stream.Flush(true);
            }
            if(replace) File.Replace(tmp,file,null);
            else File.Move(tmp,file);
        } finally {if(File.Exists(tmp)) File.Delete(tmp);}
    }
    public void Commit(Change change,bool undo) {
        if(!undo) SaveBackup(change,false);
        var backup=Read();
        if(backup.Id!=change.Id || backup.Mask!=change.Mask || backup.Original!=change.Original) throw new IOException("The Ethernet backup changed. Review it again.");
        int code;
        try {code=run(change.Id,change.Mask,undo?change.Original:-1);}
        catch(Win32Exception ex) {
            if(ex.NativeErrorCode==1223) {
                if(!undo) File.Delete(file);
                throw new OperationCanceledException("Windows approval canceled. Ethernet settings were left alone.");
            }
            throw;
        }
        if(code!=0) {
            if(!undo && code>=10 && code<=13) File.Delete(file);
            throw Failure(code);
        }
        if(undo) File.Delete(file);
        Activity.Log(undo?"Restored Ethernet":"Applied Ethernet settings");
    }
}

internal partial class Optimizer {
    EthernetTuning ethernet;
    Button tuneEthernet,autoNetwork;
    Guid ethernetId;
    string ethernetName;
    const string ReconnectWarning="This affects all users and apps. Windows will ask for administrator approval and restart this adapter. Calls, downloads and remote sessions may disconnect. Finish them first.";
    void UpdateEthernet() {
        if(Release.Store) {
            autoNetwork.IsEnabled=!checkingLink && !savingPc;
            return;
        }
        bool undo=ethernet.Pending;
        tuneEthernet.Content=undo?"Restore Ethernet":"Tune Ethernet";
        tuneEthernet.IsEnabled=!savingPc && !active && !queued && !checkingLink && (undo || ethernetId!=Guid.Empty);
        tuneEthernet.ToolTip=active || queued?"Close Rust and finish queued changes first.":undo?"Restore the saved adapter preferences.":
            ethernetId==Guid.Empty?"Connect using Ethernet to check driver options.":"Review latency settings for "+ethernetName;
        ToolTipService.SetShowOnDisabled(tuneEthernet,true);
        autoNetwork.IsEnabled=tuneEthernet.IsEnabled && ethernetId!=Guid.Empty;
        autoNetwork.ToolTip=autoNetwork.IsEnabled?"Compare every supported combination on "+ethernetName+" using the selected IP.":"Connect Ethernet, close Rust and finish any pending tests or changes.";
        ToolTipService.SetShowOnDisabled(autoNetwork,true);
    }
    async void TestEthernet() {
        if(savingPc || comparing || queued || checkingLink || running() || ethernetId==Guid.Empty) return;
        var target=ServerTarget.Parse(serverIp.Text);
        if(target==null) {
            Alert("Select a Rust server or enter a single IPv4 address, optionally followed by a port from 1 to 65535. For example, 192.0.2.10:28015.");
            serverIp.Focus();serverIp.SelectAll();return;
        }
        var id=ethernetId;
        try {
            savingPc=true;
            ((UIElement)win.Content).IsEnabled=false;
            Flash("Checking which Ethernet settings your driver supports…");
            var test=await Task.Run(()=>{
                int supported;
                int current=ethernet.Probe(id,out supported);
                var plan=new LinkBenchmark(id,supported,current,target);
                ethernet.FirstState(plan,ethernet.Pending?ethernet.Read():null);
                return plan;
            });
            message="";
            if(running()) return;
            string options=test.Supported==3?"Interrupt Moderation and Energy Efficient Ethernet (EEE)":
                test.Supported==1?"Interrupt Moderation":"Energy Efficient Ethernet (EEE)";
            string info=ethernetName+"\nTarget IP    "+target.Label+"\n\nTest "+test.Rows.Length+" combinations of "+options+" and apply the best automatically. Allow a few minutes.\n\n"+
                "Each combination sends 50 ICMP pings to "+target.Address+", plus connection checks. The game port is ignored. In-game latency can differ. If ping is blocked, the test stops.\n\n"+
                "The adapter will disconnect several times for all users. Finish calls and transfers first. Do not run over remote desktop. Changes can raise CPU or power use.\n\n"+
                "Windows will request admin approval. Keep Rust closed. Stop restores the starting settings. Restore Ethernet returns to your original preferences.\n\nStart the automatic test?";
            if(!confirmChange("Test Ethernet and apply the winner?",info)) return;
            serverIp.Text=lastServer=target.Endpoint;
            Save();
            ShowNetworkTest(test);
        } catch(Exception e) {Activity.Error("Ethernet benchmark",e);message="";Alert(e.Message);}
        finally {
            ((UIElement)win.Content).IsEnabled=true;
            savingPc=false;RefreshHealth(true);State();
        }
    }
    void NetworkRows(StackPanel scores,LinkBenchmark test,LinkScore best) {
        scores.Children.Clear();
        foreach(var row in test.Rows) {
            scores.Children.Add(Rule());
            var title=Label(test.Label(row.Bits)+(row.Bits==test.Initial?"   ·   Start":"")+(row==best?"   ✓   Active":""),15,true);
            if(row==best) title.Foreground=ColorOf("8BDBB9");
            scores.Children.Add(title);
            scores.Children.Add(Label(row.Sent==0?"Waiting for samples…":row.Metrics,14));
        }
    }
    void ShowNetworkTest(LinkBenchmark test) {
        StackPanel list;
        var d=Dialog("Ethernet benchmark",ethernetName+"\n"+test.Target.Label+"    /    2 passes of 25 pings per combination",out list);
        d.Height=Math.Min(620,SystemParameters.WorkArea.Height-20);
        var stop=(Button)((DockPanel)d.Content).Children[2];
        stop.Content="Stop & restore";
        var status=Label("Preparing the link…",17,true);
        list.Children.Add(status);
        var scores=new StackPanel();
        NetworkRows(scores,test,null);
        list.Children.Add(scores);
        list.Children.Add(Rule());
        list.Children.Add(Label("Lowest packet loss wins. At equal loss, lower average ping plus twice the jitter wins. Improvements under 1 ms keep the starting settings. EEE means Energy Efficient Ethernet."));
        bool busy=true;
        using(var cancel=new CancellationTokenSource()) {
            d.Closing+=(s,e)=>{
                if(!busy) return;
                e.Cancel=true;cancel.Cancel();stop.IsEnabled=false;
                status.Text="Stopping safely. Please wait for Ethernet to recover…";
            };
            d.Loaded+=async (s,e)=>{
                try {
                    Action<string> update=text=>d.Dispatcher.Invoke(new Action(()=>{
                        if(!cancel.IsCancellationRequested) status.Text=text;
                        NetworkRows(scores,test,null);
                    }));
                    var best=await Task.Run(()=>ethernet.Benchmark(test,update,cancel.Token));
                    Activity.Log("Ethernet test completed mask="+best.Bits);
                    status.Text=best.Bits==test.Initial?"Starting settings kept":"Best combination applied";
                    status.Foreground=ColorOf("8BDBB9");
                    NetworkRows(scores,test,best);
                    serverNote.Text=test.Target.Label+"  ·  "+test.Label(best.Bits)+"\n"+best.Metrics;
                } catch(Exception ex) {
                    Activity.Error("Ethernet test",ex);
                    status.Text=ex.Message;
                    status.Foreground=ColorOf("FFBF77");
                } finally {
                    busy=false;stop.IsEnabled=true;stop.Content="Close";stop.Focus();
                }
            };
            d.ShowDialog();
        }
    }
    int ReviewEthernet(int available,string name) {
        StackPanel list;
        var d=Dialog("Tune Ethernet",name+"\n"+ReconnectWarning,out list,"Apply & reconnect");
        d.Height=Math.Min(495,SystemParameters.WorkArea.Height-20);
        var irq=new CheckBox{Content="Disable interrupt moderation",IsChecked=true,Foreground=win.Foreground,FontWeight=FontWeights.SemiBold};
        var eee=new CheckBox{Content="Disable Energy Efficient Ethernet",IsChecked=true,Foreground=win.Foreground,FontWeight=FontWeights.SemiBold};
        if((available&EthernetTuning.Interrupts)!=0) {
            list.Children.Add(irq);
            list.Children.Add(Label("Packets can reach the CPU sooner. More interrupts may increase CPU load and hurt frame times.",14));
            list.Children.Add(Rule());
        }
        if((available&EthernetTuning.Energy)!=0) {
            list.Children.Add(eee);
            list.Children.Add(Label("Keeps the link awake between bursts of traffic. Can increase power consumption.",14));
            list.Children.Add(Rule());
        }
        list.Children.Add(Label("Only enabled, supported settings appear. Lower server ping is not guaranteed. Compare the same server before and after, then use Restore Ethernet if performance gets worse."));
        if(d.ShowDialog()!=true) return 0;
        return available & ((irq.IsChecked==true?EthernetTuning.Interrupts:0) | (eee.IsChecked==true?EthernetTuning.Energy:0));
    }
    async void TuneEthernet() {
        if(savingPc || comparing || queued || checkingLink || running()) return;
        var id=ethernetId;
        bool undo=ethernet.Pending;
        if(!undo && id==Guid.Empty) return;
        try {
            savingPc=true;
            ((UIElement)win.Content).IsEnabled=false;
            EthernetTuning.Change change;
            if(undo) {
                change=ethernet.Read();
                if(!confirmChange("Restore Ethernet and reconnect?",change.Description+"\n\n"+ReconnectWarning)) return;
            } else {
                Flash("Checking Ethernet driver options…");
                int available=await Task.Run(()=>ethernet.Probe(id));
                if(available==0) {Flash("Neither option is enabled and supported. No Ethernet changes needed.");return;}
                int mask=ReviewEthernet(available,ethernetName);
                if(mask==0) {message="";return;}
                change=new EthernetTuning.Change(id,mask);
            }
            if(running()) throw new IOException("Close Rust before changing Ethernet.");
            Flash("Waiting for Windows approval and Ethernet reconnection…");
            await Task.Run(()=>ethernet.Commit(change,undo));
            networkResult.Text="Wait for the connection to return, then test the link again.";
            Flash(undo?"Ethernet preferences restored.":"Ethernet settings saved. Check your in-game latency and frame times.");
        } catch(OperationCanceledException e) {Flash(e.Message);}
        catch(Exception e) {Activity.Error("Ethernet change",e);message="";Alert(e.Message);}
        finally {
            ((UIElement)win.Content).IsEnabled=true;
            savingPc=false;UpdateEthernet();State();
        }
    }
}
}
