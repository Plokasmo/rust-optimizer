using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RustV3 {
internal sealed class PixelPad:FrameworkElement {
    internal const int Side=31;
    internal static readonly string Empty=new string('0',Side*Side);
    readonly List<string> history=new List<string>();
    readonly Reticle draft;
    readonly Action changed;
    internal bool MirrorX,MirrorY;
    int x=15,y=15;
    bool painting;
    internal PixelPad(Reticle design,Action redraw) {
        draft=design;changed=redraw;Focusable=true;Cursor=Cursors.Cross;
        Width=Height=Side*11;
        AutomationProperties.SetName(this,"Crosshair grid. Arrow keys move, Space toggles a pixel, Ctrl+Z undoes.");
    }
    void Remember() {
        if(history.Count>=50) history.RemoveAt(0);
        history.Add(draft.Pixels);
    }
    void Apply(string pixels) {
        draft.Pixels=pixels;InvalidateVisual();changed();
    }
    internal void Undo() {
        if(history.Count==0) return;
        string last=history.Last();history.RemoveAt(history.Count-1);Apply(last);
    }
    internal void Clear() {if(draft.Pixels!=Empty) {Remember();Apply(Empty);}}
    internal void Stroke(int col,int row,bool draw,bool start) {
        if(col<0 || row<0 || col>=Side || row>=Side) return;
        if(start) {Remember();x=col;y=row;}
        var data=draft.Pixels.ToCharArray();
        int steps=Math.Max(1,Math.Max(Math.Abs(col-x),Math.Abs(row-y)));
        for(int i=1;i<=steps;i++) {
            int a=x+(int)Math.Round((col-x)*i/(double)steps),b=y+(int)Math.Round((row-y)*i/(double)steps);
            char bit=draw?'1':'0';
            data[b*Side+a]=bit;
            if(MirrorX) data[b*Side+30-a]=bit;
            if(MirrorY) data[(30-b)*Side+a]=bit;
            if(MirrorX && MirrorY) data[(30-b)*Side+30-a]=bit;
        }
        x=col;y=row;Apply(new string(data));
    }
    void Pointer(MouseEventArgs e,bool start) {
        Point p=e.GetPosition(this);
        int a=(int)Math.Floor(p.X/11),b=(int)Math.Floor(p.Y/11);
        if(start || a!=x || b!=y) Stroke(a,b,painting,start);
    }
    protected override void OnMouseDown(MouseButtonEventArgs e) {
        if(e.ChangedButton!=MouseButton.Left && e.ChangedButton!=MouseButton.Right) return;
        Focus();painting=e.ChangedButton==MouseButton.Left;
        CaptureMouse();Pointer(e,true);e.Handled=true;
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if(IsMouseCaptured) Pointer(e,false);
    }
    protected override void OnMouseUp(MouseButtonEventArgs e) {
        if(IsMouseCaptured) {ReleaseMouseCapture();e.Handled=true;}
    }
    protected override void OnKeyDown(KeyEventArgs e) {
        if(e.Key==Key.Z && Keyboard.Modifiers==ModifierKeys.Control) Undo();
        else if(e.Key==Key.Space) Stroke(x,y,draft.Pixels[y*Side+x]!='1',true);
        else if(e.Key==Key.Left) x=Math.Max(0,x-1);
        else if(e.Key==Key.Right) x=Math.Min(30,x+1);
        else if(e.Key==Key.Up) y=Math.Max(0,y-1);
        else if(e.Key==Key.Down) y=Math.Min(30,y+1);
        else return;
        InvalidateVisual();e.Handled=true;
    }
    protected override void OnRender(DrawingContext dc) {
        var grid=new SolidColorBrush(Color.FromRgb(47,50,56));
        var cell=new SolidColorBrush(Color.FromRgb(27,29,33));
        var axis=new SolidColorBrush(Color.FromRgb(76,46,43));
        var ink=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+draft.Hex));
        dc.DrawRectangle(grid,null,new Rect(0,0,Width,Height));
        for(int i=0;i<draft.Pixels.Length;i++) {
            int a=i%Side,b=i/Side;
            var fill=draft.Pixels[i]=='1'?ink:a==15 && b==15?Brushes.IndianRed:a==15 || b==15?axis:cell;
            dc.DrawRectangle(fill,null,new Rect(a*11,b*11,10,10));
        }
        if(IsKeyboardFocused) dc.DrawRectangle(null,new Pen(Brushes.White,1),new Rect(x*11+.5,y*11+.5,9,9));
    }
}
internal partial class Optimizer {
    void DrawSight() {
        bool editingPixels=sights.Current.Custom;
        if(!editingPixels && sights.Designs.Count>=CrosshairSet.Standard+32) {
            SightNotice("Remove a saved design to make room for a drawing.",true);return;
        }
        var draft=sights.Current.Copy();
        if(!editingPixels) {
            draft.Shape=12;draft.Pixels=PixelPad.Empty;draft.Weight=1;
            int n=1;
            do {draft.Name="Drawing "+n++;} while(sights.Designs.Any(d=>String.Equals(d.Name,draft.Name,StringComparison.OrdinalIgnoreCase)));
        }
        var dialog=PixelDialog(draft);
        if(dialog.ShowDialog()!=true) return;
        if(editingPixels) sights.Designs[sights.Index]=draft;
        else sights.Add(draft.Name,draft);
        SyncSight();MarkSight();FlushSight();
    }
    Window PixelDialog(Reticle draft) {
        StackPanel body;
        Button save=null;
        var dialog=Dialog("Draw a crosshair","Drag to draw. Right-drag to erase. The red guides mark the center.",out body,"Save drawing",b=>save=b);
        ((DockPanel)dialog.Content).Background=dialog.Background;
        dialog.Width=Math.Min(688,SystemParameters.WorkArea.Width-12);
        dialog.Height=Math.Min(590,SystemParameters.WorkArea.Height-12);
        dialog.MinWidth=Math.Min(660,dialog.Width);
        var view=new SightView{Design=draft,Zoom=1};
        var stage=new Grid{Height=132,Background=Scene.Range(true),ClipToBounds=true};
        stage.Children.Add(view);
        var name=new TextBox{Text=draft.Name,MaxLength=24,Style=(Style)win.Resources[typeof(TextBox)],FontSize=14,Margin=new Thickness(0,4,0,8)};
        AutomationProperties.SetName(name,"Drawing name");
        var note=Label("");
        Action update=()=>{
            view.InvalidateVisual();
            draft.Name=name.Text.Trim();
            bool taken=sights.Designs.Any(s=>!(sights.Current.Custom && s==sights.Current) && String.Equals(s.Name,draft.Name,StringComparison.OrdinalIgnoreCase));
            save.IsEnabled=draft.Valid && !taken;
            note.Text=taken?"That name is already in use.":draft.Pixels==PixelPad.Empty?"Draw at least one pixel.":!save.IsEnabled?"Give this drawing a name.":"Adjust its color and size under Design.";
        };
        var pad=new PixelPad(draft,update);
        var side=new StackPanel{Margin=new Thickness(17,0,3,0)};
        side.Children.Add(Label("Name",13,true));side.Children.Add(name);side.Children.Add(stage);
        Button lr=null,tb=null;
        lr=SightButton("Mirror left / right",()=>{pad.MirrorX=!pad.MirrorX;Highlight(lr,pad.MirrorX);});
        tb=SightButton("Mirror top / bottom",()=>{pad.MirrorY=!pad.MirrorY;Highlight(tb,pad.MirrorY);});
        lr.Margin=new Thickness(0,8,0,5);tb.Margin=new Thickness(0,0,0,5);
        side.Children.Add(lr);side.Children.Add(tb);
        side.Children.Add(Strip(SightButton("Undo",pad.Undo),SightButton("Clear",pad.Clear)));
        note.Margin=new Thickness(0,8,0,0);side.Children.Add(note);
        var row=new DockPanel();DockPanel.SetDock(pad,Dock.Left);row.Children.Add(pad);row.Children.Add(side);
        body.Children.Add(row);name.TextChanged+=(s,e)=>update();update();
        return dialog;
    }
}
}
