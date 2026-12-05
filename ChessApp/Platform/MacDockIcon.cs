using System.IO;
using System.Runtime.InteropServices;
using Avalonia.Platform;

namespace ChessApp.Platform;

internal static class MacDockIcon
{
    private const string ObjectiveC = "/usr/lib/libobjc.A.dylib";

    public static void Apply()
    {
        var applicationClass = GetClass("NSApplication");
        if (applicationClass == 0)
            return;

        using var asset = AssetLoader.Open(new System.Uri("avares://ChessApp/assets/app/pawn.png"));
        using var buffer = new MemoryStream();
        asset.CopyTo(buffer);
        var bytes = buffer.ToArray();
        var data = CreateData(GetClass("NSData"), Selector("dataWithBytes:length:"), bytes, (nuint)bytes.Length);
        var image = SendObject(Send(GetClass("NSImage"), Selector("alloc")), Selector("initWithData:"), data);
        if (image == 0)
            return;

        try
        {
            var application = Send(applicationClass, Selector("sharedApplication"));
            SendVoidWithObject(application, Selector("setApplicationIconImage:"), image);
        }
        finally
        {
            Release(image, Selector("release"));
        }
    }

    [DllImport(ObjectiveC, EntryPoint = "objc_getClass")]
    private static extern nint GetClass(string name);

    [DllImport(ObjectiveC, EntryPoint = "sel_registerName")]
    private static extern nint Selector(string name);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern nint Send(nint receiver, nint selector);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern nint SendObject(nint receiver, nint selector, nint argument);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern nint CreateData(nint receiver, nint selector, byte[] bytes, nuint length);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern void SendVoidWithObject(nint receiver, nint selector, nint argument);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern void Release(nint receiver, nint selector);
}
