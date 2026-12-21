using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using Microsoft.Win32;

namespace RustV3 {
internal partial class Optimizer {
    // All controls edit a draft until Save. Imported files never become the local file.
    internal sealed class ProfileEditor {
        readonly Optimizer ui;
        internal readonly Window Dialog;
        readonly List<ProfileFile> library;
        readonly StackPanel saved=new StackPanel();
        readonly StackPanel[] pages={new StackPanel(),new StackPanel(),new StackPanel()};
        readonly Button[] tabs=new Button[3];
        internal readonly ScrollViewer scroll;
        internal readonly TextBox name,notes;
        readonly TextBox search,filter,width,height,limit;
        internal readonly ComboBox basis,displayMode,scaling,cap;
        readonly CheckBox eyes,head,qualified;
        internal readonly CheckBox changedOnly;
        readonly Dictionary<string,CheckBox> commands=new Dictionary<string,CheckBox>();
        internal readonly Dictionary<string,ComboBox> graphics=new Dictionary<string,ComboBox>();
        readonly TextBlock status,count,details;
        readonly Button remove,use,save;
        string id;
        bool loading,dirty;
        internal ProfileEditor(Optimizer app) {
            ui=app;
            int skipped;
            library=ProfileFile.List(ui.home,out skipped);
            Dialog=new Window {Owner=ui.win,Title="My profiles",Background=ui.ColorOf("18191D"),Foreground=Brushes.White,
                FontFamily=ui.win.FontFamily,FontSize=14,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ShowInTaskbar=false,MinWidth=790,MinHeight=550,Width=944,Height=744,UseLayoutRounding=true};
            var area=SystemParameters.WorkArea;
            double scale=Math.Min(1,Math.Min((area.Width-16)/Dialog.MinWidth,(area.Height-48)/Dialog.MinHeight));
            if(scale<1) {Dialog.MinWidth*=scale;Dialog.MinHeight*=scale;}
            Dialog.Width=Math.Min(Dialog.Width,area.Width-12);Dialog.Height=Math.Min(Dialog.Height,area.Height-12);
            var layout=new DockPanel{Background=Dialog.Background};
            if(scale<1) layout.LayoutTransform=new ScaleTransform(scale,scale);
            Dialog.Content=layout;
            var rail=new DockPanel{Margin=new Thickness(16,21,16,16)};
            var side=new Border{Child=rail,Width=230,Background=ui.ColorOf("101114"),BorderBrush=ui.ColorOf("393A40"),BorderThickness=new Thickness(0,0,1,0)};
            DockPanel.SetDock(side,Dock.Left);layout.Children.Add(side);
            var tools=new StackPanel();
            var title=ui.Label("My profiles",21,true);
            count=ui.Label("",14,true);count.Foreground=ui.Red;
            tools.Children.Add(ui.Pair(title,count,15));
            tools.Children.Add(Button("+   New from current",NewDraft,"Primary"));
            var import=Button("Import JSON…",Import);import.Margin=new Thickness(0,7,0,15);tools.Children.Add(import);
            tools.Children.Add(Caption("Find a profile"));
            search=Box("Search profiles",ProfileFile.NameLength);search.TextChanged+=(s,e)=>DrawLibrary();
            search.Margin=new Thickness(0,0,0,12);tools.Children.Add(search);
            DockPanel.SetDock(tools,Dock.Top);rail.Children.Add(tools);
            rail.Children.Add(Scroll(saved));

            var body=new DockPanel{Margin=new Thickness(22,20,22,17)};
            layout.Children.Add(body);
            var footer=new StackPanel();
            footer.Children.Add(ui.Rule());
            status=ui.Label("",13);status.MinHeight=36;status.Margin=new Thickness(0,0,0,6);
            AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
            footer.Children.Add(status);
            remove=Button("Delete",Delete,"Flat");remove.Foreground=ui.ColorOf("FF957F");
            var duplicate=Button("Duplicate",Duplicate,"Flat");
            var export=Button("Export…",Export);
            export.ToolTip="Export these settings and notes to a shareable JSON file";
            save=Button("Save",()=>SaveDraft(false));
            use=Button("Save & select",()=>SaveDraft(true),"Primary");
            footer.Children.Add(ui.Pair(ui.Strip(remove,duplicate),ui.Strip(export,save,use)));
            DockPanel.SetDock(footer,Dock.Bottom);body.Children.Add(footer);

            var header=new StackPanel();
            name=Box("Profile name",ProfileFile.NameLength);
            basis=Combo("Starting preset",Profiles.Names);
            basis.Width=176;
            var right=Field("Starting preset",basis);right.Margin=new Thickness(12,0,0,0);
            header.Children.Add(ui.Pair(Field("Profile name",name),right,10));
            notes=Box("Shared notes",ProfileFile.NoteLength);
            notes.Height=66;notes.TextWrapping=TextWrapping.Wrap;notes.AcceptsReturn=true;notes.VerticalContentAlignment=VerticalAlignment.Top;
            notes.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;notes.FontWeight=FontWeights.Normal;
            header.Children.Add(Field("Notes   ·   included when you export",notes));
            var strip=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,13,0,0)};
            string[] headings={"Graphics","Display & FPS","Commands"};
            for(int i=0;i<tabs.Length;i++) {
                int n=i;
                tabs[i]=Button(headings[i],()=>Show(n),"Flat");tabs[i].BorderThickness=new Thickness(0,0,0,3);
                strip.Children.Add(tabs[i]);
            }
            header.Children.Add(strip);
            header.Children.Add(new Border{Background=ui.ColorOf("393A40"),Height=1,Margin=new Thickness(0,0,0,10)});
            DockPanel.SetDock(header,Dock.Top);body.Children.Add(header);
            scroll=Scroll(pages[0]);body.Children.Add(scroll);

