using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;

namespace ScreenMagnifier
{
    public partial class MainWindow : Window
    {
        private SelectionOverlay selectionOverlay;
        private MagnifierWindow magnifierWindow;
        private HwndSource hwndSource;

        // Константы для горячих клавиш
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 1;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public MainWindow()
        {
            InitializeComponent();

            // НЕ скрываем окно сразу - оно нужно для получения сообщений
            this.WindowState = WindowState.Normal;
            this.WindowStyle = WindowStyle.None;
            this.ShowInTaskbar = false;
            this.Width = 0;
            this.Height = 0;
            this.Opacity = 0;
            this.Top = -1000; // Убираем с экрана

            // Регистрируем горячие клавиши после инициализации
            this.Loaded += MainWindow_Loaded;
            this.Closing += MainWindow_Closing;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Регистрируем горячие клавиши
            RegisterHotKeys();

            // Показываем уведомление
            ShowStartupNotification();
        }

        private void ShowStartupNotification()
        {
            // Можно показать уведомление в трее
            try
            {
                if (App.Current is App app && app.notifyIcon != null)
                {
                    app.notifyIcon.ShowBalloonTip(3000,
                        "Screen Magnifier",
                        "Приложение запущено. Используйте Ctrl+Shift+M для вызова лупы.",
                        System.Windows.Forms.ToolTipIcon.Info);
                }
            }
            catch { /* Игнорируем ошибки уведомлений */ }
        }

        private void RegisterHotKeys()
        {
            try
            {
                // Получаем handle окна
                var helper = new WindowInteropHelper(this);
                IntPtr handle = helper.EnsureHandle();

                // Регистрируем Ctrl+Shift+M
                // MOD_CONTROL = 0x0002, MOD_SHIFT = 0x0004
                bool success = RegisterHotKey(handle, HOTKEY_ID, 0x0002 | 0x0004, 0x4D); // M key

                if (!success)
                {
                    System.Windows.MessageBox.Show("Не удалось зарегистрировать горячую клавишу Ctrl+Shift+M.\n" +
                                  "Возможно, она уже используется другой программой.",
                                  "Ошибка",
                                  MessageBoxButton.OK,
                                  (MessageBoxImage)MessageBoxIcon.Warning);
                }

                // Подписываемся на сообщения окна
                hwndSource = HwndSource.FromHwnd(handle);
                if (hwndSource != null)
                {
                    hwndSource.AddHook(WndProc);
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Ошибка регистрации горячих клавиш: {ex.Message}");
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HOTKEY_ID)
                {
                    // Вызываем выделение области
                    ShowSelectionOverlay();
                    handled = true;
                    return IntPtr.Zero;
                }
            }

            return IntPtr.Zero;
        }

        public void ShowSelectionOverlay()
        {
            // Запускаем в UI потоке
            Dispatcher.Invoke(() =>
            {
                try
                {
                    // Закрываем предыдущие окна если есть
                    magnifierWindow?.Close();
                    selectionOverlay?.Close();

                    // Создаем новое окно выделения
                    selectionOverlay = new SelectionOverlay();
                    selectionOverlay.AreaSelected += OnAreaSelected;
                    selectionOverlay.SelectionCancelled += OnSelectionCancelled;
                    selectionOverlay.Show();
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show($"Ошибка при создании окна выделения: {ex.Message}");
                }
            });
        }

        private void OnAreaSelected(System.Drawing.Rectangle area, System.Drawing.Rectangle screenBounds)
        {
            Dispatcher.Invoke(() =>
            {
                try
                {
                    // Передаем информацию о мониторе в конструктор
                    magnifierWindow = new MagnifierWindow(area, screenBounds);
                    magnifierWindow.Show();

                    selectionOverlay?.Close();
                    selectionOverlay = null;
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show($"Ошибка при создании окна лупы: {ex.Message}");
                }
            });
        }

        private void OnSelectionCancelled()
        {
            Dispatcher.Invoke(() =>
            {
                selectionOverlay = null;
            });
        }

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // Отменяем закрытие, чтобы приложение работало в фоне
            e.Cancel = true;
            this.Hide();
        }

        protected override void OnClosed(EventArgs e)
        {
            // Освобождаем ресурсы при закрытии
            UnregisterHotKeys();

            magnifierWindow?.Close();
            selectionOverlay?.Close();

            base.OnClosed(e);
        }

        private void UnregisterHotKeys()
        {
            try
            {
                if (hwndSource != null)
                {
                    hwndSource.RemoveHook(WndProc);
                    hwndSource = null;
                }

                var helper = new WindowInteropHelper(this);
                IntPtr handle = helper.Handle;
                if (handle != IntPtr.Zero)
                {
                    UnregisterHotKey(handle, HOTKEY_ID);
                }
            }
            catch { /* Игнорируем ошибки */ }
        }

        // Метод для закрытия приложения извне (например, из трея)
        public void ShutdownApplication()
        {
            UnregisterHotKeys();
            System.Windows.Application.Current.Shutdown();
        }
    }
}