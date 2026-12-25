using System.Runtime.InteropServices;
using System.Text;

namespace WindowsBar.Native;

[ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellLinkW
{
    [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, nint data, uint flags);
    void GetIDList(out nint list);
    void SetIDList(nint list);
    void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n);
    void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
    void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n);
    void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
    void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n);
}

[ComImport, Guid("00000109-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPersistStream
{
    void GetClassID(out Guid id);
    [PreserveSig] int IsDirty();
    [PreserveSig] int Load(nint stream);
}

[ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellItem
{
    void BindToHandler(nint ctx, in Guid handler, in Guid iid, out nint p);
    void GetParent(out IShellItem parent);
    [PreserveSig] int GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string? name);
}

[ComImport, Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IObjectArray
{
    void GetCount(out int count);
    [PreserveSig] int GetAt(int i, in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object? o);
}

[ComImport, Guid("3C594F9F-9F30-47A1-979A-C9E83D3D0A06"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IApplicationDocumentLists
{
    [PreserveSig] int SetAppID([MarshalAs(UnmanagedType.LPWStr)] string id);
    [PreserveSig] int GetList(int kind, int max, in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object? list);
}

static class JumpListInterop
{
    [DllImport("shlwapi.dll")] public static extern nint SHCreateMemStream(byte[] data, int size);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string s, StringBuilder o, int n, nint r);

    public static object Create(string clsid) => Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(clsid))!)!;

    /// <summary>Названия бывают ссылками на ресурс: @chrome.dll,-123.</summary>
    public static string Resolve(string s)
    {
        if (!s.StartsWith('@')) return s;
        var o = new StringBuilder(512);
        return SHLoadIndirectString(s, o, o.Capacity, 0) == 0 ? o.ToString() : s;
    }
}
