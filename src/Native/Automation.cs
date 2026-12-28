using System.Runtime.InteropServices;

namespace WindowsBar.Native;

// UI Automation: так с окнами говорят экранные дикторы. Нужны только поиск ползунков и их значение, остальное - места в таблице методов.
[ComImport, Guid("FF48DBA4-60EF-4201-AA87-54103EEF594E")] class CUIAutomation;

[ComImport, Guid("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IUIAutomation
{
    void _3(); void _4(); void _5();
    [PreserveSig] int ElementFromHandle(nint window, out IUIAutomationElement? element);
    void _7(); void _8(); void _9(); void _10(); void _11(); void _12(); void _13(); void _14(); void _15();
    void _16(); void _17(); void _18(); void _19(); void _20(); void _21(); void _22();
    [PreserveSig] int CreatePropertyCondition(int property, [MarshalAs(UnmanagedType.Struct)] object value, [MarshalAs(UnmanagedType.IUnknown)] out object? condition);
    void _24(); void _25(); void _26(); void _27();
    [PreserveSig] int CreateOrCondition([MarshalAs(UnmanagedType.IUnknown)] object a, [MarshalAs(UnmanagedType.IUnknown)] object b, [MarshalAs(UnmanagedType.IUnknown)] out object? condition);
}

[ComImport, Guid("D22108AA-8AC5-49A5-837B-37BBB3D7591E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IUIAutomationElement
{
    void _3(); void _4(); void _5();
    [PreserveSig] int FindAll(int scope, [MarshalAs(UnmanagedType.IUnknown)] object condition, out IUIAutomationElementArray? found);
    void _7(); void _8(); void _9();
    [PreserveSig] int GetCurrentPropertyValue(int property, [MarshalAs(UnmanagedType.Struct)] out object? value);
    void _11(); void _12(); void _13(); void _14(); void _15();
    [PreserveSig] int GetCurrentPattern(int pattern, [MarshalAs(UnmanagedType.IUnknown)] out object? o);
}

[ComImport, Guid("14314595-B4BC-4055-95F2-58F2E42C9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IUIAutomationElementArray
{
    [PreserveSig] int Length(out int n);
    [PreserveSig] int GetElement(int i, out IUIAutomationElement? element);
}

[ComImport, Guid("59213F4F-7346-49E5-B120-80555987A148"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IRangeValue
{
    [PreserveSig] int SetValue(double v);
    [PreserveSig] int Value(out double v);
    [PreserveSig] int IsReadOnly(out int yes);
    [PreserveSig] int Maximum(out double v);
    [PreserveSig] int Minimum(out double v);
}

[ComImport, Guid("FB377FBE-8EA6-46D5-9C73-6499642D3059"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IInvoke
{
    [PreserveSig] int Invoke();
}
