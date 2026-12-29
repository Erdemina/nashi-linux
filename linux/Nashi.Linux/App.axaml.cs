using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
namespace Nashi.Linux;
public sealed partial class App:Application
{
    public override void Initialize(){AvaloniaXamlLoader.Load(this);ApplyTheme(LinuxSettings.Load().Theme);}
    private static Avalonia.Styling.IStyle? theme;private static DesktopPalette? desktop;private static ThemeFile? custom;private static string appearance="system";
    /// Swaps the palette and shapes (Themes/*.axaml, the desktop's colours or a theme file) while the app runs; every open window follows.
    public static void ApplyTheme(string name)
    {
        if(Current is not {} app)return;
        var file=name switch{"glass"=>"Glass","frosted"=>"Frosted","brutalist"=>"Brutalist",_=>"Classic"};
        custom=ThemeFile.Find(name);desktop=name=="desktop"?DesktopPalette.Current():null;
        var next=custom?.Theme()??desktop?.Theme()??(Avalonia.Styling.IStyle)AvaloniaXamlLoader.Load(new Uri($"avares://nashi/Themes/{file}.axaml"));
        if(theme is not null)app.Styles.Remove(theme);
        app.Styles.Add(next);theme=next;ApplyAppearance(appearance);
    }
    /// The desktop may have new colours (another wallpaper): the Desktop theme takes them at once.
    private static void FollowDesktop()=>Avalonia.Threading.Dispatcher.UIThread.Post(()=>{if(desktop is null||DesktopPalette.Current()==desktop)return;ApplyTheme("desktop");UI.GestureWindow.Log($"desktop colors: {desktop?.First} {desktop?.Second}");});
    /// A theme file was saved while Nashi is open. One that cannot be read right now leaves the colours as they are.
    private static void FollowFile()=>Avalonia.Threading.Dispatcher.UIThread.Post(()=>{if(custom is not null&&ThemeFile.Find(custom.Id) is not null)ApplyTheme(custom.Id);});
    public static void ApplyAppearance(string name)
    {
        // A theme that is only dark (or only light) keeps every control that way.
        appearance=name;if(Current is {} app)app.RequestedThemeVariant=custom?.Only??name switch{"light"=>ThemeVariant.Light,"dark"=>ThemeVariant.Dark,_=>ThemeVariant.Default};
    }
    /// Tray on: closing the window keeps Nashi (and its shortcuts) running. Tray off: closing quits.
    public static void SetBackground(UI.MainWindow window,bool enabled)
    {
        if(Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)desktop.ShutdownMode=enabled?ShutdownMode.OnExplicitShutdown:ShutdownMode.OnMainWindowClose;
        if(enabled)Tray(window);else if(Current is not null)TrayIcon.SetIcons(Current,[]);
    }
    private static void Tray(UI.MainWindow window)
    {
        var open=new NativeMenuItem(UI.L10n.T("Open Nashi"));open.Click+=(_,_)=>window.Bring();
        var gesture=new NativeMenuItem(UI.L10n.T("Settings"));gesture.Click+=async(_,_)=>{window.Bring();await window.OpenSettingsAsync();};
        var quit=new NativeMenuItem(UI.L10n.T("Quit Nashi"));quit.Click+=async(_,_)=>await window.QuitAsync();
        var tray=new TrayIcon{ToolTipText="Nashi",Menu=new NativeMenu{Items={open,gesture,new NativeMenuItemSeparator(),quit}}};
        using(var stream=typeof(App).Assembly.GetManifestResourceStream("Nashi.Mark.png")!)tray.Icon=new WindowIcon(stream);
        tray.Clicked+=(_,_)=>window.Bring();
        TrayIcon.SetIcons(Current!,[tray]);
    }
    /// Avalonia's Wayland backend answers the compositor's configure only with its next frame. A dialog that has
    /// nothing more to draw leaves the first one unanswered, and Hyprland then shows it cropped, scaled for the
    /// tile it had proposed. A change too small to see, just after the window opens, sends the answer.
    private static void RedrawAfterOpening(Window window)
    {
        // Asking for a redraw is not enough: a frame is only sent when something in it changed.
        void Nudge(double opacity){if(window.Content is Avalonia.Controls.Control content)content.Opacity=opacity;}
        foreach(var delay in new[]{10,90,300})
        {
            Avalonia.Threading.DispatcherTimer.RunOnce(()=>Nudge(.999),TimeSpan.FromMilliseconds(delay));
            Avalonia.Threading.DispatcherTimer.RunOnce(()=>Nudge(1),TimeSpan.FromMilliseconds(delay+34));
        }
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if(Program.NativeWayland)Window.WindowOpenedEvent.AddClassHandler<Window>((window,_)=>RedrawAfterOpening(window));
        ThemeFile.Changed+=FollowFile;ThemeFile.Watch();Hyprland.Reloaded+=FollowDesktop;if(PlatformSettings is {} settings)settings.ColorValuesChanged+=(_,_)=>FollowDesktop();
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args=desktop.Args??[];var window=new UI.MainWindow(args);
            // In the background (tray) Nashi keeps its global shortcuts and gestures ready.
            var background=window.LinuxSettings.RunInBackground;
            SetBackground(window,background);
            // --background (used at login) starts in the tray without showing the window.
            if(background&&args.Contains("--background"))Avalonia.Threading.Dispatcher.UIThread.Post(()=>desktop.MainWindow=window);
            else desktop.MainWindow=window;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
