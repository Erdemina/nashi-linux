using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
namespace Nashi.Linux;

/// A theme anyone can write: a small JSON file with colours and shapes (guide: linux/themes/README.md).
/// It is only data. Nothing in it can load a file, reach the network or run code, so a shared theme is safe to add.
public sealed class ThemeFile
{
    public string Id{get;private init;}="";public string Name{get;private init;}="";public string Author{get;private init;}="";
    /// Null when the theme has only the other one; Nashi then keeps to that look.
    public IReadOnlyDictionary<string,Color>? Light{get;private init;}
    public IReadOnlyDictionary<string,Color>? Dark{get;private init;}
    public double? Corners{get;private init;}
    public double? Outline{get;private init;}
    public string Shadow{get;private init;}="none";
    public double Opacity{get;private init;}=1;
    /// Things the theme's author should know; the theme works anyway.
    public IReadOnlyList<string> Warnings{get;private init;}=[];
    public ThemeVariant? Only=>Light is null?ThemeVariant.Dark:Dark is null?ThemeVariant.Light:null;
    public IReadOnlyDictionary<string,Color> Colors(bool dark)=>(dark?Dark??Light:Light??Dark)!;

    // The file's names for the colours, and the brushes they set.
    private static readonly Dictionary<string,string> Names=new()
    {
        ["background"]="Paper",["text"]="Ink",["accent"]="GoldStart",["accent2"]="GoldEnd",["accentText"]="GoldInk",["surface"]="Surface",["inset"]="Inset",["muted"]="Muted",
        ["line"]="Line",["hover"]="Sage",["highlight"]="Sand",["link"]="GoldText",["wheelLine"]="WheelLine",
    };
    private static readonly string[] Keys=["$schema","name","author","light","dark","corners","border","shadow","opacity"];

