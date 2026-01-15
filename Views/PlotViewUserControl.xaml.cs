using GmtTestTool.ViewModels;
using GmtTestTool.Services;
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

        public PlotViewUserControl()
        {
            InitializeComponent();
            this.DataContextChanged += OnDataContextChanged;

            // 禁用 ScottPlot 內建選單，改用 XAML 定義的 ContextMenu
            WpfPlot1.Menu = null;

            // 徹底禁用 ScottPlot 內建的互動處理器，因為我們手動接管了 MouseDown/MouseMove/MouseUp
            WpfPlot1.UserInputProcessor.Disable();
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
            if (_viewModel == null) return;
            _viewModel.OnChartMouseDown(sender, e, WpfPlot1);
        }

        private void WpfPlot1_MouseMove(object sender, MouseEventArgs e)
        {
            if (_viewModel == null) return;
            _viewModel.OnChartMouseMove(sender, e, WpfPlot1);
        }

        private void WpfPlot1_MouseLeave(object sender, MouseEventArgs e)
        {
            if (_viewModel != null)
            {
                _viewModel.IsCursorTooltipVisible = false;
            }
        }

        private void WpfPlot1_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel != null)
            {
                _viewModel.OnChartMouseUp(sender, e, WpfPlot1);
            }
            WpfPlot1.ReleaseMouseCapture();
            Mouse.OverrideCursor = null;
        }

        private void WpfPlot1_MouseWheel(object sender, MouseWheelEventArgs e)
        {
             if (_viewModel != null)
             {
                 _viewModel.OnChartMouseWheel(sender, e, WpfPlot1);
             }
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

        private async void SaveImage_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PNG Files (*.png)|*.png|JPEG Files (*.jpg)|*.jpg|All Files (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true && _viewModel != null)
            {   
                await _viewModel.ExportPlotImageAsync(dialog.FileName);
            }
        }

        private async void ExportCsv_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true && _viewModel != null)
            {
                await _viewModel.ExportCsvAsync(dialog.FileName);
            }
        }

        private void CopyImage_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                byte[] bytes = WpfPlot1.Plot.GetImage((int)WpfPlot1.ActualWidth, (int)WpfPlot1.ActualHeight).GetImageBytes();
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
                CustomMessageBox.Show($"Failed to copy image: {ex.Message}", "Error", MsgBoxButton.OK, MsgBoxImage.Error);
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

        // ==========================================
        // Legend Dragging Logic
        // ==========================================
        private bool _isDraggingLegend;
        private Point _legendDragStartPoint;
        
        private void Legend_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var border = sender as Border;
            if (border == null) return;

            // Prevent drag if clicking directly on a CheckBox or other interactive control inside
            if (e.OriginalSource is System.Windows.Controls.Primitives.ToggleButton) return;
            // Also allow ListBoxItem selection to happen, but we can drag if we hold?
            // Usually, bubbling MouseLeftButtonDown happens AFTER children handled it. 
            // If ListBoxItem handles it, we might not get it? 
            // Actually ListBoxItem handles MouseLeftButtonDown to select.
            // So this event will fire for clicking on the Border background or padding.
            
            _isDraggingLegend = true;
            _legendDragStartPoint = e.GetPosition(this); // Get position relative to the container
            border.CaptureMouse();
        }

        private void Legend_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDraggingLegend) return;

            var border = sender as Border;
            if (border == null) return;

            var currentPoint = e.GetPosition(this);
            var offset = currentPoint - _legendDragStartPoint;

            // Apply translation directly without boundary checks
            LegendTransform.X += offset.X;
            LegendTransform.Y += offset.Y;

            _legendDragStartPoint = currentPoint;
        }

        private void Legend_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingLegend)
            {
                _isDraggingLegend = false;
                var border = sender as Border;
                border?.ReleaseMouseCapture();
            }
        }
    }
}