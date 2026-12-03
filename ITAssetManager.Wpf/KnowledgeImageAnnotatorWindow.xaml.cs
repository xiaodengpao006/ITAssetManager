using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 步骤配图标注工具（支持红框框选、箭头指示、撤销、保存合成）
    /// </summary>
    public partial class KnowledgeImageAnnotatorWindow : Window
    {
        private readonly BitmapSource? _baseBitmap;
        private readonly List<UIElement> _annotations = new();

        private bool _isDrawing = false;
        private Point _startPoint;
        private Shape? _currentShape;

        public string ResultBase64 { get; private set; } = string.Empty;

        public KnowledgeImageAnnotatorWindow() : this("")
        {
        }

        public KnowledgeImageAnnotatorWindow(string initialBase64)
        {
            InitializeComponent();

            _baseBitmap = KnowledgeImageHelper.LoadBitmapFromBase64(initialBase64);
            if (_baseBitmap != null)
            {
                imgBase.Source = _baseBitmap;
                double w = _baseBitmap.PixelWidth;
                double h = _baseBitmap.PixelHeight;

                gridCanvasContainer.Width = w;
                gridCanvasContainer.Height = h;
                drawCanvas.Width = w;
                drawCanvas.Height = h;
            }
        }

        private void DrawCanvas_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _baseBitmap == null) return;

            _isDrawing = true;
            _startPoint = e.GetPosition(drawCanvas);
            drawCanvas.CaptureMouse();

            if (rbToolRect.IsChecked == true)
            {
                var rect = new Rectangle
                {
                    Stroke = new SolidColorBrush(Color.FromRgb(239, 68, 68)), // 醒目现代红 #EF4444
                    StrokeThickness = 3,
                    Fill = new SolidColorBrush(Color.FromArgb(30, 239, 68, 68)) // 轻微半透明红底
                };
                Canvas.SetLeft(rect, _startPoint.X);
                Canvas.SetTop(rect, _startPoint.Y);
                rect.Width = 0;
                rect.Height = 0;
                drawCanvas.Children.Add(rect);
                _currentShape = rect;
            }
            else if (rbToolArrow.IsChecked == true)
            {
                var line = new Line
                {
                    Stroke = new SolidColorBrush(Color.FromRgb(239, 68, 68)),
                    StrokeThickness = 3.5,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Triangle, // 箭头尖端
                    X1 = _startPoint.X,
                    Y1 = _startPoint.Y,
                    X2 = _startPoint.X,
                    Y2 = _startPoint.Y
                };
                drawCanvas.Children.Add(line);
                _currentShape = line;
            }
        }

        private void DrawCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDrawing || _currentShape == null) return;

            Point currentPoint = e.GetPosition(drawCanvas);

            if (_currentShape is Rectangle rect)
            {
                double left = Math.Min(_startPoint.X, currentPoint.X);
                double top = Math.Min(_startPoint.Y, currentPoint.Y);
                double width = Math.Abs(currentPoint.X - _startPoint.X);
                double height = Math.Abs(currentPoint.Y - _startPoint.Y);

                Canvas.SetLeft(rect, left);
                Canvas.SetTop(rect, top);
                rect.Width = Math.Max(1, width);
                rect.Height = Math.Max(1, height);
            }
            else if (_currentShape is Line line)
            {
                line.X2 = currentPoint.X;
                line.Y2 = currentPoint.Y;
            }
        }

        private void DrawCanvas_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDrawing) return;

            _isDrawing = false;
            drawCanvas.ReleaseMouseCapture();

            if (_currentShape != null)
            {
                _annotations.Add(_currentShape);
                _currentShape = null;
            }
        }

        private void BtnUndo_Click(object sender, RoutedEventArgs e)
        {
            if (_annotations.Count > 0)
            {
                var last = _annotations[^1];
                _annotations.RemoveAt(_annotations.Count - 1);
                drawCanvas.Children.Remove(last);
            }
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            _annotations.Clear();
            drawCanvas.Children.Clear();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (_baseBitmap == null)
            {
                DialogResult = false;
                Close();
                return;
            }

            try
            {
                // 将原始图片与画布矢量图层像素级烘焙合成 (Bake RenderTargetBitmap)
                int pixelWidth = _baseBitmap.PixelWidth;
                int pixelHeight = _baseBitmap.PixelHeight;

                var rtb = new RenderTargetBitmap(
                    pixelWidth, pixelHeight,
                    96, 96,
                    PixelFormats.Pbgra32);

                gridCanvasContainer.Measure(new Size(pixelWidth, pixelHeight));
                gridCanvasContainer.Arrange(new Rect(0, 0, pixelWidth, pixelHeight));
                rtb.Render(gridCanvasContainer);

                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(rtb));

                using var ms = new MemoryStream();
                encoder.Save(ms);
                byte[] bytes = ms.ToArray();

                ResultBase64 = Convert.ToBase64String(bytes);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存标注图片失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
