using System.Globalization;
using System.Net.Sockets;
using System.Text;
namespace Nashi.Linux;

/// What the gesture wheel needs from Hyprland, over its own request socket. Everywhere else,
/// and when a request fails, these do nothing.
public static class Hyprland
{
    private static readonly string? SocketPath=Find();
    public static bool Running=>SocketPath is not null;
    private static string? Find()
    {
        if(Environment.GetEnvironmentVariable("HYPRLAND_INSTANCE_SIGNATURE") is not {Length:>0} instance||Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is not {Length:>0} runtime)return null;
        var path=Path.Combine(runtime,"hypr",instance,".socket.sock");return File.Exists(path)?path:null;
    }
    private static string? Request(string text)
    {
        if(SocketPath is null)return null;
        try
        {
            using var socket=new Socket(AddressFamily.Unix,SocketType.Stream,ProtocolType.Unspecified){ReceiveTimeout=150,SendTimeout=150};
            socket.Connect(new UnixDomainSocketEndPoint(SocketPath));socket.Send(Encoding.UTF8.GetBytes(text));
            using var reply=new MemoryStream();var buffer=new byte[8192];int read;while((read=socket.Receive(buffer))>0&&reply.Length<1_000_000)reply.Write(buffer,0,read);
            return Encoding.UTF8.GetString(reply.ToArray());
        }
        catch(Exception error)when(error is SocketException or ArgumentException){return null;}
    }
    /// The pointer in logical pixels. Hyprland reports a drag that enters a surface at the middle of
    /// that surface, not where the pointer is, so the wheel would open mid-screen without this.
    public static (double X,double Y)? Cursor()=>ParseCursor(Request("cursorpos"));
    internal static (double X,double Y)? ParseCursor(string? reply)
    {
        var parts=reply?.Split(',',StringSplitOptions.TrimEntries);
        return parts is {Length:2}&&double.TryParse(parts[0],NumberStyles.Float,CultureInfo.InvariantCulture,out var x)&&double.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var y)?(x,y):null;
    }
    /// One monitor in Hyprland's own logical layout.
    internal sealed record Monitor(string Name,double X,double Y,double Width,double Height,string Workspace="")
    {
        public bool Contains(double x,double y)=>x>=X&&y>=Y&&x<X+Width&&y<Y+Height;
    }
    internal static IReadOnlyList<Monitor> Monitors()=>ParseMonitors(Request("j/monitors"));
    internal static IReadOnlyList<Monitor> ParseMonitors(string? json)
    {
        if(json is null)return [];
        try
        {
            using var document=System.Text.Json.JsonDocument.Parse(json);
            return document.RootElement.EnumerateArray().Select(m=>
            {
                double Number(string name)=>m.GetProperty(name).GetDouble();
                // The workspace on show: an open special workspace (scratchpad) covers the normal one.
                string Shown(string key)=>m.TryGetProperty(key,out var w)&&w.TryGetProperty("name",out var n)?n.GetString()??"":"";
                var special=Shown("specialWorkspace");var workspace=special.Length>0?special:Shown("activeWorkspace");
                var scale=Number("scale");double width=Number("width")/scale,height=Number("height")/scale;
                // Odd transforms are quarter turns: the mode's sides swap in the layout.
                return m.GetProperty("transform").GetInt32()%2==1?new Monitor(m.GetProperty("name").GetString()!,Number("x"),Number("y"),height,width,workspace):new Monitor(m.GetProperty("name").GetString()!,Number("x"),Number("y"),width,height,workspace);
            }).ToList();
        }
        catch(Exception error)when(error is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or FormatException){return [];}
    }
    /// Hyprland gives XWayland its own monitor layout (side by side from 0,0), so a logical position is
    /// carried over monitor by monitor, matched by name. Null when the monitor is not known to both.
    internal static Avalonia.PixelPoint? ToX(IReadOnlyList<Monitor> monitors,IEnumerable<(string? Name,Avalonia.PixelRect Bounds)> screens,double x,double y)
    {
        if(monitors.FirstOrDefault(m=>m.Contains(x,y)) is not {} monitor)return null;
        foreach(var (name,area) in screens)
            if(name==monitor.Name)return new(area.X+(int)Math.Round((x-monitor.X)*area.Width/monitor.Width),area.Y+(int)Math.Round((y-monitor.Y)*area.Height/monitor.Height));
        return null;
    }
    /// Which of our windows need what in a tiling layout. Without these, Float and every dialog opened from the
    /// tray (no owner window) are tiled: they push the other windows aside and grow to half the screen.
    /// "float" and "pin" together are Hyprland's always-on-top. floatTitle is Float's translated title.
    internal static string[] WindowRules(string floatTitle)
    {
        const string own="class = \"^nashi$\"";
        return [
            $"hl.window_rule({{ name = \"nashi-dialog\", match = {{ {own}, title = \"^.+ · Nashi$\" }}, float = true }})",
            // Float opens at the pointer, kept inside the monitor, so several do not cover each other.
            $"hl.window_rule({{ name = \"nashi-float\", match = {{ {own}, title = \"^{floatTitle}$\" }}, float = true, pin = true, size = {{ 320, 360 }}, move = {{ \"max(16, min(cursor_x - window_w * 0.5, monitor_w - window_w - 16))\", \"max(48, min(cursor_y - 40, monitor_h - window_h - 16))\" }} }})",
            $"hl.window_rule({{ name = \"nashi-progress\", match = {{ {own}, title = \"^{ProgressTitle}$\" }}, float = true, pin = true, no_initial_focus = true, suppress_event = \"activate activatefocus\", no_blur = true, no_shadow = true, border_size = 0, rounding = 0, move = {{ \"monitor_w - window_w - 16\", \"monitor_h - window_h - 16\" }} }})",
        ];
    }
    internal const string ProgressTitle="Nashi progress";
    internal static DesktopPalette? BorderColors()=>DesktopPalette.ParseBorder(Request("j/getoption general:col.active_border"));
    /// Hyprland read its config again: borders may have new colours. Raised on a background thread.
    internal static event Action? Reloaded;
    private static bool watching;private static string floating="";
    /// Sets the rules now, and again each time Hyprland reloads its config (which drops them).
    internal static void KeepWindowRules(string floatTitle)
    {
        if(!Running)return;floating=floatTitle;Apply();if(watching)return;watching=true;
        // Lets Dolphin say which file is under the pointer (see DolphinSelection); for Qt apps started from now on.
        Request("eval hl.env(\"QT_LINUX_ACCESSIBILITY_ALWAYS_ON\", \"1\")");
        new Thread(()=>
        {
            try
            {
                using var socket=new Socket(AddressFamily.Unix,SocketType.Stream,ProtocolType.Unspecified);
                socket.Connect(new UnixDomainSocketEndPoint(Path.Combine(Path.GetDirectoryName(SocketPath)!,".socket2.sock")));
                using var reader=new StreamReader(new NetworkStream(socket));
                while(reader.ReadLine() is {} line)if(line.StartsWith("configreloaded",StringComparison.Ordinal)){Apply();Reloaded?.Invoke();}
            }
            catch(Exception error)when(error is SocketException or IOException or ArgumentException){}
        }){IsBackground=true,Name="Nashi Hyprland events"}.Start();
        static void Apply(){foreach(var rule in WindowRules(floating))Request("eval "+rule);}
    }
    /// Focus for a window that is already open, also on another workspace. A Wayland app cannot take it by itself.
    internal static void Activate(string? title)
    {
        if(Request("j/clients") is {} json&&FindWindow(json,Environment.ProcessId,title) is {} address)Request($"eval hl.dispatch(hl.dsp.focus({{ window = \"address:{address}\" }}))");
    }
    /// The focused window when the pointer is over it, and where in that window the pointer is.
    public sealed record PointedWindow(int Pid,int X,int Y);
    internal static PointedWindow? DolphinAtPointer()=>Request("j/activewindow") is {} json&&Cursor() is {} at?ParsePointed(json,"org.kde.dolphin",at.X,at.Y):null;
    internal static PointedWindow? ParsePointed(string json,string windowClass,double x,double y)
    {
        try
        {
            using var document=System.Text.Json.JsonDocument.Parse(json);var w=document.RootElement;
            if(!w.TryGetProperty("class",out var name)||name.GetString()!=windowClass)return null;
            var at=w.GetProperty("at");var size=w.GetProperty("size");var left=(int)Math.Floor(x)-at[0].GetInt32();var top=(int)Math.Floor(y)-at[1].GetInt32();
            return left>=0&&top>=0&&left<size[0].GetInt32()&&top<size[1].GetInt32()?new(w.GetProperty("pid").GetInt32(),left,top):null;
        }
        catch(Exception error)when(error is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException){return null;}
    }
    internal static string? FindWindow(string json,int pid,string? title)
    {
        try
        {
            using var document=System.Text.Json.JsonDocument.Parse(json);
            return document.RootElement.EnumerateArray().Where(c=>c.GetProperty("pid").GetInt32()==pid&&c.GetProperty("title").GetString()==title).Select(c=>c.GetProperty("address").GetString()).FirstOrDefault(a=>a is not null&&a.All(char.IsAsciiLetterOrDigit));
        }
        catch(Exception error)when(error is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or FormatException){return null;}
    }
    /// The wheel layer's window title: it carries the monitor's name, which the rule below reads.
    internal static string LayerTitle(string? monitor)=>Running&&monitor is not null&&monitor.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_')?"Nashi gesture "+monitor:"Nashi gesture";
    /// Keeps Hyprland from blurring, framing or animating the see-through full-screen wheel layers, and
    /// opens each on its own monitor (Hyprland puts new windows on the focused one). "silent" matters: with a
    /// monitor rule Hyprland switches to that monitor and moves the pointer to its middle. The rules have names,
    /// so asking again replaces them, and they live only until Hyprland reloads its config.
    /// During a drag no layer takes focus: it stays with the app the drag came from, and focusing a window
    /// on another monitor would move the pointer to that window's middle. FocusLayer is for the clicked wheel.
    /// Hyprland versions without Lua rules ignore the request.
    internal static void PrepareGestureLayers(IReadOnlyList<Monitor> monitors,bool drag)
    {
        if(!Running)return;
        var look="float = true, no_blur = true, no_shadow = true, no_anim = true, no_dim = true, border_size = 0, rounding = 0";look+=", no_initial_focus = "+(drag?"true, suppress_event = \"activate activatefocus\"":"false, suppress_event = \"\"");
        Request("eval hl.window_rule({ name = \"nashi-gesture\", match = { class = \"^nashi$\", title = \"^Nashi gesture.*\" }, "+look+" })");
        foreach(var (name,workspace,width,height) in monitors.Select(m=>(m.Name,m.Workspace,(int)Math.Round(m.Width),(int)Math.Round(m.Height))))
            if(LayerTitle(name) is var title&&title!="Nashi gesture"&&workspace.Length>0&&!workspace.Any(c=>c is '"' or '\\'||char.IsControl(c)))
                Request($"eval hl.window_rule({{ name = \"nashi-gesture-{name}\", match = {{ class = \"^nashi$\", title = \"^{title}$\" }}, workspace = \"{(workspace.StartsWith("special:",StringComparison.Ordinal)||workspace.All(char.IsAsciiDigit)?workspace:"name:"+workspace)} silent\", move = {{ 0, 0 }}, size = {{ {width}, {height} }} }})");
    }
    /// Reports the pointer again where it is. When one of our Wayland windows appears during a drag, Hyprland takes the
    /// drag off the overlay and gives it back only at the next movement, so a hand held still would lose the wheel.
    internal static void RepeatPointer(){if(Running)Request("eval local at = hl.get_cursor_pos(); hl.dispatch(hl.dsp.cursor.move({ x = at.x, y = at.y }))");}
    /// Keyboard focus for a wheel that is clicked, so Escape, arrows and Enter reach it.
    /// The pointer goes back where it was: Hyprland moves it to the middle of a window focused this way.
    /// Pinned too, so it is above a pinned Float. Not during a drag: Hyprland then ends the drag over the overlay.
    internal static void FocusLayer(string title){if(Running)Request($"eval local at = hl.get_cursor_pos(); local w = hl.get_window(\"title:^{title}$\"); if w and not w.pinned and not w.workspace.name:match(\"^special\") then hl.dispatch(hl.dsp.window.pin({{ window = \"title:^{title}$\" }})) end; hl.dispatch(hl.dsp.focus({{ window = \"title:^{title}$\" }})); hl.dispatch(hl.dsp.cursor.move({{ x = at.x, y = at.y }}))");}
}
