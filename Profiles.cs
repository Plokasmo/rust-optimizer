using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace RustV3 {
internal class Setting {
    public string Name,Key,Value;
    public Setting(string name,string key,string value) { Name=name; Key=key; Value=value; }
}
/// <summary>Builds proposed game settings. Keep the preset order stable because
/// saved profiles and benchmark results refer to these numeric indices.</summary>
internal static class Profiles {
    public static readonly string[] Names={"Performance","Quality","Balanced","Competitive"};
    public static readonly string[] Notes={
        "Reduce shadows, foliage and particles to favor frame rate.",
        "Full textures, richer lighting and longer views for exploring.",
        "Keep distant detail while cutting expensive reflections and effects.",
        "90° field of view and 1,500 m draw distance with minimal graphics detail."};
    public static List<Setting> Create(int index,bool dlss,bool native,IEnumerable<Setting> commands=null) {
        var list=new List<Setting>();
        Action<string,string,string> add=(name,key,values)=>{
            var choices=values.Split(' ');
            string val=choices.Length==1?values:choices[index];
            if(val!="-") list.Add(new Setting(name,key,val));
        };
        // Columns: Performance, Quality, Balanced, Competitive.
        add("Draw distance","graphics.drawdistance","1200 2500 1900 1500");
        add("Field of view","graphics.fov","- - - 90");
        add("Texture mip limit","graphicssettings.globaltexturemipmaplimit","1 0 1 2");
        add("Shadow quality","graphicssettings.shadowqualitypreset","0 2 1 0");
        add("Shadow lights","graphics.shadowlights","1 3 1 1");
        add("Contact shadows","graphics.contactshadows","False True False False");
        add("Earlier shadow detail reduction","graphics.aggressiveshadowlod","True False True True");
        add("Reduce distant clothing shadows","graphics.aggressiveshadowlodwearable","True False False True");
        add("Foot placement distance (m)","player.footikdistance","10 30 20 5");
        add("Filtering mode","graphicssettings.anisotropicfiltering","1 2 1 0");
        add("Anisotropic filtering","graphics.af","2 16 8 1");
        add("Level of detail bias","graphics.lodbias","0.5 2 1 0.5");
        add("Terrain parallax","graphics.parallax","0 2 0 0");
        add("Object detail","mesh.quality","30 180 100 0");
        add("Terrain detail","terrain.quality","10 100 50 0");
        add("Tree detail","tree.quality","20 150 70 0");
        add("Tree meshes","tree.meshes","10 80 40 10");
        add("Decor detail","decor.quality","0 80 20 0");
        add("Grass detail","grass.quality","0 80 25 0");
        add("Grass displacement","grass.displacement","False True False False");
        add("Particles","particle.quality","5 80 35 0");
        add("Water detail","water.quality","0 2 1 0");
        add("Water reflections","water.reflections","0 2 0 0");
        add("Ambient occlusion","effects.ao","False True False False");
        add("Light shafts","effects.shafts","False True False False");
        add("Bloom","effects.bloom","False True False False");
        add("Motion blur","effects.motionblur","False");
        add("Depth of field","graphics.dof","False");
        add("Sharpen","effects.sharpen","True False True False");
        add("VSync","graphics.vsync","0");
        if(index==3) {
            add("Anti-aliasing","effects.antialiasing","0");
            add("Advanced weather","graphics.advancedweather","False");
            add("Volumetric clouds","graphics.volumetric_clouds","0");
            add("Distant shadows","graphics.impostorshadows","False");
            add("Soft particles","graphicssettings.softparticles","False");
            add("LOD crossfade","graphicssettings.enablelodcrossfade","False");
            add("Pixel lights","graphicssettings.pixellightcount","0");
            add("Lens dirt","effects.lensdirt","False");
            add("Vignette","effects.vignet","False");
        }
        if(dlss || native) {
            add("DLAA","graphics.dlaa","False");
            add("DLSS","graphics.dlss",dlss?"2":"-1");
        }
        add("Dynamic render scale","graphics.dynamicrenderscale","False");
        add("Render scale","graphics.renderscale","1");
        if(commands!=null) list.AddRange(commands.Where(c=>!list.Any(s=>s.Key==c.Key)));
        return list;
    }
    public static IEnumerable<Setting> Managed() {
        return Create(3,false,true,Tuning.All());
    }
}
/// <summary>Reads quoted key/value entries in client.cfg. Patch the values in
/// the original text so unrelated settings, spacing and comments survive.</summary>
internal class Config {
    static readonly Regex Line=new Regex(@"(?m)^[ \t]*(?<key>[\w.]+)[ \t]+""(?<v>[^""\r\n]*)""[ \t]*(?:(?://|#)[^\r\n]*)?\r?$",RegexOptions.CultureInvariant);
    readonly Dictionary<string,string> values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    readonly string raw;
    public IEnumerable<string> Keys {get{return values.Keys;}}
    public bool Has(string key) {return values.ContainsKey(key);}
    public string Get(string key) {return Has(key)?values[key]:null;}
    public Config(string content) {
        raw=content;
        foreach(Match m in Line.Matches(raw))
            values[m.Groups["key"].Value]=m.Groups["v"].Value;
    }
    public string Patch(IEnumerable<Setting> changes) {
        var updates=changes.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
        return Line.Replace(raw,m=>{
            string v;
            if(!updates.TryGetValue(m.Groups["key"].Value,out v)) return m.Value;
            var old=m.Groups["v"];
            if(!Regex.IsMatch(v,@"^(True|False|-?\d+(?:\.\d+)?)$",RegexOptions.IgnoreCase))
                throw new InvalidDataException("Unexpected graphics value. No changes written.");
            return m.Value.Remove(old.Index-m.Index,old.Length).Insert(old.Index-m.Index,v);
        });
    }
}
internal class Store {
    static readonly Encoding Utf8=new UTF8Encoding(false,true);
    public readonly string FilePath,Folder;
    public Store(string path,string home) {
        FilePath=Path.GetFullPath(path);
        if(!String.Equals(Path.GetFileName(path),"client.cfg",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose Rust's cfg\\client.cfg file.");
        using(var sha=SHA256.Create()) Folder=Path.Combine(home,"Backups",BitConverter.ToString(sha.ComputeHash(Utf8.GetBytes(FilePath.ToUpperInvariant())),0,10).Replace("-",""));
    }
    public string[] Backups() {
        return Directory.Exists(Folder)?Directory.GetFiles(Folder,"*.cfg").OrderByDescending(x=>x).ToArray():new string[0];
    }
    static string Decode(byte[] bytes) {return Utf8.GetString(bytes).TrimStart('\uFEFF');}
    public Config Read() {return new Config(Decode(File.ReadAllBytes(FilePath)));}
    public string Snapshot(IEnumerable<string> names,Config expected) {
        var bytes=File.ReadAllBytes(FilePath);
        var actual=new Config(Decode(bytes));
        var keys=names.Distinct().ToArray();
        if(keys.Any(key=>actual.Get(key)!=expected.Get(key))) throw new IOException("Rust saved changes. Reopen the comparison and try again.");
        Directory.CreateDirectory(Folder);
        string id=DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fffffff",System.Globalization.CultureInfo.InvariantCulture);
        string path=Path.Combine(Folder,id+"-test.cfg");
        File.WriteAllLines(path+".keys",keys);
        using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write)) stream.Write(bytes,0,bytes.Length);
        if(!File.ReadAllBytes(path).SequenceEqual(bytes)) throw new IOException("Could not verify the pre-test backup.");
        return path;
    }
    /// <summary>Reread the file, check any reviewed values, and back up changed keys
    /// before replacing it. A restore merges the saved values into today's config.</summary>
    /// <returns>Number of existing keys changed. Zero means no write was needed.</returns>
    public int Apply(List<Setting> plan,string restore,Func<bool> running, Config reviewed=null) {
        if(running()) throw new IOException("Rust is running. Close it before writing settings.");
        var original=File.ReadAllBytes(FilePath);
        var cfg=new Config(Decode(original));
        if(!cfg.Has("graphics.drawdistance")) throw new InvalidDataException("No Rust graphics settings found. Run Rust once and select its client.cfg.");
        if(restore!=null) {
            if(!Backups().Contains(restore)) throw new IOException("Backup no longer available.");
            var saved=new Config(Decode(File.ReadAllBytes(restore)));
            IEnumerable<Setting> keys=Profiles.Create(0,true,false).Concat(new[]{new Setting("Field of view","graphics.fov","")});
            if(File.Exists(restore+".keys")) {
                var touched=File.ReadAllLines(restore+".keys");
                // Older Competitive backups also changed the sampling filter at half scale.
                keys=Profiles.Managed().Concat(new[]{new Setting("Scale sampling","graphics.renderscalesampling","")})
                    .Concat(NewEngine.Plan(true)).Where(s=>touched.Contains(s.Key)).GroupBy(s=>s.Key).Select(g=>g.First());
            }
            plan=keys.Where(s=>saved.Has(s.Key)).Select(s=>new Setting(s.Name,s.Key,saved.Get(s.Key))).ToList();
        }
        if(reviewed!=null && plan.Any(s=>cfg.Get(s.Key)!=reviewed.Get(s.Key)))
            throw new IOException("Rust settings changed since the preview. Review the refreshed values and apply again.");
        var changes=plan.Where(s=>cfg.Has(s.Key) && cfg.Get(s.Key)!=s.Value).ToList();
        if(changes.Count==0) return 0;
        var updated=Utf8.GetBytes((original.Length>=3 && original[0]==239 && original[1]==187 && original[2]==191?"\uFEFF":"")+cfg.Patch(changes));
        string id=DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fffffff",System.Globalization.CultureInfo.InvariantCulture);
        string tmp=Path.Combine(Path.GetDirectoryName(FilePath),"rov3-"+Guid.NewGuid().ToString("N")+".tmp");
        Directory.CreateDirectory(Folder);
        try {
            File.WriteAllBytes(tmp,updated);
            string backup=Path.Combine(Folder,id+".cfg");
            File.WriteAllLines(backup+".keys",changes.Select(s=>s.Key));
            using(var f=new FileStream(backup,FileMode.CreateNew,FileAccess.Write)) f.Write(original,0,original.Length);
            if(!File.ReadAllBytes(backup).SequenceEqual(original)) throw new IOException("Backup check failed.");
            if(!File.ReadAllBytes(FilePath).SequenceEqual(original) || running())
                throw new IOException("Rust started or its config changed. No settings applied. Try again after closing Rust.");
            File.Replace(tmp,FilePath,null);
            if(!File.ReadAllBytes(FilePath).SequenceEqual(updated)) throw new IOException("The saved file changed after writing. Check your backup.");
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
        return changes.Count;
    }
}
}
