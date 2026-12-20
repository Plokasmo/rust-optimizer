using System;
using System.Collections.Generic;
using System.Linq;

namespace RustV3 {
internal sealed class MotionOptions {
    public bool Eyes=true,Head=true,Qualified;
    public string Flags() {
        return (Eyes?" -player.eye_blinking False -player.eye_movement False":"")+
            (Head?" -client.headlerp 10 "+(Qualified?"-client.headlerp_inertia False":"-headlerp_inertia 0"):"");
    }
    public string Encode() {return (Eyes?"1":"0")+(Head?"1":"0")+(Qualified?"1":"0");}
    public void Decode(string data) {
        if(data==null || data.Length!=3 || data.Any(c=>c!='0' && c!='1')) return;
        Eyes=data[0]=='1';Head=data[1]=='1';Qualified=data[2]=='1';
    }
}
// All values are constants or bounded integers. No custom executable text is accepted.
internal sealed class Tweak {
    public readonly string Name,Key,Value,Help;
    public readonly bool Available,DefaultOn,Restart;
    public bool Enabled;
    public Tweak(string name,string key,string value,string help,bool standard,bool available=true,bool restart=false) {
        Name=name;Key=key;Value=value;Help=help;DefaultOn=standard;Available=available;Restart=restart;
        Enabled=standard;
    }
    public Setting Setting() {return new Setting(Name,Key,Value);}
}

internal sealed class Tuning {
    public readonly List<Tweak> Items;
    public readonly int DisplayCap;
    readonly bool roomy;
    public int CapMode,CompetitiveCap=2,CustomCap=120;
    public Tuning(Hardware hw,int hz) {
        DisplayCap=hz>=30?Math.Min(hz,240):0;
        int budget=BufferBudget(hw.Ram,hw.PhysicalMB);
        roomy=hw.Ram>=24 && hw.PhysicalMB>=22000;
        Items=new List<Tweak>{
            new Tweak("Max gibs · 0","effects.maxgibs","0","Limit debris when structures break.",true),
            new Tweak("Background FPS limit","fps.limitinbackground","True","Reduce work when Rust loses focus.",true),
            new Tweak("Menu FPS limit","fps.limitinmenu","True","Use the in-game frame cap in menus.",true),
            new Tweak("Distant object groups","graphics.hlod","True","Use simpler groups for distant scenery.",true),
            new Tweak("Volumetric clouds · off","graphics.volumetric_clouds","0","Reduce sky detail and GPU work.",false),
            new Tweak("GC buffer"+(budget>0?" · "+budget+" MB":""),"gc.buffer",budget.ToString(),"Reserve more RAM between collections. Test for stutter.",false,budget>0),
            new Tweak("Auto CPU affinity","system.auto_cpu_affinity","True","Rust selects cores at startup. Try on dual-CCD X3D CPUs.",false,true,true),
            new Tweak("NVIDIA Reflex · on","graphics.reflexmode","1","Reduce render queue latency on supported RTX systems.",false,hw.Rtx),
            new Tweak("Renderer consolidation","graphics.collapserenderers","True","Group detail levels to save memory. Restart required.",true,true,true),
            new Tweak("Render queue · 1 frame","graphics.maxqueuedframes","1","May lower input lag or reduce FPS. Test both ways.",false)
        };
    }
    public static int BufferBudget(int ram,long physicalMB) {
        if(ram<16 || physicalMB<=0) return 0;
        return (int)Math.Min(4096,Math.Min(physicalMB/8,ram>=32?4096:2048));
    }
    public void Preset(bool standard) {
        foreach(var t in Items) t.Enabled=standard && t.DefaultOn;
        CapMode=0;
        CompetitiveCap=standard?2:0;
    }
    public void ForHardware(Config cfg) {
        Preset(true);
        CapMode=DisplayCap>0 && cfg.Has("fps.limit")?1:0;
        foreach(var item in Items) {
            if(item.Key=="gc.buffer") item.Enabled=roomy && item.Available && cfg.Has(item.Key);
            if(item.Key=="graphics.reflexmode") item.Enabled=item.Available && cfg.Has(item.Key) && cfg.Get(item.Key)!="2";
        }
    }
    public string Encode() {
        return string.Join(",",Items.Where(t=>t.Enabled).Select(t=>t.Key))+"|"+CapMode+"|"+CustomCap+"|"+CompetitiveCap;
    }
    public void Decode(string text) {
        var parts=text.Split('|');int mode,cap,competitive=2;
        if((parts.Length!=3 && parts.Length!=4) || !int.TryParse(parts[1],out mode) || !int.TryParse(parts[2],out cap) ||
            parts.Length==4 && (!int.TryParse(parts[3],out competitive) || competitive<0 || competitive>3) ||
            mode<0 || mode>3 || cap<30 || cap>240) return;
        var keys=parts[0].Split(',');
        foreach(var t in Items) t.Enabled=keys.Contains(t.Key);
        CapMode=mode==1 && DisplayCap==0?0:mode;
        CompetitiveCap=competitive==1 && DisplayCap==0?2:competitive;
        CustomCap=cap;
    }
    public List<Setting> Plan(Config cfg,bool live=false,bool competitive=false) {
        var result=Items.Where(t=>t.Enabled && t.Available && cfg.Has(t.Key) && !(live && t.Restart))
            .Select(t=>t.Setting()).ToList();
        int mode=competitive?CompetitiveCap:CapMode;
        if(mode!=0 && cfg.Has("fps.limit")) {
            int cap=mode==1?DisplayCap:mode==2?0:CustomCap;
            if(cap>=30 && cap<=240 || mode==2)
                result.Add(new Setting("FPS limit","fps.limit",cap.ToString()));
        }
        return result;
    }
    public string F1(Config cfg,bool competitive=false) {
        var list=Plan(cfg,true,competitive);
        return list.Count==0?"":"meta.exec "+string.Join(" ",list.Select(s=>"\""+s.Key+" "+s.Value+"\""));
    }
    // Use fixed, supported launch keys only. Values come from the bounded plan.
    public string Startup(Config cfg,bool competitive=false) {
        return string.Concat(Plan(cfg,false,competitive).Where(s=>s.Key=="effects.maxgibs" || s.Key=="gc.buffer" || s.Key=="fps.limit" ||
            s.Key=="graphics.reflexmode" || s.Key=="system.auto_cpu_affinity")
            .Select(s=>" -"+s.Key+" "+s.Value));
    }
    public static IEnumerable<Setting> All() {
        var tuning=new Tuning(new Hardware(),0);
        return tuning.Items.Select(t=>t.Setting()).Concat(new[]{new Setting("FPS limit","fps.limit","0")});
    }
}
}
