using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace ScreenMagnifier
{
    public static class HotKeyManager
    {
        // Модификаторы
        public const int MOD_ALT = 0x0001;
        public const int MOD_CONTROL = 0x0002;
        public const int MOD_SHIFT = 0x0004;
        public const int MOD_WIN = 0x0008;

        // Идентификатор для нашей горячей клавиши
        private const int HOTKEY_ID = 9000;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public static bool RegisterHotKey(IntPtr handle, int modifiers, int keyCode)
        {
            return RegisterHotKey(handle, HOTKEY_ID, modifiers, keyCode);
        }

        public static bool UnregisterHotKey(IntPtr handle)
        {
            return UnregisterHotKey(handle, HOTKEY_ID);
        }
    }
}