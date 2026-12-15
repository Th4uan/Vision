using System.Runtime.InteropServices;

using Vision.Desktop.Core.Platform;

namespace Vision.Desktop.Linux.Services;

public sealed partial class X11GlobalHotkey : IGlobalHotkey
{
    public const string Shortcut = "Ctrl+Alt+Shift+T";

    private const string LibX11 = "libX11.so.6";
    private const int KeyPress = 2;
    private const int GrabModeAsync = 1;
    private const uint ShiftMask = 1 << 0;
    private const uint LockMask = 1 << 1;
    private const uint ControlMask = 1 << 2;
    private const uint Mod1Mask = 1 << 3;
    private const uint Mod2Mask = 1 << 4;
    private const ulong KeysymT = 0x74;

    private static readonly uint[] IgnoredModifiers = [0, LockMask, Mod2Mask, LockMask | Mod2Mask];
    private static readonly XErrorHandler IgnoreErrors = (_, _) => 0;

    private readonly CancellationTokenSource _stop = new();
    private Thread? _thread;
    private volatile bool _failed;

    public string Text => Shortcut;

    public event Action? Pressed;

    public bool TrySetEnabled(bool enabled)
    {
        if (!enabled)
        {
            Stop();
            return true;
        }

        if (_thread is not null) return !_failed;
        if (Environment.GetEnvironmentVariable("DISPLAY") is null) return false;

        _failed = false;
        var ready = new ManualResetEventSlim();
        _thread = new Thread(() => Run(ready)) { IsBackground = true, Name = "X11 hotkey" };
        _thread.Start();
        ready.Wait(TimeSpan.FromSeconds(2));
        return !_failed;
    }

    private void Run(ManualResetEventSlim ready)
    {
        nint display = 0;
        try
        {
            display = XOpenDisplay(0);
            if (display == 0)
            {
                _failed = true;
                return;
            }

            XSetErrorHandler(IgnoreErrors);
            var root = XDefaultRootWindow(display);
            int keycode = XKeysymToKeycode(display, KeysymT);
            uint modifiers = ControlMask | Mod1Mask | ShiftMask;
            foreach (var extra in IgnoredModifiers)
                XGrabKey(display, keycode, modifiers | extra, root, 0, GrabModeAsync, GrabModeAsync);
            XSync(display, 0);
            ready.Set();

            var buffer = new byte[192];
            while (!_stop.IsCancellationRequested)
            {
                if (XPending(display) == 0)
                {
                    Thread.Sleep(30);
                    continue;
                }

                XNextEvent(display, buffer);
                if (BitConverter.ToInt32(buffer, 0) == KeyPress)
                    Pressed?.Invoke();
            }

            foreach (var extra in IgnoredModifiers)
                XUngrabKey(display, keycode, modifiers | extra, root);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            _failed = true;
        }
        finally
        {
            ready.Set();
            if (display != 0)
                XCloseDisplay(display);
        }
    }

    private void Stop()
    {
        if (_thread is null) return;
        _stop.Cancel();
        _thread.Join(TimeSpan.FromSeconds(1));
        _thread = null;
    }

    public void Dispose()
    {
        Stop();
        _stop.Dispose();
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int XErrorHandler(nint display, nint error);

    [DllImport(LibX11)]
    private static extern nint XOpenDisplay(nint name);

    [DllImport(LibX11)]
    private static extern int XCloseDisplay(nint display);

    [DllImport(LibX11)]
    private static extern nint XDefaultRootWindow(nint display);

    [DllImport(LibX11)]
    private static extern int XKeysymToKeycode(nint display, ulong keysym);

    [DllImport(LibX11)]
    private static extern int XGrabKey(nint display, int keycode, uint modifiers, nint window, int ownerEvents, int pointerMode, int keyboardMode);

    [DllImport(LibX11)]
    private static extern int XUngrabKey(nint display, int keycode, uint modifiers, nint window);

    [DllImport(LibX11)]
    private static extern int XPending(nint display);

    [DllImport(LibX11)]
    private static extern int XNextEvent(nint display, byte[] eventBuffer);

    [DllImport(LibX11)]
    private static extern int XSync(nint display, int discard);

    [DllImport(LibX11)]
    private static extern nint XSetErrorHandler(XErrorHandler handler);
}
