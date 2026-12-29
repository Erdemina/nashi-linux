using Tmds.DBus.Protocol;
namespace Nashi.Linux;

/// The files selected in Dolphin, for the gesture shortcut pressed without a drag. Wayland gives one
/// app no way to read another's selection, and Dolphin does not publish it as the primary selection,
/// but Dolphin exports its window actions on D-Bus. Nashi finds the active Dolphin window and runs its
/// own Copy action (the same as Ctrl+C there, without faking a key press), reads the files from the
/// clipboard and puts the clipboard back as it was.
public static class DolphinSelection
{
    private static DBusConnection? connection;
    private static async Task<DBusConnection?> ConnectionAsync()
    {
        if(connection is not null)return connection;
        if(Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS") is not {Length:>0} address)return null;
        var made=new DBusConnection(address);
        try{await made.ConnectAsync();return connection=made;}
        catch(Exception error)when(error is DBusExceptionBase or IOException or InvalidOperationException or System.Net.Sockets.SocketException){made.Dispose();return null;}
    }
    /// The Dolphin window with focus, or null.
    public static async Task<(string Service,string Path)?> ActiveWindowAsync()
    {
        try
        {
            if(await ConnectionAsync() is not {} bus)return null;
            foreach(var service in (await bus.ListServicesAsync()).Where(s=>s.StartsWith("org.kde.dolphin-",StringComparison.Ordinal)))
            {
                // Windows are /dolphin/Dolphin_1, _2, …; numbers of closed windows are not reused.
                for(var n=1;n<=16;n++)
                {
                    var path=$"/dolphin/Dolphin_{n}";
                    try
                    {
                        if(!await Call(bus,service,path,"org.kde.dolphin.MainWindow","isActiveWindow","",(ref MessageWriter w)=>{},m=>m.GetBodyReader().ReadBool()))continue;
                        return (service,path);
                    }
                    catch(DBusExceptionBase){}
                }
            }
        }
        catch(Exception error)when(error is DBusExceptionBase or IOException or InvalidOperationException){}
        return null;
    }
    /// Copy is enabled even with nothing selected (it then opens Dolphin's selection mode); Invert Selection is not.
    private static Task<bool> HasSelectionAsync((string Service,string Path) window)=>EnabledAsync(window,"invert_selection");
    private static async Task<bool> EnabledAsync((string Service,string Path) window,string action)
    {
        try{return await ConnectionAsync() is {} bus&&await Call(bus,window.Service,window.Path,"org.kde.KMainWindow","actionIsEnabled","s",(ref MessageWriter w)=>w.WriteString(action),m=>m.GetBodyReader().ReadBool());}
        catch(Exception error)when(error is DBusExceptionBase or IOException or InvalidOperationException){return false;}
    }

    // ---- the file under the pointer ---------------------------------------------------------------
    // Dolphin tells screen readers where each file is and lets them select it (AT-SPI, a D-Bus of its own).
    // Qt only answers there with QT_LINUX_ACCESSIBILITY_ALWAYS_ON=1, which Nashi asks Hyprland to give to apps
    // it starts: turning accessibility on for the whole session would slow browsers down.
    /// The file's name, and the view's description, which names its folder ("1 selected item in location file:///…").
    internal sealed record PointedFile(string Name,string View)
    {
        /// Split view: Copy takes the files of the side with focus, which may not be the side under the pointer.
        internal bool IsAmong(string[] paths)=>paths.Any(p=>Path.GetFileName(p)==Name&&(!View.Contains("file://",StringComparison.Ordinal)||
            Path.GetDirectoryName(p) is {} folder&&(EndsWith("file://"+folder)||EndsWith(new Uri(folder).AbsoluteUri))));
        private bool EndsWith(string folder)=>View.IndexOf(folder,StringComparison.Ordinal) is >=0 and var at&&(at+folder.Length==View.Length||View[at+folder.Length] is not '/'||at+folder.Length+1==View.Length);
    }
    private static DBusConnection? accessibility;private const string A11y="org.a11y.atspi.";
    /// Selects the file at this point of Dolphin's window, as a right click would: a file that is already part of
    /// the selection keeps it whole, and empty space changes nothing.
    private static async Task<PointedFile?> SelectAtAsync(Hyprland.PointedWindow window)
    {
        try{return await SelectAsync(window).WaitAsync(TimeSpan.FromMilliseconds(400));}
        catch(Exception error)when(error is DBusExceptionBase or IOException or InvalidOperationException or TimeoutException or System.Net.Sockets.SocketException){UI.GestureWindow.Log("file under the pointer: "+error.Message);return null;}
    }
    private static async Task<PointedFile?> SelectAsync(Hyprland.PointedWindow window)
    {
        if(accessibility is null)
        {
            if(await ConnectionAsync() is not {} session)return null;
            var made=new DBusConnection(await Call(session,"org.a11y.Bus","/org/a11y/bus","org.a11y.Bus","GetAddress","",(ref MessageWriter w)=>{},m=>m.GetBodyReader().ReadString()));
            try{await made.ConnectAsync();}catch{made.Dispose();throw;}
            accessibility=made;
        }
        var bus=accessibility;
        try
        {
            foreach(var name in (await bus.ListServicesAsync()).Where(n=>n.StartsWith(':')))
            {
                uint pid;
                try{pid=await Call(bus,"org.freedesktop.DBus","/org/freedesktop/DBus","org.freedesktop.DBus","GetConnectionUnixProcessID","s",(ref MessageWriter w)=>w.WriteString(name),m=>m.GetBodyReader().ReadUInt32());}
                catch(DBusErrorReplyException){continue;}   // gone since the list was made
                if(pid!=window.Pid)continue;
                var frames=await Call(bus,name,"/org/a11y/atspi/accessible/root",A11y+"Accessible","GetChildren","",(ref MessageWriter w)=>{},m=>
                {
                    var reader=m.GetBodyReader();var list=new List<string>();var end=reader.ReadArrayStart(DBusType.Struct);
                    while(reader.HasNext(end)){reader.AlignStruct();reader.ReadString();list.Add(reader.ReadObjectPathAsString());}
                    return list;
                });
                foreach(var frame in frames)
                {
                    // Two windows can show the same folder, so go by the active one (AT-SPI state 1), not by title.
                    if(frames.Count>1&&(await Call(bus,name,frame,A11y+"Accessible","GetState","",(ref MessageWriter w)=>{},m=>m.GetBodyReader().ReadArrayOfUInt32()) is not {Length:>0} state||(state[0]&2)==0))continue;
                    // The view, then the file in it. Dolphin's view expects a point counted from its own corner.
                    if(await At(name,frame,window.X,window.Y,1) is not {} view)return null;
                    var (left,top)=await Call(bus,name,view,A11y+"Component","GetExtents","u",(ref MessageWriter w)=>w.WriteUInt32(1),m=>{var reader=m.GetBodyReader();reader.AlignStruct();return(reader.ReadInt32(),reader.ReadInt32());});
                    if(await At(name,view,window.X-left,window.Y-top,0) is not {} file)return null;
                    var index=await Call(bus,name,file,A11y+"Accessible","GetIndexInParent","",(ref MessageWriter w)=>{},m=>m.GetBodyReader().ReadInt32());if(index<0)return null;
                    if(!await Select("IsChildSelected",index))
                    {
                        await Call(bus,name,view,A11y+"Selection","ClearSelection","",(ref MessageWriter w)=>{},m=>m.GetBodyReader().ReadBool());
                        UI.GestureWindow.Log($"file under the pointer: item {index}, selected {await Select("SelectChild",index)}");
                    }
                    return new(await Text(name,file,"Name"),await Text(name,view,"Description"));
                    Task<bool> Select(string member,int item)=>Call(bus,name,view,A11y+"Selection",member,"i",(ref MessageWriter w)=>w.WriteInt32(item),m=>m.GetBodyReader().ReadBool());
                }
                return null;
            }
        }
        catch(Exception error)when(error is DBusConnectionClosedException or IOException){accessibility=null;bus.Dispose();throw;}
        return null;
        async Task<string> Text(string name,string path,string property)=>await Call(bus,name,path,"org.freedesktop.DBus.Properties","Get","ss",(ref MessageWriter w)=>{w.WriteString(A11y+"Accessible");w.WriteString(property);},m=>m.GetBodyReader().ReadVariantValue().GetString());
        // coordinates: 0 = screen, 1 = window. Null when nothing is there.
        async Task<string?> At(string name,string path,int x,int y,uint coordinates)=>await Call(bus,name,path,A11y+"Component","GetAccessibleAtPoint","iiu",(ref MessageWriter w)=>{w.WriteInt32(x);w.WriteInt32(y);w.WriteUInt32(coordinates);},m=>
            {var reader=m.GetBodyReader();reader.AlignStruct();reader.ReadString();return reader.ReadObjectPathAsString();}) is var found&&!found.EndsWith("/null",StringComparison.Ordinal)?found:null;
    }
    /// Runs Copy in that Dolphin window.
    public static Task<bool> CopyAsync((string Service,string Path) window)=>RunAsync(window,"edit_copy");
    private static async Task<bool> RunAsync((string Service,string Path) window,string action)
    {
        try{return await ConnectionAsync() is {} bus&&await Call(bus,window.Service,window.Path,"org.kde.KMainWindow","activateAction","s",(ref MessageWriter w)=>w.WriteString(action),m=>m.GetBodyReader().ReadBool());}
        catch(Exception error)when(error is DBusExceptionBase or IOException or InvalidOperationException){return false;}
    }

    /// The file under the pointer or the selected files: Dolphin's selection borrowed through the clipboard, or files copied (Ctrl+C)
    /// in any app in the last two minutes. Empty when there are none.
    public static async Task<string[]> FilesAsync(WaylandDropTarget target,(string Service,string Path)? dolphin,Hyprland.PointedWindow? pointed=null)
    {
        if(!target.CanReadSelection)return [];
        var file=dolphin is not null&&pointed is not null?await SelectAtAsync(pointed):null;
        if(dolphin is {} window&&await HasSelectionAsync(window))
        {
            var saved=await target.SaveClipboardAsync();var before=DateTime.UtcNow;
            // Some sources (XWayland apps, Electron) may not answer in time; Klipper's copy of the text is the fallback.
            var klipperText=saved is {Count:0}?await KlipperAsync("getClipboardContents",null):null;
            UI.GestureWindow.Log($"dolphin {window.Path}: saved clipboard {(saved is null?"empty":string.Join(",",saved.Select(k=>k.Key+":"+k.Value.Length)))}");
            if(await CopyAsync(window)&&await target.WaitClipboardChangeAsync(before,1000))
            {
                var uris=await target.ClipboardUrisAsync();var wrong=false;
                if(file is not null&&await EnabledAsync(window,"focus_inactive_split_view")&&!file.IsAmong(Paths(uris)))
                {
                    before=DateTime.UtcNow;
                    uris=await RunAsync(window,"focus_inactive_split_view")&&await CopyAsync(window)&&await target.WaitClipboardChangeAsync(before,1000)?await target.ClipboardUrisAsync():[];
                    wrong=!file.IsAmong(Paths(uris));UI.GestureWindow.Log($"other side of the split view, found {!wrong}");
                }
                if(klipperText is not null)await KlipperAsync("setClipboardContents",klipperText);else target.RestoreClipboard(saved);
                UI.GestureWindow.Log($"copied {uris.Length} uri(s), clipboard put back");
                _=Task.Delay(700).ContinueWith(_=>UI.GestureWindow.Log("clipboard after: "+string.Join(",",target.ClipboardFormats().Formats)),TaskScheduler.Default);
                // Never a file other than the one pointed at.
                if(wrong)return [];
                if(Paths(uris) is {Length:>0} files)return files;
            }
        }
        if(DateTime.UtcNow-target.ClipboardChanged<TimeSpan.FromMinutes(2)&&Paths(await target.ClipboardUrisAsync()) is {Length:>0} copied)return copied;
        return [];
    }
    /// Klipper (Plasma's clipboard history): read or set the clipboard text. Null when it is not running.
    private static async Task<string?> KlipperAsync(string member,string? text)
    {
        try
        {
            if(await ConnectionAsync() is not {} bus)return null;
            if(text is null)return await Call(bus,"org.kde.klipper","/klipper","org.kde.klipper.klipper",member,"",(ref MessageWriter w)=>{},m=>m.GetBodyReader().ReadString());
            await Call(bus,"org.kde.klipper","/klipper","org.kde.klipper.klipper",member,"s",(ref MessageWriter w)=>w.WriteString(text),_=>true);return text;
        }
        catch(Exception error)when(error is DBusExceptionBase or IOException or InvalidOperationException){return null;}
    }
    private static string[] Paths(string[] uris)=>uris.Where(u=>u.StartsWith("file://",StringComparison.Ordinal)&&Uri.TryCreate(u,UriKind.Absolute,out _)).Select(u=>new Uri(u).LocalPath).Where(p=>File.Exists(p)||Directory.Exists(p)).ToArray();

    private delegate void Body(ref MessageWriter writer);
    private static Task<T> Call<T>(DBusConnection bus,string service,string path,string iface,string member,string signature,Body body,Func<Message,T> read)
    {
        var writer=bus.GetMessageWriter();
        writer.WriteMethodCallHeader(service,path,iface,member,signature.Length==0?null:signature,MessageFlags.None);body(ref writer);
        var message=writer.CreateMessage();writer.Dispose();
        return bus.CallMethodAsync(message,(Message m,object? _)=>read(m),null);
    }
}
