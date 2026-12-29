using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RustV3 {
#if !STORE
// An extracted ZIP has the same files as the MSI. Match the Windows
// registration to the installed EXE before identifying the running copy.
internal sealed class DesktopInstall {
    const string UpgradeCode="{BDDB1984-2892-4E66-9FAC-9E9B2D474AE1}";
    internal readonly string Label,Detail;
    DesktopInstall(string label,string detail) {Label=label;Detail=detail;}

    [DllImport("msi.dll",CharSet=CharSet.Unicode)]
    static extern uint MsiEnumRelatedProducts(string upgrade,uint reserved,uint index,System.Text.StringBuilder product);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)]
    static extern int MsiQueryProductState(string product);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)]
    static extern uint MsiGetProductInfo(string product,string property,System.Text.StringBuilder value,ref uint size);

    internal static DesktopInstall Read(string runningFile) {
        try {
            string target=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Rust Optimizer","Rust Optimizer.exe");
            var registrations=new System.Collections.Generic.List<string>();
            var id=new System.Text.StringBuilder(39);
            for(uint i=0;;i++) {
                uint result=MsiEnumRelatedProducts(UpgradeCode,0,i,id);
                if(result==259) break; // ERROR_NO_MORE_ITEMS
                if(result!=0) throw new System.ComponentModel.Win32Exception((int)result);
                string product=id.ToString();
                if(MsiQueryProductState(product)!=5) continue; // Only installed products for this user.
                var version=new System.Text.StringBuilder(32);
                uint length=(uint)version.Capacity;
                result=MsiGetProductInfo(product,"VersionString",version,ref length);
                if(result!=0) throw new System.ComponentModel.Win32Exception((int)result);
                registrations.Add(version.ToString());
            }
            string fileVersion=null;
            if(File.Exists(target)) {
                var info=FileVersionInfo.GetVersionInfo(target);
                fileVersion=info.ProductName==Release.Title && info.CompanyName=="Plokasmo"
                    ?info.FileMajorPart+"."+info.FileMinorPart+"."+info.FileBuildPart:"";
            }
            return Describe(String.Equals(target,runningFile,StringComparison.OrdinalIgnoreCase),fileVersion,registrations.ToArray());
        } catch(Exception ex) {
            Activity.Error("Check desktop installation",ex);
            return new DesktopInstall("Check install","Could not check Windows Installer. Look for RUST OPTIMIZER in Settings → Apps → Installed apps.");
        }
    }

    internal static DesktopInstall Describe(bool atTarget,string fileVersion,params string[] versions) {
        if(versions.Length==0 && fileVersion==null && !atTarget)
            return new DesktopInstall("Portable","Running from an extracted folder. To install, open RustOptimizer.msi and choose Install.");
        if(String.IsNullOrEmpty(fileVersion) || !versions.Contains(fileVersion) || (atTarget && fileVersion!=Release.Number))
            return new DesktopInstall("Check install","Windows registration and app files could not be matched. Close the optimizer and run RustOptimizer.msi again. Choose Repair if offered.");
        string detail=atTarget?"This copy is installed for your Windows account. Open it from Start → RUST OPTIMIZER.":
            "This copy is portable. Version "+fileVersion+" is also installed. Open Start → RUST OPTIMIZER to use that copy.";
        if(versions.Length>1) detail+=" Windows lists more than one installation record.";
        return new DesktopInstall(atTarget?"Installed":"Portable",detail);
    }
}

