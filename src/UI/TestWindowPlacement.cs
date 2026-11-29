using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
#if !TEST_MONITOR
using System.Windows;
using System.Windows.Interop;
#endif

namespace WhaleChat
{
    // Shared by the application and the isolated desktop harness. Normal launches are untouched.
    public static class TestWindowPlacement
    {
        [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public Rect Bounds, Work; public uint Flags; }
        delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr data);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll", SetLastError=true)] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
        static MonitorInfo Info(IntPtr monitor)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(monitor, ref info)) throw new InvalidOperationException("Cannot read the test monitor.");
            return info;
        }
        static IntPtr PreferredMonitor()
        {
            var previous = SetThreadDpiAwarenessContext(new IntPtr(-4));
            try {
                var screens = new List<IntPtr>();
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data) { screens.Add(monitor); return true; }, IntPtr.Zero);
                foreach (var monitor in screens) { var screen=Info(monitor); if ((screen.Flags&1)==0 && screen.Bounds.Right-screen.Bounds.Left==1920 && screen.Bounds.Bottom-screen.Bounds.Top==1080) return monitor; }
                foreach (var monitor in screens) if ((Info(monitor).Flags&1)==0) return monitor;
                if (screens.Count==0) throw new InvalidOperationException("No test monitor is available.");
                return screens[0];
            } finally { SetThreadDpiAwarenessContext(previous); }
        }
        public static Rect WorkArea()
        {
            var previous = SetThreadDpiAwarenessContext(new IntPtr(-4));
            try {
                return Info(PreferredMonitor()).Work;
            } finally { SetThreadDpiAwarenessContext(previous); }
        }
        public static Rect WorkAreaForWindow(IntPtr window)
        {
            var previous=SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(window));
            try { return Info(PreferredMonitor()).Work; }
            finally { SetThreadDpiAwarenessContext(previous); }
        }
        public static Rect PhysicalBounds(IntPtr window)
        {
            var previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
            try { Rect bounds; if(!GetWindowRect(window,out bounds))throw new InvalidOperationException("Cannot measure the test window."); return bounds; }
            finally { SetThreadDpiAwarenessContext(previous); }
        }
        public static void Verify(IntPtr window)
        {
            var area=WorkArea();var bounds=PhysicalBounds(window);
            if(bounds.Left<area.Left || bounds.Top<area.Top || bounds.Right>area.Right || bounds.Bottom>area.Bottom)
                throw new InvalidOperationException("Test window escaped its physical monitor: "+bounds.Left+","+bounds.Top+","+bounds.Right+","+bounds.Bottom);
        }
        // Monitor geometry and placement dimensions use the target HWND's own
        // coordinate space. PhysicalBounds is deliberately a separate context.
        public static void Place(IntPtr window, int width, int height)
        {
            var previous = SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(window));
            try {
                var area = WorkAreaForWindow(window);
                int workWidth=area.Right-area.Left, workHeight=area.Bottom-area.Top;
                int w=Math.Min(width,workWidth-40), h=Math.Min(height,workHeight-40);
                if(!SetWindowPos(window,IntPtr.Zero,area.Left+Math.Max(20,(workWidth-w)/2),area.Top+Math.Max(20,(workHeight-h)/2),w,h,0x14))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Cannot place test window "+window);
            } finally { SetThreadDpiAwarenessContext(previous); }
            Verify(window);
        }
 #if !TEST_MONITOR
        static double PrimaryScale()
        {
            int physicalWidth=0;
            var previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
            try { EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr monitor,IntPtr dc,IntPtr rect,IntPtr data){var info=Info(monitor);if((info.Flags&1)!=0)physicalWidth=info.Bounds.Right-info.Bounds.Left;return true;},IntPtr.Zero); }
            finally { SetThreadDpiAwarenessContext(previous); }
            return physicalWidth>0 && SystemParameters.PrimaryScreenWidth>0 ? physicalWidth/SystemParameters.PrimaryScreenWidth : 1;
        }
        static void PlaceCurrent(Window window)
        {
            if(window.Left < -5000 || window.Top < -5000)return;
            var handle=new WindowInteropHelper(window).Handle;
            var previous=SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(handle));
            try { Rect bounds;if(GetWindowRect(handle,out bounds))Place(handle,bounds.Right-bounds.Left,bounds.Bottom-bounds.Top); }
            finally { SetThreadDpiAwarenessContext(previous); }
        }
        internal static void Attach(Window window, Window owner = null)
        {
            if (String.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WHALECHAT_TEST_ROOT"))) return;
            window.ShowActivated = false;
            // An explicitly invisible fixture and its children must share the same
            // DPI context. Moving only its child to a visible monitor scales the
            // requested logical width and breaks compact-layout contracts.
            if (owner != null && (owner.Left < -5000 || owner.Top < -5000)) {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = owner.Left; window.Top = owner.Top;
                return;
            }
            // WPF expects DIPs before HWND creation, not physical screen pixels.
            var area = WorkArea();var scale=PrimaryScale();
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = (area.Left+80)/scale; window.Top = (area.Top+40)/scale;
            window.SourceInitialized += delegate { PlaceCurrent(window); };
            window.Loaded += delegate { PlaceCurrent(window); };
        }
 #endif
    }
}
