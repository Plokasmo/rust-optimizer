using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace RustV3 {
// The live controller only requests a normal shutdown, never terminates a process.
internal sealed class SteamClient {
    internal Func<bool> Open=IsOpen,Playing=IsPlaying;
    internal Action<string> Request;
    internal Func<int,Task> Wait=ms=>Task.Delay(ms);
    internal SteamClient(string exe,Action<ProcessStartInfo> launch) {
        Request=args=>{
            if(string.IsNullOrEmpty(exe) || !File.Exists(exe)) throw new IOException("Steam.exe was not found.");
            launch(new ProcessStartInfo(exe,args){UseShellExecute=false});
        };
    }
    static bool IsOpen() {
        var all=Process.GetProcessesByName("steam");
        foreach(var p in all) p.Dispose();
        return all.Length>0;
    }
    static bool IsPlaying() {
        try {
            return Convert.ToInt64(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0))!=0;
        } catch {return false;}
    }
    internal async Task WaitForExit() {
        for(int i=0;i<80;i++) {
            await Wait(500);
            if(Open()) continue;
            await Wait(1000);
            if(!Open()) return;
        }
        throw new IOException("Steam did not exit in time. Finish downloads and cloud sync, then exit Steam normally and try again.");
    }
}

/// <summary>Builds a reviewable batch of Windows and Steam changes. Applying a
/// batch can require rollback. A restore attempts remaining items even when one
/// fails, so each failure needs its own report.</summary>
internal sealed class Recommended {
    sealed class Item {
        public WindowsOption Option;
        public object Before,After;
    }
    readonly List<Item> changes=new List<Item>();
    readonly List<string> skipped=new List<string>();
    readonly bool undo,restart,changePower;
    readonly SteamAccount.Edit edit;
    readonly SteamClient steam;
    readonly Func<bool> game;
    internal readonly string Summary;
    internal bool Restart {get{return restart;}}
    internal bool HasWork {get{return changes.Count!=0 || changePower || edit!=null && (edit.Changed || undo);}}
    internal string Skips {get{return string.Join("\n",skipped);}}
    internal Recommended(bool restore,WindowsOption[] windows,bool power,SteamAccount account,string flags,SteamClient client,Func<bool> playing,bool ferrite=false) {
        undo=restore;changePower=power;steam=client;game=playing;
        if(game()) throw new IOException("Close Rust before changing Steam launch options.");
        if(!undo && account==null) throw new IOException("Launch Rust from Steam once, then use Refresh to detect your Steam account.");
        var lines=new StringBuilder();
        foreach(var pref in windows.Where(p=>p!=null)) {
            if(undo && !pref.HasBackup) continue;
            try {
                object before=pref.Current(),after=undo?pref.Original():pref.Desired(before);
                if(!undo && object.Equals(before,after)) continue;
                if(pref.HasBackup && (!undo || !object.Equals(before,after) && !object.Equals(before,pref.Desired(after))))
                    throw new IOException("A newer Windows preference was preserved. Check the individual Undo button.");
                changes.Add(new Item{Option=pref,Before=before,After=after});
                string label=pref.Name=="Stop background recording"?"Xbox background recording":
                    pref.Name=="Enable Game Mode"?"Game Mode":pref.Gpu?"Rust GPU preference":pref.Name;
                lines.AppendLine("•  "+label+"    "+pref.Describe(before)+" → "+pref.Describe(after));
                if(!undo) lines.AppendLine(pref.Warning);
                lines.AppendLine();
            } catch(Exception e) {
                if(!undo) throw;
                skipped.Add(pref.Name+" — "+e.Message);
            }
        }
        if(!undo && windows.Any(x=>x==null)) skipped.Add("GPU preference unavailable. Select a Rust installation with RustClient.exe.");
        if(changePower) lines.AppendLine(undo?"•  Turn off the temporary power plan and restore any pending plan.\n":
            "•  Use High performance while Rust and this optimizer run together.\nThis affects all apps. Heat, fan noise and battery drain can increase.\n");
        if(account!=null && (!undo || account.Saved)) {
            try {edit=account.Review(flags,undo,ferrite);}
            catch(Exception e) {
                if(!undo) throw;
                skipped.Add("Steam — "+e.Message);
            }
        }
        if(edit!=null) {
            lines.AppendLine("Steam account "+account.Id+"   /   Rust");
            if(edit.Changed) {
                restart=steam.Open();
                if(restart && steam.Playing()) throw new IOException("A Steam game is running. Close it before applying this change.");
                if(ferrite) {
                    lines.AppendLine("Current launch options");
                    lines.AppendLine(string.IsNullOrWhiteSpace(edit.Before)?"(Empty)":edit.Before);
                    lines.AppendLine(undo?"Restore original launch options":"New launch options");
                } else lines.AppendLine(undo?"Restore the original launch options.":"These options apply every time Steam starts Rust. Resolution, frame cap and camera feel may change. A larger GC buffer uses more RAM.");
                lines.AppendLine(edit.After==null?"(Remove the launch options entry)":edit.After==""?"(Empty)":edit.After);
                if(restart) lines.Insert(0,"Steam will exit and reopen. Finish games, downloads and cloud sync first. An interruption could lose unsynced progress.\n\n");
            } else lines.AppendLine("Launch options already match. Steam will stay as it is.");
        }
        if(skipped.Count>0) lines.Append("\nSkipped\n"+Skips);
        Summary=lines.ToString().Trim();
    }
    void Commit(Action power) {
        if(game() || edit!=null && edit.Changed && steam.Open()) throw new IOException("Rust or Steam opened during review. Try again after it closes.");
        if(edit!=null && edit.Changed && edit.Account.Read().Flags!=edit.Before)
            throw new IOException("Steam updated the launch options. Review the new values and try again.");
        var applied=new Stack<Item>();
        try {
            foreach(var item in changes) {
                try {
                    item.Option.Change(undo,item.Before);
                    Activity.Log((undo?"Undo ":"Apply ")+item.Option.Name);
                    applied.Push(item);
                } catch(Exception e) {
                    if(!undo) {
                        if(item.Option.HasBackup && object.Equals(item.Option.Current(),item.After)) applied.Push(item);
                        throw;
                    }
                    Activity.Error("Restore Windows preference",e);
                    skipped.Add(item.Option.Name+" — "+e.Message);
                }
            }
            if(edit!=null && (edit.Changed || undo)) {
                try {edit.Account.Commit(edit,()=>steam.Open() || game());Activity.Log(undo?"Restored Steam options":"Saved Steam options");}
                catch(Exception e) {
                    if(!undo) throw;
                    Activity.Error("Restore Steam options",e);
                    skipped.Add("Steam — "+e.Message);
                }
            }
            if(changePower) power();
        } catch(Exception e) {
            if(undo) throw;
            var failures=new List<string>();
            foreach(var item in applied) {
                try {item.Option.Change(true,item.After);Activity.Log("Rolled back "+item.Option.Name);}
                catch(Exception rollback) {Activity.Error("Rollback Windows preference",rollback);failures.Add(item.Option.Name);}
            }
            string issue=failures.Count==0?"No new Windows preferences were kept.":"Use Restore all for "+string.Join(", ",failures)+".";
            throw new IOException(e.Message+"\n"+issue,e);
        }
    }
    internal async Task Run(Action power) {
        if(game()) throw new IOException("Close Rust before applying changes.");
        bool reopen=false;
        try {
            if(restart && steam.Open()) {
                if(steam.Playing()) throw new IOException("A Steam game started during review. Close it and try again.");
                steam.Request("-shutdown");Activity.Log("Steam shutdown requested");
                reopen=true;
                await steam.WaitForExit();
            }
            Commit(power);
        } finally {
            if(reopen && !steam.Open()) {
                try {steam.Request("-silent");Activity.Log("Steam restart requested");}
                catch {skipped.Add("Reopen Steam manually. The automatic restart failed.");}
            }
        }
    }
}

