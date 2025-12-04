using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ScreenMagnifier
{
    public partial class MagnifierWindow : Window
    {
        private System.Drawing.Rectangle captureArea;
        private System.Drawing.Rectangle targetScreen; // Исходный монитор выделения
        private DispatcherTimer captureTimer;
        private double zoomLevel = 2.0;
        private const double ZOOM_STEP = 0.25;
        private const double MIN_ZOOM = 0.25;
        private const double MAX_ZOOM = 5.0;
        private bool isFullScreen = false;
        private WindowState previousWindowState;
        private WindowStyle previousWindowStyle;
        private ResizeMode previousResizeMode;
        private Rect previousRestoreBounds;

        // Оптимизация: кэширование
        private Bitmap cachedBitmap;
        private Graphics cachedGraphics;
        private int bitmapWidth;
        private int bitmapHeight;
        private WriteableBitmap writeableBitmap;

        // Для высокопроизводительного захвата
        [DllImport("gdi32.dll")]
        static extern int BitBlt(IntPtr hdcDest, int xDest, int yDest,
            int wDest, int hDest, IntPtr hdcSource, int xSrc, int ySrc,
            int rasterOp);

        [DllImport("user32.dll")]
        static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll")]
        static extern IntPtr GetWindowDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr hWnd, IntPtr hDc);

        public MagnifierWindow(System.Drawing.Rectangle area, System.Drawing.Rectangle screenBounds)
        {
            InitializeComponent();

            captureArea = area;
            targetScreen = screenBounds; // Сохраняем исходный монитор
            bitmapWidth = Math.Max(area.Width, 10);
            bitmapHeight = Math.Max(area.Height, 10);

            // Оптимизированные настройки окна
            this.Title = $"Screen Magnifier - {bitmapWidth}×{bitmapHeight}";

            // Позиционируем рядом с выделенной областью на исходном мониторе
            PositionWindowOnTargetScreen();

            // Оптимизация WPF рендеринга
            this.UseLayoutRounding = true;
            this.SnapsToDevicePixels = true;
            RenderOptions.SetBitmapScalingMode(MagnifierImage, BitmapScalingMode.NearestNeighbor);
            RenderOptions.SetEdgeMode(MagnifierImage, EdgeMode.Aliased);

            // Создаем кэшированный bitmap
            InitializeCachedBitmap();

            // Таймер для 60 FPS (~16.7 мс)
            captureTimer = new DispatcherTimer(DispatcherPriority.Render);
            captureTimer.Interval = TimeSpan.FromMilliseconds(16); // 60 FPS
            captureTimer.Tick += CaptureTimer_Tick;

            // Начальное обновление
            UpdateZoomText();
            UpdateMagnifierImageFast();

            // Запускаем таймер
            captureTimer.Start();

            // Настройка событий для панели управления
            SetupControlPanelEvents();

            // Следим за перемещением окна
            this.LocationChanged += Window_LocationChanged;
        }

        private void Window_LocationChanged(object sender, EventArgs e)
        {
            // При перемещении окна обновляем targetScreen на текущий монитор
            if (!isFullScreen)
            {
                UpdateCurrentScreen();
            }
        }

        private void UpdateCurrentScreen()
        {
            // Определяем, на каком мониторе сейчас находится окно
            System.Drawing.Point windowCenter = new System.Drawing.Point(
                (int)(this.Left + this.Width / 2),
                (int)(this.Top + this.Height / 2));

            targetScreen = ScreenHelper.GetScreenFromPoint(windowCenter);
        }

        private void PositionWindowOnTargetScreen()
        {
            // Позиционируем окно на целевом мониторе
            double screenRight = targetScreen.Right;
            double screenLeft = targetScreen.Left;
            double screenTop = targetScreen.Top;
            double screenBottom = targetScreen.Bottom;

            // Рассчитываем позицию окна
            double windowWidth = bitmapWidth * zoomLevel;
            double windowHeight = bitmapHeight * zoomLevel;

            // Пытаемся разместить справа от выделенной области
            double preferredLeft = captureArea.Right + 10;

            // Проверяем, помещается ли окно на экране
            if (preferredLeft + windowWidth <= screenRight)
            {
                // Помещаем справа
                this.Left = preferredLeft;
            }
            else if (captureArea.Left - windowWidth - 10 >= screenLeft)
            {
                // Помещаем слева
                this.Left = captureArea.Left - windowWidth - 10;
            }
            else
            {
                // Центрируем на мониторе
                this.Left = screenLeft + (targetScreen.Width - windowWidth) / 2;
            }

            // Вертикальная позиция
            if (captureArea.Top + windowHeight <= screenBottom)
            {
                // Помещаем под выделенной областью
                this.Top = captureArea.Top;
            }
            else
            {
                // Центрируем вертикально
                this.Top = screenTop + (targetScreen.Height - windowHeight) / 2;
            }

            this.Width = windowWidth;
            this.Height = windowHeight;
        }

        private void SetupControlPanelEvents()
        {
            // Показываем/скрываем панель управления
            this.MouseEnter += (s, e) => ControlPanel.Visibility = Visibility.Visible;
            this.MouseLeave += (s, e) =>
            {
                if (!ControlPanel.IsMouseOver)
                    ControlPanel.Visibility = Visibility.Hidden;
            };

            ControlPanel.MouseEnter += (s, e) => ControlPanel.Visibility = Visibility.Visible;
            ControlPanel.MouseLeave += (s, e) =>
            {
                if (!this.IsMouseOver)
                    ControlPanel.Visibility = Visibility.Hidden;
            };
        }

        private void InitializeCachedBitmap()
        {
            try
            {
                cachedBitmap = new Bitmap(bitmapWidth, bitmapHeight,
                    System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                cachedGraphics = Graphics.FromImage(cachedBitmap);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Ошибка инициализации кэша: {ex.Message}");
            }
        }

        private void CaptureTimer_Tick(object sender, EventArgs e)
        {
            UpdateMagnifierImageFast();
        }

        private void UpdateMagnifierImageFast()
        {
            if (!IsLoaded || !IsVisible || cachedBitmap == null)
                return;

            try
            {
                CaptureScreenFast();
                UpdateWriteableBitmap();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Ошибка обновления: {ex.Message}");
            }
        }

        private void CaptureScreenFast()
        {
            cachedGraphics.CopyFromScreen(
                captureArea.Left,
                captureArea.Top,
                0, 0,
                cachedBitmap.Size,
                CopyPixelOperation.SourceCopy);
        }

        private void UpdateWriteableBitmap()
        {
            var bitmapData = cachedBitmap.LockBits(
                new System.Drawing.Rectangle(0, 0, bitmapWidth, bitmapHeight),
                ImageLockMode.ReadOnly,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);

            try
            {
                if (writeableBitmap == null ||
                    writeableBitmap.PixelWidth != bitmapWidth ||
                    writeableBitmap.PixelHeight != bitmapHeight)
                {
                    writeableBitmap = new WriteableBitmap(
                        bitmapWidth,
                        bitmapHeight,
                        96, 96,
                        PixelFormats.Bgra32,
                        null);

                    MagnifierImage.Source = writeableBitmap;
                }

                writeableBitmap.WritePixels(
                    new Int32Rect(0, 0, bitmapWidth, bitmapHeight),
                    bitmapData.Scan0,
                    bitmapData.Stride * bitmapHeight,
                    bitmapData.Stride);
            }
            finally
            {
                cachedBitmap.UnlockBits(bitmapData);
            }
        }

        private void FullScreen_Click(object sender, RoutedEventArgs e)
        {
            ToggleFullScreen();
        }

        private void ToggleFullScreen()
        {
            if (!isFullScreen)
            {
                EnterFullScreen();
            }
            else
            {
                ExitFullScreen();
            }
        }

        private void EnterFullScreen()
        {
            // Перед входом в полноэкранный режим определяем текущий монитор
            UpdateCurrentScreen();

            // Сохраняем текущие настройки окна
            previousWindowState = this.WindowState;
            previousWindowStyle = this.WindowStyle;
            previousResizeMode = this.ResizeMode;
            previousRestoreBounds = new Rect(this.Left, this.Top, this.Width, this.Height);

            // Переходим в полноэкранный режим НА ТЕКУЩЕМ МОНИТОРЕ
            this.WindowState = WindowState.Normal;
            this.WindowStyle = WindowStyle.None;
            this.ResizeMode = ResizeMode.NoResize;
            this.Topmost = true;

            // Устанавливаем окно на текущий монитор
            this.Left = targetScreen.Left;
            this.Top = targetScreen.Top;
            this.Width = targetScreen.Width;
            this.Height = targetScreen.Height;

            // Меняем Stretch для лучшего отображения
            MagnifierImage.Stretch = Stretch.Uniform;

            // Подбираем оптимальный зум для экрана
            zoomLevel = CalculateOptimalZoomForScreen();
            UpdateZoomText();

            isFullScreen = true;
            FullScreenBtn.Content = "⧉";
            FullScreenBtn.ToolTip = "Выйти из полноэкранного режима (F11)";

            // Скрываем панель управления в полноэкранном режиме
            ControlPanel.Visibility = Visibility.Hidden;

            // Отключаем слежение за перемещением в полноэкранном режиме
            this.LocationChanged -= Window_LocationChanged;
        }

        private void ExitFullScreen()
        {
            // Восстанавливаем предыдущие настройки
            this.WindowStyle = previousWindowStyle;
            this.ResizeMode = previousResizeMode;
            this.Topmost = true;

            if (previousWindowState == WindowState.Maximized)
            {
                this.WindowState = WindowState.Maximized;
            }
            else
            {
                this.Left = previousRestoreBounds.Left;
                this.Top = previousRestoreBounds.Top;
                this.Width = previousRestoreBounds.Width;
                this.Height = previousRestoreBounds.Height;
            }

            // Восстанавливаем Stretch
            MagnifierImage.Stretch = Stretch.Uniform;

            // Восстанавливаем зум
            zoomLevel = 2.0;
            UpdateZoomText();

            isFullScreen = false;
            FullScreenBtn.Content = "⛶";
            FullScreenBtn.ToolTip = "Полноэкранный режим (F11)";

            // Показываем панель управления
            ControlPanel.Visibility = Visibility.Visible;

            // Восстанавливаем слежение за перемещением
            this.LocationChanged += Window_LocationChanged;
        }

        private double CalculateOptimalZoomForScreen()
        {
            // Рассчитываем зум для текущего монитора
            double screenWidth = targetScreen.Width;
            double screenHeight = targetScreen.Height;

            double widthRatio = screenWidth / bitmapWidth;
            double heightRatio = screenHeight / bitmapHeight;

            // Берем минимальный коэффициент, чтобы изображение вписалось полностью
            return Math.Min(widthRatio, heightRatio) * 0.95;
        }

        private void ZoomIn_Click(object sender, RoutedEventArgs e)
        {
            zoomLevel = Math.Min(zoomLevel + ZOOM_STEP, MAX_ZOOM);
            UpdateZoomText();
            UpdateWindowSize();
        }

        private void ZoomOut_Click(object sender, RoutedEventArgs e)
        {
            zoomLevel = Math.Max(zoomLevel - ZOOM_STEP, MIN_ZOOM);
            UpdateZoomText();
            UpdateWindowSize();
        }

        private void UpdateZoomText()
        {
            ZoomText.Text = $"{(zoomLevel * 100):F0}%";
        }

        private void UpdateWindowSize()
        {
            if (!isFullScreen)
            {
                this.Width = bitmapWidth * zoomLevel;
                this.Height = bitmapHeight * zoomLevel;
            }
        }

        private void Window_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Delta > 0)
                ZoomIn_Click(sender, e);
            else
                ZoomOut_Click(sender, e);
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                if (isFullScreen && e.ClickCount == 2)
                {
                    ExitFullScreen();
                }
                else
                {
                    this.DragMove();
                }
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.F11:
                    ToggleFullScreen();
                    e.Handled = true;
                    break;

                case Key.Escape:
                    if (isFullScreen)
                    {
                        ExitFullScreen();
                        e.Handled = true;
                    }
                    else
                    {
                        this.Close();
                    }
                    break;

                case Key.Add:
                case Key.OemPlus:
                    if (Keyboard.Modifiers == ModifierKeys.Control)
                        ZoomIn_Click(sender, e);
                    break;

                case Key.Subtract:
                case Key.OemMinus:
                    if (Keyboard.Modifiers == ModifierKeys.Control)
                        ZoomOut_Click(sender, e);
                    break;
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            captureTimer?.Stop();
            cachedGraphics?.Dispose();
            cachedBitmap?.Dispose();
            base.OnClosed(e);
        }
    }
}