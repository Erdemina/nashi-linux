using System.Globalization;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
namespace Nashi.Linux;

/// The Desktop theme: Nashi's palette in the desktop's own colours. On Hyprland those are the active window
/// border's (many setups take it from the wallpaper), elsewhere the accent colour the desktop reports.
/// Only hue and strength come from there; lightness is Nashi's own, so text stays readable with any colour.
public sealed record DesktopPalette(Color First,Color Second)
{
    /// For tests: colours that do not depend on the desktop they run on.
    internal static DesktopPalette? Fixed;
    public static DesktopPalette Current()
    {
        if(Fixed is not null)return Fixed;
        if(Hyprland.BorderColors() is {} border)return border;
        if(Avalonia.Application.Current?.PlatformSettings?.GetColorValues() is {} system)return new(system.AccentColor1,system.AccentColor1);
        return new(Color.Parse("#E3B859"),Color.Parse("#F5D17D"));
    }
    public IReadOnlyDictionary<string,Color> Colors(bool dark)
    {
        var (_,chroma,hue)=ToOklch(First);var (_,chroma2,hue2)=ToOklch(Second);
        // A grey border gives a grey Nashi; a vivid one tints the large areas only a little.
        var tint=Math.Min(1,chroma/.08);
        Color Tone(double light,double strength)=>FromOklch(light,strength*tint,hue);
        var surface=dark?Tone(.255,.022):Tone(.99,.005);var accent=Math.Min(chroma,.15);
        // Accent for text, outlines and sliders: moved away from the background until it can be read.
        var text=dark?.80:.58;while(Contrast(FromOklch(text,accent,hue),surface)<4.5&&text is >.2 and <.97)text+=dark?.01:-.01;
        return new Dictionary<string,Color>
        {
            ["Paper"]=dark?Tone(.195,.018):Tone(.97,.012),["Ink"]=dark?Tone(.94,.010):Tone(.30,.045),["Surface"]=surface,["Inset"]=dark?Tone(.225,.020):Tone(.94,.018),
            ["Muted"]=dark?Tone(.76,.025):Tone(.48,.040),["Line"]=dark?Tone(.37,.030):Tone(.88,.022),["Sage"]=dark?Tone(.33,.045):Tone(.91,.045),
            ["Sand"]=FromOklch(dark?.34:.92,Math.Min(chroma2,.05),hue2),["Scrim"]=dark?Color.FromArgb(153,0,0,0):WithAlpha(Tone(.30,.045),102),
            ["GoldStart"]=FromOklch(.79,accent,hue),["GoldEnd"]=FromOklch(.83,Math.Min(chroma2,.15),hue2),["GoldHover"]=FromOklch(.87,Math.Min(accent,.12),hue),["GoldInk"]=Tone(.24,.040),
            ["GoldText"]=FromOklch(text,accent,hue),["WheelLine"]=WithAlpha(FromOklch(text,accent,hue),102),
        };
    }
    public Styles Theme()=>Build(Colors);
    /// Every brush the app draws with, from one set of colours for light and one for dark.
    internal static Styles Build(Func<bool,IReadOnlyDictionary<string,Color>> palette)
    {
        var all=new ResourceDictionary();
        foreach(var dark in new[]{false,true})
        {
            var colors=palette(dark);var set=new ResourceDictionary();
            foreach(var (key,color) in colors)if(key is not ("GoldStart" or "GoldEnd"))set[key]=new SolidColorBrush(color);
            set["Gold"]=Gold(colors);
            // Fluent's sliders, checkboxes and focus rings.
            foreach(var name in new[]{"","Dark1","Dark2","Dark3","Light1","Light2","Light3"})set["SystemAccentColor"+name]=colors["GoldText"];
            all.ThemeDictionaries[dark?ThemeVariant.Dark:ThemeVariant.Light]=set;
        }
        return new Styles{Resources=all};
    }
    internal static IBrush Gold(IReadOnlyDictionary<string,Color> colors)=>new LinearGradientBrush
    {
        StartPoint=new(0,0,Avalonia.RelativeUnit.Relative),EndPoint=new(1,0,Avalonia.RelativeUnit.Relative),GradientStops={new GradientStop(colors["GoldStart"],0),new GradientStop(colors["GoldEnd"],1)}
    };
    /// Hyprland's answer for general:col.active_border: "ee94b9f3 ee8bd0e9 30deg" (alpha first), one colour or more.
    internal static DesktopPalette? ParseBorder(string? json)
    {
        try
        {
            if(json is null)return null;using var document=System.Text.Json.JsonDocument.Parse(json);
            // Called "custom" before Hyprland's Lua config.
            if(!document.RootElement.TryGetProperty("gradient",out var value)&&!document.RootElement.TryGetProperty("custom",out value))return null;
            var colors=(value.GetString()??"").Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>w.Length==8&&w.All(char.IsAsciiHexDigit)).Select(w=>uint.Parse(w,NumberStyles.HexNumber,CultureInfo.InvariantCulture))
                .Where(c=>c>>24>0).Select(c=>Color.FromUInt32(c|0xFF000000)).ToArray();   // an invisible border says nothing
            return colors.Length==0?null:new(colors[0],colors[^1]);
        }
        catch(Exception error)when(error is System.Text.Json.JsonException or InvalidOperationException){return null;}
    }
    private static Color WithAlpha(Color c,byte alpha)=>Color.FromArgb(alpha,c.R,c.G,c.B);
    internal static double Contrast(Color a,Color b){var x=Luminance(a);var y=Luminance(b);return(Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
    private static double Luminance(Color c)=>.2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);
    private static double Linear(byte value){var v=value/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
    // OKLCH: equal steps of lightness look equal in every hue (bottosson.github.io/posts/oklab).
    internal static (double Light,double Chroma,double Hue) ToOklch(Color c)
    {
        double r=Linear(c.R),g=Linear(c.G),b=Linear(c.B);
        var l=Math.Cbrt(.4122214708*r+.5363325363*g+.0514459929*b);var m=Math.Cbrt(.2119034982*r+.6806995451*g+.1073969566*b);var s=Math.Cbrt(.0883024619*r+.2817188376*g+.6299787005*b);
        var x=1.9779984951*l-2.4285922050*m+.4505937099*s;var y=.0259040371*l+.7827717662*m-.8086757660*s;
        return(.2104542553*l+.7936177850*m-.0040720468*s,Math.Sqrt(x*x+y*y),Math.Atan2(y,x));
    }
    internal static Color FromOklch(double light,double chroma,double hue)
    {
        for(;;chroma-=.004)   // less colour until the screen can show it
        {
            var a=Math.Max(0,chroma)*Math.Cos(hue);var b=Math.Max(0,chroma)*Math.Sin(hue);
            var l=Math.Pow(light+.3963377774*a+.2158037573*b,3);var m=Math.Pow(light-.1055613458*a-.0638541728*b,3);var s=Math.Pow(light-.0894841775*a-1.2914855480*b,3);
            double[] rgb=[4.0767416621*l-3.3077115913*m+.2309699292*s,-1.2684380046*l+2.6097574011*m-.3413193965*s,-.0041960863*l-.7034186147*m+1.7076147010*s];
            if(chroma>0&&rgb.Any(v=>v is <-.001 or >1.001))continue;
            var bytes=rgb.Select(v=>Math.Clamp(v,0,1)).Select(v=>(byte)Math.Round(255*(v<=.0031308?v*12.92:1.055*Math.Pow(v,1/2.4)-.055))).ToArray();
            return Color.FromRgb(bytes[0],bytes[1],bytes[2]);
        }
    }
}
