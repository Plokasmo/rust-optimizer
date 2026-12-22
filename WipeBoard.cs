using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Globalization;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RustV3 {
internal sealed class Wipe {
    internal string Name,Country,Kind;
    internal int Players,Slots,Rank;
    internal bool Declared;
    internal string Region;
    internal ServerTarget Target;
    internal DateTime Utc;
    internal string Source {get{return Declared?"Scheduled":"Estimated";}}
    internal string Local {get{return Utc==DateTime.MinValue?"":Utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);}}
    internal string Search {get{return Name+" "+Country+" "+Target.Endpoint;}}
}

// Wipe Board data, CC BY 4.0. Only extract numeric public endpoints, never open feed-supplied URLs.
[DataContract]
internal sealed class WipeBoard {
    internal const string Site="https://wipeboard.net";
    const string Feed=Site+"/api/servers";
    const string Upcoming=Site+"/api/v1/wipes?hours=168&limit=100&sort=";
    internal static readonly Dictionary<string,string> Regions=new Dictionary<string,string>{
        {"","All regions"},{"EU","Europe"},{"NA","North America"},{"SA","South America"},
        {"AS","Asia"},{"ME","Middle East"},{"OC","Oceania"},{"AF","Africa"}
    };
    [DataContract]
    sealed class Schedule {
        [DataMember(Name="t")] public string Time {get;set;}
        [DataMember(Name="k")] public string Kind {get;set;}
    }
    [DataContract]
    sealed class Entry {
        [DataMember(Name="n")] public string Name {get;set;}
        [DataMember(Name="c")] public string Country {get;set;}
        [DataMember(Name="rg")] public string Region {get;set;}
        [DataMember(Name="p")] public int Players {get;set;}
        [DataMember(Name="mp")] public int Slots {get;set;}
        [DataMember(Name="rank")] public int Rank {get;set;}
        [DataMember(Name="ip")] public string Address {get;set;}
        [DataMember(Name="pt")] public int Port {get;set;}
        [DataMember(Name="src")] public string Source {get;set;}
        [DataMember(Name="wipes")] public Schedule[] Wipes {get;set;}
    }
    [DataMember] string fetchedAt {get;set;}
    [DataMember] Entry[] data {get;set;}
    [DataContract]
    sealed class SchedulePage {
        [DataMember] public string as_of {get;set;}
        [DataMember] public UpcomingServer[] wipes {get;set;}
    }
    [DataContract]
    sealed class UpcomingServer {
        [DataMember] public string name {get;set;}
        [DataMember] public string connect {get;set;}
        [DataMember] public string region {get;set;}
        [DataMember] public string country {get;set;}
        [DataMember] public int rank {get;set;}
        [DataMember] public int players {get;set;}
        [DataMember] public int max_players {get;set;}
        [DataMember] public string next_wipe {get;set;}
        [DataMember] public string next_wipe_kind {get;set;}
        [DataMember] public string schedule_source {get;set;}

        internal Entry Normalize() {
            const string prefix="steam://connect/";
            if(connect==null || !connect.StartsWith(prefix,StringComparison.Ordinal)) return null;
            string endpoint=connect.Substring(prefix.Length);
            var target=ServerTarget.ForJoin(endpoint);
            if(target==null || endpoint!=target.Endpoint) return null;
            string code=Regions.FirstOrDefault(pair=>pair.Value==region || pair.Key==region).Key;
            return new Entry{Name=name,Country=country,Region=code,Players=players,Slots=max_players,Rank=rank,
                Address=target.Address.ToString(),Port=int.Parse(endpoint.Split(':')[1],CultureInfo.InvariantCulture),
                Source=schedule_source=="owner-declared"?"user":"detected",
                Wipes=new[]{new Schedule{Time=next_wipe,Kind=next_wipe_kind}}};
        }
    }
    internal bool Partial;
    internal DateTime Updated;
    internal readonly Dictionary<string,Wipe> Servers=new Dictionary<string,Wipe>();

