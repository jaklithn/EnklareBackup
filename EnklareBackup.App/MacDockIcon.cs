using System.Runtime.InteropServices;

namespace EnklareBackup.App;

// Sets the Dock icon at runtime. Needed when the app runs outside an .app bundle (e.g. debugging),
// because macOS otherwise only reads the icon from the bundle.
public static class MacDockIcon
{
    private const string ObjC = "/usr/lib/libobjc.dylib";

    [DllImport(ObjC, EntryPoint = "objc_getClass")]
    private static extern IntPtr GetClass(string name);

    [DllImport(ObjC, EntryPoint = "sel_registerName")]
    private static extern IntPtr Selector(string name);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr arg);

    public static void TrySet(string pngPath)
    {
        if (!OperatingSystem.IsMacOS() || !File.Exists(pngPath) || AppContext.BaseDirectory.Contains(".app/Contents"))
        {
            return;
        }

        try
        {
            var path = Marshal.StringToCoTaskMemUTF8(pngPath);
            try
            {
                var nsString = Send(Send(GetClass("NSString"), Selector("alloc")), Selector("initWithUTF8String:"), path);
                var image = Send(Send(GetClass("NSImage"), Selector("alloc")), Selector("initWithContentsOfFile:"), nsString);
                if (image != IntPtr.Zero)
                {
                    var app = Send(GetClass("NSApplication"), Selector("sharedApplication"));
                    Send(app, Selector("setApplicationIconImage:"), image);
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(path);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
        }
    }
}
