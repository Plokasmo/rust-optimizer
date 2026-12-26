using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Collections.Generic;

namespace RustV3 {
/// <summary>One Rust action shared by the key picker and terminal. A craft
/// recipe describes one queue request per press. The game checks resources.</summary>
internal sealed class BindRecipe {
    internal readonly string Name,Key,Action,Help,Alias;
    internal bool Craft {get{return Action.StartsWith("craft.add ");}}
    internal BindRecipe(string name,string key,string action,string help,string alias="") {
        Name=name;Key=key;Action=action;Help=help;Alias=alias;
    }
    internal static readonly BindRecipe[] All={
        new BindRecipe("Craft bandages","h","craft.add -2072273936","Queue bandages from cloth. Each press adds the selected quantity.","bandage"),
        new BindRecipe("Craft tool cupboard (TC)","p","craft.add -97956382","Queue a tool cupboard. Each one needs 1,000 wood.","tc"),
        new BindRecipe("Craft sleeping bag","j","craft.add -1754948969","Queue a sleeping bag from cloth.","bag"),
        new BindRecipe("Craft building plan","i","craft.add 1525520776","Queue a building plan from wood.","plan"),
        new BindRecipe("Craft hammer","u","craft.add 200773292","Queue a hammer from wood.","hammer"),
        new BindRecipe("Craft key lock","l","craft.add -850982208","Queue a key lock from wood.","lock"),
        new BindRecipe("Auto-run","x","forward;sprint","Tap once to sprint forward. Tap your normal forward key to stop.","run"),
        new BindRecipe("Hold to sprint forward","x","+forward;+sprint","Move and sprint only while you hold this key."),
        new BindRecipe("F1 + combat log","f1","consoletoggle;combatlog","Open the console with recent damage information. Choose Standard F1 to reverse it."),
        new BindRecipe("Standard F1","f1","consoletoggle","Return F1 to opening and closing the Rust console."),
        new BindRecipe("Show FPS","f3","perf 1","Show the FPS counter in the bottom left."),
        new BindRecipe("Hide FPS","f4","perf 0","Turn the performance display off."),
        new BindRecipe("Respawn (F1 kill)","k","kill","Shift + key kills your Rust character. You drop your inventory. Use only if you intend to respawn."),
        new BindRecipe("Hover Loot","mouse4","+hoverloot","Hold and move over items to loot. Try Mouse 3 if your side buttons are reversed.","hoverloot"),
        new BindRecipe("Remove a bind","h","","Free the selected key. Undo the last file edit to get its previous action back.")
    };
}

/// <summary>Parse a small Rust grammar and reconstruct a single canonical line.
/// Free-form console input is never passed to Windows, the game or a config file.</summary>
internal sealed class BindLine {
    internal readonly string Key,Action;
    internal readonly BindRecipe Recipe;
    internal bool IsBind {get{return Key.Length>0;}}
    internal bool Respawn {get{return Action=="kill";}}
    internal string Line {get{return IsBind?"bind "+Key+" "+(Action.Length==0?"\"\"":Action):Action;}}
    internal static readonly string[] Keys="b c f g h i j k l m n o p q r t u v x y z mouse3 mouse4 f2 f3 f4 f5 f6 f7 f8 f9 f10 f11 f12 0 1 2 3 4 5 6 7 8 9 f1".Split(' ');
    static readonly string[] singles={"combatlog","ping","writecfg","perf 0","perf 1","perf 2","perf 3","perf 4","perf 5","perf 6"};
    BindLine(string key,string action,BindRecipe recipe) {Key=key;Action=action;Recipe=recipe;}
    internal static BindLine Parse(string input) {
        if(string.IsNullOrWhiteSpace(input) || input.Length>120 || input.Any(c=>c<' ' || c>'~'))
            throw new FormatException("Enter one short command. Type help for examples.");
        string line=Regex.Replace(input.Trim().ToLowerInvariant()," +"," ");
        string key="",action=line;
        if(line.StartsWith("bind ")) {
            var pieces=line.Split(new[]{' '},3);
            if(pieces.Length!=3) throw new FormatException("Try bind h bandage 2 or bind p tc.");
            key=pieces[1];action=pieces[2];
            string button=BaseKey(key);
            if(!Keys.Contains(button) || (key!=button && (button=="f1" || key!="[leftshift+"+button+"]")))
                throw new FormatException("Choose a key from the picker. Movement and primary mouse keys are protected.");
            if(action.Length>=2 && action.First()=='"' && action.Last()=='"') action=action.Substring(1,action.Length-2);
            if(action=="clear") action="";
            if(key=="f1" && action=="combatlog") action="consoletoggle;combatlog";
            if((key=="f1")!=(action=="consoletoggle" || action=="consoletoggle;combatlog"))
                throw new FormatException("Keep F1 for the console. Try bind f1 combatlog or bind f1 consoletoggle.");
        }
        if(action=="kill" && !key.StartsWith("[leftshift+"))
            throw new FormatException("Respawn needs a deliberate Shift combination. Choose Respawn in the picker.");
        foreach(var recipe in BindRecipe.All) {
            if(recipe.Craft) {
                var parts=action.Split(' ');
                bool alias=parts[0]==recipe.Alias;
                if(!alias && !(parts.Length>=2 && parts[0]+" "+parts[1]==recipe.Action)) continue;
                int start=alias?1:2,qty=1;
                if(parts.Length>start && (parts.Length!=start+1 || !int.TryParse(parts[start],NumberStyles.None,CultureInfo.InvariantCulture,out qty) || qty<1 || qty>10))
                    throw new FormatException("Choose a quantity from 1 to 10.");
                return new BindLine(key,recipe.Action+" "+qty.ToString(CultureInfo.InvariantCulture),recipe);
            }
            if(key!="" && (recipe.Action==action || (recipe.Alias!="" && recipe.Alias==action)))
                return new BindLine(key,recipe.Action,recipe);
        }
        if(singles.Contains(action) && (key=="" || action!="writecfg")) return new BindLine(key,action,null);
        throw new FormatException("Unknown command. Type help for supported commands and examples.");
    }
    internal static string BaseKey(string key) {
        return key.StartsWith("[leftshift+") && key.EndsWith("]")?key.Substring(11,key.Length-12):key;
    }
}

/// <summary>Snapshot of Rust's keys.cfg. Compare bytes again at commit time.
/// Undo is available only for the exact result of our last edit on this install.</summary>
internal sealed class KeyFile {
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    static readonly Regex Row=new Regex(@"(?im)^[ \t]*bind[ \t]+(?<key>[^ \t\r\n]+)[ \t]+(?<action>[^\r\n]*)",RegexOptions.CultureInvariant);
    readonly string file,folder,body,undoFile;
    readonly byte[] original;
    readonly bool bom;
    readonly Dictionary<string,Match> rows=new Dictionary<string,Match>(StringComparer.OrdinalIgnoreCase);
    static string Hash(byte[] bytes) {using(var stream=new MemoryStream(bytes)) return Integrity.Hash(stream);}
    static byte[] Read(string path) {
        var info=new FileInfo(path);
        if(!info.Exists || info.Length<1 || info.Length>524288 || (info.Attributes&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Choose an existing Rust keys.cfg under 512 KB.");
        return File.ReadAllBytes(path);
    }
    internal KeyFile(string config,string home) {
        file=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(config),"keys.cfg"));
        folder=Path.Combine(home,"Key backups",Hash(Utf8.GetBytes(file.ToUpperInvariant())).Substring(0,20));
        original=Read(file);
        string text=Utf8.GetString(original);
        bom=text.StartsWith("\uFEFF",StringComparison.Ordinal);
        body=bom?text.Substring(1):text;
        foreach(Match row in Row.Matches(body)) {
            string key=row.Groups["key"].Value;
            if(rows.ContainsKey(key)) throw new InvalidDataException("Duplicate key in keys.cfg. Resolve it in Rust before editing.");
            rows.Add(key,row);
        }
        if(rows.Count==0 || body.Contains("\0")) throw new InvalidDataException("No readable Rust key bindings found.");
        if(Directory.Exists(folder)) undoFile=Directory.GetFiles(folder,Hash(original)+"-*.bak")
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }
    internal IEnumerable<string> Assigned {get{return rows.Keys.OrderBy(k=>k,StringComparer.OrdinalIgnoreCase);}}
    internal string Current(string key) {
        Match row;
        return rows.TryGetValue(key,out row)?row.Groups["action"].Value.Trim().Trim('"'):"";
    }
    internal bool CanUndo {get {return undoFile!=null;}}
    internal void Apply(BindLine edit,Func<bool> running) {
        if(!edit.IsBind) throw new InvalidOperationException("Only a bind can be saved here.");
        Match m;
        string result;
        string newline=body.Contains("\r\n")?"\r\n":"\n";
        if(rows.TryGetValue(edit.Key,out m)) {
            int length=m.Length;
            if(edit.Action=="" && body.Substring(m.Index+length).StartsWith(newline)) length+=newline.Length;
            result=body.Remove(m.Index,length).Insert(m.Index,edit.Action==""?"":edit.Line);
        } else {
            if(edit.Action=="") throw new InvalidOperationException("This key is already free.");
            result=body+(body.EndsWith("\n")?"":newline)+edit.Line+newline;
        }
        if(!Row.IsMatch(result)) throw new InvalidOperationException("Cannot remove the last binding.");
        byte[] bytes=Utf8.GetBytes((bom?"\uFEFF":"")+result);
        if(bytes.Length>524288) throw new IOException("The new keys.cfg is too large.");
        Commit(bytes,running,true);
    }
    internal void Undo(Func<bool> running) {
        if(!CanUndo) throw new InvalidOperationException("No matching backup. Reload keys and review again.");
        var saved=Read(undoFile);
        if(Path.GetFileName(undoFile)!=Hash(original)+"-"+Hash(saved)+".bak")
            throw new InvalidDataException("The key backup changed. No bindings were overwritten.");
        Commit(saved,running,false);
    }
    void Commit(byte[] updated,Func<bool> running,bool backup) {
        if(running()) throw new IOException("Close Rust before changing keys.cfg.");
        if(original.SequenceEqual(updated)) throw new InvalidOperationException("That binding is already saved.");
        var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllBytes(temp,updated);
            if(backup) {
                Directory.CreateDirectory(folder);
                var path=Path.Combine(folder,Hash(updated)+"-"+Hash(original)+".bak");
                if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Unexpected link in the key backup folder.");
                File.WriteAllBytes(path,original);
                if(!Read(path).SequenceEqual(original)) throw new IOException("Could not verify the key backup.");
            }
            if(!Read(file).SequenceEqual(original) || running()) throw new IOException("Rust opened or the bindings changed. Reload keys and review again.");
            File.Replace(temp,file,null);
        } finally {if(File.Exists(temp)) File.Delete(temp);}
    }
}
}
