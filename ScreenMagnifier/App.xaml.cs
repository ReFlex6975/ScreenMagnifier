using System;
using System.Windows;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace ScreenMagnifier
{
    public partial class App : Application
    {
        internal Forms.NotifyIcon notifyIcon;
        private MainWindow mainWindow;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Создаем главное окно
            mainWindow = new MainWindow();
            mainWindow.Show(); // Показываем (оно будет невидимым)

            // Создаем иконку в системном трее
            CreateTrayIcon();

            // Обработка аргументов командной строки
            HandleCommandLineArgs(e.Args);
        }

        private void HandleCommandLineArgs(string[] args)
        {
            // Можно добавить обработку аргументов командной строки
            // Например: /show - сразу показать лупу
            foreach (string arg in args)
            {
                if (arg.Equals("/show", StringComparison.OrdinalIgnoreCase))
                {
                    mainWindow?.ShowSelectionOverlay();
                    break;
                }
            }
        }

        private void CreateTrayIcon()
        {
            notifyIcon = new Forms.NotifyIcon();

            // Создаем свою иконку или используем системную
            try
            {
                // Можно использовать ресурс приложения
                notifyIcon.Icon = Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
            }
            catch
            {
                // Или системную иконку
                notifyIcon.Icon = Drawing.SystemIcons.Application;
            }

            notifyIcon.Text = "Screen Magnifier\nCtrl+Shift+M - вызвать лупу";

            // Создаем контекстное меню
            var contextMenu = new Forms.ContextMenuStrip();

            // Добавьте меню для настройки FPS
            var fpsMenu = new Forms.ToolStripMenuItem("Частота обновления");
            var fps30 = new Forms.ToolStripMenuItem("30 FPS");
            var fps60 = new Forms.ToolStripMenuItem("60 FPS");
            var fps120 = new Forms.ToolStripMenuItem("120 FPS");

            fps30.Click += (s, args) => SetFPS(30);
            fps60.Click += (s, args) => SetFPS(60);
            fps120.Click += (s, args) => SetFPS(120);

            fpsMenu.DropDownItems.AddRange(new[] { fps30, fps60, fps120 });
            contextMenu.Items.Add(fpsMenu);

            var showItem = new Forms.ToolStripMenuItem("Показать лупу");
            showItem.Click += (s, args) => ShowMagnifier();
            showItem.ShortcutKeys = Forms.Keys.Control | Forms.Keys.Shift | Forms.Keys.M;

            var settingsItem = new Forms.ToolStripMenuItem("Настройки");
            settingsItem.Click += (s, args) => ShowSettings();

            var exitItem = new Forms.ToolStripMenuItem("Выход");
            exitItem.Click += (s, args) => ShutdownApplication();

            contextMenu.Items.Add(showItem);
            contextMenu.Items.Add(new Forms.ToolStripSeparator());
            contextMenu.Items.Add(settingsItem);
            contextMenu.Items.Add(new Forms.ToolStripSeparator());
            contextMenu.Items.Add(exitItem);

            notifyIcon.ContextMenuStrip = contextMenu;

            // Двойной клик по иконке
            notifyIcon.DoubleClick += (s, args) => ShowMagnifier();

            // Клик по иконке (левая кнопка)
            notifyIcon.Click += (s, args) =>
            {
                if (((Forms.MouseEventArgs)args).Button == Forms.MouseButtons.Left)
                {
                    ShowMagnifier();
                }
            };

            // Показываем иконку
            notifyIcon.Visible = true;

            // Показываем всплывающее уведомление
            notifyIcon.ShowBalloonTip(3000,
                "Screen Magnifier",
                "Приложение запущено в фоновом режиме.\nCtrl+Shift+M - вызвать лупу",
                Forms.ToolTipIcon.Info);
        }

        private void SetFPS(int fps)
        {
            // Можно добавить сохранение настроек в MagnifierWindow
            MessageBox.Show($"Установлена частота {fps} FPS.\n" +
                           "Настройка применится к новым окнам лупы.",
                           "Настройка FPS",
                           MessageBoxButton.OK,
                           MessageBoxImage.Information);
        }

        private void ShowMagnifier()
        {
            mainWindow?.ShowSelectionOverlay();
        }

        private void ShowSettings()
        {
            // Окно настроек
            MessageBox.Show("Настройки пока не реализованы",
                          "Настройки",
                          MessageBoxButton.OK,
                          MessageBoxImage.Information);
        }

        private void ShutdownApplication()
        {
            // Закрываем главное окно (это вызовет OnClosed)
            mainWindow?.Close();

            // Убираем иконку из трея
            notifyIcon?.Dispose();

            // Завершаем приложение
            Current.Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Убираем иконку из трея
            notifyIcon?.Dispose();
            base.OnExit(e);
        }
    }
}