            filter=Box("Filter graphics",60);
            filter.Margin=new Thickness(0,0,10,0);
            var reset=Button("Reset graphics",()=>{foreach(var c in graphics.Values) c.SelectedIndex=0;});
            reset.ToolTip="Clear graphics overrides and use the starting preset";
            changedOnly=new CheckBox{Content="Changes only",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)};
            changedOnly.Checked+=(s,e)=>FilterGraphics();changedOnly.Unchecked+=(s,e)=>FilterGraphics();
            var findRow=ui.Pair(filter,ui.Strip(changedOnly,reset),6);
            var findLabel=ui.Label("Find setting",13,true);findLabel.Margin=new Thickness(0,0,9,0);
            findRow.Children.Insert(1,findLabel);pages[0].Children.Add(findRow);
            details=ui.Label("");details.Margin=new Thickness(0,0,0,6);pages[0].Children.Add(details);
            foreach(var setting in GraphicChoice.All) {
                var field=Combo(setting.Name,new[]{"Preset","Keep in-game"}.Concat(setting.Values.Select(v=>DisplayValue(setting.Key,v))).ToArray());
                field.Width=182;field.ToolTip=setting.Key;
                graphics.Add(setting.Key,field);
                var row=Row(pages[0],setting.Name,field);
                row.ToolTip=setting.Key;
                field.SelectionChanged+=(s,e)=>{
                    row.Foreground=field.SelectedIndex>0?ui.ColorOf("FF927C"):Brushes.White;
                    if(!loading && changedOnly.IsChecked==true) FilterGraphics();else Describe();
                };
            }
            filter.TextChanged+=(s,e)=>FilterGraphics();
            basis.SelectionChanged+=(s,e)=>Defaults();

