using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace RustV3 {
[DataContract]
internal sealed class Reticle {
    [DataMember] public string Name,Hex;
    [DataMember(EmitDefaultValue=false)] public string Pixels;
    internal bool Custom {get{return Shape==12;}}
    [DataMember] public int Shape,Length,Gap,Weight,Outline,Dot,Opacity;
    internal Reticle Copy() {return (Reticle)MemberwiseClone();}
    internal bool Valid {
        get {
            return !String.IsNullOrWhiteSpace(Name) && Name.Length<=24 && !Name.Any(Char.IsControl) &&
                Regex.IsMatch(Hex??"",@"\A[A-Fa-f0-9]{6}\z") && Shape>=0 && Shape<=12 &&
                (Custom?Weight<=3 && Pixels!=null && Pixels.Length==961 && Pixels.Contains("1") && Pixels.All(c=>c=='1' || c=='0'):Pixels==null) &&
                Length>=2 && Length<=32 && Gap>=0 && Gap<=24 && Weight>=1 && Weight<=8 &&
                Outline>=0 && Outline<=4 && Dot>=(Shape==1?1:0) && Dot<=16 && Opacity>=10 && Opacity<=100;
        }
    }
    internal static readonly string[] Names={"Cross","Dot","Classic","Ring","Ring dot","T","X","Chevron","Corners","Square","Diamond","Split"};
    internal static Reticle Default(int shape) {
        return new Reticle{Name=Names[shape],Shape=shape,Hex="73FF56",Opacity=100,Outline=1,Weight=2,
            Length=shape==1?3:shape==8?5:7,Gap=shape==0?0:shape==8?5:3,
            Dot=shape==1?5:shape==2 || shape==4 || shape==11?3:0};
    }
    // Draw the same geometry for the preset tiles, preview and Windows overlay.
    internal void Draw(DrawingContext dc,Point center,double scale) {
        var ink=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+Hex));
        dc.PushTransform(new TranslateTransform(center.X,center.Y));
        dc.PushTransform(new ScaleTransform(scale,scale));
        dc.PushOpacity(Opacity/100.0);
        if(Outline>0) Paint(dc,Brushes.Black,Outline);
        Paint(dc,ink,0);
        dc.Pop();dc.Pop();dc.Pop();
    }
    void Paint(DrawingContext dc,Brush brush,double border) {
        if(Custom) {
            double size=Weight+2*border;
            for(int i=0;i<Pixels.Length;i++) if(Pixels[i]=='1')
                dc.DrawRectangle(brush,null,new Rect((i%31-15)*Weight-Math.Floor(size/2),(i/31-15)*Weight-Math.Floor(size/2),size,size));
            return;
        }
        double g=Gap,r=g+Length,w=Weight+2*border;
        var pen=new Pen(brush,w){LineJoin=PenLineJoin.Miter};
        Action<double,double,double,double> line=(x,y,a,b)=>{
            double dx=a-x,dy=b-y,ratio=border/Math.Sqrt(dx*dx+dy*dy);
            dc.DrawLine(pen,new Point(x-dx*ratio,y-dy*ratio),new Point(a+dx*ratio,b+dy*ratio));
        };
        bool rotated=Shape==6 || Shape==10;
        if(rotated) dc.PushTransform(new RotateTransform(45));
        switch(Shape) {
            case 1:break;
            case 3:case 4:
                dc.DrawEllipse(null,pen,new Point(),Length,Length);break;
            case 7:
                line(-r,g+Length,0,g);line(0,g,r,g+Length);break;
            case 8:
                foreach(int i in new[]{-1,1}) foreach(int j in new[]{-1,1}) {
                    line(i*g,j*r,i*r,j*r);line(i*r,j*g,i*r,j*r);
                }
                break;
            case 9:case 10:
                dc.DrawRectangle(null,pen,new Rect(-Length,-Length,2*Length,2*Length));break;
            default:
                line(-r,0,-g,0);line(g,0,r,0);
                if(Shape!=11) {
                    if(Shape!=5) line(0,-r,0,-g);
                    line(0,g,0,r);
                }
                break;
        }
        if(rotated) dc.Pop();
        if(Dot>0) dc.DrawEllipse(brush,null,new Point(),Dot/2.0+border,Dot/2.0+border);
    }
}

