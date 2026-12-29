using System.Globalization;
using System.Net.Sockets;
using System.Text;
namespace Nashi.Linux;

/// Two things the gesture wheel needs from Hyprland, over its own request socket. Everywhere else,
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
            var buffer=new byte[4096];var read=socket.Receive(buffer);return Encoding.UTF8.GetString(buffer,0,read);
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
    /// Keeps Hyprland from blurring, framing or animating the see-through full-screen wheel layer. The rule
    /// has a name, so asking again replaces it, and it lives only until Hyprland reloads its config.
    /// Hyprland versions without Lua rules ignore the request.
    public static void PrepareGestureLayer()=>Request("eval hl.window_rule({ name = \"nashi-gesture\", match = { class = \"^nashi$\", title = \"^Nashi gesture$\" }, float = true, no_blur = true, no_shadow = true, no_anim = true, no_dim = true, border_size = 0, rounding = 0 })");
}
