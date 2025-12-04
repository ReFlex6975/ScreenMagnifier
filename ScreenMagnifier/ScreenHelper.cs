using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;

namespace ScreenMagnifier
{
    public static class ScreenHelper
    {
        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip,
            MonitorEnumProc lpfnEnum, IntPtr dwData);

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor,
            ref RECT lprcMonitor, IntPtr dwData);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        // Получаем все мониторы
        public static List<Rectangle> GetAllScreens()
        {
            var screens = new List<Rectangle>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
                (IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData) =>
                {
                    var mi = new MONITORINFO();
                    mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                    GetMonitorInfo(hMonitor, ref mi);

                    screens.Add(new Rectangle(
                        mi.rcMonitor.left,
                        mi.rcMonitor.top,
                        mi.rcMonitor.right - mi.rcMonitor.left,
                        mi.rcMonitor.bottom - mi.rcMonitor.top));
                    return true;
                }, IntPtr.Zero);

            return screens;
        }

        // Находим монитор, на котором находится точка (System.Drawing.Point)
        public static Rectangle GetScreenFromPoint(System.Drawing.Point point)
        {
            var screens = GetAllScreens();
            foreach (var screen in screens)
            {
                if (screen.Contains(point))
                    return screen;
            }
            return screens.FirstOrDefault();
        }

        // Альтернативная версия для System.Windows.Point
        public static Rectangle GetScreenFromPoint(System.Windows.Point point)
        {
            return GetScreenFromPoint(new System.Drawing.Point((int)point.X, (int)point.Y));
        }

        // Находим монитор, на котором находится окно
        public static Rectangle GetScreenFromWindow(Window window)
        {
            var centerPoint = new System.Drawing.Point(
                (int)(window.Left + window.Width / 2),
                (int)(window.Top + window.Height / 2));
            return GetScreenFromPoint(centerPoint);
        }

        // Получаем главный монитор
        public static Rectangle GetPrimaryScreen()
        {
            var screens = GetAllScreens();
            var primaryScreen = System.Windows.Forms.Screen.PrimaryScreen.Bounds;

            foreach (var screen in screens)
            {
                if (screen.X == primaryScreen.X && screen.Y == primaryScreen.Y)
                    return screen;
            }

            return screens.FirstOrDefault();
        }

        public static System.Drawing.Rectangle GetVirtualScreen()
        {
            var screens = GetAllScreens();

            if (screens.Count == 0)
                return System.Drawing.Rectangle.Empty;

            int minX = int.MaxValue, minY = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue;

            foreach (var screen in screens)
            {
                minX = Math.Min(minX, screen.Left);
                minY = Math.Min(minY, screen.Top);
                maxX = Math.Max(maxX, screen.Right);
                maxY = Math.Max(maxY, screen.Bottom);
            }

            return new System.Drawing.Rectangle(minX, minY, maxX - minX, maxY - minY);
        }

        public static Rectangle GetScreenFromWindowPosition(double left, double top, double width, double height)
        {
            // Центр окна
            System.Drawing.Point center = new System.Drawing.Point(
                (int)(left + width / 2),
                (int)(top + height / 2));

            return GetScreenFromPoint(center);
        }
    }
}