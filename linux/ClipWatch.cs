// 클립보드가 바뀐 것 알기 (PassOver 리눅스 판과 같은 코드)
using System;
using System.Runtime.InteropServices;
using System.Threading;
using NowKit;

namespace DNCNow;

/// <summary>클립보드의 주인이 바뀌면 알림 (XFixes). 되풀이해 묻지 않음. Wayland 에서는 데스크톱이 XWayland 에 넘겨줄 때만 (GNOME 은 이 창이 앞에 있을 때)</summary>
sealed unsafe class ClipWatch : IDisposable
{
    [DllImport("libX11.so.6")] static extern IntPtr XOpenDisplay(IntPtr n); [DllImport("libX11.so.6")] static extern IntPtr XDefaultRootWindow(IntPtr d); [DllImport("libX11.so.6")] static extern IntPtr XInternAtom(IntPtr d, [MarshalAs(UnmanagedType.LPUTF8Str)] string n, bool only);
    [DllImport("libX11.so.6")] static extern int XNextEvent(IntPtr d, byte* e); [DllImport("libX11.so.6")] static extern int XPending(IntPtr d); [DllImport("libX11.so.6")] static extern int XConnectionNumber(IntPtr d); [DllImport("libX11.so.6")] static extern int XCloseDisplay(IntPtr d);
    [DllImport("libXfixes.so.3")] static extern bool XFixesQueryExtension(IntPtr d, out int ev, out int err); [DllImport("libXfixes.so.3")] static extern void XFixesSelectSelectionInput(IntPtr d, IntPtr w, IntPtr sel, ulong mask);
    [StructLayout(LayoutKind.Sequential)] struct PollFd { public int Fd; public short Events, Got; } [DllImport("libc", EntryPoint = "poll")] static extern int Poll(PollFd* f, ulong n, int ms);
    volatile bool _stop; public bool Works { get; private set; }
    public ClipWatch(Action changed)
    {
        var go = new ManualResetEventSlim(); new Thread(() =>
        {
            IntPtr d = IntPtr.Zero;
            try
            {
                d = XOpenDisplay(IntPtr.Zero); if (d == IntPtr.Zero || !XFixesQueryExtension(d, out int ev, out _)) { go.Set(); return; }
                XFixesSelectSelectionInput(d, XDefaultRootWindow(d), XInternAtom(d, "CLIPBOARD", false), 1); XPending(d); Works = true; go.Set(); byte* e = stackalloc byte[256];
                while (!_stop) { while (XPending(d) > 0) { XNextEvent(d, e); if (*(int*)e == ev) changed(); } var p = new PollFd { Fd = XConnectionNumber(d), Events = 1 }; Poll(&p, 1, 60_000); }
            }
            catch (DllNotFoundException) { go.Set(); } catch (Exception x) { Kit.Log("클립보드 살피기: " + x.Message); go.Set(); }
            finally { if (d != IntPtr.Zero) XCloseDisplay(d); }
        }) { IsBackground = true, Name = "clipboard" }.Start(); go.Wait(2000);
    }
    public void Dispose() => _stop = true;
}