    static bool Timestamp(string value,out DateTime utc) {
        return DateTime.TryParseExact(value,new[]{"yyyy-MM-dd'T'HH:mm:ss'Z'","yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"},
            CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out utc);
    }
    static bool PublicIP(IPAddress ip) {
        var b=ip.GetAddressBytes();
        return b[0]!=10 && !(b[0]==172 && b[1]>=16 && b[1]<=31) && !(b[0]==192 && b[1]==168) &&
            !(b[0]==169 && b[1]==254) && !(b[0]==100 && b[1]>=64 && b[1]<=127) &&
            !(b[0]==198 && (b[1]==18 || b[1]==19)) && b[3]!=255;
    }
    internal static WipeBoard Read(Stream stream,DateTime now) {
        var settings=new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=1500000};
        var raw=(WipeBoard)new DataContractJsonSerializer(typeof(WipeBoard),settings).ReadObject(stream);
        return Build(raw,now,false);
    }
    static WipeBoard Build(WipeBoard raw,DateTime now,bool partial) {
        var board=new WipeBoard{Partial=partial};
        if(raw==null || raw.data==null || !Timestamp(raw.fetchedAt,out board.Updated) ||
            board.Updated<now.AddHours(-1) || board.Updated>now.AddMinutes(5))
            throw new InvalidDataException("Wipe schedule missing or out of date. Check your PC clock.");
        foreach(var entry in raw.data) {
            if(entry==null || string.IsNullOrWhiteSpace(entry.Name) || entry.Players<0 || entry.Slots<0) continue;
            var endpoint=entry.Address+":"+entry.Port;
            var target=ServerTarget.ForJoin(endpoint);
            if(target==null || target.Endpoint!=endpoint || !PublicIP(target.Address) || board.Servers.ContainsKey(endpoint)) continue;
            string name=Regex.Replace(entry.Name,@"[\p{C}\s]+"," ").Trim();
            if(name.Length==0) continue;
            var item=new Wipe{
                Name=name.Substring(0,Math.Min(name.Length,110)),Target=target,
                Country=Regex.IsMatch(entry.Country??"",@"\A[A-Z]{2}\z")?entry.Country:"—",
                Players=entry.Players,Slots=entry.Slots,Rank=entry.Rank,Region=entry.Region??"",
                Declared=entry.Source=="user" || entry.Source=="query"};
            if(entry.Wipes!=null) foreach(var wipe in entry.Wipes) {
                DateTime stamp;
                if(wipe==null || !Timestamp(wipe.Time,out stamp) || stamp<=now || stamp>now.AddDays(7)) continue;
                if(item.Utc!=DateTime.MinValue && stamp>=item.Utc) continue;
                item.Utc=stamp;
                item.Kind=wipe.Kind=="full"?"Full":wipe.Kind=="map"?"Map":wipe.Kind=="bp"?"BP":"Wipe";
            }
            if(!partial || item.Utc>now) board.Servers.Add(endpoint,item);
        }
        return board;
    }
    internal static WipeBoard Download() {return Download(Request);}
    internal static WipeBoard Download(Func<string,Stream> open) {
        try {
            using(var input=open(Feed)) {
                var full=Read(input,DateTime.UtcNow);
                if(full.Servers.Count>0) return full;
            }
        } catch(InvalidDataException) {Activity.Warn("Wipe directory unavailable. Trying schedule.");}
          catch(SerializationException) {Activity.Warn("Wipe directory format changed. Trying schedule.");}
        // The raw directory may lag behind the upcoming-wipes endpoint.
        // Keep both queries global so region and search preferences stay local.
        WipeBoard result=null;
        foreach(string order in new[]{"time","players"}) {
            try {
                using(var input=open(Upcoming+order)) {
                    var page=(SchedulePage)new DataContractJsonSerializer(typeof(SchedulePage)).ReadObject(input);
                    if(page==null || page.wipes==null || page.wipes.Length>100) continue;
                    var valid=Build(new WipeBoard{fetchedAt=page.as_of,
                        data=page.wipes.Where(x=>x!=null).Select(x=>x.Normalize()).ToArray()},DateTime.UtcNow,true);
                    if(valid.Servers.Count==0) continue;
                    if(result==null) result=valid;
                    else foreach(var pair in valid.Servers)
                        if(!result.Servers.ContainsKey(pair.Key)) result.Servers.Add(pair.Key,pair.Value);
                }
            } catch(Exception ex) {
                if(!(ex is IOException || ex is InvalidDataException || ex is WebException || ex is SerializationException)) throw;
                Activity.Warn("Wipe schedule "+order+" unavailable "+ex.GetType().Name);
            }
        }
        if(result==null) throw new InvalidDataException("No recent wipe schedule available.");
        return result;
    }
    static Stream Request(string url) {
        var request=(HttpWebRequest)WebRequest.Create(url);
        request.UserAgent="RustOptimizer/"+Release.Number+" (Windows desktop Rust wipe calendar)";
        request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        request.AllowAutoRedirect=false;
        request.Timeout=request.ReadWriteTimeout=12000;
        using(var response=(HttpWebResponse)request.GetResponse())
        using(var input=response.GetResponseStream())
        using(var data=new MemoryStream()) {
            int read;
            var buffer=new byte[8192];
            while((read=input.Read(buffer,0,buffer.Length))>0) {
                if(data.Length+read>24*1024*1024) throw new InvalidDataException("Server directory exceeded 24 MB.");
                data.Write(buffer,0,read);
            }
            return new MemoryStream(data.GetBuffer(),0,(int)data.Length,false);
        }
    }
}

internal sealed class JoinPlan {
    internal readonly ServerTarget Target;
    internal readonly DateTime Due;
    internal readonly bool InGame;
    internal JoinPlan(ServerTarget target,DateTime due,bool inGame) {
        if(target==null || !target.Endpoint.Contains(":")) throw new ArgumentException("Enter an IPv4 address with the game port.");
        Target=target; Due=due; InGame=inGame;
    }
    internal string SteamArguments {get{return "-applaunch 252490 +connect "+Target.Endpoint;}}
    internal static DateTime ParseLocal(string value,TimeZoneInfo zone) {
        DateTime time;
        if(!DateTime.TryParseExact(value.Trim(),new[]{"yyyy-MM-dd HH:mm","yyyy-MM-dd HH:mm:ss"},
            CultureInfo.InvariantCulture,DateTimeStyles.None,out time) || zone.IsInvalidTime(time) || zone.IsAmbiguousTime(time))
            throw new ArgumentException("Enter an unambiguous local date and time using yyyy-MM-dd HH:mm:ss.");
        return TimeZoneInfo.ConvertTimeToUtc(time,zone);
    }
    internal void Check(DateTime now,bool running) {
        if(now>Due.AddSeconds(5)) throw new IOException("Join window missed. Check the server and use Join now.");
        if(running!=InGame) throw new IOException("Rust opened or closed after you armed the timer. Choose Join now to retry.");
    }
    internal static async Task WaitUntil(DateTime time,CancellationToken cancel) {
        while(true) {
            cancel.ThrowIfCancellationRequested();
            double left=(time-DateTime.UtcNow).TotalMilliseconds;
            if(left<=0) return;
            await Task.Delay((int)Math.Min(1000,Math.Ceiling(left)),cancel);
        }
    }
}
}