            displayMode=Combo("Resolution",new[]{"Native on this PC","4:3 stretched","Custom size"});
            Row(pages[1],"Resolution",displayMode);
            width=Box("Width in pixels",5);height=Box("Height in pixels",5);width.Width=height.Width=83;
            var size=Row(pages[1],"Custom pixels",ui.Strip(width,ui.Label("×"),height));
            displayMode.SelectionChanged+=(s,e)=>((DockPanel)size.Parent).Visibility=displayMode.SelectedIndex==2?Visibility.Visible:Visibility.Collapsed;
            scaling=Combo("Upscaling",new[]{"Auto · Quality","Off","Keep current"});
            Row(pages[1],"Upscaling",scaling);
            cap=Combo("Frame limit",new[]{"Keep current","Display refresh","Unlimited","Custom FPS"});
            Row(pages[1],"Frame limit",cap);
            limit=Box("Custom FPS limit",3);limit.Width=90;
            var fps=Row(pages[1],"Custom FPS  ·  30–240",limit);
            cap.SelectionChanged+=(s,e)=>((DockPanel)fps.Parent).Visibility=cap.SelectedIndex==3?Visibility.Visible:Visibility.Collapsed;
            pages[1].Children.Add(ui.Rule());
            pages[1].Children.Add(ui.Label("Native and 4:3 use the receiving PC’s display. Auto uses DLSS Max Quality when available. Render scale always stays at 100%. A display cap uses the detected refresh rate up to 240 FPS."));
            pages[2].Children.Add(ui.Label("Checked commands apply where supported. Leave a box clear to keep the saved game value. Memory and hardware options adjust to the receiving PC."));
            pages[2].Children.Add(ui.Rule());
            foreach(var item in ui.tuning.Items) {
                string label=item.Key=="gc.buffer"?"GC buffer · automatic":item.Name;
                if(!item.Available || !ui.cfg.Has(item.Key)) label+="   ·   skipped on this PC";
                var box=Toggle(label,item.Help);commands.Add(item.Key,box);
                pages[2].Children.Add(box);
            }
            pages[2].Children.Add(ui.Rule());
            pages[2].Children.Add(ui.Label("Steam launch options",15,true));
            eyes=Toggle("Disable eye animations","Affects character animation.");
            head=Toggle("Head smoothing · 10","Affects camera movement.");
            qualified=Toggle("Use full inertia command name","Use -client.headlerp_inertia False when head smoothing is on.");
            foreach(var check in new[]{eyes,head,qualified}) pages[2].Children.Add(check);
            head.Checked+=(s,e)=>qualified.IsEnabled=true;head.Unchecked+=(s,e)=>qualified.IsEnabled=false;

