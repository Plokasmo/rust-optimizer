using System;
using System.Windows;
using System.Windows.Controls;

namespace RustV3 {
internal partial class Optimizer {
    bool advancedPreference;
    bool advancedView {get{return !newEngine && advancedPreference;}set{advancedPreference=value;}}
    static bool AdvancedPage(int index) {return index>=1 && index<=4;}
    // View selection never changes the profile, commands, overlay, or queued plan.
    // Keep an invalid editor visible so players can correct it before switching.
    void SetInterface(bool advanced) {
        if(newEngine || advanced==advancedView || comparing || savingPc || installing || bindSending!=null) return;
        if(!advanced && (!CapValid || !Valid)) {
            Navigate(!CapValid?1:0);
            Flash(!CapValid?"Fix the frame limit before switching to Simple.":"Choose Native or correct the screen size before switching to Simple.");
            return;
        }
        advancedView=advanced;
        ShowInterface();
        Navigate(!advanced && AdvancedPage(page)?0:page);
        Refresh();
        Save();
        Activity.Log(advanced?"Advanced view":"Simple view");
    }
    void ShowInterface() {
        Get<StackPanel>("ViewMode").Visibility=Get<Grid>("RegularPanel").Visibility=newEngine?Visibility.Collapsed:Visibility.Visible;
        Get<StackPanel>("EnginePanel").Visibility=newEngine?Visibility.Visible:Visibility.Collapsed;
        nav[5].Visibility=newEngine?Visibility.Collapsed:Visibility.Visible;
        B("Boost").ToolTip=newEngine?"Save this preset and use its Steam startup options for this launch. Rust keeps its screen size.":"Back up and apply the profile and auto commands, then launch through Steam.";
        B("Launch").ToolTip=newEngine?"Start Rust without adding launch options.":"Launch using your saved game settings and the selected resolution.";
        var more=advancedView?Visibility.Visible:Visibility.Collapsed;
        var less=advancedView?Visibility.Collapsed:Visibility.Visible;
        Highlight(B("Simple"),!advancedView);Highlight(B("Advanced"),advancedView);
        Get<Border>("SimplePanel").Visibility=less;
        foreach(string name in new[]{"AdvancedPanel","AdvancedSuggestion","Reason","Logs"})
            Get<FrameworkElement>(name).Visibility=more;
        for(int i=1;i<=4;i++) nav[i].Visibility=more;
        nav[0].Content=advancedView?"Game profile":"Play";
        B("Review").Content=advancedView?"Review settings":"Review changes";
        terminalPanel.Visibility=more;bindTips.Visibility=less;
        if(!advancedView && (pendingBind==null || !pendingBind.IsBind || pendingBind.Recipe==null ||
            (!pendingBind.Respawn && pendingBind.Key!=BindLine.BaseKey(pendingBind.Key)))) PickBind(bindRecipe.SelectedIndex);
        sightAdvancedTab.Content=advancedView?"Advanced":"Hotkeys";
        BindState();
    }
    void UpdateSimple(bool measured,string reason,string dlss,bool stretch,bool listed) {
        T("SimpleRecommendation").Text=(measured?"Test winner · ":"Suggested · ")+Profiles.Names[recommended];
        T("SimpleReason").Text=reason;
        B("SimpleUse").Visibility=B("Use").Visibility;
        B("SimpleUse").Content=measured?"Use winner":"Use suggestion";
        Highlight(B("SimpleNative"),aspect==0);
        Highlight(B("SimpleStretch"),aspect==1);
        T("SimpleSize").Text=Width+" × "+Height+(aspect==2?"   ·   Custom":"")+
            (!Valid?"   ·   Choose a screen size":!listed?"   ·   Your display may use a different size":
            stretch?"   ·   Stretching may need full-screen GPU scaling.":sights.Borderless?"   ·   Borderless":"   ·   Fullscreen");
        T("SimplePlan").Text=store==null?"One step before you play":(custom==null?ProfileName:"Custom profile")+"   ·   "+
            (Dlss?"DLSS Quality":upscale==2?"Current scaling":"100% render scale");
        T("SimplePlan").ToolTip=dlss;
        T("SimpleTip").Text=store==null?"Run Rust once, close it and reopen the optimizer. You can also select your game file above.":
            "Optimize & play backs up your game settings, applies this profile and its commands, then starts Rust through Steam.";
    }
}
}
