using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;

namespace RustV3 {
internal static partial class Tests {
    static void CheckBindings(string root) {
        Check(BindLine.Parse(" BIND H Bandage 2 ").Line=="bind h craft.add -2072273936 2","bind bandage alias expands to the Rust item ID and quantity");
        Check(BindLine.Parse("bind mouse4 hoverloot").Line=="bind mouse4 +hoverloot" &&
            BindLine.Parse("bind mouse3 +hoverloot").Action=="+hoverloot","Hover Loot accepts either side button");
        Check(BindLine.Parse("bind mouse3 tc").Line=="bind mouse3 craft.add -97956382 1","bind TC to a side mouse button");
        Check(BindLine.Parse("bind p \"craft.add -97956382 1\"").Line==BindLine.Parse("bind p tc").Line,"bind quoted craft from F1 normalizes");
        Check(BindLine.Parse("tc").Line=="craft.add -97956382 1" && !BindLine.Parse("tc").IsBind,"bind terminal separates one-time crafting from hotkeys");
        Check(BindLine.Parse("bind x run").Action=="forward;sprint" && BindLine.Parse("bind x clear").Line=="bind x \"\"","bind automatic sprint and unbind syntax");
        Check(BindLine.Parse("bind [leftshift+k] kill").Respawn && BindLine.BaseKey("[leftshift+k]")=="k","bind respawn is a two-key action");
        Check(BindLine.Parse("bind f1 combatlog").Action=="consoletoggle;combatlog" &&
            RustConsole.ConsoleBind("bind f1 consoletoggle;combatlog") && RustConsole.ConsoleBind("bind f1 \"client.consoletoggle\"") &&
            !RustConsole.ConsoleBind("bind f1 consoletoggle;kill"),"bind F1 preserves console controls for joins and benchmarks");
        foreach(var cmd in new[]{"ping","writecfg","combatlog","perf 0","perf 6","bag 10","plan","lock","hammer"}) {
            var line=BindLine.Parse(cmd);
            Check(!line.IsBind && BindLine.Parse(line.Line).Line==line.Line && !RustConsole.SafeLine(line.Line),"bind terminal round trip for "+cmd);
        }
        foreach(var cmd in new[]{"", "kill","hoverloot","+hoverloot","bind mouse4 +hoverloot;kill", "bind k kill", "bind f1 clear","bind f1 kill","bind f1 tc","bind [leftshift+f1] kill",
            "bind h consoletoggle","bind mouse0 run","bind w tc","bind x exec cfg","bind h tc 0","tc -1","bandage 11","bind p tc 2;kill",
            "perf 2\nquit","combatlog;kill","craft.add 42 1","bind p \"\";quit","global.exec test.cfg","client.connect 127.0.0.1:28015",
            "bind p bandage 1 1","bind [leftshift+k] kill;kill","bind k writecfg",new string('a',121)}) {
            bool refused=false;try {BindLine.Parse(cmd);}catch(FormatException){refused=true;}
            Check(refused,"bind terminal refuses unsafe or malformed input "+(cmd.Length>60?"(long)":cmd.Replace("\n"," ")));
        }
        var dir=Path.Combine(root,"bindings");Directory.CreateDirectory(dir);
        var cfg=Path.Combine(dir,"client.cfg");var path=Path.Combine(dir,"keys.cfg");
        var sample="// untouched café\r\nbind f1 consoletoggle\r\nbind h +hoverloot\r\nbind mouse0 +attack";
        File.WriteAllText(path,sample,new UTF8Encoding(true));
        var oldBytes=File.ReadAllBytes(path);
        Func<KeyFile> read=()=>new KeyFile(cfg,dir);
        var original=read();
        Check(original.Current("H")=="+hoverloot" && !original.CanUndo,"bind detects existing key regardless of case");
        var edit=BindLine.Parse("bind h bandage");
        bool blocked=false;
        try {original.Apply(edit,()=>true);} catch(IOException) {blocked=true;}
        Check(blocked && File.ReadAllBytes(path).SequenceEqual(oldBytes),"bind does not edit the file while Rust is active");
        int calls=0;blocked=false;
        try {original.Apply(edit,()=>++calls==2);} catch(IOException) {blocked=true;}
        Check(blocked && File.ReadAllBytes(path).SequenceEqual(oldBytes),"bind stops if Rust opens before replacement");
        File.AppendAllText(path,"\r\nbind f2 perf 1");blocked=false;
        try {original.Apply(edit,()=>false);}catch(IOException){blocked=true;}
        Check(blocked && File.ReadAllText(path).EndsWith("bind f2 perf 1"),"bind preserves external changes made after review");
        File.WriteAllBytes(path,oldBytes);
        original.Apply(edit,()=>false);
        Check(File.ReadAllText(path)==sample.Replace("bind h +hoverloot",edit.Line) &&
            File.ReadAllBytes(path).Take(3).SequenceEqual(oldBytes.Take(3)) && read().CanUndo,"bind preserves BOM, comments, other commands and newlines");
        read().Undo(()=>false);
        Check(File.ReadAllBytes(path).SequenceEqual(oldBytes) && !read().CanUndo,"bind undo restores the exact original bytes");
        original.Apply(edit,()=>false);
        var saved=read();
        var backup=Directory.GetFiles(dir,"*.bak",SearchOption.AllDirectories).Single();
        File.AppendAllText(backup,"\nbind x +use");blocked=false;
        try {saved.Undo(()=>false);}catch(InvalidDataException){blocked=true;}
        Check(blocked && read().Current("h")==edit.Action,"bind undo rejects a modified backup");
        File.WriteAllBytes(path,oldBytes);
        read().Apply(BindLine.Parse("bind p tc"),()=>false);
        Check(File.ReadAllText(path).EndsWith("\r\nbind p craft.add -97956382 1\r\n"),"bind appends on a separate line");
        File.AppendAllText(path,"bind q +use\r\n");
        Check(!read().CanUndo,"bind undo refuses to overwrite a later edit");
        read().Apply(BindLine.Parse("bind p clear"),()=>false);
        Check(!File.ReadAllText(path).Contains("bind p ") && read().Current("q")=="+use","bind removal leaves other bindings alone");
        File.AppendAllText(path,"bind H +use");blocked=false;
        try {read();}catch(InvalidDataException){blocked=true;}
        Check(blocked,"bind rejects ambiguous duplicate rows");
        File.Delete(path);
        var backups=Path.Combine(dir,"Key backups");
        foreach(string sub in Directory.GetDirectories(backups)) {
            foreach(string item in Directory.GetFiles(sub,"*.bak")) File.Delete(item);
            Directory.Delete(sub);
        }
        Directory.Delete(backups);Directory.Delete(dir);
    }
}
internal partial class Optimizer {
    internal void CheckBindsPage(string config) {
        var path=Path.Combine(Path.GetDirectoryName(config),"keys.cfg");
        Tests.Check(configPath==config && !File.Exists(path),"bind UI uses a temporary settings directory");
        Navigate(7);
        Tests.Check(!bindSave.IsEnabled && bindCopy.IsEnabled,"bind missing config permits copying only");
        const string sample="bind h +hoverloot\nbind f1 consoletoggle\nbind mouse0 +attack\n";
        File.WriteAllText(path,sample);
        try {
            LoadBinds();
            Tests.Check(bindSave.IsEnabled && bindCurrent.Text.Contains("+hoverloot"),"bind UI explains a conflicting shortcut");
            Tests.Check(keySnapshot.Assigned.SequenceEqual(new[]{"f1","h","mouse0"}),"bind browser shows saved keys in order");
            RenderTest("obj/Docs-binds.png",1060,854,7);
            RenderTest("obj/Binds-small.png",910,830,7);
            Tests.Check(nav[7].ActualWidth>0 && nav[7].TranslatePoint(new Point(nav[7].ActualWidth,0),win).X<910,"bind tab visible at minimum width");
            FindFreeKey();
            Tests.Check(keySnapshot.Current(pendingBind.Key)=="","bind finds an unused key");
            for(int i=0;i<BindRecipe.All.Length;i++) {
                PickBind(i);
                Tests.Check(pendingBind.Recipe==BindRecipe.All[i] && BindLine.Parse(pendingBind.Line).Line==pendingBind.Line,
                    "bind picker round trip for "+BindRecipe.All[i].Name);
            }
            RunPreview("bind mouse4 hoverloot");
            Tests.Check(pendingBind.Line=="bind mouse4 +hoverloot" && !bindQuantity.IsEnabled && bindSave.IsEnabled,"Hover Loot picks the front side button");
            keySnapshot.Apply(pendingBind,()=>false);
            LoadBinds();
            Tests.Check(!bindSave.IsEnabled && keySnapshot.Current("h")=="+hoverloot" && keySnapshot.Current("mouse4")=="+hoverloot","Hover Loot preserves a second binding and prevents duplicate edits");
            keySnapshot.Undo(()=>false);LoadBinds();
            RunPreview("bind mouse4 bandage 4");
            Tests.Check(bindQuantity.SelectedIndex==3 && pendingBind.Key=="mouse4" && bindSave.IsEnabled,"bind terminal updates picker and preview");
            commandEntry.Text="quit";
            Tests.Check(!bindCopy.IsEnabled && !bindSave.IsEnabled,"bind editing invalidates a previous preview");
            PreviewCommand();
            Tests.Check(pendingBind==null && File.ReadAllText(path)==sample,"bind unknown commands cannot be saved");
            RunPreview("ping");
            Tests.Check(!bindSave.IsEnabled && bindCopy.IsEnabled && !pendingBind.IsBind,"bind live command cannot be written offline");
            RunPreview("clear");
            Tests.Check(terminal.Children.Count==0 && !bindSave.IsEnabled,"bind clear resets the terminal");
        } finally {File.Delete(path);Navigate(0);}
    }
}
}
