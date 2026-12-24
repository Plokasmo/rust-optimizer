using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace RustV3 {
internal partial class Optimizer {
    CrosshairSet sights;
    readonly CrosshairOverlay overlay=new CrosshairOverlay();
    readonly SightInput sightInput=new SightInput(),previewInput=new SightInput();
    readonly DispatcherTimer sightClock=new DispatcherTimer(),sightSave=new DispatcherTimer();
    readonly SightView previewMark=new SightView();
    readonly Button[] sightButtons=new Button[CrosshairSet.Standard];
    readonly Slider[] sightSliders=new Slider[8];
    readonly TextBlock[] sightValues=new TextBlock[8];
    readonly TextBlock[] sightLabels=new TextBlock[8];
    Button drawSight;
    readonly ComboBox[] sightKeys=new ComboBox[4];
    readonly int[] keyCodes=CrosshairSet.Keys.Keys.ToArray();
    readonly string[] sightColors={"FFFFFF","73FF56","00E9FF","FFD932","FF563F","FF62D7","9186FF","111111"};
    readonly Button[] colorButtons=new Button[8];
    ComboBox savedSights,aimMode;
    Button sightEnable,sightDesignTab,sightAdvancedTab,sightDelete,sightCycle,sightWindow,sightZoom,sightBackdrop;
    TextBlock sightNote,sightTitle,previewHint,sightState;
    Grid sightScene;
    StackPanel sightDesign,sightAdvanced;
    TextBox sightName,sightHex;
    bool syncSight,sightDirty,overPreview,isAdvanced;
    int rangeScene,rangeZoom;
    string SightFile {get{return Path.Combine(home,"crosshairs.json");}}
    static readonly Func<int,bool> SightKeyDown=CrosshairOverlay.Down;
    static readonly string[] zoomText={"1×","2×","4×"};
    Button SightButton(string title,Action click,string style="Small") {
        var b=ActionButton(title,click,style);b.Padding=new Thickness(10,6,10,6);
        AutomationProperties.SetName(b,title);return b;
    }
    ComboBox SightCombo(string label,string[] choices) {
        var box=new ComboBox{Style=(Style)win.Resources["WipeFilter"],MinWidth=152,MaxDropDownHeight=256};
        foreach(string value in choices) box.Items.Add(value);
        AutomationProperties.SetName(box,label);return box;
    }
    void BuildSightPage() {
        string warning="";
        try {sights=CrosshairSet.Load(SightFile);}
        catch(Exception ex) {
            Activity.Error("Read crosshair settings",ex);
            sights=new CrosshairSet();
            warning="Could not read the previous designs. Using defaults. Changes will replace the damaged file.";
        }
        var parent=Get<StackPanel>("SightPage");
        var heading=Label("Crosshair",22,true);
        sightState=Label("");
        sightEnable=SightButton("Enable overlay",ToggleSight,"Primary");
        sightEnable.MinWidth=145;sightEnable.Padding=new Thickness(14,8,14,8);
        var title=Strip(heading,sightState);sightState.Margin=new Thickness(15,0,0,0);
        parent.Children.Add(Pair(title,sightEnable,12));
        var columns=Columns(parent,1.08,1);
        var left=new StackPanel();columns.Children.Add(left);
        sightScene=new Grid{Height=184,ClipToBounds=true,Background=Scene.Range(false)};
        sightScene.Children.Add(previewMark);
        sightTitle=Label("",14,true);sightTitle.Margin=new Thickness(10,5,10,5);
        var badge=new Border{Child=sightTitle,Background=ColorOf("C516171A"),HorizontalAlignment=HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(11)};
        sightScene.Children.Add(badge);
        previewHint=Label("",13,true);previewHint.VerticalAlignment=VerticalAlignment.Bottom;previewHint.Margin=new Thickness(14,0,0,10);
        sightScene.Children.Add(previewHint);
        sightScene.MouseEnter+=(s,e)=>{overPreview=true;previewInput.Unfocus();RunSightClock();};
        sightScene.MouseLeave+=(s,e)=>EndSightPreview();
        sightScene.MouseDown+=(s,e)=>{sightScene.Focusable=true;sightScene.Focus();};
        left.Children.Add(new Border{Child=sightScene,BorderThickness=new Thickness(1),BorderBrush=ColorOf("4D4E50")});
        sightBackdrop=SightButton("Day",()=>{
            rangeScene=(rangeScene+1)%3;
            sightScene.Background=rangeScene==2?ColorOf("494E52"):Scene.Range(rangeScene==1);
            sightBackdrop.Content=new[]{"Day","Dusk","Grey"}[rangeScene];
        });
        sightBackdrop.ToolTip="Change preview background";sightBackdrop.Width=64;
        sightZoom=SightButton("1×",()=>{
            rangeZoom=(rangeZoom+1)%3;
            previewMark.Zoom=1<<rangeZoom;previewMark.InvalidateVisual();sightZoom.Content=zoomText[rangeZoom];
        });
        sightZoom.ToolTip="Change preview magnification only";sightZoom.Width=47;
        drawSight=SightButton("Draw custom",DrawSight);
        var tools=Pair(Label("Presets",16,true),Strip(drawSight,sightBackdrop,sightZoom),7);
        tools.Margin=new Thickness(0,10,0,7);left.Children.Add(tools);
        var grid=new UniformGrid{Columns=6,Rows=2,Margin=new Thickness(-3,0,-3,8)};
        for(int i=0;i<sightButtons.Length;i++) {
            int index=i;
            var button=SightButton(Reticle.Names[i],()=>PickSight(index));
            var face=new StackPanel();
            var icon=new SightView{Design=Reticle.Default(i),Height=27,Width=40};
            icon.Design.Hex="F8F9F8";icon.Design.Outline=0;
            face.Children.Add(icon);
            var text=Label(Reticle.Names[i],12);text.HorizontalAlignment=HorizontalAlignment.Center;face.Children.Add(text);
            button.Content=face;button.Margin=new Thickness(3);button.Padding=new Thickness(1,3,1,5);
            grid.Children.Add(button);sightButtons[i]=button;
        }
        left.Children.Add(grid);
        savedSights=SightCombo("My crosshairs",new string[0]);
        savedSights.SelectionChanged+=(s,e)=>{
            if(syncSight) return;
            if(savedSights.SelectedIndex>0) PickSight(CrosshairSet.Standard+savedSights.SelectedIndex-1);
            else if(sights.Index>=CrosshairSet.Standard) SyncSight();
        };
        sightDelete=SightButton("Delete",()=>{
            if(sights.Index<CrosshairSet.Standard || MessageBox.Show(win,"Delete this saved crosshair?","Crosshair",MessageBoxButton.YesNo,
                MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            sights.Remove();SyncSight();MarkSight();
        });
        sightDelete.Margin=new Thickness(8,0,0,0);
        left.Children.Add(Pair(savedSights,sightDelete,8));
        sightName=new TextBox{MaxLength=24,FontSize=14,ToolTip="Give this copy a name"};
        AutomationProperties.SetName(sightName,"Name for a new crosshair");
        var copy=SightButton("Save copy",SaveSightCopy);
        copy.Margin=new Thickness(8,0,0,0);
        var nameLabel=Label("Name",13,true);nameLabel.Margin=new Thickness(0,0,9,0);
        var nameLine=Pair(sightName,copy);nameLine.Children.Insert(1,nameLabel);
        left.Children.Add(nameLine);
        sightName.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;SaveSightCopy();}};

        var right=Card(columns,2);
        sightDesignTab=SightButton("Design",()=>SightTab(false),"Flat");
        sightAdvancedTab=SightButton("Advanced",()=>SightTab(true),"Flat");
        foreach(var b in new[]{sightDesignTab,sightAdvancedTab}) b.BorderThickness=new Thickness(0,0,0,3);
        var reset=SightButton("Reset",ResetSight);
        right.Children.Add(Pair(Strip(sightDesignTab,sightAdvancedTab),reset,12));
        sightDesign=new StackPanel();sightAdvanced=new StackPanel();
        right.Children.Add(sightDesign);right.Children.Add(sightAdvanced);
        var palette=new UniformGrid{Rows=1,Margin=new Thickness(-2,0,8,0)};
        string[] labels={"White","Lime","Cyan","Yellow","Red","Pink","Purple","Black"};
        for(int i=0;i<sightColors.Length;i++) {
            int n=i;
            var b=SightButton(labels[i],()=>{sights.Current.Hex=sightColors[n];SyncSight();MarkSight();});
            b.ToolTip=labels[i];b.Content="";b.Padding=new Thickness(0);b.Margin=new Thickness(2);
            b.Background=ColorOf(sightColors[n]);b.Height=26;
            colorButtons[i]=b;palette.Children.Add(b);
        }
        sightHex=new TextBox{Width=94,MaxLength=7,FontFamily=new FontFamily("Consolas"),FontSize=14,ToolTip="Six-digit hex color, e.g. #73FF56"};
        AutomationProperties.SetName(sightHex,"Crosshair hex color");
        sightHex.TextChanged+=(s,e)=>{
            if(syncSight) return;
            string hex=sightHex.Text.TrimStart('#').ToUpperInvariant();
            if(hex.Length!=6 || !hex.All(Uri.IsHexDigit)) {sightHex.BorderBrush=Red;return;}
            sights.Current.Hex=hex;UpdatePalette();MarkSight();
        };
        sightHex.LostKeyboardFocus+=(s,e)=>{
            if(syncSight) return;
            if(sightHex.BorderBrush==Red) SightNotice("Enter six hex digits, for example #00E9FF. The previous color was kept.",true);
            SyncColor();
        };
        sightDesign.Children.Add(Pair(palette,sightHex,11));
        string[] titles={"Length","Gap","Thickness","Center dot","Outline","Opacity","Offset X","Offset Y"};
        int[] low={2,0,1,0,0,10,-50,-50},high={32,24,8,16,4,100,50,50};
        for(int i=0;i<titles.Length;i++) {
            int index=i;
            var slider=new Slider{Style=(Style)win.Resources["SightSlider"],Minimum=low[i],Maximum=high[i],SmallChange=1,LargeChange=2};
            AutomationProperties.SetName(slider,titles[i]);
            sightSliders[i]=slider;
            var value=Label("",13,true);value.Width=50;value.TextAlignment=TextAlignment.Right;sightValues[i]=value;
            var l=Label(titles[i],14,true);l.Width=99;sightLabels[i]=l;
            var row=Pair(slider,value,i<6?8:0);row.Children.Insert(1,l);
            slider.ValueChanged+=(s,e)=>{if(!syncSight) ChangeSightSize(index,(int)slider.Value);};
            if(i<6) sightDesign.Children.Add(row);
            else {if(i==6) BuildSightControls();sightAdvanced.Children.Add(row);}
        }
        var demo=Label("Try the aim button over the preview. Open the tab beside Design to change aim behavior and shortcuts.");
        demo.Margin=new Thickness(0,8,0,0);sightDesign.Children.Add(demo);
        sightNote=Label("");sightNote.Margin=new Thickness(0,9,0,0);
        AutomationProperties.SetLiveSetting(sightNote,AutomationLiveSetting.Polite);
        right.Children.Add(sightNote);
        sightSave.Interval=TimeSpan.FromMilliseconds(350);
        sightSave.Tick+=(s,e)=>FlushSight();
        sightClock.Tick+=(s,e)=>TickSight();
        win.Loaded+=(s,e)=>RunSightClock();
        win.Closed+=(s,e)=>{sightClock.Stop();FlushSight();overlay.Dispose();};
        SightTab(false);SyncSight();SightNotice(warning);
    }
    void BuildSightControls() {
        aimMode=SightCombo("Hide while aiming",new[]{"Hold","Toggle","Never"});
        aimMode.SelectionChanged+=(s,e)=>{
            if(syncSight || aimMode.SelectedIndex<0) return;
            sights.AimMode=aimMode.SelectedIndex;ResetSightInput();SyncSight();MarkSight();
        };
        sightAdvanced.Children.Add(Pair(Label("Hide while aiming",14,true),aimMode,6));
        string[] keys={"Aim button","Show / hide","Previous preset","Next preset"};
        for(int i=0;i<4;i++) {
            int n=i;
            var combo=SightCombo(keys[i],keyCodes.Select(k=>CrosshairSet.Keys[k]).ToArray());
            sightKeys[i]=combo;
            combo.SelectionChanged+=(s,e)=>{if(!syncSight && combo.SelectedIndex>=0) BindSight(n,keyCodes[combo.SelectedIndex]);};
            sightAdvanced.Children.Add(Pair(Label(keys[i],14,true),combo,6));
        }
        sightCycle=SightButton("Cycle saved only",()=>{sights.OnlySaved=!sights.OnlySaved;SyncSight();MarkSight();});
        sightCycle.MinWidth=152;sightAdvanced.Children.Add(Pair(Label("Cycle through",14,true),sightCycle,6));
        sightWindow=SightButton("Borderless launch",()=>{
            sights.Borderless=!sights.Borderless;SyncSight();MarkSight();Refresh();
            SightNotice("Applies to new launches here. Review PC & Steam separately for saved launch options.");
        });
        sightWindow.MinWidth=152;
        sightWindow.ToolTip="Borderless can help show the overlay. It may change stretched resolution scaling.";
        sightAdvanced.Children.Add(Pair(Label("Launch mode",14,true),sightWindow,6));
    }
    void BindSight(int slot,int key) {
        var binds=new[]{sights.Aim,sights.Toggle,sights.Previous,sights.Next};
        if(slot==0 && key==0 || key!=0 && binds.Where((v,i)=>i!=slot).Contains(key)) {
            SyncSight();SightNotice(slot==0 && key==0?"Choose Never above to disable aim hiding.":"That key is in use. Choose another or disable the other shortcut.",true);
            return;
        }
        binds[slot]=key;
        sights.Aim=binds[0];sights.Toggle=binds[1];sights.Previous=binds[2];sights.Next=binds[3];
        ResetSightInput();SyncSight();MarkSight();
    }
    void ResetSightInput() {
        sightInput.Paused=false;sightInput.Unfocus();previewInput.Unfocus();
        previewMark.Visibility=Visibility.Visible;
    }
    void ToggleSight() {
        sights.Enabled=!sights.Enabled;
        ResetSightInput();SyncSight();MarkSight();RunSightClock();
        Activity.Log("Crosshair overlay "+(sights.Enabled?"enabled":"disabled"));
    }
    void SightTab(bool advanced) {
        isAdvanced=advanced;
        sightAdvanced.Visibility=advanced?Visibility.Visible:Visibility.Collapsed;
        sightDesign.Visibility=advanced?Visibility.Collapsed:Visibility.Visible;
        sightDesignTab.BorderBrush=advanced?Brushes.Transparent:Red;
        sightAdvancedTab.BorderBrush=advanced?Red:Brushes.Transparent;
        sightDesignTab.Foreground=advanced?Soft:Brushes.White;
        sightAdvancedTab.Foreground=advanced?Brushes.White:Soft;
        AutomationProperties.SetItemStatus(sightAdvancedTab,advanced?"Selected":"");
        AutomationProperties.SetItemStatus(sightDesignTab,advanced?"":"Selected");
        SightNotice("");
    }
    void ResetSight() {
        if(isAdvanced) {
            var defaults=new CrosshairSet();
            sights.X=sights.Y=0;sights.Aim=defaults.Aim;sights.Toggle=defaults.Toggle;sights.Next=defaults.Next;
            sights.Previous=defaults.Previous;sights.AimMode=0;sights.OnlySaved=sights.Borderless=false;
            ResetSightInput();Refresh();
        } else sights.Reset();
        SyncSight();MarkSight();
    }
    void SaveSightCopy() {
        try {
            sights.Add(sightName.Text);
            sightName.Clear();SyncSight();MarkSight();FlushSight();
        } catch(InvalidDataException ex) {SightNotice(ex.Message,true);}
    }
    void PickSight(int index) {
        sights.Index=index;SyncSight();MarkSight();
    }
    void SightNotice(string text,bool warning=false) {
        sightNote.Foreground=warning?ColorOf("FFB579"):Soft;
        sightNote.Text=text!=""?text:isAdvanced?"Shortcuts work in Rust and still reach the game. Choose unused keys.":"Edits save automatically to this design. Save a copy to keep a variation.";
    }
    void UpdatePalette() {
        sightHex.BorderBrush=ColorOf("43444A");
        for(int i=0;i<colorButtons.Length;i++) {
            bool current=sights.Current.Hex==sightColors[i];
            var b=colorButtons[i];
            b.BorderBrush=current?Brushes.White:ColorOf("68696B");
            b.Foreground=i==7?Brushes.White:Brushes.Black;b.Content=current?"✓":"";
        }
    }
    void SyncColor() {
        bool previous=syncSight;syncSight=true;
        sightHex.Text="#"+sights.Current.Hex;UpdatePalette();syncSight=previous;
    }
    void ChangeSightSize(int index,int value) {
        var d=sights.Current;
        switch(index) {
            case 0:d.Length=value;break;
            case 1:d.Gap=value;break;
            case 2:d.Weight=value;break;
            case 3:d.Dot=value;break;
            case 4:d.Outline=value;break;
            case 5:d.Opacity=value;break;
            case 6:sights.X=value;break;
            case 7:sights.Y=value;break;
        }
        sightValues[index].Text=value+(index==5?"%":" px");MarkSight();
    }
    void SyncSight() {
        syncSight=true;
        try {
            var d=sights.Current;
            for(int i=0;i<sightButtons.Length;i++) Highlight(sightButtons[i],i==sights.Index);
            savedSights.Items.Clear();savedSights.Items.Add("My designs  ·  "+(sights.Designs.Count-CrosshairSet.Standard));
            foreach(var item in sights.Designs.Skip(CrosshairSet.Standard)) savedSights.Items.Add(item.Name);
            savedSights.SelectedIndex=Math.Max(0,sights.Index-CrosshairSet.Standard+1);
            sightDelete.IsEnabled=sights.Index>=CrosshairSet.Standard;
            savedSights.IsEnabled=sightCycle.IsEnabled=sights.Designs.Count>CrosshairSet.Standard;
            sightCycle.Content=sights.OnlySaved?"My designs only":"All presets";
            sightWindow.Content=sights.Borderless?"Borderless":"Exclusive";
            sightEnable.Content=sights.Enabled?"Disable overlay":"Enable overlay";
            sightEnable.Style=(Style)win.Resources[sights.Enabled?"Small":"Primary"];
            AutomationProperties.SetName(sightEnable,(string)sightEnable.Content);
            sightState.Text=!sights.Enabled?"Preview only":sightInput.Paused?"Paused  ·  "+CrosshairSet.Keys[sights.Toggle]+" to resume in Rust":"Enabled  ·  Rust only";
            sightState.Foreground=sights.Enabled && !sightInput.Paused?ColorOf("89E7AF"):Soft;
            sightTitle.Text=d.Name;
            drawSight.Content=d.Custom?"Edit drawing":"Draw custom";
            sightSliders[2].Maximum=d.Custom?3:8;
            sightLabels[2].Text=d.Custom?"Pixel size":"Thickness";
            AutomationProperties.SetName(sightSliders[2],sightLabels[2].Text);
            aimMode.SelectedIndex=sights.AimMode;
            int[] binds={sights.Aim,sights.Toggle,sights.Previous,sights.Next};
            for(int i=0;i<sightKeys.Length;i++) sightKeys[i].SelectedIndex=Array.IndexOf(keyCodes,binds[i]);
            sightKeys[0].IsEnabled=sights.AimMode!=2;
            previewHint.Text=sights.AimMode==2?"Always visible while Rust is focused":
                (sights.AimMode==0?"Hold ":"Press ")+CrosshairSet.Keys[sights.Aim]+" here to test aiming";
            SyncColor();
            int[] values={d.Length,d.Gap,d.Weight,d.Dot,d.Outline,d.Opacity,sights.X,sights.Y};
            sightSliders[3].Minimum=d.Shape==1?1:0;
            for(int i=0;i<values.Length;i++) {
                sightSliders[i].Value=values[i];
                bool radial=d.Shape==3 || d.Shape==4 || d.Shape==9 || d.Shape==10;
                bool available=!(d.Shape==1 && i<3 || i==1 && radial || d.Custom && (i==0 || i==1 || i==3));
                sightSliders[i].IsEnabled=available;
                sightValues[i].Text=available?values[i]+(i==5?"%":" px"):"—";
            }
            previewMark.Design=d;previewMark.InvalidateVisual();
        } finally {syncSight=false;}
    }
    void MarkSight() {
        sightDirty=true;sightSave.Stop();sightSave.Start();
        previewMark.InvalidateVisual();overlay.Invalidate();SightNotice("");
    }
    void FlushSight() {
        sightSave.Stop();
        if(!sightDirty) return;
        try {sights.Save(SightFile);sightDirty=false;Activity.Log("Saved crosshair settings");}
        catch(Exception ex) {Activity.Error("Save crosshair",ex);SightNotice("Unable to save changes. Check the permissions on your local settings folder.",true);}
    }
    void EndSightPreview() {
        overPreview=false;previewInput.Unfocus();previewMark.Visibility=Visibility.Visible;
        RunSightClock();
    }
    void RunSightClock() {
        if(!sights.Enabled) {overlay.Hide();sightInput.Unfocus();}
        if(!win.IsLoaded || !sights.Enabled && !overPreview) {sightClock.Stop();return;}
        sightClock.Interval=TimeSpan.FromMilliseconds(16);sightClock.Start();
    }
    void TickSight() {
        try {
            bool demo=overPreview && page==6 && win.IsActive;
            if(demo) {
                previewMark.Visibility=previewInput.Sample(sights,SightKeyDown,true)?Visibility.Visible:Visibility.Hidden;
            } else if(overPreview) {previewInput.Unfocus();previewMark.Visibility=Visibility.Visible;}
            Point center=new Point();
            bool focused=sights.Enabled && !comparing && !installing && overlay.Target(out center,sights);
            var interval=TimeSpan.FromMilliseconds(focused || demo?16:200);
            if(sightClock.Interval!=interval) sightClock.Interval=interval;
            if(!focused) {sightInput.Unfocus();overlay.Hide();return;}
            int old=sights.Index;bool paused=sightInput.Paused;
            bool show=sightInput.Sample(sights,SightKeyDown,false);
            if(old!=sights.Index || paused!=sightInput.Paused) {
                SyncSight();
                if(old!=sights.Index) MarkSight();
                Activity.Log("Crosshair shortcut");
            }
            if(show) overlay.Present(sights.Current,center);else overlay.Hide();
        } catch(Exception ex) {
            sightClock.Stop();overlay.Dispose();sights.Enabled=false;
            Activity.Error("Crosshair overlay",ex);SyncSight();MarkSight();
            SightNotice("Overlay stopped. Check Errors for details. You can enable it again.",true);
        }
    }
}
}
