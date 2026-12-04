using System.Runtime.InteropServices;
using static GrandBazaarSync.Localization;

namespace GrandBazaarSync;

internal static class ExplorerCopy
{
    private static readonly Guid FileOperationClass = new("3AD05575-8857-4850-9277-11B85BDB8E09");
    private static readonly Guid ShellItemId = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");
    private const uint NoProgressDialog = 0x0004;
    private const uint NoErrorDialog = 0x0400;
    private const uint FailOnFirstError = 0x00100000;

    internal static void Copy(string localDirectory, object destinationFolder)
    {
        dynamic folder = destinationFolder;
        object item = folder.Self;
        ThrowIfFailed(SHGetIDListFromObject(item, out var pidl));
        IShellItem destination;
        try { ThrowIfFailed(SHCreateItemFromIDList(pidl, ShellItemId, out destination)); }
        finally { Marshal.FreeCoTaskMem(pidl); }

        var type = Type.GetTypeFromCLSID(FileOperationClass, throwOnError: true)!;
        var operation = (IFileOperation)Activator.CreateInstance(type)!;
        operation.SetOperationFlags(NoProgressDialog | NoErrorDialog | FailOnFirstError);
        foreach (string file in Directory.EnumerateFiles(localDirectory))
        {
            ThrowIfFailed(SHCreateItemFromParsingName(file, IntPtr.Zero, ShellItemId, out var source));
            operation.CopyItem(source, destination, null, IntPtr.Zero);
        }
        operation.PerformOperations();
        operation.GetAnyOperationsAborted(out var aborted);
        if (aborted) throw new IOException(T("ExplorerCancelled"));
    }

    private static void ThrowIfFailed(int hr) => Marshal.ThrowExceptionForHR(hr);

    [DllImport("shell32.dll")]
    private static extern int SHGetIDListFromObject([MarshalAs(UnmanagedType.IUnknown)] object item, out IntPtr pidl);

    [DllImport("shell32.dll")]
    private static extern int SHCreateItemFromIDList(IntPtr pidl, in Guid riid, out IShellItem item);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string name, IntPtr bindContext, in Guid riid, out IShellItem item);

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem { }

    [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperation
    {
        // Keep the native IFileOperation vtable order, including methods unused by the tool.
        void Advise(IntPtr sink, out uint cookie);
        void Unadvise(uint cookie);
        void SetOperationFlags(uint flags);
        void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);
        void SetProgressDialog(IntPtr dialog);
        void SetProperties(IntPtr properties);
        void SetOwnerWindow(IntPtr owner);
        void ApplyPropertiesToItem(IntPtr item);
        void ApplyPropertiesToItems(IntPtr items);
        void RenameItem(IntPtr item, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr sink);
        void RenameItems(IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] string name);
        void MoveItem(IntPtr item, IntPtr destination, [MarshalAs(UnmanagedType.LPWStr)] string? name, IntPtr sink);
        void MoveItems(IntPtr items, IntPtr destination);
        void CopyItem(IShellItem item, IShellItem destination,
            [MarshalAs(UnmanagedType.LPWStr)] string? name, IntPtr sink);
        void CopyItems(IntPtr items, IntPtr destination);
        void DeleteItem(IntPtr item, IntPtr sink);
        void DeleteItems(IntPtr items);
        void NewItem(IntPtr destination, uint attributes, [MarshalAs(UnmanagedType.LPWStr)] string name,
            [MarshalAs(UnmanagedType.LPWStr)] string? template, IntPtr sink);
        void PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
    }
}