internal sealed class UpdatePackage {
    internal const string Project="https://github.com/Plokasmo/rust-optimizer";
    const string Api="https://api.github.com/repos/Plokasmo/rust-optimizer/releases/latest";
    const string AssetName="RustOptimizer.msi";
    [DataContract] sealed class Metadata {
        [DataMember(IsRequired=true)] public string tag_name {get;set;}
        [DataMember(IsRequired=true)] public bool draft {get;set;}
        [DataMember(IsRequired=true)] public bool prerelease {get;set;}
        [DataMember(IsRequired=true)] public Asset[] assets {get;set;}
    }
    [DataContract] sealed class Asset {
        [DataMember] public string name {get;set;}
        [DataMember] public string browser_download_url {get;set;}
        [DataMember] public string digest {get;set;}
        [DataMember] public long size {get;set;}
    }
    readonly string digest,url;
    readonly long size;
    internal readonly Version Version;
    UpdatePackage(Version version,Asset asset) {
        Version=version;digest=asset.digest.Substring(7);url=asset.browser_download_url;size=asset.size;
    }
    internal static UpdatePackage Read(Stream input,Version current) {
        var meta=(Metadata)new DataContractJsonSerializer(typeof(Metadata)).ReadObject(input);
        Version version;
        if(meta==null || meta.draft || meta.prerelease || !Regex.IsMatch(meta.tag_name??"",@"\Av[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,5}\z") ||
           !Version.TryParse(meta.tag_name.Substring(1),out version) || meta.tag_name!="v"+version ||
           version.Major>255 || version.Minor>255 || version.Build>65535) throw new InvalidDataException();
        if(version<=current) return null;
        var files=(meta.assets??new Asset[0]).Where(a=>a!=null && a.name==AssetName).ToArray();
        if(files.Length!=1 || files[0].size<1 || files[0].size>32*1024*1024 ||
           files[0].browser_download_url!=Project+"/releases/download/"+meta.tag_name+"/"+AssetName ||
           !Regex.IsMatch(files[0].digest??"",@"\Asha256:[A-Fa-f0-9]{64}\z")) throw new InvalidDataException();
        return new UpdatePackage(version,files[0]);
    }
    internal static bool AssetRedirect(Uri uri) {
        return uri!=null && uri.IsAbsoluteUri && uri.Scheme=="https" && uri.IsDefaultPort && uri.UserInfo=="" &&
            (uri.Host=="release-assets.githubusercontent.com" || uri.Host=="objects.githubusercontent.com");
    }
    static void Get(string url,Stream destination,long limit,bool asset) {
        var uri=new Uri(url);
        var clock=Stopwatch.StartNew();
        for(int hop=0;hop<3;hop++) {
            var req=(HttpWebRequest)WebRequest.Create(uri);
            req.UserAgent="RustOptimizer/"+Release.Number;
            req.Accept=asset?"application/octet-stream":"application/vnd.github+json";
            req.Timeout=req.ReadWriteTimeout=asset?15000:6500;
            req.AllowAutoRedirect=false;
            using(var response=(HttpWebResponse)req.GetResponse()) {
                if(asset && (response.StatusCode==HttpStatusCode.Found || response.StatusCode==HttpStatusCode.RedirectKeepVerb)) {
                    if(!Uri.TryCreate(response.Headers["Location"],UriKind.Absolute,out uri) || !AssetRedirect(uri))
                        throw new InvalidDataException();
                    continue;
                }
                if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit) throw new InvalidDataException();
                using(var stream=response.GetResponseStream()) {
                    int count;long total=0;
                    var buffer=new byte[32768];
                    while((count=stream.Read(buffer,0,buffer.Length))>0) {
                        total+=count;
                        if(total>limit || clock.Elapsed.TotalSeconds>(asset?60:10)) throw new InvalidDataException();
                        destination.Write(buffer,0,count);
                    }
                }
                return;
            }
        }
        throw new InvalidDataException();
    }
    // On exit, check the exact file again while holding a read lock. A delayed
    // installation must never trust the bytes simply because they were valid earlier.
    internal void OpenVerified(string file,Action<ProcessStartInfo> open) {
        using(var locked=File.OpenRead(file)) {
            Verify(locked);
            open(new ProcessStartInfo(file){UseShellExecute=true});
        }
    }
    internal static UpdatePackage Latest() {
        using(var reply=new MemoryStream()) {
            Get(Api,reply,1024*1024,false);
            reply.Position=0;
            return Read(reply,new Version(Release.Number));
        }
    }
    internal void Verify(Stream content) {
        if(content.Length!=size || !String.Equals(digest,Integrity.Hash(content),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Installer integrity check failed.");
    }

    // Ask Windows Attachment Services to apply the local download policy and security checks.
    [ComImport,Guid("73DB1241-1E85-4581-8E4F-A81E1D0F8C57"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAttachmentExecute {
        void SetClientTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetClientGuid(ref Guid guid);
        void SetLocalPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void SetSource([MarshalAs(UnmanagedType.LPWStr)] string source);
        void SetReferrer([MarshalAs(UnmanagedType.LPWStr)] string url);
        void CheckPolicy();
        void Prompt(IntPtr parent,int prompt,out int action);
        void Save();
    }
    /// <summary>Stage a release in its own folder. Verify the open stream and
    /// preserve Windows attachment metadata before returning the installer path.</summary>
    internal string Download(string home) {
        var folder=Path.Combine(home,"Updates",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,AssetName);
        try {
            using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)) {
                Get(url,output,size,true);
                output.Position=0;
                Verify(output);
            }
            SaveAttachment(file,url);
            return file;
        } catch {
            try {File.Delete(file);Directory.Delete(folder);} catch {}
            throw;
        }
    }
    internal static void SaveAttachment(string file,string source) {
        // Attachment Services is apartment-threaded. Task.Run downloads on an MTA
        // thread, so create, use and release the shell object on the same STA.
        System.Runtime.ExceptionServices.ExceptionDispatchInfo failure=null;
        var worker=new Thread(()=>{
            try {SaveOnSta(file,source);}
            catch(Exception ex) {failure=System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex);}
        }){IsBackground=true};
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        worker.Join();
        if(failure!=null) failure.Throw();
    }
    static void SaveOnSta(string file,string source) {
        var service=(IAttachmentExecute)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("4125DD96-E03A-4103-8F70-E0597D803B9C")));
        try {
            service.SetLocalPath(file);
            service.SetSource(source);
            service.Save();
        } finally {Marshal.FinalReleaseComObject(service);}
    }
}

