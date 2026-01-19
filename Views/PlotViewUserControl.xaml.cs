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
            // Unsubscribe from old ViewModel
            if (e.OldValue is PlotViewModel oldVm)
            {
                oldVm.CursorModeChanged -= OnCursorModeChanged;
            }

            if (e.NewValue is PlotViewModel vm)
            {
                _viewModel = vm;
                _viewModel.Initialize(WpfPlot1.Plot, () => 
                {
                    Dispatcher.Invoke(() => WpfPlot1.Refresh());
                });

                // Subscribe to cursor mode changes
                _viewModel.CursorModeChanged += OnCursorModeChanged;

                // Set initial state
                UpdateUserInputProcessor(_viewModel.IsShowCursor);
            }
        }

        private void OnCursorModeChanged(object? sender, bool isShowCursor)
        {
            UpdateUserInputProcessor(isShowCursor);
        }

        private void UpdateUserInputProcessor(bool isShowCursor)
        {
            // Always disable ScottPlot's UserInputProcessor to prevent conflicts
            // We handle all mouse interactions manually (pan, zoom, cursor)
            WpfPlot1.UserInputProcessor.Disable();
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
                 // Always handle the event to prevent ScottPlot's UserInputProcessor from intercepting it
                 // This ensures our custom zoom logic (horizontal/intelligent vertical) always works
                 e.Handled = true;
             }
        }

        private void PickColor(string title, string initialColorHex, Action<string> onSelected)
        {
            if (_viewModel == null) return;
            var dialog = new Dialogs.ColorPickerDialog(initialColorHex);
            dialog.Owner = Window.GetWindow(this);
            if (dialog.ShowDialog().GetValueOrDefault())
            {
                onSelected(dialog.SelectedColorHex);
            }
        }

        private void SelectGridColor_Click(object sender, RoutedEventArgs e) => PickColor("Grid Color", _viewModel?.GridColorHex ?? "#000000", hex => _viewModel!.GridColorHex = hex);
        private void SelectOutlineColor_Click(object sender, RoutedEventArgs e) => PickColor("Outline Color", _viewModel?.OutlineColorHex ?? "#000000", hex => _viewModel!.OutlineColorHex = hex);
        private void SelectBackgroundColor_Click(object sender, RoutedEventArgs e) => PickColor("Background Color", _viewModel?.BackgroundColorHex ?? "#FFFFFF", hex => _viewModel!.BackgroundColorHex = hex);
        private void SelectCrosshairColor_Click(object sender, RoutedEventArgs e) => PickColor("Crosshair Color", _viewModel?.CrosshairColorHex ?? "#000000", hex => _viewModel!.CrosshairColorHex = hex);

        private void SelectSignalLineColor_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel?.SelectedSignal == null) return;
            PickColor("Line Color", _viewModel.SelectedSignal.ColorHex, hex => _viewModel.SelectedSignal.ColorHex = hex);
        }

        private void SelectSignalMarkerColor_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel?.SelectedSignal == null) return;
            PickColor("Marker Color", _viewModel.SelectedSignal.MarkerColorHex, hex => _viewModel.SelectedSignal.MarkerColorHex = hex);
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