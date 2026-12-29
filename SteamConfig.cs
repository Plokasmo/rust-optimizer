using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace RustV3 {
// Parse Valve's quoted KeyValues, but splice only the Rust LaunchOptions token.
// Re-serializing the whole tree could change unrelated games, comments or escapes.
internal sealed class SteamConfig {
    static readonly string[] Branch={"UserLocalConfigStore","Software","Valve","Steam","apps","252490","LaunchOptions"};
    internal static readonly Encoding Utf8=new UTF8Encoding(false,true);
    readonly string text;
    int pos,closing=-1,keyStart=-1,valueStart,valueEnd;
    public string Flags {get;private set;}
    public bool Found {get{return closing>=0;}}
    public SteamConfig(string source) {
        text=source;
        if(text.StartsWith("\uFEFF",StringComparison.Ordinal)) pos++;
        Parse(0,true);
    }
    static InvalidDataException Invalid() {return new InvalidDataException("Unrecognized Steam configuration. Open Steam and check Rust properties.");}
    bool Next() {
        while(pos<text.Length) {
            if(char.IsWhiteSpace(text[pos])) {pos++;continue;}
            if(text[pos]=='/' && pos+1<text.Length && text[pos+1]=='/') {
                while(pos<text.Length && text[pos]!='\n') pos++;
                continue;
            }
            return true;
        }
        return false;
    }
    string Quoted(bool read) {
        if(text[pos++]!='"') throw Invalid();
        var result=read?new StringBuilder():null;
        while(pos<text.Length) {
            char c=text[pos++];
            if(c=='"') return read?result.ToString():null;
            if(c=='\\') {
                if(pos>=text.Length) throw Invalid();
                c=text[pos++];
                if(read && c!='"' && c!='\\') result.Append('\\');
            }
            if(read) result.Append(c);
        }
        throw Invalid();
    }
    void Parse(int depth,bool match) {
        if(depth>100) throw Invalid();
        bool seen=false;
        while(Next()) {
            if(text[pos]=='}') {
                if(depth==0) throw Invalid();
                if(match && depth==Branch.Length-1) closing=pos;
                pos++;
                return;
            }
            int start=pos;
            string key=Quoted(match);
            bool target=match && string.Equals(key,Branch[depth],StringComparison.OrdinalIgnoreCase);
            if(target && seen) throw new InvalidDataException("Duplicate Steam entries for Rust. Check your Steam properties first.");
            seen|=target;
            if(!Next()) throw Invalid();
            bool leaf=target && depth==Branch.Length-1;
            if(text[pos]=='{') {
                if(leaf) throw Invalid();
                pos++;
                Parse(depth+1,target);
            } else {
                if(target && !leaf) throw Invalid();
                if(leaf) {keyStart=start;valueStart=pos;Flags=Quoted(true);valueEnd=pos;}
                else Quoted(false);
            }
        }
        if(depth!=0) throw Invalid();
    }
    static string Quote(string s) {return "\""+s.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";}
    public string WithFlags(string flags) {
        if(!Found) throw new InvalidDataException("Steam has no Rust entry for this account. Start Rust once from Steam first.");
        if(flags==Flags) return text;
        if(keyStart>=0) {
            if(flags!=null) return text.Substring(0,valueStart)+Quote(flags)+text.Substring(valueEnd);
            int start=keyStart,end=valueEnd;
            while(start>0 && (text[start-1]=='\t' || text[start-1]==' ')) start--;
            if(start==0 || text[start-1]=='\n') {
                if(end<text.Length && text[end]=='\r') end++;
                if(end<text.Length && text[end]=='\n') end++;
            } else start=keyStart;
            return text.Remove(start,end-start);
        }
        string line="\"LaunchOptions\"\t\t"+Quote(flags);
        int indent=text.LastIndexOf('\n',closing)+1;
        string padding=text.Substring(indent,closing-indent);
        if(padding.Trim().Length!=0) return text.Insert(closing,line+" ");
        string nl=text.Contains("\r\n")?"\r\n":"\n";
        return text.Insert(indent,padding+"\t"+line+nl);
    }
    static string Key(string token) {
        token=token.Trim('"');
        if(!token.StartsWith("-") && !token.StartsWith("+")) return "";
        string key=token.Substring(1).Split('=')[0].ToLowerInvariant();
        return key=="client.headlerp_inertia"?"headlerp_inertia":key;
    }
    // Only the app's fixed key/value pairs can replace existing options.
    static readonly Regex Token=new Regex(@"\G\s*((?:[^\s""]|""(?:\\.|[^""\\])*"")+)",RegexOptions.CultureInvariant);
    static List<string> Tokens(string original) {
        string old=(original??"").Trim();
        if(old.Length>8192 || old.IndexOf("%command%",StringComparison.OrdinalIgnoreCase)>=0 ||
           old.Any(c=>char.IsControl(c) && c!='\t'))
            throw new InvalidDataException("This launch line needs manual review. Check Rust properties in Steam.");
        var parts=new List<string>();
        for(int i=0;i<old.Length;) {
            var m=Token.Match(old,i);
            if(!m.Success) throw new InvalidDataException("Unbalanced quotes in Steam options. Fix them in Steam first.");
            parts.Add(m.Groups[1].Value);
            i+=m.Length;
        }
        return parts;
    }
    // Steam also appends its saved options on -applaunch. Only add the missing
    // commands, and never rely on the order Steam uses to resolve a conflict.
    internal static string MissingStartup(string original,string requested) {
        if(string.IsNullOrEmpty(requested)) return "";
        var parts=Tokens(original);
        var pairs=requested.Split(' ');
        var missing=new List<string>();
        for(int i=0;i<pairs.Length;i+=2) {
            string key=Key(pairs[i]);
            int index=parts.FindIndex(s=>Key(s)==key);
            if(index<0) {missing.Add(pairs[i]);missing.Add(pairs[i+1]);continue;}
            if(!parts[index].Trim('"').Equals(pairs[i],StringComparison.OrdinalIgnoreCase) || index+1>=parts.Count ||
                parts[index+1].Trim('"')!=pairs[i+1] || parts.Skip(index+1).Any(s=>Key(s)==key))
                throw new IOException("Steam already sets "+key+" differently. Open Steam startup and review the new options, or use Launch only.");
        }
        return string.Join(" ",missing);
    }
    public static string Merge(string original,string requested,bool ferrite=false) {
        var parts=Tokens(original);
        string[] pairs=requested.Split(' ');
        var replace=new HashSet<string>();
        for(int i=0;i<pairs.Length;i+=2) replace.Add(Key(pairs[i]));
        var keep=new List<string>();
        for(int i=0;i<parts.Count;i++) {
            string key=Key(parts[i]);
            bool legacy=false;
            if(ferrite && parts[i].StartsWith("-")) {
                // Standalone switches never consume the next token.
                if(key=="force-d3d11" || key=="force-d3d12" || key=="high") continue;
                legacy=key=="cpucount" || key=="maxmem" || key=="gc.buffer" || key=="window-mode";
            }
            if(!legacy && !replace.Contains(key)) {keep.Add(parts[i]);continue;}
            if(!parts[i].Contains("=") && i+1<parts.Count &&
               (Key(parts[i+1])=="" || Regex.IsMatch(parts[i+1],@"^-\d+$"))) i++;
        }
        keep.Add(requested);
        return string.Join(" ",keep);
    }
}

internal sealed class SteamAccount {
    public readonly string Id,FileName;
    readonly string backup;
    public bool Saved {get{return File.Exists(backup);}}
    public SteamAccount(string home,string file,string id) {
        Id=id;FileName=Path.GetFullPath(file);
        backup=Path.Combine(home,"Steam",id+".undo");
    }
    static string ActiveId() {
        try {
            object id=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",null);
            if(id is int) return unchecked((uint)(int)id).ToString();
        } catch {}
        return "";
    }
    public static SteamAccount[] Find(string home,string exe) {
        if(exe==null) return new SteamAccount[0];
        string folder=Path.Combine(Path.GetDirectoryName(exe),"userdata"),active=ActiveId();
        var accounts=new List<SteamAccount>();
        string[] paths;
        try {paths=Directory.GetDirectories(folder);}
        catch(IOException) {return accounts.ToArray();}
        catch(UnauthorizedAccessException) {return accounts.ToArray();}
        foreach(string path in paths) {
            string id=Path.GetFileName(path);
            if(!Regex.IsMatch(id,@"^[1-9][0-9]{0,9}$")) continue;
            var account=new SteamAccount(home,Path.Combine(path,@"config\localconfig.vdf"),id);
            try {
                if(account.Saved || File.Exists(account.FileName) && account.Read().Found) accounts.Add(account);
            } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(InvalidDataException) {} catch(DecoderFallbackException) {}
        }
        return accounts.OrderByDescending(a=>a.Id==active).ThenByDescending(a=>a.Saved).ThenBy(a=>a.Id).ToArray();
    }
    string Load() {
        var file=new FileInfo(FileName);
        if(!file.Exists || file.Length>67108864 || (file.Attributes&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Steam’s local configuration is unavailable. Check this account in Steam.");
        return SteamConfig.Utf8.GetString(File.ReadAllBytes(FileName));
    }
    public SteamConfig Read() {return new SteamConfig(Load());}
    static string Pack(string value) {return value==null?"-":Convert.ToBase64String(SteamConfig.Utf8.GetBytes(value));}
    static string Unpack(string value) {return value=="-"?null:SteamConfig.Utf8.GetString(Convert.FromBase64String(value));}
    string Checksum(string data) {
        using(var sha=SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(SteamConfig.Utf8.GetBytes(Id+"\n"+data)));
    }
    // The third field retains the last committed line during an interrupted reapply.
    string[] ReadBackup() {
        var fields=File.ReadAllText(backup).Split('\n');
        if(fields.Length!=4 || Checksum(string.Join("\n",fields.Take(3)))!=fields[3])
            throw new InvalidDataException("The saved Steam backup is damaged. Steam was left alone.");
        return fields.Take(3).Select(Unpack).ToArray();
    }
    static void Write(string path,string content,bool replace,Action check) {
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                byte[] bytes=SteamConfig.Utf8.GetBytes(content);
                f.Write(bytes,0,bytes.Length);
                f.Flush(true);
            }
            check();
            if(replace) File.Replace(temp,path,null);
            else File.Move(temp,path);
        } finally {if(File.Exists(temp)) File.Delete(temp);}
    }
    void SaveBackup(string first,string expected,string previous) {
        Directory.CreateDirectory(Path.GetDirectoryName(backup));
        string body=Pack(first)+"\n"+Pack(expected)+"\n"+Pack(previous);
        Write(backup,body+"\n"+Checksum(body),Saved,()=>{});
        if(!ReadBackup().SequenceEqual(new[]{first,expected,previous})) throw new IOException("Could not verify the Steam backup.");
    }
    public sealed class Edit {
        internal SteamAccount Account;
        internal string First,Before,After;
        internal bool Undo,HadBackup;
        internal bool Changed {get{return Before!=After;}}
    }
    public Edit Review(string flags,bool undo,bool ferrite=false) {
        var current=Read();
        if(!current.Found) throw new IOException("Rust was not found on this Steam account. Launch Rust from Steam once.");
        bool saved=Saved;
        var values=saved?ReadBackup():new[]{current.Flags};
        if(!values.Contains(current.Flags)) throw new IOException("Steam options changed outside this app. Your edits were kept. To resume, restore this line in Rust’s Steam properties first.\n\n"+(values[1]??""));
        string next=undo?values[0]:SteamConfig.Merge(values[0],flags,ferrite);
        return new Edit{Account=this,First=values[0],Before=current.Flags,After=next,Undo=undo,HadBackup=saved};
    }
    public void Commit(Edit edit,Func<bool> busy) {
        string contents=Load();
        var doc=new SteamConfig(contents);
        if(!doc.Found || doc.Flags!=edit.Before || Saved!=edit.HadBackup || Saved && ReadBackup()[0]!=edit.First)
            throw new IOException("Steam options changed during review. Check the latest options and try again.");
        if(edit.Changed) {
            string updated=doc.WithFlags(edit.After);
            if(new SteamConfig(updated).Flags!=edit.After) throw new InvalidDataException("Could not verify the Steam edit.");
            if(busy()) throw new IOException("Rust or Steam opened before the save. Try again after it closes.");
            if(!edit.Undo) SaveBackup(edit.First,edit.After,edit.Before);
            try {
                Write(FileName,updated,true,()=>{
                    if(Load()!=contents || busy()) throw new IOException("Steam is busy or its file changed. Please try again.");
                });
            } catch {
                // Replace failed before commit. Roll back the journal only if the
                // reviewed launch line is still on disk.
                if(!edit.Undo && Read().Flags==edit.Before) {
                    if(edit.HadBackup) SaveBackup(edit.First,edit.Before,edit.Before);
                    else File.Delete(backup);
                }
                throw;
            }
            if(Read().Flags!=edit.After) throw new IOException("Steam did not keep the new launch options. Your backup is available.");
        }
        if(edit.Undo && Saved) File.Delete(backup);
        else if(edit.Changed) SaveBackup(edit.First,edit.After,edit.After);
    }
}
}
