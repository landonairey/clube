using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Where a resized window goes on its monitor (GL973). Either way its horizontal centre stays where it was (GL992), moved
    /// only as far as it takes to stay on the monitor.
    /// </summary>
    public enum WindowPlacement
    {
        /// <summary>Its top meets the top of the monitor's work area.</summary>
        SnapToTop,

        /// <summary>Its top stays where it is, moved only as far as it takes to stay on the monitor.</summary>
        KeepPosition,
    }

    /// <summary>
    /// The game's own window on Windows (GL462, GL972, GL973): takes the border and title bar off or puts them back, and sizes
    /// the window so its drawing area (the client area) is exactly the asked size, fitted to the work area of the monitor it is
    /// on. The window's outer size counts the frame and title bar, whose thickness depends on the monitor's DPI, so the outer
    /// size is worked out from the client size for the window's style and DPI. Elsewhere (other platforms, the Editor) it does
    /// nothing and <see cref="IsAvailable"/> is false.
    /// </summary>
    public static class WindowFrame
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        public static bool IsAvailable => Handle != IntPtr.Zero;

        /// <summary>Sets the frame and the client size; returns the client size actually asked of Windows (after fitting).</summary>
        public static Vector2Int Apply(bool borderless, int width, int height, WindowPlacement placement)
        {
            IntPtr window = Handle;
            if (window == IntPtr.Zero)
            {
                return new Vector2Int(width, height);
            }
            // Where the window shows now (without the invisible part of the resize border Windows 10 and 11 add).
            GetWindowRect(window, out Rect32 before);
            Rect32 shownBefore = VisibleBounds(window, before);

            int style = GetWindowLong(window, StyleIndex);
            style = borderless ? style & ~Frame : style | Frame;
            SetWindowLong(window, StyleIndex, style);
            int exStyle = GetWindowLong(window, ExStyleIndex);
            uint dpi = DpiOf(window);

            // First pass: the new frame at the asked size, so the invisible border of the new style can be measured.
            Rect32 outer = OuterFor(width, height, style, exStyle, dpi);
            SetWindowPos(window, IntPtr.Zero, shownBefore.Left, shownBefore.Top, outer.Width, outer.Height, FrameChanged | NoZOrder | NoActivate | ShowWindow);
            GetWindowRect(window, out Rect32 now);
            Rect32 shown = VisibleBounds(window, now);
            int insetLeft = shown.Left - now.Left;
            int insetTop = shown.Top - now.Top;
            int insetRight = now.Right - shown.Right;
            int insetBottom = now.Bottom - shown.Bottom;

            var monitorInfo = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            GetMonitorInfo(MonitorFromWindow(window, NearestMonitor), ref monitorInfo);
            Rect32 work = monitorInfo.Work;

            // Fit the shown window into the monitor's work area, taking the excess off the client size.
            int clientWidth = width;
            int clientHeight = height;
            int overWidth = outer.Width - insetLeft - insetRight - work.Width;
            int overHeight = outer.Height - insetTop - insetBottom - work.Height;
            if (overWidth > 0 || overHeight > 0)
            {
                clientWidth -= Mathf.Max(0, overWidth);
                clientHeight -= Mathf.Max(0, overHeight);
                outer = OuterFor(clientWidth, clientHeight, style, exStyle, dpi);
            }
            int shownWidth = outer.Width - insetLeft - insetRight;
            int shownHeight = outer.Height - insetTop - insetBottom;
            // GL992: the window's horizontal centre stays where it was (GL973 kept the left edge), as far as the work area allows.
            int centre = shownBefore.Left + shownBefore.Width / 2;
            int left = Mathf.Clamp(centre - shownWidth / 2, work.Left, Mathf.Max(work.Left, work.Right - shownWidth));
            int top = placement == WindowPlacement.SnapToTop
                ? work.Top
                : Mathf.Clamp(shownBefore.Top, work.Top, Mathf.Max(work.Top, work.Bottom - shownHeight));
            SetWindowPos(window, IntPtr.Zero, left - insetLeft, top - insetTop, outer.Width, outer.Height, FrameChanged | NoZOrder | NoActivate | ShowWindow);
            return new Vector2Int(clientWidth, clientHeight);
        }

        /// <summary>The window's client size now, as Windows has it.</summary>
        public static Vector2Int ClientSize
        {
            get
            {
                IntPtr window = Handle;
                if (window == IntPtr.Zero || !GetClientRect(window, out Rect32 client))
                {
                    return new Vector2Int(Screen.width, Screen.height);
                }
                return new Vector2Int(client.Width, client.Height);
            }
        }

        private const int StyleIndex = -16;
        private const int ExStyleIndex = -20;
        private const int Caption = 0x00C00000;
        private const int ThickFrame = 0x00040000;
        private const int SystemMenu = 0x00080000;
        private const int MinimizeBox = 0x00020000;
        private const int MaximizeBox = 0x00010000;
        private const int Frame = Caption | ThickFrame | SystemMenu | MinimizeBox | MaximizeBox;
        private const uint FrameChanged = 0x0020;
        private const uint NoZOrder = 0x0004;
        private const uint NoActivate = 0x0010;
        private const uint ShowWindow = 0x0040;
        private const uint NearestMonitor = 2;
        private const int ExtendedFrameBounds = 9;

        private static IntPtr handle;

        // The player's window: the top-level "UnityWndClass" window of this process (works while the game is unfocused,
        // where GetActiveWindow gives nothing).
        private static IntPtr Handle
        {
            get
            {
                if (handle != IntPtr.Zero && IsWindow(handle))
                {
                    return handle;
                }
                handle = IntPtr.Zero;
                uint process = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
                IntPtr found = IntPtr.Zero;
                while ((found = FindWindowEx(IntPtr.Zero, found, "UnityWndClass", null)) != IntPtr.Zero)
                {
                    GetWindowThreadProcessId(found, out uint owner);
                    if (owner == process)
                    {
                        handle = found;
                        break;
                    }
                }
                if (handle == IntPtr.Zero)
                {
                    handle = GetActiveWindow();
                }
                return handle;
            }
        }

        private static Rect32 OuterFor(int clientWidth, int clientHeight, int style, int exStyle, uint dpi)
        {
            var rect = new Rect32 { Left = 0, Top = 0, Right = clientWidth, Bottom = clientHeight };
            try
            {
                AdjustWindowRectExForDpi(ref rect, style, false, exStyle, dpi);
            }
            catch (EntryPointNotFoundException)
            {
                AdjustWindowRectEx(ref rect, style, false, exStyle);
            }
            return rect;
        }

        private static uint DpiOf(IntPtr window)
        {
            try
            {
                uint dpi = GetDpiForWindow(window);
                return dpi > 0 ? dpi : 96;
            }
            catch (EntryPointNotFoundException)
            {
                return 96;
            }
        }

        private static Rect32 VisibleBounds(IntPtr window, Rect32 fallback)
        {
            try
            {
                if (DwmGetWindowAttribute(window, ExtendedFrameBounds, out Rect32 bounds, Marshal.SizeOf<Rect32>()) == 0)
                {
                    return bounds;
                }
            }
            catch (DllNotFoundException)
            {
            }
            return fallback;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect32
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public Rect32 Monitor;
            public Rect32 Work;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr window, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr window, int index, int value);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out Rect32 rect);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr window, out Rect32 rect);

        [DllImport("user32.dll")]
        private static extern bool AdjustWindowRectEx(ref Rect32 rect, int style, bool menu, int exStyle);

        [DllImport("user32.dll")]
        private static extern bool AdjustWindowRectExForDpi(ref Rect32 rect, int style, bool menu, int exStyle, uint dpi);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect32 value, int size);
#else
        public static bool IsAvailable => false;

        public static Vector2Int Apply(bool borderless, int width, int height, WindowPlacement placement)
        {
            return new Vector2Int(width, height);
        }

        public static Vector2Int ClientSize => new Vector2Int(Screen.width, Screen.height);
#endif
    }
}
