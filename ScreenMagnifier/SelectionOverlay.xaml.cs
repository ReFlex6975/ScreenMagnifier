using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace ScreenMagnifier
{
    public partial class SelectionOverlay : Window
    {
        public event Action<System.Drawing.Rectangle, System.Drawing.Rectangle> AreaSelected;
        public event Action SelectionCancelled;

        private System.Windows.Point startPoint;
        private bool isSelecting = false;
        private DispatcherTimer animationTimer;

        // Для плавной анимации
        private double targetLeft, targetTop, targetWidth, targetHeight;
        private double currentLeft, currentTop, currentWidth, currentHeight;

        public SelectionOverlay()
        {
            InitializeComponent();

            // Устанавливаем курсор
            this.Cursor = Cursors.Cross;

            // Устанавливаем окно на !!!ВСЮ виртуальную область всех мониторов
            var allScreens = ScreenHelper.GetAllScreens();

            // Находим минимальные и максимальные координаты всех мониторов
            int minX = int.MaxValue, minY = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue;

            foreach (var screen in allScreens)
            {
                minX = Math.Min(minX, screen.Left);
                minY = Math.Min(minY, screen.Top);
                maxX = Math.Max(maxX, screen.Right);
                maxY = Math.Max(maxY, screen.Bottom);
            }

            // Настраиваем окно на всю виртуальную область
            this.WindowState = WindowState.Normal;
            this.WindowStyle = WindowStyle.None;
            this.AllowsTransparency = true;
            this.Background = Brushes.Transparent;
            this.Topmost = true;
            this.ShowInTaskbar = false;

            // Устанавливаем размеры окна на всю виртуальную область
            this.Left = minX;
            this.Top = minY;
            this.Width = maxX - minX;
            this.Height = maxY - minY;

            // Настраиваем фон
            OverlayRect.Width = this.Width;
            OverlayRect.Height = this.Height;

            // Таймер для плавной анимации прямоугольника
            animationTimer = new DispatcherTimer();
            animationTimer.Interval = TimeSpan.FromMilliseconds(16);
            animationTimer.Tick += AnimationTimer_Tick;
            animationTimer.Start();

            // Обновляем текст подсказки
            UpdateMonitorInfo(allScreens);
        }

        private void UpdateMonitorInfo(System.Collections.Generic.List<System.Drawing.Rectangle> screens)
        {
            MonitorText.Text = $"Доступно мониторов: {screens.Count}. Выделите область на любом мониторе";
        }

        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            if (!isSelecting) return;

            currentLeft = Lerp(currentLeft, targetLeft, 0.5);
            currentTop = Lerp(currentTop, targetTop, 0.5);
            currentWidth = Lerp(currentWidth, targetWidth, 0.5);
            currentHeight = Lerp(currentHeight, targetHeight, 0.5);

            Canvas.SetLeft(SelectionRect, currentLeft);
            Canvas.SetTop(SelectionRect, currentTop);
            SelectionRect.Width = currentWidth;
            SelectionRect.Height = currentHeight;
        }

        private double Lerp(double a, double b, double t)
        {
            return a + (b - a) * t;
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                // Получаем координаты относительно окна
                startPoint = e.GetPosition(this);
                isSelecting = true;
                SelectionRect.Visibility = Visibility.Visible;

                currentLeft = targetLeft = startPoint.X;
                currentTop = targetTop = startPoint.Y;
                currentWidth = targetWidth = 0;
                currentHeight = targetHeight = 0;

                // Прячем подсказку при начале выделения
                MonitorInfo.Visibility = Visibility.Collapsed;
            }
        }

        private void Window_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isSelecting) return;

            System.Windows.Point currentPoint = e.GetPosition(this);

            targetLeft = Math.Min(startPoint.X, currentPoint.X);
            targetTop = Math.Min(startPoint.Y, currentPoint.Y);
            targetWidth = Math.Max(Math.Abs(currentPoint.X - startPoint.X), 10);
            targetHeight = Math.Max(Math.Abs(currentPoint.Y - startPoint.Y), 10);

            UpdateSizeInfo(currentPoint, targetWidth, targetHeight);
        }

        private void UpdateSizeInfo(System.Windows.Point currentPoint, double width, double height)
        {
            SizeText.Text = $"{width:F0} × {height:F0}";
            SizeInfo.Visibility = Visibility.Visible;

            double infoX = currentPoint.X + 15;
            double infoY = currentPoint.Y + 15;

            if (infoX + 100 > this.Width)
                infoX = currentPoint.X - 110;
            if (infoY + 40 > this.Height)
                infoY = currentPoint.Y - 45;

            Canvas.SetLeft(SizeInfo, infoX);
            Canvas.SetTop(SizeInfo, infoY);
        }

        private void Window_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (isSelecting && e.LeftButton == MouseButtonState.Released)
            {
                isSelecting = false;
                animationTimer.Stop();

                // Преобразуем координаты относительно окна в абсолютные координаты экрана
                System.Windows.Point topLeftWindow = new System.Windows.Point(targetLeft, targetTop);
                System.Windows.Point bottomRightWindow = new System.Windows.Point(targetLeft + targetWidth, targetTop + targetHeight);

                // Конвертируем в абсолютные координаты
                System.Windows.Point topLeftScreen = PointToScreen(topLeftWindow);
                System.Windows.Point bottomRightScreen = PointToScreen(bottomRightWindow);

                System.Drawing.Rectangle selectedArea = new System.Drawing.Rectangle(
                    (int)topLeftScreen.X,
                    (int)topLeftScreen.Y,
                    (int)(bottomRightScreen.X - topLeftScreen.X),
                    (int)(bottomRightScreen.Y - topLeftScreen.Y));

                // Определяем, на каком мониторе находится выделение
                System.Drawing.Point centerPoint = new System.Drawing.Point(
                    (int)((topLeftScreen.X + bottomRightScreen.X) / 2),
                    (int)((topLeftScreen.Y + bottomRightScreen.Y) / 2));

                var screen = ScreenHelper.GetScreenFromPoint(centerPoint);

                // Проверяем, что область не пустая
                if (selectedArea.Width > 5 && selectedArea.Height > 5)
                {
                    AreaSelected?.Invoke(selectedArea, screen);
                }

                this.Close();
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                SelectionCancelled?.Invoke();
                this.Close();
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            animationTimer?.Stop();
            base.OnClosed(e);
        }
    }
}