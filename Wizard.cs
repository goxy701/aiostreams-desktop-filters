using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using Json = System.Collections.Generic.Dictionary<string,object>;
using Path = System.IO.Path;

sealed class Wizard {
    internal readonly Grid Root=(Grid)XamlReader.Parse(Catalog.Resource("Wizard.xaml"));
    readonly StackPanel body,steps;
    readonly Button next,back,cancel;
    readonly Window window;
    readonly string destination=Path.GetDirectoryName(Filters.Desktop);
    static readonly Brush Accent=ColorOf("#5A3DCC"), Muted=ColorOf("#556076");
    Action forward,previous;
    bool online,busy;

    static Brush ColorOf(string color) { return (Brush)new BrushConverter().ConvertFromString(color); }
    T Find<T>(string name) where T:FrameworkElement { return (T)Root.FindName(name); }
    static TextBlock Text(string value, double size=14, bool bold=false) {
        return new TextBlock {Text=value,FontSize=size,LineHeight=Math.Ceiling(size*1.42),
            TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            Foreground=bold?ColorOf("#1D253A"):Muted};
    }
    static void Add(Panel parent,FrameworkElement element,double bottom=12) {
        element.Margin=new Thickness(0,0,0,bottom);
        parent.Children.Add(element);
    }
    void Note(string text) {
        Add(body,new Border { CornerRadius=new CornerRadius(8),Background=ColorOf("#F1F4FA"),
            Padding=new Thickness(15,12,15,12),Child=Text(text,13)});
    }
    void Detail(string title,string description) {
        Add(body,Text(title,15,true),2);
        Add(body,Text(description),14);
    }
    Button Option(string label, Action action) {
        var button=new Button {Content=label,HorizontalAlignment=HorizontalAlignment.Left};
        button.Click+=(s,e)=>Invoke(action);
        Add(body,button,10);
        return button;
    }
    void Invoke(Action action) {
        if (busy || action==null) return;
        try { action(); }
        catch (Exception ex) { MessageBox.Show(window,ex.Message,"Desktop Filters",MessageBoxButton.OK,MessageBoxImage.Warning); }
    }
    public static int Show(bool uninstall) {
        var app=new Application();
        var area=SystemParameters.WorkArea;
        var window=new Window {Title="AIOStreams Desktop Filters Setup",WindowStartupLocation=WindowStartupLocation.CenterScreen,
            Width=Math.Min(762,area.Width),Height=Math.Min(574,area.Height),
            MinWidth=Math.Min(656,area.Width),MinHeight=Math.Min(460,area.Height)};
        var wizard=new Wizard(window);
        window.Content=wizard.Root;
        if (uninstall) wizard.ConfirmRemove();
        else if (Filters.Installed && Filters.RunningInstalled) wizard.Manage();
        else wizard.Choose();
        return app.Run(window);
    }
    internal Wizard(Window host,bool includeProfile=false) {
        window=host;
        online=includeProfile;
        body=Find<StackPanel>("Body");
        steps=Find<StackPanel>("Steps");
        back=Find<Button>("Back");
        next=Find<Button>("Next");
        cancel=Find<Button>("Cancel");
        Find<TextBlock>("Version").Text="Version "+Filters.Version+" beta";
        next.Click+=(s,e)=>Invoke(forward);
        back.Click+=(s,e)=>Invoke(previous);
        cancel.Click+=(s,e)=>Close();
        if (window!=null) window.Closing+=(s,e)=>e.Cancel=busy;
    }
    void Close() { if (!busy && window!=null) window.Close(); }
    void Steps(int active) {
        steps.Children.Clear();
        string[] names=active<0 ? new[]{"Maintenance"} : new[]{"Choose setup","Review","Install"};
        for(int i=0;i<names.Length;i++) {
            bool done=i<active, current=i==active || active<0;
            var line=new StackPanel {Orientation=Orientation.Horizontal};
            var number=Text(done?"\u2713":active<0?"\u2022":(i+1).ToString(),13,true);
            number.HorizontalAlignment=HorizontalAlignment.Center;
            number.VerticalAlignment=VerticalAlignment.Center;
            number.Foreground=current||done?ColorOf("#32275B"):ColorOf("#C1BDDE");
            var label=Text(names[i],14,current);
            label.VerticalAlignment=VerticalAlignment.Center;
            label.Foreground=current||done?Brushes.White:ColorOf("#C1BDDE");
            label.Margin=new Thickness(11,0,0,0);
            line.Children.Add(new Border {Width=26,Height=26,CornerRadius=new CornerRadius(13),
                Background=current?Brushes.White:done?ColorOf("#C0B5FE"):Brushes.Transparent,
                BorderBrush=current||done?Brushes.Transparent:ColorOf("#736D99"),BorderThickness=new Thickness(1),Child=number});
            line.Children.Add(label);
            Add(steps,line,16);
        }
    }
    void Page(int step,string title,string description,string primary,Action go,Action prev=null,string left="Back") {
        Steps(step);
        body.Children.Clear();
        Find<ScrollViewer>("Scroll").ScrollToTop();
        Find<TextBlock>("Heading").Text=title;
        Find<TextBlock>("Intro").Text=description;
        next.Content=primary;
        next.IsEnabled=true;
        next.Visibility=go==null?Visibility.Collapsed:Visibility.Visible;
        next.Background=ColorOf(primary=="Uninstall"||primary=="Forget"?"#B12B42":"#5A3DCC");
        next.IsDefault=primary!="Uninstall" && primary!="Forget";
        forward=go;
        previous=prev;
        back.Content=left;
        back.Visibility=prev==null?Visibility.Collapsed:Visibility.Visible;
        cancel.Visibility=go==null || primary=="Finish" || primary=="Close"?Visibility.Collapsed:Visibility.Visible;
    }
    RadioButton Choice(string title,string description,bool selected) {
        var panel=new StackPanel();
        Add(panel,Text(title,16,true),4);
        panel.Children.Add(Text(description));
        var button=new RadioButton {Content=panel,IsChecked=selected,GroupName="setup"};
        AutomationProperties.SetName(button,title);
        AutomationProperties.SetHelpText(button,description);
        body.Children.Add(button);
        return button;
    }
    internal void Choose() {
        bool missing=!Filters.HasDesktop;
        bool manage=Filters.Installed || Starter.Exists;
        if (missing && !DesktopDownload.Supported(destination)) {
            Page(-1,"Desktop not found","Install AIOStreams Desktop in the default folder, then reopen setup.",
                 "Close",Close,manage?(Action)Manage:null,"Manage");
            Detail("Expected location",destination);
            Option("Official downloads",()=>Process.Start("https://aiostreams.org/download/"));
            return;
        }
        Page(0,"Choose your setup",missing?"Setup can download AIOStreams Desktop for this PC.":
            "Close AIOStreams Desktop before installing. Your existing settings stay in place.",
            "Next",Review,manage?(Action)Manage:null,"Manage");
        var local=Choice("Filters only","Filter by year and rating. Sort by rating, release year or title.",!online);
        var starter=Choice("Filters and Movies & TV","Add movies and shows from 10 services, Torrentio and OpenSubtitles using a separate online profile.",online);
        local.Checked+=(s,e)=>online=false;
        starter.Checked+=(s,e)=>online=true;
        Note(missing?"Desktop requires a 31 MB download. If you already use a portable copy elsewhere, cancel to avoid a second installation.":
             Filters.Installed?"Filters are installed. Continue to update or repair them, or select Manage for status and removal.":
             "Choose Filters only for an offline install with your current profile.");
    }
    internal void Review() {
        bool download=!Filters.HasDesktop;
        bool create=online && (!Starter.Exists || !Starter.Load().ContainsKey("streamsId"));
        Page(1,"Ready to install","Only your Windows account will use this installation.","Install",()=>Install(download,create),Choose);
        if (download) Detail("AIOStreams Desktop 0.33.0","Download the official x64 app from GitHub, verify it and add a Start menu shortcut.");
        Detail("Desktop Filters",Filters.InstallPath);
        Detail("Automatic repair","A Windows task watches for Desktop updates while you're signed in. It repairs filters on folder changes and checks every minute.");
        if (create) {
            Note("aiometadata.stremio.ru and aiostreams-nightly.fortheweak.cloud receive your settings and separate generated logins. Windows encrypts your backup. P2P playback exposes your IP and uploads to peers.");
            var consent=new CheckBox {Content=Text("I agree to create the online starter profile.",14,true),VerticalContentAlignment=VerticalAlignment.Center};
            AutomationProperties.SetName(consent,"Agree to online setup");
            next.IsEnabled=false;
            consent.Checked+=(s,e)=>next.IsEnabled=true;
            consent.Unchecked+=(s,e)=>next.IsEnabled=false;
            body.Children.Add(consent);
        } else Note(online?"Setup will reuse your saved starter profile.":"Setup will not create or change any online accounts.");
    }
    void Install(bool download,bool create) {
        bool localReady=false;
        Work("Installing filters",2,progress=>{
            if (download && !Filters.HasDesktop) DesktopDownload.Download(destination,progress);
            Filters.Install(progress);
            localReady=true;
            if (online && create) Starter.Setup(progress);
        },Complete,()=>localReady?"Filters installed. Online setup did not finish.":"Installation incomplete");
    }
    async void Work(string label,int step,Action<Action<string>> run,Action success,Func<string> error) {
        Page(step,label,"Keep setup open while it finishes.",null,null);
        var bar=new ProgressBar {Height=7,IsIndeterminate=true,Foreground=Accent,Background=ColorOf("#E8E6F6"),BorderThickness=new Thickness(0)};
        Add(body,bar,18);
        var status=Text("Checking files...");
        Add(body,status);
        busy=true;
        try {
            await Task.Run(()=>run(message=>Root.Dispatcher.Invoke(new Action(()=>status.Text=message))));
            busy=false;
            success();
        } catch (Exception ex) {
            busy=false;
            Page(-1,error(),"You can return to setup and try again.","Close",Close,Choose,"Setup");
            Note(ex is InvalidOperationException || ex is IOException || ex is UnauthorizedAccessException ?
                ex.Message : "Check your connection and Windows permissions, then try again.");
            if (Filters.Installed || Starter.Exists) Option("Manage installation",Manage);
        }
    }
    internal void Complete() {
        Page(3,"Installation complete","Automatic repair is active. You can manage the filters from the Windows Start menu.","Finish",Close);
        if (online) {
            Detail("Sign in to Desktop","Open your profile, select your name and enter the AIOStreams password.");
            Option("View sign-in details",()=>Credentials(Complete));
            Note("P2P uploads to peers and shares your IP. To opt in, open Settings - Player - Streaming on this device - Play torrent versions.");
        } else Detail("Try the filters","Open Discover or a collection. Choose a year, minimum rating or sort order.");
        Option("Open AIOStreams Desktop",()=>{
            if (online) Starter.Connect(Starter.Load());
            else Process.Start(Path.Combine(Filters.Desktop,"aiostreams-desktop.exe"));
        });
    }
    internal void Manage() {
        Page(-1,"Manage filters","Choose Setup to repair the filters or add a Movies & TV profile.","Close",Close,Choose,"Setup");
        if (Filters.Installed) {
            Option("Check status",()=>{
                string result="";
                Work("Checking installation",-1,progress=>result=Filters.Check(),()=>{
                    Page(-1,"Filters are active","Windows has scheduled automatic repair.","Close",Close,Manage);
                    Detail("Desktop script",result);
                    Detail("Location",Filters.InstallPath);
                },()=>"Check failed");
            });
            Option("Uninstall filters",ConfirmRemove);
        }
        if (Starter.Exists) {
            Option("Saved profile",()=>Credentials(Manage));
            Option("Forget local logins",ConfirmForget);
        }
    }
    internal void ConfirmRemove() {
        Page(-1,"Uninstall filters?","Setup will restore the original catalog script and remove the repair task and Start menu shortcut.",
             "Uninstall",()=>Work("Removing filters",-1,progress=>Filters.Remove(),()=>{
                 Page(-1,"Filters removed","Reopen Desktop to use the original catalogs.","Finish",Close);
             },()=>"Removal incomplete"),Manage);
        Note("This keeps Desktop, your saved logins and your online profiles.");
    }
    void ConfirmForget() {
        Page(-1,"Forget saved logins?","Back up both logins first. This deletes the local backup only. Your online accounts will remain active.",
            "Forget",()=>{Starter.Forget();Choose();},Manage);
    }
    void Credentials(Action backTo) {
        var profile=Starter.Load();
        Page(-1,"Sign-in details","Keep these details private. Use a password manager to save both logins.","Close",Close,backTo);
        if (profile.ContainsKey("streamsId")) {
            Account("AIOStreams",profile,"streams");
            Option("Open this profile",()=>Starter.Connect(profile));
            if (Filters.Installed) {
                bool restore=Filters.Routed;
                Option(restore ? "Restore original shortcuts" : "Use this profile for Desktop and Start menu shortcuts",()=>
                    Work("Updating shortcuts",-1,progress=>{
                        if (restore) Filters.RestoreLinks();
                        else Filters.RouteLinks();
                    },()=>Credentials(backTo),()=>"Shortcut update failed"));
            }
        } else Note("Choose Filters and Movies & TV to finish setting up the profile.");
        Account("AIOMetadata",profile,"metadata");
    }
    void Account(string title,Json p,string prefix) {
        string value=(string)p[prefix+"Id"];
        string password=(string)p[prefix+"Password"];
        Add(body,Text(title,15,true),5);
        var box=new TextBox {Text="Username: "+value+"\nPassword: ********",IsReadOnly=true,Padding=new Thickness(9),
            FontFamily=new FontFamily("Consolas"),FontSize=13,BorderBrush=ColorOf("#CCD3E1"),TextWrapping=TextWrapping.Wrap};
        AutomationProperties.SetName(box,title+" credentials");
        Add(body,box,6);
        bool shown=false;
        Button reveal=null;
        reveal=Option("Show password",()=>{
            shown=!shown;
            box.Text="Username: "+value+"\nPassword: "+(shown?password:"********");
            reveal.Content=shown?"Hide password":"Show password";
        });
    }
}
