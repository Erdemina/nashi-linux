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
        foreach(var (name,workspace) in monitors.Select(m=>(m.Name,m.Workspace)))
            if(LayerTitle(name) is var title&&title!="Nashi gesture"&&workspace.Length>0&&!workspace.Any(c=>c is '"' or '\\'||char.IsControl(c)))
                Request($"eval hl.window_rule({{ name = \"nashi-gesture-{name}\", match = {{ class = \"^nashi$\", title = \"^{title}$\" }}, workspace = \"{(workspace.StartsWith("special:",StringComparison.Ordinal)||workspace.All(char.IsAsciiDigit)?workspace:"name:"+workspace)} silent\", move = {{ 0, 0 }} }})");
    }
    /// Keyboard focus for a wheel that is clicked, so Escape, arrows and Enter reach it.
    /// The pointer goes back where it was: Hyprland moves it to the middle of a window focused this way.
    internal static void FocusLayer(string title){if(Running)Request($"eval local at = hl.get_cursor_pos(); hl.dispatch(hl.dsp.focus({{ window = \"title:^{title}$\" }})); hl.dispatch(hl.dsp.cursor.move({{ x = at.x, y = at.y }}))");}
}
