using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace RustV3 {
internal partial class Optimizer {
    // Read a snapshot on the UI thread. Worker and crash paths never touch WPF.
    int shownErrorCount=-1;
    void UpdateErrorButton() {
        var count=Activity.Count;
        if(shownErrorCount==count) return;
        shownErrorCount=count;
        var button=B("Errors");
        button.Content=count==0?"Errors":"Errors  "+(count>99?"99+":count.ToString());
        button.Foreground=count>0?ColorOf("FFAE84"):Brushes.White;
        AutomationProperties.SetName(button,"Recent errors and crashes. "+count+" this session.");
    }
    void OpenIssues() {BuildIssues().ShowDialog();}
    Window BuildIssues() {
        StackPanel body;
        var dialog=Dialog("Errors and crashes","Newest first, in UTC. Match a report’s reference to the activity log. Review the details before sharing.",out body);
        dialog.Width=Math.Min(738,SystemParameters.WorkArea.Width-12);
        dialog.Height=Math.Min(710,SystemParameters.WorkArea.Height-12);
        ((DockPanel)dialog.Content).Background=dialog.Background;
        var filter=new ComboBox{Style=(Style)win.Resources["WipeFilter"],MinWidth=144};
        AutomationProperties.SetName(filter,"Filter by severity");
        foreach(var label in new[]{"All reports","Errors only","Crashes only"}) filter.Items.Add(label);
        filter.SelectedIndex=0;
        var count=Label("",13,true);
        var list=new StackPanel();
        Action redraw=()=>{
            var reports=Activity.Recent().Where(i=>filter.SelectedIndex==0 || i.Level==(filter.SelectedIndex==1?"ERROR":"CRASH")).ToArray();
            count.Text=reports.Length==1?"1 report":reports.Length+" reports";
            list.Children.Clear();
            if(Activity.DiskProblem) {
                var warn=Label("Windows couldn’t read or save some logs. Copy any reports you need before closing the app.",14,true);
                warn.Foreground=ColorOf("FFBB78");list.Children.Add(warn);list.Children.Add(Rule());
            }
            if(reports.Length==0) {
                list.Children.Add(Label(filter.SelectedIndex==0?"No errors or crashes recorded.":"Nothing matches this filter.",16,true));
                list.Children.Add(Label("Open the folder for daily activity logs and older reports.",14));
            }
            foreach(var report in reports) IssueRow(list,report);
        };
        var refresh=ActionButton("Refresh",redraw);
        var top=Pair(count,Strip(filter,refresh,ActionButton("Open folder",OpenLogs)),14);
        var dock=(DockPanel)dialog.Content;
        DockPanel.SetDock(top,Dock.Top);dock.Children.Insert(2,top);
        filter.SelectionChanged+=(s,e)=>redraw();
        body.Children.Add(list);redraw();
        return dialog;
    }
    void IssueRow(StackPanel list,Issue report) {
        var box=Card(list);
        ((Border)box.Parent).Margin=new Thickness(0,0,9,12);
        var level=Label(report.Level,13,true);
        level.Foreground=ColorOf(report.Level=="CRASH"?"FF816C":"FFBC74");
        box.Children.Add(Pair(level,Label(report.When),5));
        box.Children.Add(Label(report.Area,17,true));
        var reason=Label(report.Reason,14);reason.Margin=new Thickness(0,4,0,7);box.Children.Add(reason);
        box.Children.Add(Label(report.Next,14,true));
        var details=new TextBox{Text=report.Technical,Style=(Style)win.Resources[typeof(TextBox)],IsReadOnly=true,
            Visibility=Visibility.Collapsed,FontFamily=new FontFamily("Consolas"),FontWeight=FontWeights.Normal,FontSize=13,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=152,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,9,0,0)};
        AutomationProperties.SetName(details,"Technical details for "+report.Area);
        Button expand=null,copy=null;
        expand=ActionButton("Details",()=>{
            bool show=details.Visibility!=Visibility.Visible;
            details.Visibility=show?Visibility.Visible:Visibility.Collapsed;expand.Content=show?"Hide details":"Details";
        });
        copy=ActionButton("Copy report",()=>{
            try {Clipboard.SetText(report.Text);copy.Content="Copied";}
            catch(System.Runtime.InteropServices.COMException) {copy.Content="Retry copy";Activity.Warn("Report clipboard busy");}
        });
        copy.ToolTip="Copy this report and its technical details. No activity history is included.";
        var reference=Label("Reference  "+report.Reference);
        var actions=Pair(reference,Strip(expand,copy));actions.Margin=new Thickness(0,12,0,0);
        box.Children.Add(actions);box.Children.Add(details);
    }
}
}
