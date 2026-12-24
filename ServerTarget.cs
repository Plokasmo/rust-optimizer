using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace RustV3 {
internal sealed class ServerTarget {
    internal const string Default="1.1.1.1";
    internal readonly IPAddress Address;
    internal readonly string Endpoint;
    internal string Label {get{return Endpoint==Default?"Cloudflare  ·  "+Default:Endpoint;}}
    ServerTarget(IPAddress address,string endpoint) {Address=address;Endpoint=endpoint;}
    internal static ServerTarget ForJoin(string input) {
        var target=Parse(input);
        return target!=null && target.Endpoint.Contains(":")?target:null;
    }

    internal static ServerTarget Parse(string input) {
        if(string.IsNullOrWhiteSpace(input) || input.Length>128) return null;
        var match=Regex.Match(input.Trim(),@"\A(?:(?:client\.)?connect[ \t]+)?([0-9.]{7,15})(?::([0-9]{1,5}))?\z",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(!match.Success) return null;
        string host=match.Groups[1].Value;
        IPAddress ip;
        // TryParse also accepts shorthand and octal addresses. Require canonical dotted decimal.
        if(!IPAddress.TryParse(host,out ip) || ip.AddressFamily!=AddressFamily.InterNetwork || ip.ToString()!=host ||
            IPAddress.IsLoopback(ip) || ip.GetAddressBytes()[0]==0 || ip.GetAddressBytes()[0]>=224) return null;
        if(!match.Groups[2].Success) return new ServerTarget(ip,host);
        ushort port;
        if(!ushort.TryParse(match.Groups[2].Value,out port) || port==0) return null;
        return new ServerTarget(ip,host+":"+port);
    }
}

[DataContract]
internal sealed class RustServers {
    [DataContract]
    internal sealed class Entry {
        [DataMember] internal string Endpoint {get;set;}
        [DataMember] internal string Address {get;set;}
        [DataMember] internal string Value {get;set;}
        [DataMember] internal long Timestamp {get;set;}
    }
    [DataMember] Entry[] FavoriteServers {get;set;}
    [DataMember] Entry[] HistoryServers {get;set;}

    internal static RustServers Read(string path) {
        using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
            if(file.Length>1024*1024) throw new InvalidDataException("Rust server list is too large.");
            return (RustServers)new DataContractJsonSerializer(typeof(RustServers)).ReadObject(file) ?? new RustServers();
        }
    }

    internal sealed class Option {
        internal string Category,Host;
        internal ServerTarget Target;
        internal long Timestamp;
    }
    internal IEnumerable<Option> Choices(bool? favoritesOnly=null) {
        var seen=new HashSet<string>();
        foreach(bool favorites in new[]{true,false}) {
            if(favoritesOnly.HasValue && favoritesOnly.Value!=favorites) continue;
            var entries=favorites?FavoriteServers:HistoryServers;
            if(entries==null) continue;
            foreach(var entry in entries.Where(x=>x!=null).OrderByDescending(x=>x.Timestamp)) {
                var target=ServerTarget.Parse(entry.Address)??ServerTarget.Parse(entry.Endpoint)??ServerTarget.Parse(entry.Value);
                if(target==null || !seen.Add(target.Endpoint)) continue;
                var name=entry.Endpoint??entry.Value??"";
                if(!Regex.IsMatch(name,@"\A[A-Za-z0-9._-]{1,64}(:[0-9]{1,5})?\z") || ServerTarget.Parse(name)!=null) name="";
                yield return new Option{Category=favorites?"Favorite":"Recent",Host=name,Target=target,Timestamp=entry.Timestamp};
            }
        }
    }
}

internal partial class Optimizer {
    string lastServer=ServerTarget.Default;
    TextBox serverIp;
    TextBlock serverNote;
    static readonly string ServerHint=Release.Store?"Check ping, jitter and replies without changing your network adapter.":
        "Test all compares ping, jitter and loss to this IP and applies the winner. Close Rust first. Ethernet will reconnect several times.";
    DockPanel ServerRow() {
        var pick=ActionButton("Rust servers  ▾",()=>ServerDialog().ShowDialog());
        serverIp=new TextBox{Text=lastServer,FontSize=14,Margin=new Thickness(10,0,8,0),
            ToolTip="Enter an IPv4 address or IP:port. You can paste a Rust connect command."};
        System.Windows.Automation.AutomationProperties.SetName(serverIp,"Benchmark server IPv4 address and optional port");
        serverIp.GotKeyboardFocus+=(s,e)=>serverIp.SelectAll();
        var label=Label("Target IP",14,true);
        var row=new DockPanel{Margin=new Thickness(0,4,0,6)};
        DockPanel.SetDock(pick,Dock.Right);
        row.Children.Add(pick);row.Children.Add(label);row.Children.Add(serverIp);
        return row;
    }
    Window ServerDialog(Action<string> join=null) {
        StackPanel list;
        var d=Dialog("Choose a Rust server",join==null?"Favorites and recent connections from Rust. The latency test pings the selected IP. The game port helps identify the server.":
            "Choose a favorite or recent address with a game port. Confirm the wipe time with the server owner.",out list);
        var dock=(DockPanel)d.Content;
        var search=new TextBox{Style=(Style)win.Resources[typeof(TextBox)],FontSize=14,Margin=new Thickness(10,0,0,0)};
        System.Windows.Automation.AutomationProperties.SetName(search,"Filter by host or IP");
        var filter=new DockPanel{Margin=new Thickness(0,0,0,12)};
        filter.Children.Add(Label("Filter by host or IP",14,true));filter.Children.Add(search);
        var scroll=(ScrollViewer)dock.Children[dock.Children.Count-1];
        DockPanel.SetDock(filter,Dock.Top);dock.Children.Insert(dock.Children.Count-1,filter);
        d.Loaded+=(s,e)=>search.Focus();
        var servers=new RustServers();
        string empty="No saved addresses found. Paste an IPv4 address and game port manually.";
        if(store!=null) {
            var path=Path.Combine(Path.GetDirectoryName(store.FilePath),"favorites.cfg");
            if(File.Exists(path)) {
                try {servers=RustServers.Read(path);}
                catch(Exception) {empty="Could not read Rust’s favorites.cfg. Try again after Rust closes or type an IP.";}
            }
        }
        var buttons=new List<Button>();
        foreach(var choice in servers.Choices()) {
            var endpoint=choice.Target.Endpoint;
            if(join!=null && !endpoint.Contains(":")) continue;
            string caption=choice.Category+"  "+choice.Host+"  "+endpoint;
            var button=Choice(list,d,caption,()=>{if(join==null) serverIp.Text=endpoint;else join(endpoint);});
            button.ToolTip=caption;
            System.Windows.Automation.AutomationProperties.SetName(button,caption);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            var category=Label(choice.Category);
            category.Width=78;
            if(choice.Category=="Favorite") category.Foreground=ColorOf("FF846D");
            var host=Label(choice.Host,14,true);
            host.TextWrapping=TextWrapping.NoWrap;host.TextTrimming=TextTrimming.CharacterEllipsis;
            var address=Label(endpoint,14,choice.Host=="");
            address.Margin=new Thickness(10,0,0,0);
            var row=Pair(host,address);
            row.Children.Insert(1,category);
            button.Content=row;
            buttons.Add(button);
        }
        var hint=Label(buttons.Count==0?empty:"No matching Rust servers. Try another host or IP.");
        hint.Margin=new Thickness(0,6,0,10);
        hint.Visibility=buttons.Count==0?Visibility.Visible:Visibility.Collapsed;
        list.Children.Add(hint);
        if(join==null) {
            list.Children.Add(Rule());
            Choice(list,d,"General connection     Cloudflare     "+ServerTarget.Default,()=>serverIp.Text=ServerTarget.Default);
        }
        search.TextChanged+=(s,e)=>{
            int count=0;
            foreach(var button in buttons) {
                bool show=button.ToolTip.ToString().IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0;
                button.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                if(show) count++;
            }
            hint.Visibility=count==0?Visibility.Visible:Visibility.Collapsed;
            scroll.ScrollToTop();
        };
        return d;
    }
}
}