            Dialog.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Escape) {e.Handled=true;Dialog.Close();}
                if(e.Key==Key.S && Keyboard.Modifiers==ModifierKeys.Control) {e.Handled=true;Run(()=>SaveDraft(false));}
            };
            Dialog.Closing+=(s,e)=>{if(!Discard()) e.Cancel=true;};
            var start=ui.CaptureProfile();
            if(start.Id==null) start.Name=ProfileFile.Unique(start.Name,library);
            Load(start,start.Id==null?"New profile from your current choices. Select a saved profile on the left to edit it.":"Editing your current selection. Save to update the stored profile.");
            if(skipped>0) Notice(skipped+" unreadable profile file(s) skipped. Your other profiles are available.",true);
        }

        TextBlock Caption(string text) {
            var label=ui.Label(text,13,true);label.Margin=new Thickness(0,0,0,4);return label;
        }
        StackPanel Field(string title,FrameworkElement input) {
            var panel=new StackPanel();panel.Children.Add(Caption(title));panel.Children.Add(input);return panel;
        }
        TextBlock Row(StackPanel panel,string title,FrameworkElement input) {
            var label=ui.Label(title,14,true);
            var row=ui.Pair(label,input);row.Margin=new Thickness(0,4,0,4);
            panel.Children.Add(row);return label;
        }
        static ScrollViewer Scroll(StackPanel content) {
            return new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,9,0)};
        }
        void Run(Action act) {
            try {act();}
            catch(Exception e) {Activity.Error("Profile editor",e);Notice(e is InvalidDataException?e.Message:"Unable to open or save that file. Check its location and permissions.",true);}
        }
        Button Button(string caption,Action action,string style="Small") {
            var b=ui.ActionButton(caption,()=>Run(action),style);b.Padding=new Thickness(10,8,10,8);return b;
        }
        TextBox Box(string title,int max) {
            var box=new TextBox{MaxLength=max,Style=(Style)ui.win.Resources[typeof(TextBox)],FontSize=14,MinHeight=34,ToolTip=title};
            AutomationProperties.SetName(box,title);box.TextChanged+=(s,e)=>{if(box!=search && box!=filter) Changed();};return box;
        }
        ComboBox Combo(string title,string[] choices) {
            var field=new ComboBox{Style=(Style)ui.win.Resources["WipeFilter"],MinWidth=165};
            foreach(var text in choices) field.Items.Add(text);
            AutomationProperties.SetName(field,title);field.SelectionChanged+=(s,e)=>Changed();return field;
        }
        CheckBox Toggle(string title,string tip) {
            var box=new CheckBox{Content=title,ToolTip=tip,Foreground=Brushes.White,Margin=new Thickness(0,6,0,7),FontSize=14};
            box.Checked+=(s,e)=>Changed();box.Unchecked+=(s,e)=>Changed();return box;
        }
        internal void Show(int index) {
            for(int i=0;i<tabs.Length;i++) {
                tabs[i].Foreground=i==index?Brushes.White:ui.Soft;
                tabs[i].BorderBrush=i==index?ui.Red:Brushes.Transparent;
                AutomationProperties.SetItemStatus(tabs[i],i==index?"Selected":"");
            }
            scroll.Content=pages[index];scroll.ScrollToTop();
        }
        static string DisplayValue(string key,string value) {
            if(value==GraphicChoice.Keep) return "Keep in-game";
            if(key=="graphics.fov") return value+"°";
            if(key=="graphics.drawdistance") return value+" m";
            if(key=="graphics.vsync") return value=="1"?"On":"Off";
            return Value(key,value);
        }
        void Defaults() {
            if(basis.SelectedIndex<0) return;
            foreach(var field in GraphicChoice.All) {
                var box=graphics[field.Key];int index=box.SelectedIndex;
                box.Items[0]="Preset · "+DisplayValue(field.Key,field.Defaults[basis.SelectedIndex]);
                box.SelectedIndex=index;
            }
        }
        void FilterGraphics() {
            string q=filter.Text.Trim();
            foreach(var field in GraphicChoice.All) {
                var row=(DockPanel)graphics[field.Key].Parent;
                bool match=(field.Name+" "+field.Key).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
                row.Visibility=match && (changedOnly.IsChecked!=true || graphics[field.Key].SelectedIndex>0)?Visibility.Visible:Visibility.Collapsed;
            }
            Describe();
        }
        void Describe() {
            if(loading) return;
            int changed=graphics.Values.Count(c=>c.SelectedIndex>0);
            details.Text=changedOnly.IsChecked==true && changed==0?"No custom graphics yet. Clear Changes only to edit the preset.":
                graphics.Values.All(c=>((DockPanel)c.Parent).Visibility==Visibility.Collapsed)?"No matching settings. Try a different name.":
                changed+" custom "+(changed==1?"setting":"settings")+"   ·   100% render scale   ·   Keep in-game skips that setting";
        }
        void Notice(string text,bool warning=false) {status.Text=text;status.Foreground=warning?ui.ColorOf("FFBB78"):ui.Soft;}
        void Changed() {
            if(loading || dirty) return;
            dirty=true;use.Content="Save & select";save.IsEnabled=true;
            Notice("Unsaved changes. Ctrl+S saves to this PC. Select a profile to review it in Game profile.");
        }
        bool Discard() {
            return !dirty || MessageBox.Show(Dialog,"Discard unsaved profile changes?","My profiles",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        }
        void DrawLibrary() {
            saved.Children.Clear();count.Text=library.Count.ToString();
            foreach(var item in library.Where(p=>p.Name.IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0)) {
                var entry=item;
                var b=Button("Open saved profile",()=>{if(Discard()) Load(entry,"Edit your saved settings or select this profile to review it in the main window.");});
                var title=ui.Label(entry.Name,14,true);title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
                var panel=new StackPanel();panel.Children.Add(title);
                panel.Children.Add(ui.Label(entry.Base+"  ·  "+(entry.DisplayMode==0?"Native":entry.DisplayMode==1?"4:3":entry.Width+"×"+entry.Height),12));
                b.Content=panel;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Margin=new Thickness(0,0,0,5);
                b.ToolTip=entry.Name+(entry.Notes==""?"":"\n"+entry.Notes);AutomationProperties.SetName(b,entry.Name);ui.Highlight(b,entry.Id==id);
                saved.Children.Add(b);
            }
            if(saved.Children.Count==0) saved.Children.Add(ui.Label(library.Count==0?"No saved profiles yet. Start with your current choices or import a shared file.":"No matches. Try a different name."));
        }
        internal void Load(ProfileFile item,string message) {
            loading=true;
            id=item.Id;name.Text=item.Name;notes.Text=item.Notes;
            basis.SelectedIndex=item.Preset;
            var changes=item.Changes();
            foreach(var field in GraphicChoice.All) {
                string value;
                graphics[field.Key].SelectedIndex=!changes.TryGetValue(field.Key,out value)?0:value==GraphicChoice.Keep?1:Array.IndexOf(field.Values,value)+2;
            }
            filter.Text="";changedOnly.IsChecked=false;
            displayMode.SelectedIndex=item.DisplayMode;width.Text=item.Width.ToString();height.Text=item.Height.ToString();
            scaling.SelectedIndex=item.Upscaling;cap.SelectedIndex=item.FpsMode;limit.Text=item.Limit.ToString();
            foreach(var pair in commands) pair.Value.IsChecked=item.Commands.Contains(pair.Key);
            eyes.IsChecked=item.Motion[0]=='1';head.IsChecked=item.Motion[1]=='1';qualified.IsChecked=item.Motion[2]=='1';qualified.IsEnabled=head.IsChecked==true;
            loading=dirty=false;
            remove.IsEnabled=id!=null;save.IsEnabled=true;use.Content=id==null?"Save & select":"Select profile";
            DrawLibrary();Describe();Show(0);Notice(message);
            if(item.DisplayMode==2 && (item.Width<640 || item.Height<480) || item.FpsMode==3 && item.Limit<30) {
                Show(1);
                Notice("Finish the resolution or FPS limit here before saving or exporting.",true);
            }
        }
        internal ProfileFile Read() {
            var data=new ProfileFile{Id=id,Base=Profiles.Names[basis.SelectedIndex],Name=name.Text.Trim(),Notes=notes.Text,
                DisplayMode=displayMode.SelectedIndex,Width=displayMode.SelectedIndex==2?Limit(width.Text,16384,0):1440,
                Height=displayMode.SelectedIndex==2?Limit(height.Text,8640,0):1080,Upscaling=scaling.SelectedIndex,
                FpsMode=cap.SelectedIndex,Limit=cap.SelectedIndex==3?Limit(limit.Text,240,0):120,
                Motion=(eyes.IsChecked==true?"1":"0")+(head.IsChecked==true?"1":"0")+(qualified.IsChecked==true?"1":"0"),
                Commands=commands.Where(p=>p.Value.IsChecked==true).Select(p=>p.Key).ToArray(),
                Graphics=GraphicChoice.All.Where(f=>graphics[f.Key].SelectedIndex>0).Select(f=>{
                    int i=graphics[f.Key].SelectedIndex;return f.Key+"="+(i==1?GraphicChoice.Keep:f.Values[i-2]);
                }).ToArray()};
            if(data.Width<640 || data.Height<480 || data.Limit<30) Show(1);
            data.Validate();return data;
        }
        void NewDraft() {
            if(!Discard()) return;
            var data=ui.CaptureProfile();data.Id=null;
            data.Name=ProfileFile.Unique(data.Name,library);
            Load(data,"Copied the current game profile. Change the name and save to keep a separate copy.");name.Focus();name.SelectAll();
        }
        internal void Duplicate() {
            var data=Read();data.Id=null;data.Name=ProfileFile.Unique(data.Name,library);
            Load(data,"Duplicate ready. Save to keep this copy.");Changed();name.Focus();name.SelectAll();
        }
        internal void SaveDraft(bool select) {
            var item=Read();
            if(select && id!=null && !dirty) {
                ui.UseCustom(item);Dialog.Close();return;
            }
            if(library.Any(p=>p.Id!=item.Id && String.Equals(p.Name,item.Name,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("A profile already has this name. Choose another name or edit the existing profile.");
            item.Save(ui.home);
            library.RemoveAll(p=>p.Id==item.Id);library.Add(item);
            library.Sort((a,b)=>StringComparer.CurrentCultureIgnoreCase.Compare(a.Name,b.Name));
            id=item.Id;dirty=false;
            Activity.Log("Saved custom profile");
            bool active=ui.custom!=null && ui.custom.Id==id;
            if(select || active) ui.UseCustom(item);
            if(select) {Dialog.Close();return;}
            // The controls already contain this draft. Reloading it would discard the
            // selected tab, graphics filter, scroll position and text selection.
            if(name.Text!=item.Name) {loading=true;name.Text=item.Name;loading=false;}
            remove.IsEnabled=true;use.Content="Select profile";
            if(search.Text.Length>0) search.Clear();else DrawLibrary();
            Notice(active?"Saved. The selected profile is updated. Game settings are unchanged.":"Saved to My profiles. Choose Select profile when you want to use it.");
        }
        void Delete() {
            if(id==null || MessageBox.Show(Dialog,"Delete this saved profile and discard any edits? Export a copy first if you want to keep it. Rust’s saved settings will stay unchanged.",
                "Delete profile",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            RemoveSaved();
        }
        internal void RemoveSaved() {
            File.Delete(ProfileFile.LocalPath(ui.home,id));library.RemoveAll(p=>p.Id==id);
            if(ui.custom!=null && ui.custom.Id==id) {ui.Select(ui.profile);ui.Save();}
            Activity.Log("Deleted custom profile");dirty=false;
            if(library.Count==0) NewDraft();else Load(library[0],"Profile removed from this PC.");
        }
        void Import() {
            var picker=new OpenFileDialog{Title="Import a shared profile",Filter="Rust Optimizer profiles (*.json)|*.json",CheckFileExists=true};
            if(picker.ShowDialog(Dialog)!=true) return;
            var incoming=ProfileFile.Open(picker.FileName);
            if(Discard()) Preview(incoming);
        }
        internal void Preview(ProfileFile data) {
            data.Id=null;data.Name=ProfileFile.Unique(data.Name,library);
            Load(data,"");Changed();
            Notice("Import preview. Check the notes, display and commands before saving a new copy. No settings have been applied.",true);
            Activity.Log("Previewed profile import");
        }
        void Export() {
            var item=Read();
            var picker=new SaveFileDialog{Title="Export profile and notes",FileName="Rust profile.json",Filter="Rust Optimizer profiles (*.json)|*.json",DefaultExt=".json",AddExtension=true,OverwritePrompt=true};
            if(picker.ShowDialog(Dialog)!=true) return;
            item.WriteFile(picker.FileName,true);Activity.Log("Exported custom profile");
            Notice("Exported this draft with its notes. Share the JSON file. Your local saved version stays unchanged.");
        }
    }
}
}
