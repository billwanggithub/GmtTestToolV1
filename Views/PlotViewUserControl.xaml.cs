using GmtTestTool.ViewModels;
using ScottPlot;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GmtTestTool.Views
{
    public partial class PlotViewUserControl : UserControl
    {
        private PlotViewModel? _viewModel;
        private bool _isDragging1;
        private bool _isDragging2;

        public PlotViewUserControl()
        {
            InitializeComponent();
            this.DataContextChanged += OnDataContextChanged;

            // 禁用 ScottPlot 內建選單，改用 XAML 定義的 ContextMenu
            WpfPlot1.Menu = null;
            
            WpfPlot1.MouseDown += WpfPlot1_MouseDown;
            WpfPlot1.MouseMove += WpfPlot1_MouseMove;
            WpfPlot1.MouseUp += WpfPlot1_MouseUp;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is PlotViewModel vm)
            {
                _viewModel = vm;
                _viewModel.Initialize(WpfPlot1.Plot, () => 
                {
                    Dispatcher.Invoke(() => WpfPlot1.Refresh());
                });
            }
        }

        private void WpfPlot1_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel == null || !_viewModel.AreMarkersVisible) return;

            // Priority: Cursor Dragging (Left Click)
            // If dragging cursor, we handle it and consume event so ScottPlot doesn't Pan.
            // But ScottPlot Pan is also Left Click.
            // If user clicks ON the cursor, we drag cursor.
            // If user clicks elsewhere, we let ScottPlot Pan.

            var mousePos = e.GetPosition(WpfPlot1);
            var mousePoint = new Pixel((float)mousePos.X, (float)mousePos.Y);
            
            var c1Pix = WpfPlot1.Plot.GetPixel(new Coordinates(_viewModel.Cursor1X, _viewModel.Cursor1Y));
            var c2Pix = WpfPlot1.Plot.GetPixel(new Coordinates(_viewModel.Cursor2X, _viewModel.Cursor2Y));

            double threshold = 20; 
            double dist1 = Math.Sqrt(Math.Pow(mousePoint.X - c1Pix.X, 2) + Math.Pow(mousePoint.Y - c1Pix.Y, 2));
            double dist2 = Math.Sqrt(Math.Pow(mousePoint.X - c2Pix.X, 2) + Math.Pow(mousePoint.Y - c2Pix.Y, 2));

            if (dist1 < threshold)
            {
                _isDragging1 = true;
                if (_viewModel != null) _viewModel.IsDraggingCursor1 = true;
                WpfPlot1.CaptureMouse();
                e.Handled = true; 
                return;
            }
            else if (dist2 < threshold)
            {
                _isDragging2 = true;
                if (_viewModel != null) _viewModel.IsDraggingCursor2 = true;
                WpfPlot1.CaptureMouse();
                e.Handled = true;
                return;
            }

            // Signal Selection (Hit-Testing)
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                var nearest = _viewModel.GetNearestSignal(mousePoint);
                if (nearest != null)
                {
                    _viewModel.SelectedSignal = nearest;
                    WpfPlot1.Refresh();
                    // We don't set Handled = true here so ScottPlot can still Pan if the user continues to drag
                }
            }
        }

        private void WpfPlot1_MouseMove(object sender, MouseEventArgs e)
        {
            if (_viewModel == null) return;

            if (_isDragging1 || _isDragging2)
            {
                var mousePos = e.GetPosition(WpfPlot1);
                var mousePoint = new Pixel((float)mousePos.X, (float)mousePos.Y);
                
                // Get correct axes based on selected signal
                var xAxis = WpfPlot1.Plot.Axes.Bottom;
                var yAxis = (_viewModel.SelectedSignal?.UseRightAxis == true) 
                    ? WpfPlot1.Plot.Axes.Right 
                    : WpfPlot1.Plot.Axes.Left;

                var coords = WpfPlot1.Plot.GetCoordinates(mousePoint, xAxis, yAxis);

                if (_isDragging1)
                {
                    _viewModel.UpdateCursor1(coords.X, coords.Y);
                    WpfPlot1.Refresh();
                }
                else if (_isDragging2)
                {
                    _viewModel.UpdateCursor2(coords.X, coords.Y);
                    WpfPlot1.Refresh();
                }
            }
        }

        private void WpfPlot1_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _isDragging1 = false;
            _isDragging2 = false;
            if (_viewModel != null)
            {
                _viewModel.IsDraggingCursor1 = false;
                _viewModel.IsDraggingCursor2 = false;
            }
            WpfPlot1.ReleaseMouseCapture();
        }

        private void SelectGridColor_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel == null) return;
            var dialog = new Dialogs.ColorPickerDialog(_viewModel.GridColorHex);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog().GetValueOrDefault())
            {
                _viewModel.GridColorHex = dialog.SelectedColorHex;
            }
        }

        private void SelectOutlineColor_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel == null) return;
            var dialog = new Dialogs.ColorPickerDialog(_viewModel.OutlineColorHex);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog().GetValueOrDefault())
            {
                _viewModel.OutlineColorHex = dialog.SelectedColorHex;
            }
        }

        private void SelectBackgroundColor_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel == null) return;
            var dialog = new Dialogs.ColorPickerDialog(_viewModel.BackgroundColorHex);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog().GetValueOrDefault())
            {
                _viewModel.BackgroundColorHex = dialog.SelectedColorHex;
            }
        }

        private void SelectCrosshairColor_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel == null) return;
            var dialog = new Dialogs.ColorPickerDialog(_viewModel.CrosshairColorHex);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog().GetValueOrDefault())
            {
                _viewModel.CrosshairColorHex = dialog.SelectedColorHex;
            }
        }

        private void SelectSignalLineColor_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel?.SelectedSignal == null) return;
            var dialog = new Dialogs.ColorPickerDialog(_viewModel.SelectedSignal.ColorHex);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog().GetValueOrDefault())
            {
                _viewModel.SelectedSignal.ColorHex = dialog.SelectedColorHex;
            }
        }

        private void SelectSignalMarkerColor_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel?.SelectedSignal == null) return;
            var dialog = new Dialogs.ColorPickerDialog(_viewModel.SelectedSignal.MarkerColorHex);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog().GetValueOrDefault())
            {
                _viewModel.SelectedSignal.MarkerColorHex = dialog.SelectedColorHex;
            }
        }

        private void SaveImage_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel == null) return;
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = "PlotImage.png",
                Filter = "PNG Files (*.png)|*.png|JPEG Files (*.jpg)|*.jpg|All Files (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                WpfPlot1.Plot.Save(dialog.FileName, (int)WpfPlot1.ActualWidth, (int)WpfPlot1.ActualHeight);
            }
        }

        private void ExportCsv_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel == null) return;

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = "PlotData.csv",
                Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                _viewModel.ExportCsv(dialog.FileName);
            }
        }

        private void CopyImage_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Render image to bytes
                byte[] bytes = WpfPlot1.Plot.GetImage((int)WpfPlot1.ActualWidth, (int)WpfPlot1.ActualHeight).GetImageBytes();
                
                // Convert to BitmapImage
                var image = new System.Windows.Media.Imaging.BitmapImage();
                using (var stream = new System.IO.MemoryStream(bytes))
                {
                    image.BeginInit();
                    image.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat;
                    image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.EndInit();
                }
                
                Clipboard.SetImage(image);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to copy image: {ex.Message}");
            }
        }

        private void OpenNewWindow_Click(object sender, RoutedEventArgs e)
        {
            try 
            {
                byte[] bytes = WpfPlot1.Plot.GetImage((int)WpfPlot1.ActualWidth, (int)WpfPlot1.ActualHeight).GetImageBytes();
                var image = new System.Windows.Media.Imaging.BitmapImage();
                using (var stream = new System.IO.MemoryStream(bytes))
                {
                    image.BeginInit();
                    image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.EndInit();
                }

                var window = new Window
                {
                    Title = "Plot View",
                    Width = 800,
                    Height = 600,
                    Content = new System.Windows.Controls.Image { Source = image }
                };
                window.Show();
            }
            catch { }
        }
    }
}
