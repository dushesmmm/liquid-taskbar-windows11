using System.Runtime.InteropServices;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WindowsBar.Native;

namespace WindowsBar.Graphics;

/// <summary>Окно, которое рисует композитор: общая часть бара и меню.</summary>
abstract class GlassWindow : Window
{
    readonly DesktopWindowTarget target;

    protected float Scale { get; }
    protected ContainerVisual Group { get; }
    protected Backdrop? Backdrop { get; }

    protected GlassWindow(uint exStyle, string title, Rect bounds, float scale, bool lens = true) : base(ExNoRedirect | ExTopmost | ExToolWindow | exStyle, title)
    {
        Scale = scale;
        var one = 1;
        Marshal.ThrowExceptionForHR(Win32.DwmSetWindowAttribute(Hwnd, 17 /* USE_HOSTBACKDROPBRUSH */, ref one, 4));
        var c = Gfx.Compositor;
        c.Interop<ICompositorDesktopInterop>().CreateDesktopWindowTarget(Hwnd, true, out var p);
        target = DesktopWindowTarget.FromAbi(p);
        Marshal.Release(p);
        Place(bounds);
        if (lens) Backdrop = Backdrop.TryCreate(Hwnd, bounds);

        var root = c.CreateContainerVisual();
        root.Scale = new(scale, scale, 1);
        Group = c.CreateContainerVisual();
        root.Children.InsertAtTop(Group);
        target.Root = root;
    }

    public override void Dispose()
    {
        Backdrop?.Dispose();
        target.Dispose();
        base.Dispose();
    }
}
