using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.ComponentModel;

namespace RustV3 {
internal sealed class LinkScore {
    internal readonly int Bits;
    internal int Sent,Received,Pairs;
    long total,variation;
    internal LinkScore(int bits) {Bits=bits;}
    internal int Missed {get{return Sent-Received;}}
    internal double Average {get{return (double)total/Received;}}
    internal double Jitter {get{return (double)variation/Pairs;}}
    internal double Cost {get{return Average+2*Jitter;}}
    internal string Metrics {
        get {return Average.ToString("0.0")+" ms avg    "+Jitter.ToString("0.0")+" ms jitter    "+
            (100.0*Missed/Sent).ToString("0.#")+"% loss  ("+Missed+"/"+Sent+")";}
    }
    internal void AddPass(int[] replies,int expected=LinkBenchmark.Samples) {
        if(replies.Length!=expected || replies.Count(x=>x>=0)<replies.Length/2+1)
            throw new IOException("Too few ping replies from the selected host to rank the settings reliably.");
        int last=-1;
        foreach(int ms in replies) {
            Sent++;
            if(ms<0) continue;
            total+=ms;Received++;
            if(last>=0) {variation+=Math.Abs(last-ms);Pairs++;}
            last=ms;
        }
    }
}

internal sealed class LinkBenchmark {
    internal const int Samples=25;
    internal readonly int Supported,Initial;
    internal readonly Guid Id;
    internal readonly ServerTarget Target;
    internal readonly LinkScore[] Rows;
    internal LinkBenchmark(Guid id,int supported,int initial,ServerTarget target) {
        if(target==null) throw new ArgumentNullException("target");
        Target=target;
        if(id==Guid.Empty || supported<1 || supported>3 || (initial&supported)!=initial)
            throw new ArgumentException("No supported Ethernet settings found.");
        Id=id;Initial=initial;Supported=supported;
        Rows=new[]{0,1,3,2}.Where(x=>(x&supported)==x).Select(x=>new LinkScore(initial^x)).ToArray();
    }
    internal string Label(int bits) {
        var labels=new List<string>();
        if((Supported&1)!=0) labels.Add("Moderation "+((bits&1)!=0?"on":"off"));
        if((Supported&2)!=0) labels.Add("EEE "+((bits&2)!=0?"on":"off"));
        return string.Join("  /  ",labels);
    }
    internal LinkScore Run(Action<int> set,Func<int[]> sample,Action<string> progress) {
        int step=0;
        var sequence=Rows.Concat(Rows.Reverse());
        foreach(var row in sequence) {
            progress("Pass "+(++step)+" of "+(Rows.Length*2)+"    "+Label(row.Bits));
            set(row.Bits);
            row.AddPass(sample());
        }
        var best=Rows.OrderBy(r=>r.Missed).ThenBy(r=>r.Cost).First();
        if(best.Missed==Rows[0].Missed && Rows[0].Cost-best.Cost<1) best=Rows[0];
        progress("Verifying connection    "+Label(best.Bits));
        set(best.Bits);
        return best;
    }
}

internal sealed partial class EthernetTuning {
    [DllImport("iphlpapi.dll")] static extern int GetBestInterface(uint address,out uint index);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe,out uint id);
    static bool OnRoute(Guid id,IPAddress address) {
        uint index;
        if(GetBestInterface(BitConverter.ToUInt32(address.GetAddressBytes(),0),out index)!=0) return false;
        try {
            var card=NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n=>n.NetworkInterfaceType==NetworkInterfaceType.Ethernet &&
                n.OperationalStatus==OperationalStatus.Up && string.Equals(n.Id.Trim('{','}'),id.ToString(),StringComparison.OrdinalIgnoreCase));
            var ipv4=card==null?null:card.GetIPProperties().GetIPv4Properties();
            return ipv4!=null && ipv4.Index==index;
        } catch(NetworkInformationException) {return false;}
    }
    static int ReadByte(NamedPipeServerStream pipe) {
        var data=new byte[1];
        var read=pipe.ReadAsync(data,0,1);
        if(!read.Wait(45000) || read.Result!=1) throw new IOException("The adapter helper stopped responding.");
        return data[0];
    }
    internal static int PingOnce(Ping p,IPAddress address) {
        try {
            var reply=p.Send(address,800);
            if(reply.Status==IPStatus.Success && reply.Address.Equals(address)) return (int)reply.RoundtripTime;
        } catch(PingException) {}
        return -1;
    }
    static void Check(CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(Game.Running()) throw new IOException("Rust started during the test.");
    }
    static void Ready(LinkBenchmark test,CancellationToken token) {
        var address=test.Target.Address;
        var sw=Stopwatch.StartNew();
        using(var ping=new Ping()) {
            int good=0;
            while(sw.Elapsed.TotalSeconds<30) {
                Check(token);
                if(OnRoute(test.Id,address) && PingOnce(ping,address)>=0) {
                    if(++good>=3) return;
                } else good=0;
                token.WaitHandle.WaitOne(450);
            }
        }
        throw new IOException("No stable Ethernet replies from "+address+". The host may block ICMP. Check your route or choose another target.");
    }
    static int[] Sample(LinkBenchmark test,CancellationToken token) {
        var address=test.Target.Address;
        var samples=new int[LinkBenchmark.Samples];
        using(var ping=new Ping()) {
            for(int i=0;i<samples.Length;i++) {
                token.ThrowIfCancellationRequested();
                if(!OnRoute(test.Id,address)) throw new IOException("Network route changed. Results were discarded.");
                samples[i]=PingOnce(ping,address);
                token.WaitHandle.WaitOne(250);
            }
        }
        Check(token);
        return samples;
    }
    // A previous manual change or benchmark can already own part of the backup.
    internal Change FirstState(LinkBenchmark test,Change previous) {
        if(previous!=null && (previous.Id!=test.Id || (previous.Mask&test.Supported)!=previous.Mask))
            throw new IOException("Restore the existing Ethernet backup before testing a different adapter or driver.");
        int first=previous==null?test.Initial:(test.Initial&~previous.Mask)|previous.Original;
        return new Change(test.Id,test.Supported,first);
    }
    internal void SaveWinner(Change first,int winner) {
        int changed=first.Original^winner;
        SaveBackup(changed==0?null:new Change(first.Id,changed,first.Original&changed),true);
    }
    internal LinkScore Benchmark(LinkBenchmark test,Action<string> progress,CancellationToken token) {
        var previous=Pending?Read():null;
        var first=FirstState(test,previous);
        progress("Checking the Ethernet route and replies from "+test.Target.Address+"…");
        Ready(test,token);
        var session=Guid.NewGuid();
        progress("Waiting for Windows approval…");
        using(var pipe=new NamedPipeServerStream(session.ToString("N"),PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)) {
            var connection=pipe.WaitForConnectionAsync();
            Process helper;
            try {helper=StartHelper(test.Id,test.Supported,test.Initial,session);}
            catch(Win32Exception ex) {
                if(ex.NativeErrorCode==1223) throw new OperationCanceledException("Windows approval canceled. No adapter changes.");
                throw;
            }
            using(helper) {
                bool saved=false;
                LinkScore best;
                try {
                    var clock=Stopwatch.StartNew();
                    while(!connection.Wait(100)) {
                        token.ThrowIfCancellationRequested();
                        if(helper.HasExited) throw Failure(helper.ExitCode);
                        if(clock.Elapsed.TotalSeconds>30) throw new IOException("Windows could not start the adapter test.");
                    }
                    uint pid;
                    if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out pid) || pid!=helper.Id || ReadByte(pipe)!=8+test.Initial)
                        throw new IOException("Could not verify the adapter session.");
                    Check(token);
                    SaveBackup(first,previous!=null);
                    saved=true;
                    var backup=Read();
                    if(backup.Id!=first.Id || backup.Mask!=first.Mask || backup.Original!=first.Original)
                        throw new IOException("Ethernet backup verification failed.");
                    best=test.Run(bits=>{
                        Check(token);
                        pipe.WriteByte((byte)bits);
                        if(ReadByte(pipe)!=bits) throw new IOException("Driver state could not be verified.");
                        Ready(test,token);
                    },()=>Sample(test,token),progress);
                    Check(token);
                    pipe.WriteByte(4);
                    if(!helper.WaitForExit(15000) || helper.ExitCode!=0) throw new IOException("The driver did not confirm the winning settings.");
                } catch(Exception e) {
                    pipe.Dispose();
                    if(!saved) throw;
                    progress("Restoring the starting Ethernet settings…");
                    if(!helper.WaitForExit(60000) || helper.ExitCode!=20)
                        throw new IOException(e.Message+" Automatic recovery could not be verified. Use Restore Ethernet.");
                    SaveBackup(previous,true);
                    throw new IOException((e is OperationCanceledException?"Test stopped.":e.Message)+" Starting settings restored.");
                }
                SaveWinner(first,best.Bits);
                return best;
            }
        }
    }
}
}
