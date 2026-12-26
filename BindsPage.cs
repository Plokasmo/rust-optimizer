using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RustV3 {
internal partial class Optimizer {
    ComboBox bindRecipe,bindKey,bindQuantity;
    TextBlock bindHelp,bindCurrent,bindPreview,bindMode,bindHint;
    Button bindSave,bindCopy,bindUndo,bindFree;
    TextBox commandEntry;
    StackPanel terminal;
    Border terminalPanel,bindTips;
    ScrollViewer commandScroll;
    readonly List<string> commandHistory=new List<string>();
    int historyPosition;
    bool bindingUi,bindLive;
    string bindSource;
    BindLine pendingBind;
    KeyFile keySnapshot;
    CancellationTokenSource bindSending;
    static readonly FontFamily ConsoleFont=new FontFamily("Consolas");
    const string CommandHelp="bind h bandage 2   •   bind p tc   •   bind x run\nbind f1 combatlog   •   bind h clear   •   perf 1\nbind mouse4 +hoverloot   •   ↑ for history";

    void BuildBinds() {
        var root=Get<StackPanel>("BindPage");
        bindUndo=ActionButton("Undo bind",UndoBind);
        var reload=ActionButton("Reload keys",LoadBinds,"Flat");
        root.Children.Add(Pair(Label("Key bindings",22,true),Strip(reload,ActionButton("Saved keys",ShowSavedKeys),bindUndo),10));
        var columns=Columns(root,0.88,1.12);
        var left=Card(columns);
        var right=Card(columns,2);
        terminalPanel=(Border)right.Parent;
        var tips=Card(columns,2);
        bindTips=(Border)tips.Parent;
        tips.Children.Add(Label("Set up a shortcut",19,true));
        tips.Children.Add(Rule());
        tips.Children.Add(Label("1   Choose an action",15,true));
        tips.Children.Add(Label("For crafting, choose how many items one press should add to the queue.",14));
        tips.Children.Add(Rule());
        tips.Children.Add(Label("2   Pick a key",15,true));
        tips.Children.Add(Label("Find free key checks your saved controls. Saved keys shows what you already use.",14));
        tips.Children.Add(Rule());
        tips.Children.Add(Label("3   Review and save",15,true));
        tips.Children.Add(Label("Close Rust for a backup. With Rust open, confirm the command and check the result in F1.",14));
        bindRecipe=SightCombo("Choose an action",BindRecipe.All.Select(r=>r.Name).ToArray());
        bindKey=SightCombo("Shortcut key",BindLine.Keys.Select(k=>k=="mouse4"?"Mouse 4 · front":k=="mouse3"?"Mouse 3 · rear":k.ToUpperInvariant()).ToArray());
        bindQuantity=SightCombo("Items per press",Enumerable.Range(1,10).Select(n=>n.ToString()).ToArray());
        bindQuantity.MinWidth=bindKey.MinWidth=72;
        bindQuantity.SelectedIndex=0;
        bindFree=ActionButton("Find free key",FindFreeKey,"Flat");
        bindFree.Padding=new Thickness(6,3,6,3);
        left.Children.Add(Pair(Label("Action",15,true),bindFree,8));
        left.Children.Add(bindRecipe);
        var fields=Columns(left,1,1);
        fields.Margin=new Thickness(0,12,0,9);
        var keys=new StackPanel();var counts=new StackPanel();
        fields.Children.Add(keys);Grid.SetColumn(counts,2);fields.Children.Add(counts);
        var keyLabel=Label("Key");var amount=Label("Items per press");
        amount.Margin=keyLabel.Margin=new Thickness(0,0,0,5);
        keys.Children.Add(keyLabel);keys.Children.Add(bindKey);
        counts.Children.Add(amount);counts.Children.Add(bindQuantity);
        bindHelp=Label("",14);bindHelp.MinHeight=42;left.Children.Add(bindHelp);
        var shortcuts=new WrapPanel();
        foreach(var shortcut in new[]{SightButton("Hover Loot",()=>PickBind(Array.FindIndex(BindRecipe.All,r=>r.Action=="+hoverloot"))),
            SightButton("Bandage",()=>PickBind(0)),SightButton("TC",()=>PickBind(1)),SightButton("Auto-run",()=>PickBind(6)),SightButton("F1 log",()=>PickBind(8))}) {
            shortcut.Padding=new Thickness(7,6,7,6);shortcut.Margin=new Thickness(0,0,5,4);shortcuts.Children.Add(shortcut);
        }
        shortcuts.Margin=new Thickness(0,8,0,0);left.Children.Add(shortcuts);
        var mode=Label("PREVIEW ONLY",11,true);mode.Foreground=ColorOf("FFA48F");
        right.Children.Add(Pair(Label("F1 terminal",17,true),mode,9));
        terminal=new StackPanel();
        commandScroll=new ScrollViewer{Content=terminal,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Height=91};
        right.Children.Add(new Border{Background=ColorOf("101114"),Child=commandScroll,Padding=new Thickness(10,7,5,7)});
        commandEntry=new TextBox{Style=(Style)win.Resources[typeof(TextBox)],MaxLength=120,FontFamily=ConsoleFont,
            FontSize=14,FontWeight=FontWeights.Normal,Background=ColorOf("101114"),Padding=new Thickness(9,7,9,7)};
        AutomationProperties.SetName(commandEntry,"F1 command. Press Enter to preview, up or down for history.");
        commandEntry.ToolTip="Enter previews one command. Type help for examples. No command runs on Enter.";
        commandEntry.PreviewKeyDown+=CommandKey;
        commandEntry.TextChanged+=(s,e)=>{if(!bindingUi) {pendingBind=null;BindState();}};
        var entry=Pair(commandEntry,ActionButton("Preview",PreviewCommand),9);
        entry.Margin=new Thickness(0,7,0,9);((Button)entry.Children[0]).Margin=new Thickness(8,0,0,0);
        right.Children.Add(entry);
        right.Children.Add(Strip(SightButton("Combat log",()=>RunPreview("combatlog")),SightButton("Ping",()=>RunPreview("ping")),
            SightButton("FPS",()=>RunPreview("perf 1")),SightButton("Writecfg",()=>RunPreview("writecfg")),SightButton("Help",()=>RunPreview("help"))));
        TerminalLine("Type help or try one of these commands.",true);
        TerminalLine("bind h bandage 2     bind p tc\nbind mouse4 +hoverloot");
        var review=Card(root);((Border)review.Parent).Margin=new Thickness(0,14,0,0);
        bindMode=Label("",12,true);bindMode.Foreground=ColorOf("FF957F");
        bindPreview=Label("",16,true);bindPreview.FontFamily=ConsoleFont;bindPreview.Margin=new Thickness(0,4,0,0);
        var preview=new StackPanel();preview.Children.Add(bindMode);preview.Children.Add(bindPreview);
        bindSave=ActionButton("Save bind",SaveBind,"Primary");
        bindCopy=ActionButton("Copy command",CopyBind);
        review.Children.Add(Pair(preview,Strip(bindCopy,bindSave),6));
        bindCurrent=Label("",14);review.Children.Add(bindCurrent);
        bindHint=Label("");bindHint.Margin=new Thickness(0,3,0,0);review.Children.Add(bindHint);
        bindRecipe.SelectionChanged+=(s,e)=>{if(!bindingUi && bindRecipe.SelectedIndex>=0) PickBind(bindRecipe.SelectedIndex);};
        bindKey.SelectionChanged+=(s,e)=>SelectBind();
        bindQuantity.SelectionChanged+=(s,e)=>SelectBind();
        PickBind(0);
    }
    void LoadBinds() {
        bindSource=configPath;bindLive=active;
        keySnapshot=null;
        if(store!=null && File.Exists(Path.Combine(Path.GetDirectoryName(configPath),"keys.cfg"))) {
            try {keySnapshot=new KeyFile(configPath,home);}
            catch(Exception e) {Activity.Error("Read binds",e);}
        }
        BindState();
    }
    void ShowSavedKeys() {
        LoadBinds();
        if(keySnapshot==null) {Flash("No keys.cfg found. Run Rust once and use Change file.");return;}
        var saved=keySnapshot;
        StackPanel list;
        var dialog=Dialog("Saved keys","Search the bindings in keys.cfg. Live changes appear after you save in Rust. Select a key to preview replacing its action.",out list);
        var search=new TextBox{Style=(Style)win.Resources[typeof(TextBox)],MaxLength=60,Margin=new Thickness(0,0,0,12)};
        AutomationProperties.SetName(search,"Search keys and actions");
        list.Children.Add(search);
        var results=new StackPanel();list.Children.Add(results);
        Action refresh=()=>{
            results.Children.Clear();
            foreach(var name in saved.Assigned) {
                string key=name.ToLowerInvariant(),action=saved.Current(name);
                if(action=="" || (key+" "+action).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0) continue;
                var text=Label(key.ToUpperInvariant()+"    "+(action.Length>96?action.Substring(0,93)+"…":action),14,true);
                text.FontFamily=ConsoleFont;
                var choose=ActionButton("Use key",()=>{
                    bindKey.SelectedIndex=Array.IndexOf(BindLine.Keys,key);
                    SelectBind();dialog.Close();
                });
                choose.IsEnabled=bindKey.IsEnabled && key!="f1" && BindLine.Keys.Contains(key);
                results.Children.Add(Pair(text,choose,6));
            }
            if(results.Children.Count==0) results.Children.Add(Label("No saved keys match.",14));
        };
        search.TextChanged+=(s,e)=>refresh();
        refresh();dialog.Loaded+=(s,e)=>search.Focus();dialog.ShowDialog();
    }
    void PickBind(int index) {
        var item=BindRecipe.All[index];
        bindingUi=true;
        bindRecipe.SelectedIndex=index;
        bindKey.SelectedIndex=Array.IndexOf(BindLine.Keys,item.Key);
        bindKey.IsEnabled=item.Key!="f1";
        bindQuantity.IsEnabled=item.Craft;bindQuantity.SelectedIndex=0;
        ((StackPanel)bindQuantity.Parent).Visibility=item.Craft?Visibility.Visible:Visibility.Collapsed;
        bindingUi=false;
        SelectBind();
    }
    void SelectBind() {
        if(bindingUi || bindKey.SelectedIndex<0 || bindQuantity.SelectedIndex<0) return;
        var item=BindRecipe.All[bindRecipe.SelectedIndex];
        string key=BindLine.Keys[bindKey.SelectedIndex];
        if(key=="f1" && item.Key!="f1") {
            bindKey.SelectedIndex=Array.IndexOf(BindLine.Keys,item.Key);
            Flash("F1 is reserved for console actions.");
            return;
        }
        if(item.Action=="kill") key="[leftshift+"+key+"]";
        string action=item.Action==""?"\"\"":item.Action;
        if(item.Craft) action+=" "+(bindQuantity.SelectedIndex+1);
        bindHelp.Text=item.Help;bindHelp.Foreground=item.Action=="kill"?ColorOf("FFAD96"):Soft;
        SetPreview(BindLine.Parse("bind "+key+" "+action));
    }
    void FindFreeKey() {
        if(keySnapshot==null) return;
        for(int i=0;i<BindLine.Keys.Length;i++) {
            var key=BindLine.Keys[i];
            if(key.StartsWith("f") && key.Length>1) continue;
            if(keySnapshot.Current(key)!="" || keySnapshot.Current("[leftshift+"+key+"]")!="") continue;
            bindKey.SelectedIndex=i;SelectBind();return;
        }
        Flash("No free key found. Choose a key to review its current action.");
    }
    void SetPreview(BindLine line) {
        pendingBind=line;
        bindingUi=true;commandEntry.Text=line.Line;commandEntry.CaretIndex=commandEntry.Text.Length;bindingUi=false;
        BindState();
    }
    void TerminalLine(string line,bool accent=false) {
        var text=Label(line,13);
        text.FontFamily=ConsoleFont;text.Foreground=ColorOf(accent?"FF9D88":"D1D4D9");
        text.Margin=new Thickness(0,1,0,2);terminal.Children.Add(text);
        if(terminal.Children.Count>40) terminal.Children.RemoveAt(0);
        commandScroll.ScrollToEnd();
    }
    void CommandKey(object sender,KeyEventArgs e) {
        if(e.Key==Key.Enter) {e.Handled=true;PreviewCommand();return;}
        if(e.Key!=Key.Up && e.Key!=Key.Down) return;
        e.Handled=true;
        historyPosition=Math.Max(0,Math.Min(commandHistory.Count,historyPosition+(e.Key==Key.Up?-1:1)));
        commandEntry.Text=historyPosition==commandHistory.Count?"":commandHistory[historyPosition];
        commandEntry.CaretIndex=commandEntry.Text.Length;
    }
    void PreviewCommand() {RunPreview(commandEntry.Text);}
    void RunPreview(string input) {
        string cmd=input.Trim().ToLowerInvariant();
        if(cmd=="clear") {terminal.Children.Clear();commandEntry.Clear();pendingBind=null;BindState();return;}
        if(cmd=="help") {TerminalLine(CommandHelp,true);commandEntry.SelectAll();return;}
        try {
            var line=BindLine.Parse(input);
            if(line.IsBind && line.Recipe!=null && (line.Respawn || line.Key==BindLine.BaseKey(line.Key))) {
                PickBind(Array.IndexOf(BindRecipe.All,line.Recipe));
                bindingUi=true;
                bindKey.SelectedIndex=Array.IndexOf(BindLine.Keys,BindLine.BaseKey(line.Key));
                if(line.Recipe.Craft) bindQuantity.SelectedIndex=int.Parse(line.Action.Split(' ').Last())-1;
                bindingUi=false;
            }
            SetPreview(line);
            TerminalLine("> "+line.Line,true);
            TerminalLine(line.IsBind?"Bind ready for review.":"One command ready. Read the result in Rust.");
            commandHistory.Add(line.Line);
            if(commandHistory.Count>20) commandHistory.RemoveAt(0);
            historyPosition=commandHistory.Count;
        } catch(FormatException e) {
            pendingBind=null;BindState();TerminalLine(e.Message,true);
        }
    }
    string Conflict(BindLine line) {
        if(!line.IsBind) return line.Action=="writecfg"?"Writecfg saves all current Rust settings and binds.":
            line.Recipe!=null?"Queue this craft once. Rust checks materials and the crafting queue.":"One command. Read Rust’s response in F1.";
        if(keySnapshot==null) return "No readable keys.cfg. Run Rust once, then choose its client.cfg and reload keys.";
        string current=keySnapshot.Current(line.Key);
        string info=current==line.Action?"Already saved in keys.cfg.":current==""?"No saved action for this key.":"Replaces  "+(current.Length>76?current.Substring(0,73)+"…":current);
        if(line.Key!=BindLine.BaseKey(line.Key)) info+="  The base key still works while Shift is held.";
        if(line.Key=="f7" || line.Key=="f8" || line.Key=="f9") info+="  Also a default crosshair shortcut.";
        return info;
    }
    void BindState() {
        var line=pendingBind;
        bool live=active,valid=line!=null;
        bindMode.Text=!valid?"PREVIEW REQUIRED":line.IsBind?"KEY BINDING":"ONE-TIME COMMAND";
        bindPreview.Text=!valid?"Press Enter to check the command":advancedView || !line.IsBind?line.Line:
            line.Key.ToUpperInvariant().Replace("[LEFTSHIFT+","Shift + ").TrimEnd(']')+"    →    "+line.Recipe.Name+
            (line.Recipe.Craft?" × "+line.Action.Split(' ').Last():"");
        bindCurrent.Text=valid?Conflict(line):"Choose an action or type help in the terminal.";
        bindCurrent.Foreground=valid && (line.Respawn || bindCurrent.Text.StartsWith("Replaces"))?ColorOf("FFB18F"):Soft;
        bindHint.Text=!valid?"":line.Respawn?line.Recipe.Help:
            live?"Saved keys may differ in game. Close F1 and chat before sending. Use writecfg to save.":
            line.IsBind?"Save while Rust is closed. A backup is made before each edit.":"Open Rust to send, or copy and paste into the F1 console.";
        bindFree.IsEnabled=keySnapshot!=null && bindKey.IsEnabled;
        bindUndo.IsEnabled=!live && keySnapshot!=null && keySnapshot.CanUndo && !queued;
        bindUndo.ToolTip="Restore the previous keys.cfg if the file is unchanged since the last edit.";
        bindCopy.IsEnabled=valid;
        bindSave.Content=live || (valid && !line.IsBind)?"Send to F1":"Save bind";
        bindSave.IsEnabled=valid && !queued && !comparing && !installing && bindSending==null &&
            (live?store!=null && joinCancel==null:keySnapshot!=null && line.IsBind && keySnapshot.Current(line.Key)!=line.Action);
    }
    bool ConfirmBind(BindLine line,string note) {
        string risk=line.Respawn?"\n\nWARNING  "+line.Recipe.Help:"";
        return MessageBox.Show(win,line.Line+"\n\n"+Conflict(line)+risk+"\n\n"+note,"Review Rust command",
            MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    }
    void CopyBind() {
        if(pendingBind==null) return;
        Clipboard.SetText(pendingBind.Line);TerminalLine("Copied. Paste into Rust with F1, Ctrl+V, Enter.");
        if(!advancedView) Flash("Copied. Open F1 in Rust, paste the command and press Enter.");
    }
    void UndoBind() {
        if(keySnapshot==null || !keySnapshot.CanUndo || running()) return;
        if(MessageBox.Show(win,"Restore keys.cfg from before your last bind edit?","Undo bind",MessageBoxButton.YesNo,
            MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
        try {keySnapshot.Undo(running);TerminalLine("Restored the previous key bindings.",true);}
        finally {LoadBinds();}
    }
    void SaveBind() {
        var line=pendingBind;
        if(line==null || !bindSave.IsEnabled || bindSending!=null) return;
        if(active!=running()) {TerminalLine("Rust changed state. Review the action again.");return;}
        if(active) {
            if(ConfirmBind(line,"Send this one command to Rust? Close chat, menus and F1 first. This uses the clipboard and keyboard. Esc cancels before submission. Live changes have no optimizer backup. Check your server rules."))
                SendBind(line);
            return;
        }
        if(!line.IsBind || keySnapshot==null || !ConfirmBind(line,"Save to keys.cfg? Rust will use the new shortcut next time it starts. A backup is created first.")) return;
        try {keySnapshot.Apply(line,running);TerminalLine("Saved. Rust will load this change on startup.",true);}
        finally {LoadBinds();}
    }
    async void SendBind(BindLine line) {
        using(var cancel=new CancellationTokenSource()) {
            bindSending=cancel;
            try {
                win.IsEnabled=false;
                using(var game=new RustConsole(configPath,cancel.Token)) {
                    await game.Focus();
                    await game.PlayerCommand(line);
                }
                TerminalLine("Sent. Check F1 for the result. Close F1 before sending again.",true);
                if(!advancedView) Flash("Sent. Check the result in Rust’s F1 console.");
                Activity.Log("Sent reviewed player command");
            } catch(OperationCanceledException) {TerminalLine("Input stopped. Check F1 before retrying.",true);Flash("Input stopped. Check F1 before retrying.");}
            catch(Exception e) {Activity.Error("Send to F1",e);TerminalLine(e.Message,true);Flash("Couldn’t send the command. Open Errors for details.");}
            finally {bindSending=null;win.IsEnabled=true;UpdateErrorButton();BindState();}
        }
    }
}
}