#endif
internal partial class Optimizer {
#if !STORE
    UpdatePackage available;
    string preparedInstaller;
    bool openOnExit;
    bool checking;
    string updateStatus="Check GitHub for a new release.";
#endif
    bool installing=false;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetCurrentPackageFamilyName(ref uint length,System.Text.StringBuilder name);
    internal static string StoreDataFolder(string local) {
        uint size=256;
        var family=new System.Text.StringBuilder((int)size);
        // The unpackaged smoke build has no package family. Keep preview files isolated too.
        if(GetCurrentPackageFamilyName(ref size,family)!=0) return Path.Combine(local,"RustOptimizerStorePreview");
        return Path.Combine(local,"Packages",family.ToString(),"LocalState");
    }
    void OpenLogs() {
        string path=Activity.Folder ?? Path.Combine(home,"Logs");
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
    }
    void QuickStart() {
        StackPanel steps;
        if(newEngine) {
            var how=Dialog("New engine  /  Screen tips","Both profiles keep your resolution and 100% render scale. Competitive uses minimum detail. Balanced keeps textures and objects clearer.",out steps);
            steps.Children.Add(Label("Frame Pacing",16,true));
            steps.Children.Add(Label("Check Screen → VSync → Frame Pacing in Rust. If the optimizer shows Unavailable, choose it there. Both profiles turn off anti-aliasing and dynamic upscaling.",14));
            steps.Children.Add(Rule());
            steps.Children.Add(Label("Steam startup",16,true));
            steps.Children.Add(Label("Competitive starts uncapped. Balanced aims 3 FPS below the refresh rate, up to 240 FPS. Compare both in the same scene. Save settings also limits menu FPS to 60 and background FPS to 20 where available.",14));
            steps.Children.Add(Rule());
            steps.Children.Add(Label("Optional tests from STELIC",16,true));
            steps.Children.Add(Label("At 1080p, try Screen → Upscaling → Ultra Performance with anti-aliasing off. Leave Dynamic Upscaling off. At 1440p or 4K, try Dynamic Upscaling instead.",14));
            steps.Children.Add(Label("These tests can soften distant players. Compare the same spot in Rust. Turn both upscaling options off to return to full resolution.",14));
            steps.Children.Add(Rule());
            steps.Children.Add(Label("Save and undo",16,true));
            steps.Children.Add(Label("Save settings backs up your game file. Optimize & play also passes this profile’s launch commands to Steam. Use Steam startup to save or restore the launch options for your library.",14));
            steps.Children.Add(Rule());
            steps.Children.Add(Label("Choose Binds → Hover Loot to assign a side button. Check what it replaces before saving. Use Backups for graphics and Undo bind for keys.",14));
            how.ShowDialog();return;
        }
        var d=Dialog("Quick start",store==null?"Start Rust once and close it. Use Find Rust settings to choose Rust’s cfg\\client.cfg.":
            "Your Rust settings file is connected. You can try different profiles before saving.",out steps);
        d.Height=Math.Min(525,win.ActualHeight);
        steps.Children.Add(Label("Simple keeps Play, Wipe day, Crosshair and Binds handy. Choose Advanced for custom sizes, commands, benchmarks, Steam and PC options.",14));
        steps.Children.Add(Rule());
        steps.Children.Add(Label("1   Choose a profile",16,true));
        steps.Children.Add(Label(Profiles.Names[recommended]+" is the current suggestion. Native keeps your display’s usual size. For 4:3 stretched, you may also need to enable full-screen scaling in your graphics driver.",14));
        steps.Children.Add(Rule());
        steps.Children.Add(Label("2   Review and play",16,true));
        steps.Children.Add(Label("Review settings shows each change. Optimize & play makes a backup, saves the profile and opens Rust. If Rust is open, queue the changes and keep this app open until Rust closes.",14));
        steps.Children.Add(Rule());
        steps.Children.Add(Label("3   Undo changes",16,true));
        steps.Children.Add(Label("Choose Backups to undo game settings. In Advanced, open PC & Steam and choose Restore all for changes made there.",14));
        if(Release.Store) steps.Children.Add(Label("Before uninstalling, restore changes and export any profiles you want to keep. Removing the Store app deletes its local backups.",14,true));
        steps.Children.Add(Rule());
        if(!queued) Choice(steps,d,store==null?"Find Rust settings":"Select "+Profiles.Names[recommended]+" and review changes",()=>{
            Navigate(0);
            if(store==null) Browse();
            else {Select(recommended);Review();}
        });
        d.ShowDialog();
    }
    void CheckOnOpen(object sender,RoutedEventArgs args) {
        win.Loaded-=CheckOnOpen;
#if STORE
        Activity.Log("Microsoft Store manages app updates");
    }
    void UpdatesMenu() {
        Process.Start(new ProcessStartInfo("ms-windows-store://downloadsandupdates"){UseShellExecute=true});
    }
#else
        CheckUpdates();
    }
    void RefreshInstallStatus() {
        var state=DesktopInstall.Read(typeof(Optimizer).Assembly.Location);
        var button=B("InstallStatus");
        button.Content=state.Label;
        button.ToolTip=state.Detail;
        button.Foreground=ColorOf(state.Label=="Installed"?"91EFC7":state.Label=="Portable"?"E2DAD6":"FFBE86");
        button.Visibility=Visibility.Visible;
    }
    async void CheckUpdates(bool manual=false) {
        if(checking || installing) return;
        checking=true;available=null;
        var button=B("Updates");
        button.Content="Checking…";button.ToolTip="Checking GitHub for a stable release";
        Activity.Log("Checking for updates");
        try {
            available=await Task.Run(()=>UpdatePackage.Latest());
            updateStatus=available==null?"You’re up to date.":"A newer stable release is available.";
            Activity.Log(available==null?"Current release":"Update available "+available.Version);
        } catch(WebException ex) {
            var response=ex.Response as HttpWebResponse;
            updateStatus=response!=null && response.StatusCode==HttpStatusCode.NotFound?
                "No public release was found yet. You can keep using this copy.":
                "Couldn’t reach GitHub. Check your connection or try again later.";
            Activity.Error("Check GitHub "+ex.Status+(response==null?"":" HTTP "+(int)response.StatusCode),ex);
            if(response!=null) response.Dispose();
        } catch(Exception ex) {
            updateStatus="The release details could not be verified. No update was downloaded.";
            Activity.Error("Read release",ex);
        } finally {
            checking=false;
            button.Content=available==null?"Updates":"Update ready";
            button.Foreground=available==null?Brushes.White:ColorOf("91EFC7");
            button.ToolTip=updateStatus;
            ShowUpdateOffer();
            if(manual && win.IsLoaded && !comparing) Flash(updateStatus);
        }
    }
    // An inline offer never takes focus away from Rust. Dismissal is session-only.
    void ShowUpdateOffer() {
        Get<Border>("UpdateOffer").Visibility=available==null?Visibility.Collapsed:Visibility.Visible;
        if(available==null) return;
        B("Later").Visibility=openOnExit?Visibility.Collapsed:Visibility.Visible;
        B("Stay").Content=openOnExit?"Cancel update":"Stay on this version";
        T("OfferTitle").Text=openOnExit?"Ready to install "+available.Version+" on exit":"Update to "+available.Version+"?   ·   Running "+Release.Number;
        T("OfferNote").Text=openOnExit?"The installer will open when you close the optimizer. Rust can keep running.":
            "Rust can stay open. Install on exit waits for you to close the optimizer. This installer is unsigned.";
    }
    void DismissUpdate() {
        openOnExit=false;
        Get<Border>("UpdateOffer").Visibility=Visibility.Collapsed;
        Activity.Log("Stayed on current release");
        if(preparedInstaller!=null) {
            try {File.Delete(preparedInstaller);}
            catch(Exception e) {Activity.Error("Remove canceled installer",e);}
            preparedInstaller=null;
        }
    }
    bool DownloadBusy {get{return comparing || savingPc || joinCancel!=null || bindSending!=null || checkingLink || measuring || reading;}}
    bool UpdateBusy {get{return DownloadBusy || queued;}}
    // Nothing is registered with Windows, and consent never survives an app restart.
    void FinishUpdate() {
        if(!openOnExit || preparedInstaller==null || available==null) return;
        openOnExit=false;
        try {
            available.OpenVerified(preparedInstaller,info=>Process.Start(info));
            Activity.Log("Opened verified installer after closing the optimizer");
        } catch(Exception e) {
            Activity.Error("Open update",e);
            MessageBox.Show("The installer could not be verified or opened. Reopen RUST OPTIMIZER and check the installation status before trying again.",Release.Title);
        }
    }
    void UpdatesMenu() {
        RefreshInstallStatus();
        StackPanel list;
        var status=B("InstallStatus");
        var d=Dialog("Installation and updates",status.Content+"   ·   Running "+Release.Number,out list);
        d.Height=Math.Min(510,win.ActualHeight);
        list.Children.Add(Label((string)status.ToolTip,14,true));
        list.Children.Add(Rule());
        list.Children.Add(Label(checking?"Checking GitHub for a new release…":updateStatus,14));
        list.Children.Add(Rule());
        if(available!=null) {
            list.Children.Add(Label(openOnExit?"The download is ready. Close the optimizer to open the installer, or cancel the update here.":
                "Update now closes the optimizer. Install on exit downloads the unsigned installer, checks it against GitHub’s SHA-256 digest and waits for you to close the optimizer. Rust can stay open.",14));
            list.Children.Add(Label("Your backups stay in place. Reopen RUST OPTIMIZER from Start. A portable copy stays in its original folder.",14));
            list.Children.Add(Rule());
            if(openOnExit) Choice(list,d,"Cancel update",DismissUpdate);
            else Choice(list,d,"Install on exit",()=>PrepareUpdate(true));
            var get=Choice(list,d,"Update now",InstallUpdate);
            get.Style=(Style)win.Resources["Primary"];
        } else if(!checking) Choice(list,d,"Check again",()=>CheckUpdates(true));
        Choice(list,d,"View releases on GitHub  ↗",()=>Process.Start(new ProcessStartInfo(UpdatePackage.Project+"/releases"){UseShellExecute=true}));
        d.ShowDialog();
    }
    void InstallUpdate() {PrepareUpdate(false);}
    async void PrepareUpdate(bool later) {
        if(available==null || installing) return;
        if(later?DownloadBusy:UpdateBusy) {
            Alert("Finish active tasks first. If you have a queued graphics profile, choose Install on exit. Rust can stay open.");return;
        }
        installing=true;
        var root=(UIElement)win.Content;
        root.IsEnabled=false;
        try {
            Activity.Log("Requested installer "+available.Version);
            B("Updates").Content="Downloading…";
            Flash("Downloading and checking the Windows installer…");
            if(preparedInstaller==null) preparedInstaller=await Task.Run(()=>available.Download(home));
            using(var locked=File.OpenRead(preparedInstaller)) available.Verify(locked);
            openOnExit=true;
            Activity.Log(later?"Update prepared for exit":"Update confirmed for immediate install");
            ShowUpdateOffer();
            installing=false;
            if(later) Flash("Installer ready. You can keep using the optimizer.");
            else if(!UpdateBusy) win.Close();
            else {openOnExit=false;ShowUpdateOffer();Flash("Finish active tasks, then choose Update now.");}
        } catch(Exception ex) {
            openOnExit=false;preparedInstaller=null;
            ShowUpdateOffer();
            Activity.Error("Install update",ex);
            Alert("The update could not be verified or opened. Keep your current copy and try again later. If Windows blocked the file, check Protection History.");
        } finally {
            installing=false;root.IsEnabled=true;B("Updates").Content="Update ready";
            if(win.IsLoaded) State();
        }
    }
#endif
}
}