    // ---- where themes are --------------------------------------------------------------------------
    public const string Prefix="file:";
    public static string UserFolder=>Path.Combine(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is {Length:>0} x&&Path.IsPathFullyQualified(x)?x:Path.Combine(AppPaths.Home,".config"),"nashi","themes");
    private static string BundledFolder=>Path.Combine(AppContext.BaseDirectory,"themes");
    /// Every theme that can be read, and what is wrong with the others. A user's file replaces a bundled one of the same name.
    public static (IReadOnlyList<ThemeFile> Themes,IReadOnlyList<string> Problems) All()
    {
        var found=new SortedDictionary<string,ThemeFile>(StringComparer.OrdinalIgnoreCase);var problems=new List<string>();
        foreach(var folder in new[]{BundledFolder,UserFolder})
            foreach(var path in Files(folder))
                try{var theme=Load(path);found[theme.Id]=theme;}
                catch(Exception error)when(error is FormatException or IOException or UnauthorizedAccessException){problems.Add(Path.GetFileName(path)+": "+error.Message);}
        return([..found.Values.OrderBy(t=>t.Name,StringComparer.CurrentCultureIgnoreCase)],problems);
    }
    private static IEnumerable<string> Files(string folder)
    {
        try{return Directory.Exists(folder)?Directory.EnumerateFiles(folder,"*.json").Order(StringComparer.Ordinal).Take(200).ToList():[];}
        catch(Exception error)when(error is IOException or UnauthorizedAccessException){return [];}
    }
    /// The theme a setting names ("file:nord"), or null when it is gone or cannot be read.
    public static ThemeFile? Find(string id)
    {
        if(!IsId(id))return null;
        foreach(var folder in new[]{UserFolder,BundledFolder})
            if(Path.Combine(folder,id[Prefix.Length..]+".json") is var path&&File.Exists(path))
                try{return Load(path);}catch(Exception error)when(error is FormatException or IOException or UnauthorizedAccessException){UI.GestureWindow.Log("theme "+id+": "+error.Message);return null;}
        return null;
    }
    public static bool IsId(string? id)=>id is not null&&id.StartsWith(Prefix,StringComparison.Ordinal)&&id.Length>Prefix.Length&&!id.AsSpan(Prefix.Length).ContainsAny('/','\\','\0');
    /// Checks a theme and copies it to the user's folder. A different theme of the same name there is kept.
    public static ThemeFile Add(string path)
    {
        var theme=Load(path);Directory.CreateDirectory(UserFolder);var target=Path.Combine(UserFolder,Path.GetFileName(path));
        if(Path.GetFullPath(path)==target)return theme;
        if(File.Exists(target)&&!File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(path)))target=Free(Path.GetFileNameWithoutExtension(path));
        File.Copy(path,target,true);return Load(target);
    }
    /// A new theme to edit, with every setting written out.
    public static string Create()
    {
        Directory.CreateDirectory(UserFolder);var path=Free("my-theme");File.WriteAllText(path,Starter);return path;
    }
    private static string Free(string name){for(var n=1;;n++)if(Path.Combine(UserFolder,(n==1?name:$"{name}-{n}")+".json") is var path&&!File.Exists(path))return path;}
    private static FileSystemWatcher? watcher;private static Timer? settle;
    /// Tells when a file in the user's folder changes, so a theme can be edited with Nashi open. Raised on a background thread.
    public static event Action? Changed;
    public static void Watch()
    {
        if(watcher is not null)return;
        try
        {
            Directory.CreateDirectory(UserFolder);settle=new(_=>Changed?.Invoke());
            watcher=new(UserFolder,"*.json");void Soon(object? sender,FileSystemEventArgs e)=>settle?.Change(150,Timeout.Infinite);   // editors save in several steps
            watcher.Changed+=Soon;watcher.Created+=Soon;watcher.Deleted+=Soon;watcher.Renamed+=Soon;watcher.EnableRaisingEvents=true;
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or ArgumentException){watcher=null;}
    }

    // ---- reading -----------------------------------------------------------------------------------
    public static ThemeFile Load(string path)
    {
        if(new FileInfo(path).Length>100_000)throw new FormatException("The file is too large for a theme.");
        return Parse(File.ReadAllText(path),Path.GetFileNameWithoutExtension(path));
    }
    /// Throws FormatException with a message for the theme's author.
    public static ThemeFile Parse(string json,string id)
    {
        try
        {
            using var document=JsonDocument.Parse(json,new JsonDocumentOptions{CommentHandling=JsonCommentHandling.Skip,AllowTrailingCommas=true});var root=document.RootElement;
            if(root.ValueKind!=JsonValueKind.Object)throw new FormatException("A theme is one { … } object.");
            var warnings=new List<string>();foreach(var key in root.EnumerateObject().Select(p=>p.Name).Where(k=>!Keys.Contains(k)))warnings.Add($"\"{key}\" is not a theme setting.");
            var light=Palette(root,"light",warnings);var dark=Palette(root,"dark",warnings);
            if(light is null&&dark is null)throw new FormatException("Add \"light\", \"dark\" or both, each with background, text and accent.");
            var shadow=Text(root,"shadow")??"none";if(shadow is not("none" or "soft" or "hard"))throw new FormatException("\"shadow\" is none, soft or hard.");
            return new(){Id=Prefix+id,Name=Text(root,"name") is {Length:>0} name?name:id,Author=Text(root,"author")??"",Light=light,Dark=dark,Corners=Number(root,"corners",0,40),Outline=Number(root,"border",0,5),Shadow=shadow,Opacity=Number(root,"opacity",.3,1)??1,Warnings=warnings};
        }
        catch(JsonException error){throw new FormatException($"Not valid JSON (line {error.LineNumber+1}).");}
    }
    private static string? Text(JsonElement at,string key)
    {
        if(!at.TryGetProperty(key,out var value))return null;
        if(value.ValueKind!=JsonValueKind.String)throw new FormatException($"\"{key}\" needs text in quotes.");
        var text=new string(value.GetString()!.Where(c=>!char.IsControl(c)).ToArray()).Trim();return text.Length>60?text[..60]:text;
    }
    private static double? Number(JsonElement at,string key,double least,double most)
    {
        if(!at.TryGetProperty(key,out var value))return null;
        return value.ValueKind==JsonValueKind.Number&&value.GetDouble() is var number&&number>=least&&number<=most?number:throw new FormatException(FormattableString.Invariant($"\"{key}\" is a number from {least} to {most}."));
    }
    private static IReadOnlyDictionary<string,Color>? Palette(JsonElement root,string look,List<string> warnings)
    {
        if(!root.TryGetProperty(look,out var at))return null;
        if(at.ValueKind!=JsonValueKind.Object)throw new FormatException($"\"{look}\" needs colors in {{ … }}.");
        var set=new Dictionary<string,Color>();
        foreach(var entry in at.EnumerateObject())
        {
            if(!Names.TryGetValue(entry.Name,out var brush)){warnings.Add($"{look}: \"{entry.Name}\" is not a theme color.");continue;}
            var text=entry.Value.ValueKind==JsonValueKind.String?entry.Value.GetString()!:"";
            if(!(text.Length is 4 or 7&&text[0]=='#'&&text.AsSpan(1).IndexOfAnyExcept(System.Buffers.SearchValues.Create("0123456789abcdefABCDEF"))<0))throw new FormatException($"{look}: \"{entry.Name}\" needs a color such as \"#89b4fa\".");
            set[brush]=Color.Parse(text);
        }
        foreach(var needed in new[]{"background","text","accent"})if(!set.ContainsKey(Names[needed]))throw new FormatException($"{look}: \"{needed}\" is missing.");
        Color paper=set["Paper"],ink=set["Ink"],accent=set["GoldStart"];
        void Default(string key,Color value)=>set.TryAdd(key,value);
        Default("GoldEnd",accent);Default("Surface",Mix(paper,ink,.05));Default("Inset",Mix(paper,ink,.09));Default("Line",Mix(paper,ink,.20));
        Default("Muted",Readable(Mix(paper,ink,.65),ink,set["Surface"]));Default("Sage",Mix(set["Surface"],accent,.18));Default("Sand",Mix(set["Surface"],set["GoldEnd"],.26));
        Default("GoldInk",DesktopPalette.Contrast(paper,accent)>=DesktopPalette.Contrast(ink,accent)?paper:ink);
        Default("GoldText",Readable(accent,ink,set["Surface"]));Default("WheelLine",Mix(set["Surface"],set["GoldText"],.45));
        set["GoldHover"]=Mix(accent,Avalonia.Media.Colors.White,.18);set["Scrim"]=Color.FromArgb(140,0,0,0);
        foreach(var (front,back,least) in new[]{("text","background",4.5),("text","surface",4.5),("text","inset",4.5),("text","hover",4.5),("text","highlight",4.5),("muted","surface",3.0),("accentText","accent",4.5),("accentText","accent2",4.5)})
            if(DesktopPalette.Contrast(set[Names[front]],set[Names[back]]) is var contrast&&contrast<least)warnings.Add(FormattableString.Invariant($"{look}: {front} on {back} is hard to read (contrast {contrast:0.0}, needs {least:0.0})."));
        return set;
    }
    private static Color Mix(Color a,Color b,double part){byte Of(byte x,byte y)=>(byte)Math.Round(x+(y-x)*part);return Color.FromRgb(Of(a.R,b.R),Of(a.G,b.G),Of(a.B,b.B));}
    // Moves a derived colour towards the text colour until it can be read.
    private static Color Readable(Color color,Color ink,Color back){for(var part=0d;part<1;part+=.05)if(Mix(color,ink,part) is var c&&DesktopPalette.Contrast(c,back)>=4.5)return c;return ink;}

    // ---- drawing -----------------------------------------------------------------------------------
    public Styles Theme()
    {
        var styles=DesktopPalette.Build(dark=>Opacity>=1?Colors(dark):Colors(dark).ToDictionary(c=>c.Key,c=>c.Key switch
        {
            "Paper"=>Seen(c.Value,Opacity),"Surface" or "Inset"=>Seen(c.Value,Opacity+(1-Opacity)*.4),_=>c.Value
        }));
        void Add(Func<Selector?,Selector> where,params (AvaloniaProperty Property,object Value)[] setters){var style=new Style(where);foreach(var (property,value) in setters)style.Setters.Add(new Setter(property,value));styles.Add(style);}
        if(Opacity<1)Add(x=>x.OfType<Window>(),(TopLevel.TransparencyLevelHintProperty,new WindowTransparencyLevelCollection([WindowTransparencyLevel.Transparent])));
        if(Corners is {} corners)
        {
            var small=new CornerRadius(Math.Min(corners,corners*.55+1));var pill=new CornerRadius(corners>=12?999:corners);
            Add(x=>x.OfType<Border>().Class("card"),(Border.CornerRadiusProperty,new CornerRadius(corners)));
            foreach(var name in new[]{"inset","tile","tile-frame"})Add(x=>x.OfType<Border>().Class(name),(Border.CornerRadiusProperty,small));
            foreach(var name in new[]{"pill","disc","gesture-switch","gesture-tab"})Add(x=>x.OfType<Border>().Class(name),(Border.CornerRadiusProperty,pill));
            Add(x=>x.OfType<Button>(),(Button.CornerRadiusProperty,small));foreach(var name in new[]{"chip","wheel"})Add(x=>x.OfType<Button>().Class(name),(Button.CornerRadiusProperty,pill));
            Add(x=>x.OfType<TextBox>(),(TextBox.CornerRadiusProperty,small));Add(x=>x.OfType<ComboBox>(),(ComboBox.CornerRadiusProperty,small));Add(x=>x.OfType<NumericUpDown>(),(NumericUpDown.CornerRadiusProperty,small));
        }
        if(Outline is {} width)
        {
            var edge=new Thickness(width);foreach(var name in new[]{"card","tile","gesture-switch"})Add(x=>x.OfType<Border>().Class(name),(Border.BorderThicknessProperty,edge));
            Add(x=>x.OfType<Button>(),(Button.BorderThicknessProperty,edge));Add(x=>x.OfType<Button>().Class("quiet"),(Button.BorderThicknessProperty,new Thickness(0)));
        }
        if(Shadow!="none")
            Add(x=>x.OfType<Border>().Class("card"),(Border.BoxShadowProperty,BoxShadows.Parse(Shadow=="hard"?"6 6 0 0 "+Colors(Only!=ThemeVariant.Light)["Line"]:"0 8 30 0 #30000000")));
        return styles;
    }
    private static Color Seen(Color c,double opacity)=>Color.FromArgb((byte)Math.Round(255*opacity),c.R,c.G,c.B);

    internal const string Starter="""
        {
          // Save this file and Nashi changes at once. The guide explains every setting:
          // https://github.com/Erdemina/nashi-linux/blob/linux/linux/themes/README.md
          "name": "My theme",
          "author": "",

          "dark": {
            "background": "#1b1a23",
            "text": "#eceaf5",
            "accent": "#b79cf5",
            "accent2": "#f2a7d8"
          },
          "light": {
            "background": "#f7f5fc",
            "text": "#2b2738",
            "accent": "#a98bf0",
            "accent2": "#ee97cd"
          },

          "corners": 18,
          "border": 1,
          "shadow": "none",
          "opacity": 1
        }

        """;
}