[DataContract]
internal sealed class CrosshairSet {
    internal const int Standard=12;
    [DataMember] internal List<Reticle> Designs=Enumerable.Range(0,Standard).Select(Reticle.Default).ToList();
    [DataMember] internal int Index,X,Y,AimMode;
    [DataMember] internal bool Enabled,OnlySaved,Borderless;
    [DataMember] internal int Aim=2,Toggle=119,Next=120,Previous=118;
    internal Reticle Current {get{return Designs[Index];}}
    internal static readonly Dictionary<int,string> Keys=BuildKeys();
    static Dictionary<int,string> BuildKeys() {
        var keys=new Dictionary<int,string>{{0,"Disabled"},{2,"Right mouse"},{4,"Middle mouse"},{5,"Mouse 4"},{6,"Mouse 5"},
            {1,"Left mouse"},{160,"Left Shift"},{162,"Left Ctrl"},{164,"Left Alt"},{32,"Space"},{45,"Insert"},{36,"Home"},
            {35,"End"},{33,"Page Up"},{34,"Page Down"},{145,"Scroll Lock"}};
        for(int i=2;i<=12;i++) keys.Add(111+i,"F"+i);
        for(int i=0;i<10;i++) keys.Add(96+i,"Num "+i);
        for(int i=65;i<=90;i++) keys.Add(i,((char)i).ToString());
        return keys;
    }
    internal bool KeysValid() {
        var used=new HashSet<int>();
        return Aim!=0 && new[]{Aim,Toggle,Next,Previous}.All(k=>Keys.ContainsKey(k) && (k==0 || used.Add(k)));
    }
    internal bool Valid() {
        return Designs!=null && Designs.Count>=Standard && Designs.Count<=Standard+32 &&
            Index>=0 && Index<Designs.Count && Designs.All(s=>s!=null && s.Valid) &&
            Enumerable.Range(0,Standard).All(i=>Designs[i].Shape==i && Designs[i].Name==Reticle.Names[i]) &&
            Designs.Select(s=>s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==Designs.Count &&
            X>=-50 && X<=50 && Y>=-50 && Y<=50 && AimMode>=0 && AimMode<=2 && KeysValid();
    }
    internal void Step(int delta) {
        int start=OnlySaved && Designs.Count>Standard?Standard:0;
        int n=Designs.Count-start;
        Index=Index<start?(delta>0?start:Designs.Count-1):start+(Index-start+n+delta)%n;
    }
    internal void Add(string name,Reticle source=null) {
        var copy=(source??Current).Copy();copy.Name=name.Trim();
        if(Designs.Count>=Standard+32) throw new InvalidDataException("You have 32 saved designs. Remove one before adding another.");
        if(!copy.Valid || Designs.Any(d=>String.Equals(d.Name,copy.Name,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Choose a unique name between 1 and 24 characters.");
        Designs.Add(copy);Index=Designs.Count-1;
    }
    internal void Remove() {
        if(Index<Standard) return;
        int original=Current.Custom?0:Current.Shape;
        Designs.RemoveAt(Index);Index=original;
        if(Designs.Count==Standard) OnlySaved=false;
    }
    internal void Reset() {
        if(Current.Custom) {
            Current.Weight=1;Current.Outline=1;Current.Opacity=100;Current.Hex="73FF56";return;
        }
        var fresh=Reticle.Default(Current.Shape);fresh.Name=Current.Name;Designs[Index]=fresh;
    }
    internal static CrosshairSet Load(string file) {
        if(!File.Exists(file)) return new CrosshairSet();
        using(var stream=File.OpenRead(file)) {
            if(stream.Length>65536) throw new InvalidDataException("Oversized crosshair settings.");
            var value=(CrosshairSet)new DataContractJsonSerializer(typeof(CrosshairSet)).ReadObject(stream);
            if(value==null || !value.Valid()) throw new InvalidDataException("Invalid crosshair settings.");
            return value;
        }
    }
    internal void Save(string file) {
        if(!Valid()) throw new InvalidDataException("Check the crosshair settings.");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string temp=file+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                new DataContractJsonSerializer(typeof(CrosshairSet)).WriteObject(output,this);
            if(File.Exists(file)) File.Replace(temp,file,null);else File.Move(temp,file);
        } finally {if(File.Exists(temp)) File.Delete(temp);}
    }
}

// One action per press. Losing focus releases the aim latch and disarms held shortcuts.
internal sealed class SightInput {
    bool ready,aimed,wasAim,wasToggle,wasNext,wasPrevious;
    internal bool Paused;
    internal void Unfocus() {ready=aimed=false;}
    internal bool Sample(CrosshairSet settings,Func<int,bool> down,bool preview) {
        bool aim=settings.AimMode!=2 && down(settings.Aim);
        bool toggle=!preview && settings.Toggle!=0 && down(settings.Toggle);
        bool next=!preview && settings.Next!=0 && down(settings.Next);
        bool previous=!preview && settings.Previous!=0 && down(settings.Previous);
        if(ready) {
            if(settings.AimMode==1 && aim && !wasAim) aimed=!aimed;
            if(toggle && !wasToggle) Paused=!Paused;
            if(next && !wasNext) settings.Step(1);
            else if(previous && !wasPrevious) settings.Step(-1);
        }
        if(settings.AimMode!=1) aimed=aim;
        wasAim=aim;wasNext=next;wasPrevious=previous;wasToggle=toggle;ready=true;
        return !Paused && !aimed;
    }
}

internal sealed class SightView:FrameworkElement {
    internal Reticle Design;
    internal double Zoom=1;
    internal bool Physical;
    protected override void OnRender(DrawingContext dc) {
        if(Design==null) return;
        double scale=Zoom;
        var src=PresentationSource.FromVisual(this);
        if(Physical && src!=null && src.CompositionTarget!=null) scale*=src.CompositionTarget.TransformFromDevice.M11;
        Design.Draw(dc,new Point(ActualWidth/2,ActualHeight/2),scale);
    }
}
}
