using System;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace RustV3 {
internal partial class Optimizer {
    const string ByTime="Next wipe",ByRank="Most popular",ByPop="Pop (online)",Favorites="Favorites",Recent="Last played";
    static readonly string[] WipeViews={ByTime,ByRank,ByPop,Favorites,Recent};
    string wipeRegion="",wipeView=ByTime;
    ComboBox regionFilter,viewFilter;
    WipeBoard board;
    DateTime lastFetch;
    bool fetching,feedFailed;
    bool Personal {get{return wipeView==Favorites || wipeView==Recent;}}
    RustServers.Option[] savedServers=new RustServers.Option[0];
    string savedError="";
    Wipe selectedWipe;
    DateTime nextWipe;
    bool measuring,joinSending;
    JoinPlan pendingJoin;
    CancellationTokenSource joinCancel;
    StackPanel wipeRows,joinFields;
    ScrollViewer wipeScroll;
    TextBox findWipe,joinAddress,joinWhen;
    TextBlock wipeTitle,feedStatus,joinName,joinHint,joinStatus,latency;
    Button reloadWipes,measure,bestTested,joinNow,armJoin;
    readonly Dictionary<string,LinkScore> checks=new Dictionary<string,LinkScore>();
    readonly Dictionary<Wipe,TextBlock> countdowns=new Dictionary<Wipe,TextBlock>();

    TextBox WipeInput(string label) {
        var input=new TextBox{FontSize=14,ToolTip=label,MinHeight=34};
        System.Windows.Automation.AutomationProperties.SetName(input,label);
        input.GotKeyboardFocus+=(s,e)=>input.SelectAll();
        return input;
    }
    ComboBox WipeFilter(string label,IEnumerable<string> options,string selected) {
        var combo=new ComboBox{Style=(Style)win.Resources["WipeFilter"],ItemsSource=options.ToArray(),SelectedItem=selected,ToolTip=label};
        System.Windows.Automation.AutomationProperties.SetName(combo,label);
        return combo;
    }
    void BuildWipes() {
        var pagePanel=Get<StackPanel>("WipePage");
        var source=ActionButton("Wipe Board  ↗",()=>Process.Start(new ProcessStartInfo(WipeBoard.Site){UseShellExecute=true}),"Flat");
        source.ToolTip="Wipe Board • CC BY 4.0 • times converted to local time";
        reloadWipes=ActionButton("Refresh",RefreshWipes);
        wipeTitle=Label("",20,true);
        pagePanel.Children.Add(Pair(wipeTitle,Strip(source,reloadWipes),4));
        feedStatus=Label("");
        feedStatus.Margin=new Thickness(0,0,0,12);pagePanel.Children.Add(feedStatus);
        var cols=Columns(pagePanel,1.56,1);
        var left=new StackPanel();cols.Children.Add(left);
        regionFilter=WipeFilter("Region",WipeBoard.Regions.Values,WipeBoard.Regions[wipeRegion]);
        regionFilter.SelectionChanged+=(s,e)=>SelectRegion(WipeBoard.Regions.First(r=>r.Value==(string)regionFilter.SelectedItem).Key);
        viewFilter=WipeFilter("Server list and sort order",WipeViews,wipeView);
        viewFilter.SelectionChanged+=(s,e)=>{
            wipeView=(string)viewFilter.SelectedItem;Activity.Log("Server view "+wipeView);
            ReadSavedServers();DisplayFeedStatus();DrawWipes();wipeScroll.ScrollToTop();
        };
        findWipe=WipeInput("Filter by server, country or IP");
        findWipe.Margin=new Thickness(8,0,9,0);
        findWipe.TextChanged+=(s,e)=>{DrawWipes();wipeScroll.ScrollToTop();};
        var search=Pair(findWipe,Strip(regionFilter,viewFilter),8);
        search.Children.Insert(1,Label("Search",14,true));
        left.Children.Add(search);
        wipeRows=new StackPanel();
        wipeScroll=new ScrollViewer{Content=wipeRows,Height=388,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        left.Children.Add(wipeScroll);

        var right=Card(cols,2);
        joinName=Label("Choose a server",17,true);
        joinName.TextWrapping=TextWrapping.NoWrap;joinName.TextTrimming=TextTrimming.CharacterEllipsis;
        right.Children.Add(joinName);
        joinHint=Label("Pick a wipe or enter an IP:port and local time.");
        joinHint.Margin=new Thickness(0,5,0,10);right.Children.Add(joinHint);
        joinFields=new StackPanel();right.Children.Add(joinFields);
        joinAddress=WipeInput("Server IPv4 address and game port");
        joinAddress.Margin=new Thickness(0,0,6,0);
        joinAddress.TextChanged+=(s,e)=>{
            if(selectedWipe!=null && selectedWipe.Target.Endpoint!=joinAddress.Text) {
                selectedWipe=null;joinWhen.Clear();DrawWipes();
            }
            ShowTarget();
        };
        var saved=ActionButton("Saved  ▾",()=>ServerDialog(ChooseAddress).ShowDialog());
        joinFields.Children.Add(Pair(joinAddress,saved,7));
        joinFields.Children.Add(Label("Local wipe time  ·  YYYY-MM-DD HH:mm:ss"));
        joinWhen=WipeInput("Local join time, for example 2027-01-07 20:00:00");
        joinWhen.Margin=new Thickness(0,5,0,8);joinFields.Children.Add(joinWhen);
        joinWhen.TextChanged+=(s,e)=>ShowTarget();
        joinFields.Children.Add(Rule());
        measure=ActionButton("Check ping",MeasureServer);
        bestTested=ActionButton("Best tested",PickBest);
        bestTested.ToolTip="Pick the checked server with the fewest losses, then the lowest average ping plus twice its jitter.";
        var tune=ActionButton("Ethernet ↗",()=>{
            serverIp.Text=ReadTarget().Endpoint;Navigate(2);
        },"Flat");
        if(Release.Store) tune.Content="Test ping ↗";
        tune.ToolTip=Release.Store?"Use this IP for the server latency test.":"Use this IP for the Ethernet benchmark. No settings change until you confirm Test all.";
        measure.Padding=bestTested.Padding=tune.Padding=new Thickness(7,8,7,8);
        joinFields.Children.Add(Pair(Strip(measure,bestTested),tune));
        latency=Label("");latency.Margin=new Thickness(0,6,0,0);
        joinFields.Children.Add(latency);
        right.Children.Add(Rule());
        joinNow=ActionButton("Join now",()=>StartJoin(false));
        armJoin=ActionButton("Auto-join",()=>{if(joinCancel!=null) joinCancel.Cancel();else StartJoin(true);},"Primary");
        armJoin.Margin=new Thickness(8,0,0,0);
        right.Children.Add(Pair(joinNow,armJoin));
        joinStatus=Label("For a faster start, open Rust first and stay at the main menu. Keep the optimizer open.");
        joinStatus.Margin=new Thickness(0,8,0,0);right.Children.Add(joinStatus);
        ShowTarget();
    }
    void SelectRegion(string code) {
        if(code==wipeRegion) return;
        wipeRegion=code;Activity.Log("Region "+code);
        regionFilter.SelectedItem=WipeBoard.Regions[code];
        wipeScroll.ScrollToTop();
        DrawWipes();
    }
    void ReadSavedServers() {
        if(!Personal) return;
        savedServers=new RustServers.Option[0];
        savedError="";
        if(store==null) {savedError="Select Rust’s client.cfg under the app title to read saved servers.";return;}
        var path=Path.Combine(Path.GetDirectoryName(store.FilePath),"favorites.cfg");
        if(!File.Exists(path)) {savedError="Rust hasn’t saved a favorites.cfg file here yet.";return;}
        try {
            savedServers=RustServers.Read(path).Choices(wipeView==Favorites).Where(o=>o.Target.Endpoint.Contains(":")).ToArray();
        } catch(Exception e) {Activity.Error("Saved servers",e);savedError="Couldn’t read Rust’s favorites.cfg. Try again after Rust closes.";}
    }
    void OpenWipes() {
        ReadSavedServers();
        if((DateTime.UtcNow-lastFetch).TotalMinutes>=10 && !fetching) RefreshWipes();
        else {DisplayFeedStatus();DrawWipes();WipeTick();}
    }
    void DisplayFeedStatus() {
        if(board!=null && board.Updated<DateTime.UtcNow.AddHours(-1)) {board=null;feedFailed=true;}
        if(selectedWipe!=null && selectedWipe.Utc!=DateTime.MinValue && joinCancel==null) {
            Wipe latest=null;
            if(board!=null) board.Servers.TryGetValue(selectedWipe.Target.Endpoint,out latest);
            bool obsolete=latest==null || latest.Utc!=selectedWipe.Utc || latest.Utc<=DateTime.UtcNow;
            bool automatic=selectedWipe.Local==joinWhen.Text;
            selectedWipe=latest;
            if(obsolete && automatic) {
                joinWhen.Clear();
                joinStatus.Text="The listed wipe changed or expired. Pick a wipe again or enter a verified time.";
            }
            ShowTarget();
        }
        wipeTitle.Text=Personal?"Saved servers   /   "+wipeView:"Upcoming wipes   /   Next 7 days";
        feedStatus.Foreground=board!=null && board.Partial || feedFailed?ColorOf("FFBF77"):Soft;
        if(fetching) feedStatus.Text="Updating wipe times and player counts…";
        else if(feedFailed || board==null) feedStatus.Text="Couldn’t load Wipe Board. "+(board==null?"Saved servers and manual entry are still available.":"Showing the last list from "+board.Updated.ToLocalTime().ToString("g")+".");
        else if(board.Partial) feedStatus.Text="Partial schedule  ·  Up to 100 soonest and 100 busiest servers. Times are local. Verify times and player counts with the server.";
        else {
            var order=wipeView==ByRank?"Wipe Board rank  ·  Includes 7-day activity and uptime":
                wipeView==ByPop?"Most players online first":wipeView==Recent?"Rust history  ·  Most recently played first":
                wipeView==Favorites?"Rust favorites  ·  Earliest wipe first":"Earliest wipe first";
            feedStatus.Text=order+"   ·   Local time   ·   Updated "+board.Updated.ToLocalTime().ToString("HH:mm");
        }
    }
    async void RefreshWipes() {
        if(fetching || (DateTime.UtcNow-lastFetch).TotalSeconds<60) return;
        fetching=true;reloadWipes.IsEnabled=false;lastFetch=DateTime.UtcNow;
        ReadSavedServers();
        DisplayFeedStatus();DrawWipes();
        try {
            board=await Task.Run(()=>WipeBoard.Download());
            feedFailed=false;
            if(board.Partial) Activity.Warn("Wipe calendar loaded from partial schedule");else Activity.Log("Wipe calendar loaded");
        } catch(Exception ex) {
            Activity.Error("Wipe calendar",ex);feedFailed=true;
        } finally {
            fetching=false;DisplayFeedStatus();DrawWipes();
        }
    }
    static string Countdown(TimeSpan span) {
        if(span.TotalSeconds<=0) return "Due now";
        if(span.TotalDays>=1) return span.Days+"d "+span.Hours+"h";
        if(span.TotalHours>=1) return span.Hours+"h "+span.Minutes+"m";
        return span.Minutes+"m "+span.Seconds.ToString("00")+"s";
    }
    void WipeTick() {
        var now=DateTime.UtcNow;
        reloadWipes.IsEnabled=!fetching && (now-lastFetch).TotalSeconds>=60;
        if(!fetching && (now-lastFetch).TotalMinutes>=10 && joinCancel==null) RefreshWipes();
        if(now>=nextWipe || board!=null && board.Updated<now.AddHours(-1) ||
            joinCancel==null && selectedWipe!=null && selectedWipe.Utc!=DateTime.MinValue &&
            selectedWipe.Utc<=now && selectedWipe.Local==joinWhen.Text) {DisplayFeedStatus();DrawWipes();}
        foreach(var item in countdowns) item.Value.Text=Countdown(item.Key.Utc-now);
        if(pendingJoin!=null && !joinSending) joinStatus.Text="Armed  ·  "+Countdown(pendingJoin.Due-now)+"\n"+
            (pendingJoin.InGame?"Keep Rust’s main menu focused and F1 closed.":"Keep Rust closed. Steam will launch at the selected time.");
    }
    IEnumerable<Wipe> VisibleServers(DateTime now,string filter) {
        IEnumerable<Wipe> items;
        if(Personal) {
            items=savedServers.Select(saved=>{
                Wipe match;
                if(board!=null && board.Servers.TryGetValue(saved.Target.Endpoint,out match)) return match;
                return new Wipe{Target=saved.Target,Name=saved.Host==""?saved.Target.Endpoint:saved.Host,Players=-1};
            });
        } else items=board.Servers.Values.Where(item=>item.Utc>now);
        items=items.Where(item=>(wipeRegion=="" || item.Region==wipeRegion) &&
            (filter.Length==0 || item.Search.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0));
        if(wipeView==Recent) return items;
        if(wipeView==Favorites) return items.OrderBy(item=>item.Utc>now?item.Utc:DateTime.MaxValue);
        if(wipeView==ByRank) return items.OrderBy(item=>item.Rank>0?item.Rank:int.MaxValue).ThenByDescending(item=>item.Players).Take(100);
        if(wipeView==ByPop) return items.OrderByDescending(item=>item.Players).ThenBy(item=>item.Utc).Take(100);
        return items.OrderBy(item=>item.Utc).ThenByDescending(item=>item.Players).Take(100);
    }
    void DrawWipes() {
        var now=DateTime.UtcNow;
        wipeRows.Children.Clear();countdowns.Clear();nextWipe=DateTime.MaxValue;
        if(Personal && savedServers.Length==0) {
            wipeRows.Children.Add(Label(savedError!=""?savedError:wipeView==Favorites?"No saved Rust favorites with a game port yet.":"No recent Rust connections with a game port yet.",14));
            return;
        }
        if(board==null && !Personal) {
            wipeRows.Children.Add(Label(fetching?"Loading wipe schedule…":"No schedule available. You can still use Saved or type an address.",14));
            return;
        }
        var filter=findWipe.Text.Trim();
        foreach(var item in VisibleServers(now,filter)) {
            bool upcoming=item.Utc>now;
            if(upcoming && item.Utc<nextWipe) nextWipe=item.Utc;
            var button=ActionButton("Select wipe",()=>SelectWipe(item));
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Padding=new Thickness(11,7,11,7);button.Margin=new Thickness(0,0,4,5);
            button.IsEnabled=joinCancel==null;
            bool picked=selectedWipe!=null && item.Target.Endpoint==selectedWipe.Target.Endpoint && item.Utc==selectedWipe.Utc;
            Highlight(button,picked);
            var title=Label(item.Name,14,true);
            title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
            var clock=Label(upcoming?Countdown(item.Utc-now):"No wipe listed",14,true);
            clock.Margin=new Thickness(8,0,0,0);
            clock.Foreground=ColorOf(picked?"FF927F":"EDC398");
            if(upcoming) countdowns[item]=clock;
            var lines=new StackPanel();lines.Children.Add(Pair(title,clock,3));
            LinkScore score;
            var count=(wipeView==ByRank && item.Rank>0?"#"+item.Rank+"   ":"")+(item.Players>=0?(board!=null && board.Partial?"~":"")+item.Players+
                (item.Slots>=item.Players && item.Slots>0?" / "+item.Slots:" players"):"")+
                (checks.TryGetValue(item.Target.Endpoint,out score)?"   "+score.Average.ToString("0")+" ms":"");
            var when=upcoming?item.Utc.ToLocalTime().ToString("ddd dd MMM  HH:mm")+"   ·   "+item.Country+"   ·   "+item.Kind+"   ·   "+item.Source:
                item.Target.Endpoint+(item.Country==null?"":"   ·   "+item.Country);
            if(wipeView==Recent) {
                var saved=savedServers.First(x=>x.Target.Endpoint==item.Target.Endpoint);
                if(saved.Timestamp>0 && saved.Timestamp<=DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                    when="Played "+DateTimeOffset.FromUnixTimeSeconds(saved.Timestamp).LocalDateTime.ToString("dd MMM HH:mm")+"   ·   "+(upcoming?"Wipe "+item.Utc.ToLocalTime().ToString("dd MMM HH:mm"):item.Target.Endpoint);
            }
            lines.Children.Add(Pair(Label(when),Label(count)));
            button.Content=lines;button.ToolTip=item.Name+"\n"+item.Target.Endpoint+"  ·  "+item.Local;
            System.Windows.Automation.AutomationProperties.SetName(button,item.Name+" "+when);
            wipeRows.Children.Add(button);
        }
        if(wipeRows.Children.Count==0) wipeRows.Children.Add(Label(Personal && wipeRegion!=""?
            "No matching saved servers here. Choose All regions to include servers with unknown locations.":"No matching servers. Try another search or region.",14));
    }
    void SelectWipe(Wipe item) {
        if(joinCancel!=null) return;
        selectedWipe=item;joinAddress.Text=item.Target.Endpoint;joinWhen.Text=item.Utc>DateTime.UtcNow?item.Local:"";
        ShowTarget();DrawWipes();
    }
    void ChooseAddress(string endpoint) {
        Wipe match;
        if(board!=null && board.Servers.TryGetValue(endpoint,out match)) SelectWipe(match);
        else {selectedWipe=null;joinAddress.Text=endpoint;joinWhen.Clear();ShowTarget();DrawWipes();}
    }
    ServerTarget ReadTarget() {
        var target=ServerTarget.ForJoin(joinAddress.Text);
        if(target==null) throw new ArgumentException("Enter a server IPv4 address with a port, for example 192.0.2.10:28015.");
        return target;
    }
    void ShowTarget() {
        var target=ServerTarget.ForJoin(joinAddress.Text);
        bool fromFeed=selectedWipe!=null && selectedWipe.Utc>DateTime.UtcNow && selectedWipe.Local==joinWhen.Text;
        joinName.Text=selectedWipe!=null?selectedWipe.Name:target!=null?"Custom server":"Choose a server";
        joinName.ToolTip=joinName.Text;
        joinHint.Text=fromFeed?selectedWipe.Source+" "+selectedWipe.Kind.ToLowerInvariant()+" wipe  ·  "+selectedWipe.Country+"  ·  "+
            (board!=null && board.Partial?"~"+selectedWipe.Players+" reported":selectedWipe.Players+" online"):
            selectedWipe!=null?"Enter a local time to schedule, or join now.":"Select a wipe or enter an IP:port and local time.";
        measure.IsEnabled=!measuring && target!=null;
        bestTested.IsEnabled=!measuring && checks.Count>0;
        joinNow.IsEnabled=target!=null && joinCancel==null;
        armJoin.IsEnabled=joinCancel!=null || target!=null && joinWhen.Text.Trim().Length>0;
        LinkScore score;
        latency.Text=target!=null && checks.TryGetValue(target.Endpoint,out score)?score.Metrics:"Check 8 pings per server. Best tested compares only the servers you check.";
    }
    void PickBest() {
        if(checks.Count==0) return;
        var best=checks.OrderBy(pair=>pair.Value.Missed).ThenBy(pair=>pair.Value.Cost).First();
        ChooseAddress(best.Key);
        joinStatus.Text="Best of "+checks.Count+" checked this session. Verify the wipe time before arming.";
    }
    async void MeasureServer() {
        if(measuring || joinCancel!=null) return;
        var target=ServerTarget.ForJoin(joinAddress.Text);
        if(target==null) return;
        measuring=true;ShowTarget();latency.Text="Checking "+target.Address+"…";
        checks.Remove(target.Endpoint);
        try {
            var score=await Task.Run(()=>{
                var samples=new int[8];
                using(var ping=new Ping()) {
                    for(int i=0;i<samples.Length;i++) {
                        samples[i]=EthernetTuning.PingOnce(ping,target.Address);
                        if(i<samples.Length-1) Thread.Sleep(250);
                    }
                }
                var result=new LinkScore(0);result.AddPass(samples,samples.Length);return result;
            });
            checks[target.Endpoint]=score;Activity.Log("Ping completed");
        } catch(IOException) {
            Activity.Log("Ping replies insufficient");
        } catch(Exception e) {Activity.Error("Ping",e);joinStatus.Text="Ping unavailable. "+e.Message;}
        finally {
            measuring=false;ShowTarget();DrawWipes();
            var current=ServerTarget.ForJoin(joinAddress.Text);
            if(current!=null && current.Endpoint==target.Endpoint && !checks.ContainsKey(target.Endpoint))
                latency.Text="Too few replies. The host may block ICMP. You can still join.";
        }
    }

    async void StartJoin(bool scheduled) {
        if(joinCancel!=null) return;
        try {
            if(comparing || savingPc || queued || measuring) throw new IOException("Finish the current check or queued change first.");
            var target=ReadTarget();
            var now=DateTime.UtcNow;
            bool fromFeed=selectedWipe!=null && selectedWipe.Utc>DateTime.UtcNow && selectedWipe.Local==joinWhen.Text;
            var due=!scheduled?now:fromFeed?selectedWipe.Utc:JoinPlan.ParseLocal(joinWhen.Text,TimeZoneInfo.Local);
            if(scheduled && (due<=now || due>now.AddDays(7))) throw new IOException("Choose a future time within the next seven days.");
            bool live=running();
            var path=live && store!=null?store.FilePath:Game.SteamExe();
            if(live && store==null) throw new IOException("Select the running installation’s client.cfg under the app title.");
            if(!live && path==null) throw new IOException("Steam was not found. Open Steam and try again.");
            string route=live?
                (scheduled?"Leave Rust in front at the main menu at least 3 seconds beforehand. ":"The optimizer will bring Rust to the front. ")+
                "Stay at the main menu with F1 closed. This uses F1 and temporarily replaces clipboard text. Only use where automation is allowed. A connect command can disconnect an active session.":
                "Keep Rust closed. Steam will launch Rust and request this server once. Updates, loading and a Steam confirmation may delay entry. For a faster start, open Rust first and arm from its main menu.";
            string detail=target.Endpoint+"   ·   "+(scheduled?due.ToLocalTime().ToString("F"):"Now")+
                (scheduled && fromFeed?"\n"+selectedWipe.Source+" wipe time from Wipe Board. Confirm any delays with the operator.":"")+
                (scheduled && fromFeed && board!=null && board.Partial?"\nPartial schedule. Verify the wipe time with the server before arming.":"")+
                "\n\n"+route+"\n\nKeep this app open and your PC awake. One request only. A server may open late or put you in its queue.";
            if(!confirmChange(scheduled?"Arm automatic join?":"Join this server?",detail)) return;
            if(scheduled && DateTime.UtcNow>=due) throw new IOException("The scheduled time passed. Use Join now.");
            var plan=new JoinPlan(target,scheduled?due:DateTime.UtcNow,live);
            using(var cancel=new CancellationTokenSource()) {
                pendingJoin=plan;joinCancel=cancel;Activity.Log(scheduled?"Join scheduled":"Join confirmed");
                try {
                    joinFields.IsEnabled=false;armJoin.Content="Cancel join";nav[5].Content="Wipe day •";
                    ShowTarget();DrawWipes();WipeTick();
                    if(scheduled) await JoinPlan.WaitUntil(live?due.AddSeconds(-2):due,cancel.Token);
                    cancel.Token.ThrowIfCancellationRequested();
                    plan.Check(DateTime.UtcNow,running());
                    if(comparing || savingPc || queued || !win.IsEnabled ||
                        Application.Current.Windows.OfType<Window>().Any(w=>w.IsVisible && w!=win))
                        throw new IOException("Another task or dialog is active. Join canceled.");
                    joinSending=true;
                    joinStatus.Text="Sending one join request to "+target.Endpoint+"…";
                    if(live) {
                        using(var client=new RustConsole(path,cancel.Token)) {
                            if(!scheduled) {
                                await client.Focus();
                                plan=new JoinPlan(target,DateTime.UtcNow,true);
                            }
                            await client.Connect(plan);
                        }
                    } else {
                        launchSteam(new ProcessStartInfo(path,plan.SteamArguments){UseShellExecute=false});
                    }
                    Activity.Log("Join sent");
                    joinStatus.Text="Request sent to "+target.Endpoint+". Check Rust for loading, queue position or an error.";
                } finally {
                    joinSending=false;pendingJoin=null;joinCancel=null;
                    joinFields.IsEnabled=true;nav[5].Content="Wipe day";armJoin.Content="Auto-join";ShowTarget();DrawWipes();
                }
            }
        } catch(OperationCanceledException e) {
            Activity.Log("Join canceled");joinStatus.Text="Stopped. "+(e.CancellationToken.IsCancellationRequested?"Check Rust before trying again.":e.Message);
        } catch(Exception e) {Activity.Error("Join",e);joinStatus.Text=e.Message;}
        if(page!=5) Flash(joinStatus.Text);
    }
}
}
