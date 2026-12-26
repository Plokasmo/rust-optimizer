using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;
using System.Xml.Linq;
using System.Text;
using System.Windows;

namespace RustV3 {
// The same closed set drives the editor, file validation, and game settings.
internal sealed class GraphicChoice {
    internal readonly string Key,Name;
    internal readonly string[] Values;
    internal readonly string[] Defaults;
    internal const string Keep="keep";
    static string[] Range(int low,int high,int step) {
        return Enumerable.Range(0,1+(high-low)/step).Select(i=>(low+i*step).ToString()).ToArray();
    }
    GraphicChoice(Setting item,List<Setting>[] plans) {
        Key=item.Key;Name=item.Name;
        Defaults=plans.Select(p=>p.Where(x=>x.Key==Key).Select(x=>x.Value).FirstOrDefault()??Keep).ToArray();
        switch(Key) {
            case "graphics.drawdistance": Values=Range(500,2500,100);break;
            case "graphics.fov": Values=Range(70,90,1);break;
            case "graphicssettings.globaltexturemipmaplimit":
            case "graphicssettings.shadowqualitypreset": Values=Range(0,3,1);break;
            case "graphics.shadowlights": Values=Range(1,3,1);break;
            case "player.footikdistance": Values=Range(5,30,5);break;
            case "graphics.af": Values=new[]{"1","2","4","8","16"};break;
            case "graphics.lodbias": Values=new[]{"0.5","0.75","1","1.25","1.5","1.75","2"};break;
            case "mesh.quality": case "tree.quality": Values=Range(0,180,5);break;
            case "tree.meshes": Values=Range(10,80,5);break;
            case "grass.quality": case "particle.quality": case "decor.quality": case "terrain.quality":
                Values=Range(0,100,5);break;
            case "water.quality": case "water.reflections": case "graphics.parallax":
            case "graphicssettings.anisotropicfiltering": Values=Range(0,2,1);break;
            case "graphics.vsync": Values=new[]{"0","1"};break;
            default:
                Values=item.Value=="True" || item.Value=="False"?new[]{"False","True"}:
                    Defaults.Where(v=>v!=Keep).Distinct().ToArray();
                break;
        }
    }
    internal static readonly GraphicChoice[] All=Build();
    static GraphicChoice[] Build() {
        var plans=Enumerable.Range(0,4).Select(i=>Profiles.Create(i,false,false)).ToArray();
        return plans[3].Where(s=>s.Key!="graphics.renderscale" && s.Key!="graphics.dynamicrenderscale" &&
            s.Key!="graphics.volumetric_clouds").Select(x=>new GraphicChoice(x,plans)).ToArray();
    }
    internal static readonly Dictionary<string,GraphicChoice> ByKey=All.ToDictionary(c=>c.Key);
}

// Only portable user choices are serialized. IDs and paths are assigned locally.
[DataContract]
internal sealed class ProfileFile {
    internal string Id;
    [DataMember(IsRequired=true,Order=0)] public int Format=1;
    [DataMember(IsRequired=true,Order=1)] public string Name;
    [DataMember(IsRequired=true,Order=2)] public string Notes="";
    [DataMember(IsRequired=true,Order=3)] public string Base;
    [DataMember(IsRequired=true,Order=4)] public string[] Graphics=new string[0];
    [DataMember(IsRequired=true,Order=5)] public int DisplayMode;
    [DataMember(IsRequired=true,Order=6)] public int Width=1440;
    [DataMember(IsRequired=true,Order=7)] public int Height=1080;
    [DataMember(IsRequired=true,Order=8)] public int Upscaling;
    [DataMember(IsRequired=true,Order=9)] public int FpsMode;
    [DataMember(IsRequired=true,Order=10)] public int Limit=120;
    [DataMember(IsRequired=true,Order=11)] public string[] Commands=new string[0];
    [DataMember(IsRequired=true,Order=12)] public string Motion="110";
    internal int Preset {get{return Array.IndexOf(Profiles.Names,Base);}}
    const int MaxBytes=32768;
    internal const int NameLength=40,NoteLength=1200;
    static readonly HashSet<string> CommandKeys=new HashSet<string>(new Tuning(new Hardware(),0).Items.Select(t=>t.Key));
    static readonly HashSet<string> Fields=new HashSet<string>(typeof(ProfileFile).GetFields().Select(f=>f.Name));
    internal static string Folder(string home) {return Path.Combine(home,"Profiles");}
    internal static string LocalPath(string home,string id) {
        Guid guid;
        if(!Guid.TryParseExact(id,"N",out guid)) throw new InvalidDataException("Invalid profile ID.");
        return Path.Combine(Folder(home),guid.ToString("N")+".json");
    }
    internal Dictionary<string,string> Changes() {
        var result=new Dictionary<string,string>();
        if(Graphics==null || Graphics.Length>GraphicChoice.All.Length) throw new InvalidDataException("Invalid graphics list.");
        foreach(string value in Graphics) {
            var pair=(value??"").Split('=');
            GraphicChoice item;
            if(pair.Length!=2 || !GraphicChoice.ByKey.TryGetValue(pair[0],out item) || result.ContainsKey(pair[0]) ||
                (pair[1]!=GraphicChoice.Keep && !item.Values.Contains(pair[1])))
                throw new InvalidDataException("This profile contains an unknown, repeated or out-of-range graphics setting.");
            result.Add(pair[0],pair[1]);
        }
        return result;
    }
    static bool UnsafeChar(char c) {
        return (Char.IsControl(c) && c!='\n' && c!='\r' && c!='\t') ||
            (c>='\u202A' && c<='\u202E') || (c>='\u2066' && c<='\u2069');
    }
    internal void Validate() {
        if(Format!=1 || Preset<0) throw new InvalidDataException("Unsupported profile format or base preset.");
        if(String.IsNullOrWhiteSpace(Name) || Name.Length>NameLength || Name.Any(c=>Char.IsControl(c) || UnsafeChar(c)) ||
            Name!=Name.Trim() || Profiles.Names.Contains(Name,StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("Give your profile its own name using 1–40 characters.");
        if(Notes==null || Notes.Length>NoteLength || Notes.Any(UnsafeChar)) throw new InvalidDataException("Use up to 1,200 characters of plain text for notes.");
        if(DisplayMode<0 || DisplayMode>2 || Upscaling<0 || Upscaling>2 || Width<640 || Width>16384 || Height<480 || Height>8640)
            throw new InvalidDataException("Choose a valid display mode and size between 640 × 480 and 16384 × 8640.");
        if(FpsMode<0 || FpsMode>3 || Limit<30 || Limit>240) throw new InvalidDataException("Use an FPS limit from 30 to 240.");
        if(Commands==null || Commands.Length>CommandKeys.Count || Commands.Distinct().Count()!=Commands.Length ||
           Commands.Any(k=>!CommandKeys.Contains(k)) || Motion==null || Motion.Length!=3 || Motion.Any(c=>c!='0' && c!='1'))
            throw new InvalidDataException("Invalid command or motion options. Only built-in switches are accepted.");
        Changes();
    }
    internal void Adjust(List<Setting> plan) {
        foreach(var change in Changes()) {
            var current=plan.Find(s=>s.Key==change.Key);
            if(change.Value==GraphicChoice.Keep) {if(current!=null) plan.Remove(current);}
            else if(current!=null) current.Value=change.Value;
            else plan.Add(new Setting(GraphicChoice.ByKey[change.Key].Name,change.Key,change.Value));
        }
    }
    internal void SetTuning(Tuning tuning) {
        foreach(var command in tuning.Items) command.Enabled=Commands.Contains(command.Key);
        int mode=FpsMode==1 && tuning.DisplayCap==0?0:FpsMode;
        if(Preset==3) tuning.CompetitiveCap=mode; else tuning.CapMode=mode;
        tuning.CustomCap=Limit;
    }
    /// <summary>Read a shared JSON file as untrusted data. Bound its size and depth
    /// and reject duplicate or unknown fields before the editor receives it.</summary>
    internal static ProfileFile Open(string path) {
        try {
            using(var file=File.OpenRead(path)) {
                if(file.Length==0 || file.Length>MaxBytes) throw new InvalidDataException("Choose a profile JSON file up to 32 KB.");
                var limits=new XmlDictionaryReaderQuotas{MaxDepth=5,MaxStringContentLength=4096,MaxArrayLength=128};
                using(var xml=JsonReaderWriterFactory.CreateJsonReader(file,limits)) {
                    var root=XElement.Load(xml,LoadOptions.PreserveWhitespace);
                    if(xml.Read() || (string)root.Attribute("type")!="object" || root.Attribute("__type")!=null ||
                        !Fields.SetEquals(root.Elements().Select(e=>e.Name.LocalName)) || root.Elements().Count()!=Fields.Count)
                        throw new InvalidDataException("The profile contains missing, duplicate or unrecognized fields.");
                    foreach(var field in root.Elements()) {
                        var type=typeof(ProfileFile).GetField(field.Name.LocalName).FieldType;
                        string expected=type==typeof(int)?"number":type==typeof(string[])?"array":"string";
                        if((string)field.Attribute("type")!=expected || field.HasElements && expected!="array" ||
                           field.Elements().Any(e=>(string)e.Attribute("type")!="string" || e.HasElements))
                            throw new InvalidDataException("Invalid profile field type.");
                    }
                    using(var reader=root.CreateReader()) {
                        var data=(ProfileFile)new DataContractJsonSerializer(typeof(ProfileFile)).ReadObject(reader);
                        data.Validate();return data;
                    }
                }
            }
        } catch(Exception e) {
            if(e is InvalidDataException || e is IOException || e is UnauthorizedAccessException) throw;
            throw new InvalidDataException("Couldn’t read this file. Choose a JSON export from RUST OPTIMIZER.",e);
        }
    }
    internal void WriteFile(string path,bool replace) {
        Validate();
        if(!String.Equals(Path.GetExtension(path),".json",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Choose a .json filename.");
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=JsonReaderWriterFactory.CreateJsonWriter(file,Encoding.UTF8,false,true,"  ")) {
                new DataContractJsonSerializer(typeof(ProfileFile)).WriteObject(writer,this);
            }
            Open(tmp);
            if(replace && File.Exists(path)) File.Replace(tmp,path,null);
            else File.Move(tmp,path);
        } finally {if(File.Exists(tmp)) File.Delete(tmp);}
    }
    internal void Save(string home) {
        string id=Id??Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(Folder(home));
        WriteFile(LocalPath(home,id),Id!=null);Id=id;
    }
    internal static List<ProfileFile> List(string home,out int skipped) {
        var result=new List<ProfileFile>();skipped=0;
        if(Directory.Exists(Folder(home))) foreach(string path in Directory.EnumerateFiles(Folder(home),"*.json")) {
            string id=Path.GetFileNameWithoutExtension(path);
            Guid parsed;
            if(!Guid.TryParseExact(id,"N",out parsed)) continue;
            try {
                var item=Open(path);item.Id=id;result.Add(item);
            } catch(Exception e) {skipped++;Activity.Error("Read saved profile",e);}
        }
        return result.OrderBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    internal static string Unique(string name,IEnumerable<ProfileFile> library) {
        string stem=String.IsNullOrWhiteSpace(name)?"My profile":name.Trim();
        string result=stem;
        for(int i=2;library.Any(p=>String.Equals(p.Name,result,StringComparison.OrdinalIgnoreCase));i++) {
            string suffix=" ("+i+")";
            result=stem.Substring(0,Math.Min(NameLength-suffix.Length,stem.Length)).TrimEnd()+suffix;
        }
        return result;
    }
}

internal partial class Optimizer {
    ProfileFile custom;
    string[] priorSettings;
    string[] ControlSettings() {
        return new[]{aspect.ToString(),customW.ToString(),customH.ToString(),upscale.ToString(),tuning.Encode(),motion.Encode()};
    }
    void ReadControls(string[] data) {
        aspect=Limit(data[0],2,0);
        customW=Limit(data[1],16384,1440);customH=Limit(data[2],8640,1080);
        upscale=Limit(data[3],2,0);
        if(data.Length>=5) savedTuning=data[4];
        if(data.Length>=6) motion.Decode(data[5]);
    }
    string ProfileName {get{return newEngine?EngineName:custom==null?Profiles.Names[profile]:custom.Name;}}
    ProfileFile CaptureProfile() {
        return new ProfileFile {
            Id=custom==null?null:custom.Id, Name=custom==null?"My "+Profiles.Names[profile]:custom.Name,
            Notes=custom==null?"":custom.Notes,Base=Profiles.Names[profile],Graphics=custom==null?new string[0]:custom.Graphics.ToArray(),
            DisplayMode=aspect,Width=aspect==2?Width:1440,Height=aspect==2?Height:1080,Upscaling=upscale,
            FpsMode=CurrentCap,Limit=CurrentCap==3?Limit(inputCap.Text,240,0):tuning.CustomCap,
            Commands=tuning.Items.Where(t=>t.Enabled).Select(t=>t.Key).ToArray(),Motion=motion.Encode()
        };
    }
    // Selecting a profile changes the preview. Only the normal review and
    // apply flow may write an imported selection to the game.
    void UseCustom(ProfileFile item) {
        if(queued || comparing || savingPc || installing) return;
        item.Validate();
        if(custom==null) priorSettings=ControlSettings();
        custom=item;profile=item.Preset;upscale=item.Upscaling;
        if(item.DisplayMode==2){customW=item.Width;customH=item.Height;}
        item.SetTuning(tuning);motion.Decode(item.Motion);inputCap.Text=tuning.CustomCap.ToString();
        SetMode(item.DisplayMode);
        Navigate(0);Save();
        Activity.Log("Selected custom profile");
        Flash("Profile selected. Review settings before saving changes to Rust.");
    }
    void ManageProfiles() {
        if(queued || comparing || savingPc || installing) return;
        Activity.Log("Opened profile manager");
        new ProfileEditor(this).Dialog.ShowDialog();
    }
}
}