internal partial class Optimizer {
    SteamAccount account;
    SteamAccount[] accounts;
    Func<SteamAccount[]> findAccounts;
    SteamClient client;
    Func<bool,string,bool> confirmBatch;
    Action<string> batchWarning;
    bool savingPc;
    Button applyPc,restorePc,pickAccount;
    TextBlock accountState;
    void DetectAccounts() {
        string exe=Game.SteamExe();
        client=new SteamClient(exe,launchSteam);
        accounts=findAccounts();
        account=accounts.FirstOrDefault();
    }
    void BuildBatchBar(StackPanel parent) {
        findAccounts=()=>SteamAccount.Find(home,Game.SteamExe());
        batchWarning=Alert;
        confirmBatch=(undo,details)=>BatchDialog(undo,details).ShowDialog()==true;
        accountState=Label("",14,true);
        pickAccount=ActionButton("Switch",()=>{
            account=accounts[(Array.IndexOf(accounts,account)+1)%accounts.Length];UpdatePcPage();
        });
        pickAccount.ToolTip="Select the next Steam account that has Rust.";
        applyPc=ActionButton("Apply recommended",()=>RunBatch(false),"Primary");
        restorePc=ActionButton("Restore all",()=>RunBatch(true));
        restorePc.ToolTip="Restore Windows, any Ethernet backup, the session power plan and this Steam account’s Rust options. Graphics backups are separate.";
        applyPc.ToolTip="Review Windows changes and save your previewed Rust options to Steam.";
        if(Release.Store) {
            restorePc.ToolTip="Restore this app’s temporary power plan and Steam changes. Windows Settings changes are separate.";
            applyPc.ToolTip="Review the temporary power plan and Steam launch options.";
        }
        parent.Children.Add(Pair(Pair(accountState,pickAccount),Strip(restorePc,applyPc),12));
    }
    void UpdateBatchBar() {
        if(accounts==null) DetectAccounts();
        bool ready=!active && !queued && !comparing && !savingPc;
        pickAccount.Visibility=accounts.Length>1?Visibility.Visible:Visibility.Collapsed;
        pickAccount.Margin=new Thickness(0,0,12,0);
        restorePc.IsEnabled=ready && (armed || power.Pending || ethernet.Pending || options.Any(w=>w!=null && w.HasBackup) || account!=null && account.Saved);
        applyPc.IsEnabled=ready && account!=null && Valid && CapValid;
        accountState.Text=active || queued?"Close Rust and finish queued changes first.":account==null?"Launch Rust once in Steam, then refresh.":
            (accounts.Length==1?"Windows + Steam":"Steam account "+account.Id)+"   /   "+(account.Saved?"Launch options backed up":"Review before saving");
        accountState.ToolTip=account==null?"Could not find a readable Rust entry in Steam.":"Steam account "+account.Id;
    }
    Window BatchDialog(bool undo,string details) {
        StackPanel list;
        var dialog=Dialog(newEngine?(undo?"Restore Steam launch options?":"Save Ferrite launch options?"):
            undo?"Restore Windows and Steam?":"Apply Windows and Steam changes?",
            newEngine?(undo?"Restore the original launch options for this account. Game settings stay as they are.":
            "Steam uses this line for every Rust launch, including Unity. This replaces earlier optimizer options and removes recognized legacy switches. You can restore the original line here."):
            undo?"Restore the saved preferences for this installation and Steam account. Game graphics backups stay separate.":
            Release.Store?"Review Steam launch options and the optional session power plan. Changes you made directly in Windows Settings stay separate.":
            "Game Mode and recording affect all games on this Windows account. Changes persist until restored, except the session power plan. FPS gains vary.",
            out list,newEngine?(undo?"Restore Steam":"Save to Steam"):undo?"Restore all":"Apply & save");
        dialog.Width=Math.Min(740,SystemParameters.WorkArea.Width-24);
        dialog.Height=Math.Min(undo?585:740,SystemParameters.WorkArea.Height-30);
        foreach(string line in details.Replace("\r","").Split('\n')) {
            if(line=="") {list.Children.Add(new Border{Height=12});continue;}
            bool risk=line.StartsWith("Steam will") || line==ReconnectWarning || line=="Skipped";
            bool heading=line.StartsWith("•") || line.StartsWith("Steam account");
            var body=Label(line,14,risk || heading);
            body.Margin=new Thickness(0,0,10,2);
            if(risk) {
                body.Foreground=ColorOf("FFBF77");
                list.Children.Add(new Border{Child=body,Background=ColorOf("30251D"),Padding=new Thickness(12,9,10,9),CornerRadius=new CornerRadius(5)});
            } else if(line.StartsWith("-") || line.StartsWith("+")) {
                body.FontFamily=new System.Windows.Media.FontFamily("Consolas");
                body.Foreground=ColorOf("F0EDEB");
                list.Children.Add(new Border{Child=body,Background=ColorOf("101114"),Margin=new Thickness(0,6,0,0),Padding=new Thickness(12,10,8,8),CornerRadius=new CornerRadius(5)});
            } else list.Children.Add(body);
        }
        return dialog;
    }
    async void RunBatch(bool undo,bool ferrite=false) {
        if(savingPc || queued || comparing || active) return;
        try {
            savingPc=true;
            if(ferrite!=newEngine || NewEngine.Installed(configPath)!=ferrite)
                throw new IOException("Rust changed engine. Scan again before saving to Steam.");
            if(ferrite && !undo && (store==null || EngineFlags=="")) throw new IOException("Scan again to check the available Ferrite settings.");
            var job=ferrite?new Recommended(undo,new WindowsOption[0],false,account,undo?null:EngineFlags,client,running,true):
                new Recommended(undo,options,undo?armed || power.Pending:powerSwitch.IsEnabled && !armed,
                    account,undo?null:PlayFlags(true),client,running);
            EthernetTuning.Change network=null;
            string networkIssue="";
            if(undo && !ferrite && ethernet.Pending) {
                try {network=ethernet.Read();}
                catch(Exception e) {networkIssue=e.Message;}
            }
            if(!job.HasWork && network==null) {
                if(networkIssue!="") {batchWarning(networkIssue);return;}
                if(job.Skips!="") batchWarning(job.Skips);else Flash(undo?"No backups to restore.":ferrite?"Steam already uses these options.":"Windows and Steam already match these settings.");
                return;
            }
            string details=network!=null?"•  Restore Ethernet on "+network.Description+"\n"+ReconnectWarning+"\n\n":networkIssue==""?"":networkIssue+"\n\n";
            if(!confirmBatch(undo,details+job.Summary)) {Activity.Log("Batch canceled");return;}
            Activity.Log((undo?"Restore ":"Apply ")+(ferrite?"Ferrite startup":"PC and Steam")+" confirmed");
            ((UIElement)win.Content).IsEnabled=false;
            Flash(job.Restart?"Waiting for Steam to exit normally…":"Saving preferences…");
            await job.Run(()=>{
                if(undo) power.End();
                armed=!undo;
                powerObserved=active;
            });
            if(network!=null) {
                Flash("Waiting for Windows approval to restore Ethernet…");
                try {await Task.Run(()=>ethernet.Commit(network,true));}
                catch(Exception e) {networkIssue="Ethernet — "+e.Message;}
            }
            string skipped=(job.Skips+"\n"+networkIssue).Trim();
            Activity.Log(skipped.Length>0?"Batch completed with exceptions":"Batch completed");
            if(skipped.Length>0) batchWarning("Finished with the following exceptions.\n\n"+skipped);
            Flash(skipped.Length>0?"Finished with exceptions. Check the individual settings.":ferrite?
                (undo?"Original Steam launch options restored.":"Saved launch options to Steam. Use Save settings for the graphics profile."):undo?
                "Windows and Steam restored. Game graphics and commands are unchanged.":
                "Windows and Steam settings saved. Launch Rust from Steam or Optimize & play.");
        } catch(Exception e) {Activity.Error("PC and Steam",e);message="";batchWarning(e.Message);}
        finally {
            savingPc=false;
            ((UIElement)win.Content).IsEnabled=true;
            State();
        }
    }
    // When Steam has a saved line, use it once. Do not silently override a changed resolution.
    string LaunchArguments(bool optimize) {
        if(newEngine) {
            if(!optimize) return "";
            string requested=EngineFlags;
            if(requested=="") return "";
            // Steam launches the active account, even if a different account was edited.
            var currentAccount=findAccounts().FirstOrDefault();
            if(currentAccount==null) return " "+requested;
            if(currentAccount.Saved) {
                if(currentAccount.Review(requested,false,true).Changed)
                    throw new IOException("Your saved Steam options differ from this profile. Open Steam startup to save the new options or restore the original line.");
                return "";
            }
            string missing=SteamConfig.MissingStartup(currentAccount.Read().Flags,requested);
            return missing==""?"":" "+missing;
        }
        string flags=PlayFlags(optimize);
        string folder=Path.Combine(home,"Steam");
        if(!Directory.Exists(folder) || !Directory.EnumerateFiles(folder,"*.undo").Any()) return " "+flags;
        if(accounts==null) DetectAccounts();
        if(account==null || !account.Saved) return " "+flags;
        var current=account.Review(flags,false);
        if(optimize?current.Changed:!(current.Before??"").Contains(flags))
            throw new IOException("Your selections differ from Steam’s saved options. Use PC & Steam → Apply recommended to update them, or Restore all to return to one-time launches.");
        return "";
    }
}
}
