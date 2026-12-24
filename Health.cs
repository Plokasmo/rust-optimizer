using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace RustV3 {
internal class PowerSession {
    public static readonly Guid High=new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    [DllImport("powrprof.dll")] static extern int PowerGetActiveScheme(IntPtr key,out IntPtr guid);
    [DllImport("powrprof.dll")] static extern int PowerSetActiveScheme(IntPtr key,ref Guid guid);
    [DllImport("powrprof.dll")] static extern int PowerEnumerate(IntPtr root,IntPtr scheme,IntPtr sub,int access,uint index,out Guid result,ref uint size);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
    static Guid Current() {
        IntPtr p;
        int code=PowerGetActiveScheme(IntPtr.Zero,out p);
        if(code!=0) throw new Win32Exception(code);
        try {return (Guid)Marshal.PtrToStructure(p,typeof(Guid));} finally {LocalFree(p);}
    }
    static void Set(Guid id) {
        int code=PowerSetActiveScheme(IntPtr.Zero,ref id);
        if(code!=0) throw new Win32Exception(code);
        if(Current()!=id) throw new IOException("Windows did not activate this power plan.");
    }
    internal static bool Supported() {
        for(uint i=0;i<256;i++) {
            Guid g; uint size=16;
            if(PowerEnumerate(IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,16,i,out g,ref size)!=0) break;
            if(g==High) return true;
        }
        return false;
    }
    public string Name() {
        try {
            var id=read();
            if(id==High) return "High performance";
            if(id==new Guid("381b4222-f694-41f0-9685-ff5bb260df2e")) return "Balanced";
            if(id==new Guid("a1841308-3541-4fab-bc81-f71556f20b4a")) return "Power saver";
            return "Custom plan";
        } catch {return "Unknown plan";}
    }
    readonly string file;
    readonly Func<Guid> read;
    readonly Action<Guid> write;
    public PowerSession(string root,Func<Guid> reader=null,Action<Guid> writer=null) {
        file=Path.Combine(root,"power-restore.txt");read=reader??Current;write=writer??Set;
    }
    public bool Pending {get{return File.Exists(file);}}
    public void Begin() {
        if(Pending) return;
        var before=read();
        if(before==High) return;
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file,before.ToString());
        try {write(High);} catch {End();throw;}
    }
    public void End() {
        if(!Pending) return;
        var saved=Guid.Parse(File.ReadAllText(file));
        if(read()==High) write(saved); // a manual switch takes precedence
        File.Delete(file);
    }
}

internal class HealthMonitor {
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In,Out] ulong[] data);
    [DllImport("pdh.dll")] static extern uint PdhOpenQueryW(IntPtr source,IntPtr user,out IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr query,string path,IntPtr user,out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterArrayW(IntPtr counter,uint format,ref uint bytes,out uint count,IntPtr items);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
    IntPtr query,counter;
    long totalLast,idleLast;
    bool started;
    public void Stop() {
        if(query!=IntPtr.Zero) PdhCloseQuery(query);
        started=false;query=counter=IntPtr.Zero;totalLast=0;
    }
    public double Cpu() {
        long idle,kernel,user;
        if(!GetSystemTimes(out idle,out kernel,out user)) return -1;
        long total=kernel+user;
        double percent=totalLast==0 || total<=totalLast?-1:100.0*(1-(double)(idle-idleLast)/(total-totalLast));
        idleLast=idle; totalLast=total;
        return percent;
    }
    // Windows reports one instance per process and engine. Sum across processes per 3D engine.
    public double Gpu() {
        try {
            if(!started) {
                started=true;
                if(PdhOpenQueryW(IntPtr.Zero,IntPtr.Zero,out query)!=0) return -1;
                if(PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out counter)!=0) return -1;
            }
            if(counter==IntPtr.Zero || PdhCollectQueryData(query)!=0) return -1;
            uint size=0,count;
            PdhGetFormattedCounterArrayW(counter,512,ref size,out count,IntPtr.Zero);
            if(size==0 || size>16777216) return -1;
            var buffer=Marshal.AllocHGlobal((int)size);
            try {
                if(PdhGetFormattedCounterArrayW(counter,512,ref size,out count,buffer)!=0 || 24L*count>size) return -1;
                var sums=new Dictionary<string,double>();
                for(int i=0;i<count;i++) {
                    var item=IntPtr.Add(buffer,24*i);
                    int status=Marshal.ReadInt32(item,8);
                    if(status!=0 && status!=1) continue;
                    string name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(item));
                    if(name==null || !name.EndsWith("_3D",StringComparison.OrdinalIgnoreCase)) continue;
                    int start=name.IndexOf("_luid_",StringComparison.OrdinalIgnoreCase);
                    if(start<0) continue;
                    string key=name.Substring(start);
                    double sum;
                    sums.TryGetValue(key,out sum);
                    sums[key]=sum+BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item,16));
                }
                return sums.Count==0?-1:Math.Min(100,sums.Values.Max());
            } finally {Marshal.FreeHGlobal(buffer);}
        } catch {return -1;}
    }
    public static double Ram(out double free) {
        ulong[] mem=new ulong[8];mem[0]=64;free=-1;
        if(!GlobalMemoryStatusEx(mem) || mem[1]==0) return -1;
        free=mem[2]/1073741824.0;
        return 100*(1-(double)mem[2]/mem[1]);
    }
    public static string TopApps() {
        var groups=new Dictionary<string,long>();
        foreach(var p in Process.GetProcesses()) {
            using(p) try {
                var name=p.ProcessName;
                if(p.Id==0 || name=="System" || name=="RustClient" || name=="Rust") continue;
                long total;groups.TryGetValue(name,out total);groups[name]=total+p.WorkingSet64;
            } catch {}
        }
        return string.Join("\n",groups.OrderByDescending(g=>g.Value).Take(3).Select(g=>g.Key+"    "+(g.Value/1048576)+" MB"));
    }
    public static IPAddress Gateway(out string description,out Guid ethernetId,out string adapterName) {
        ethernetId=Guid.Empty;adapterName="";
        description="No IPv4 gateway found";
        foreach(var n in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up && (n.NetworkInterfaceType==NetworkInterfaceType.Ethernet || n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211))) {
            var ip=n.GetIPProperties().GatewayAddresses.Select(g=>g.Address).FirstOrDefault(a=>a.AddressFamily==AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
            if(ip==null) continue;
            adapterName=n.Description;
            if(n.NetworkInterfaceType==NetworkInterfaceType.Ethernet) Guid.TryParse(n.Id,out ethernetId);
            description=(n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211?"Wi-Fi":"Ethernet")+(n.Speed>0?"   /   "+n.Speed/1000000+" Mbps link":"");
            return ip;
        }
        return null;
    }
    public static string CheckLink(IPAddress address) {
        var times=new List<long>();
        using(var ping=new Ping()) {
            for(int i=0;i<10;i++) {
                try {
                    var reply=ping.Send(address,550);
                    if(reply.Status==IPStatus.Success) times.Add(reply.RoundtripTime);
                } catch(PingException) {}
                System.Threading.Thread.Sleep(110);
            }
        }
        return LinkSummary(times);
    }
    internal static string LinkSummary(List<long> times) {
        if(times.Count==0) return "No replies. The gateway may block ping.";
        string variation=times.Count<2?"": "   ·   "+times.Skip(1).Select((v,i)=>Math.Abs(v-times[i])).Average().ToString("0.#")+" ms jitter";
        return times.Count+"/10 replies   ·   "+times.Average().ToString("0.#")+" ms avg   ·   "+times.Max()+" ms peak"+variation;
    }
}
internal partial class Optimizer {
    PowerSession power;
    readonly HealthMonitor monitor=new HealthMonitor();
    bool armed,checkingLink,powerObserved;
    Button powerSwitch,linkButton;
    TextBlock powerName,advice,bigApps,networkName,networkResult;
    readonly TextBlock[] metrics=new TextBlock[4];
    readonly TextBlock[] subtitles=new TextBlock[4];
    readonly Border[] meters=new Border[4];
    IPAddress gateway;
    int healthTicks;
    void BuildHealth() {
        power=new PowerSession(home);
        var pagePanel=Get<StackPanel>("HealthPage");
        var cards=new UniformGrid{Rows=1,Columns=4,Margin=new Thickness(0,7,-22,13)};
        pagePanel.Children.Add(cards);
        string[] labels={"CPU LOAD","GPU 3D LOAD","MEMORY IN USE","RUST DRIVE"};
        for(int i=0;i<4;i++) {
            var c=new StackPanel{Margin=new Thickness(0,0,22,0)};cards.Children.Add(c);
            c.Children.Add(new TextBlock{Text=labels[i],Style=(Style)win.Resources["Kicker"]});
            metrics[i]=Label("—",32,true);metrics[i].Margin=new Thickness(0,5,0,0);c.Children.Add(metrics[i]);
            var track=new Grid{Background=ColorOf("393A3F"),Height=4,Margin=new Thickness(0,8,0,8)};
            meters[i]=new Border{RenderTransform=new System.Windows.Media.ScaleTransform(0,1)};
            track.Children.Add(meters[i]);c.Children.Add(track);
            subtitles[i]=Label("");c.Children.Add(subtitles[i]);
        }
        advice=Label("");advice.Margin=new Thickness(0,0,0,13);pagePanel.Children.Add(advice);
        var columns=Columns(pagePanel,1.1,1);
        var left=Card(columns);
        powerSwitch=ActionButton("Toggle session power",TogglePowerPlan);
        powerSwitch.IsEnabled=PowerSession.Supported() || power.Pending;
        powerName=Label("");powerName.Margin=new Thickness(0,4,0,8);
        left.Children.Add(Pair(Label("High performance plan",18,true),powerSwitch));
        left.Children.Add(powerName);
        left.Children.Add(Label("Optional while Rust and this app are open. Uses more power and may increase heat. Restores your previous plan on exit. Test on AC power."));
        left.Children.Add(new Border{Style=(Style)win.Resources["Rule"]});
        left.Children.Add(Label("Windows settings",17,true));
        var links=new UniformGrid{Rows=2,Columns=2,Margin=new Thickness(-4,8,-4,0)};
        foreach(var link in new[]{"Game Mode|gaming-gamemode","Captures|gaming-gamedvr","GPU preferences|display-advancedgraphics","Startup apps|startupapps"}) {
            var pair=link.Split('|');
            var button=ActionButton(pair[0]+"  ↗",()=>Process.Start(new ProcessStartInfo("ms-settings:"+pair[1]){UseShellExecute=true}));
            button.Margin=new Thickness(4);links.Children.Add(button);
        }
        left.Children.Add(links);
        var right=new StackPanel{Margin=new Thickness(12,5,0,0)};Grid.SetColumn(right,2);columns.Children.Add(right);
        var rescan=ActionButton("Refresh",()=>bigApps.Text=HealthMonitor.TopApps());
        right.Children.Add(Pair(Label("Largest apps by RAM",17,true),rescan));
        bigApps=Label("");bigApps.MinHeight=54;bigApps.Margin=new Thickness(0,4,0,4);right.Children.Add(bigApps);
        right.Children.Add(Label("Close unused apps yourself. Shared memory may be counted twice."));
        right.Children.Add(Rule());
        ethernet=new EthernetTuning(home);
        linkButton=ActionButton("Test link",TestLink);
        tuneEthernet=ActionButton("Tune Ethernet",TuneEthernet);
        autoNetwork=Release.Store?ActionButton("Test ping",TestStoreServer,"Primary"):ActionButton("Test all",TestEthernet,"Primary");
        right.Children.Add(Pair(Label("Local connection",17,true),linkButton));
        networkName=Label("");networkName.Margin=new Thickness(0,4,0,5);right.Children.Add(networkName);
        networkResult=Label("Check router response times with 10 local pings. Server latency can differ.");right.Children.Add(networkResult);
        right.Children.Add(Rule());
        if(Release.Store) tuneEthernet.Visibility=Visibility.Collapsed;
        right.Children.Add(Pair(Label(Release.Store?"Server connection":"Ethernet",17,true),Strip(tuneEthernet,autoNetwork),4));
        right.Children.Add(ServerRow());
        serverNote=Label(ServerHint);right.Children.Add(serverNote);
        serverIp.TextChanged+=(s,e)=>serverNote.Text=ServerHint;
        if(power.Pending) TryPower();
    }
    async void TestStoreServer() {
        var target=ServerTarget.Parse(serverIp.Text);
        if(checkingLink || savingPc) return;
        if(target==null) {serverNote.Text="Choose a server or enter an IPv4 address.";return;}
        try {
            checkingLink=true;linkButton.IsEnabled=false;serverIp.IsEnabled=false;UpdateEthernet();
            serverNote.Text="Checking the selected server…";
            var result=await Task.Run(()=>HealthMonitor.CheckLink(target.Address));
            lastServer=target.Endpoint;
            serverNote.Text=target.Endpoint+"   /   "+result.Replace("gateway","server");
        } catch(Exception e) {Activity.Error("Test server",e);serverNote.Text="Could not measure the server. Try another address.";}
        finally {checkingLink=false;linkButton.IsEnabled=gateway!=null;serverIp.IsEnabled=true;UpdateEthernet();}
    }
    void TryPower() {
        powerObserved=active;
        try {
            if(armed && active) power.Begin(); else power.End();
            Activity.Log(armed && active?"Session power applied":"Session power released");
        } catch(Exception e) {
            armed=false;
            Activity.Error("Power plan",e);Flash("Power plan error. "+e.Message);
        }
    }
    async void TestLink() {
        if(gateway==null || checkingLink) return;
        var ip=gateway;
        checkingLink=true;linkButton.IsEnabled=false;UpdateEthernet();networkResult.Text="Testing local gateway…";
        try {
            string result=await Task.Run(()=>HealthMonitor.CheckLink(ip));
            Activity.Log("Local link check complete");
            if(object.Equals(ip,gateway)) networkResult.Text=result;
        }
        catch(Exception ex) {Activity.Error("Link check",ex);networkResult.Text=ex.Message;}
        finally {checkingLink=false;linkButton.IsEnabled=gateway!=null;UpdateEthernet();}
    }
    void Metric(int i,double value,string note) {
        metrics[i].Text=value>=0?value.ToString("0")+"%":"—";
        meters[i].Background=value>=90?Red:ColorOf("BDBCB9");
        meters[i].RenderTransform=new System.Windows.Media.ScaleTransform(value>=0?Math.Min(value/100,1):0,1);
        subtitles[i].Text=note;
    }
    void RefreshHealth(bool first) {
        double free,cpu=monitor.Cpu(),gpu=monitor.Gpu(),ram=HealthMonitor.Ram(out free);
        Metric(0,cpu,cpu<0?(first?"Sampling…":"Counter unavailable"):hw.Threads+" logical processors");
        Metric(1,gpu,gpu<0?(first?"Sampling…":"Counter unavailable"):"Busiest 3D engine");
        Metric(2,ram,free<0?"Unavailable":free.ToString("0.0")+" GB available");
        try {
            var drive=new DriveInfo(Path.GetPathRoot(configPath));
            Metric(3,100.0*(1.0-(double)drive.AvailableFreeSpace/drive.TotalSize),(drive.AvailableFreeSpace/1073741824)+" GB free  ·  "+drive.Name);
        } catch {Metric(3,-1,"Config needed");}
        advice.Text=ram>90?"Memory is nearly full. Close unused apps before increasing the GC buffer.":gpu>94?"High 3D load. Try lower shadows, a lower resolution or Quality upscaling if available.":cpu>90?"High CPU load. Reduce draw distance and particles, then compare frame times.":"Readings update every two seconds.";
        powerName.Text="Windows   /   "+power.Name()+(!powerSwitch.IsEnabled?"  ·  High performance unavailable":"");
        powerSwitch.Content=armed?active?"On":"Armed":power.Pending?"Restore":"Off";
        Highlight(powerSwitch,armed);
        if(first || ++healthTicks>=8) {
            healthTicks=0;
            try {bigApps.Text=HealthMonitor.TopApps();} catch {bigApps.Text="Memory details unavailable";}
            try {
                string name;
                var ip=HealthMonitor.Gateway(out name,out ethernetId,out ethernetName);
                if(!object.Equals(ip,gateway)) networkResult.Text="Test router latency with 10 pings. This measures the local link only.";
                gateway=ip;networkName.Text=name;networkName.ToolTip=ethernetName;
            } catch {gateway=null;ethernetId=Guid.Empty;networkName.Text="Adapter information unavailable";}
            linkButton.IsEnabled=!checkingLink && gateway!=null;
        }
        UpdateEthernet();
    }
}
}
