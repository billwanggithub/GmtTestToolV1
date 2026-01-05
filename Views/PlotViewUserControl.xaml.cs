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
        private AxisLimits _lockedLimits; // 用於鎖定圖表背景

        public PlotViewUserControl()
        {
            InitializeComponent();
            this.DataContextChanged += OnDataContextChanged;

            // 禁用 ScottPlot 內建選單，改用 XAML 定義的 ContextMenu
            WpfPlot1.Menu = null;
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

            // 只有當滑鼠在繪圖區域內時才嘗試抓取游標 (避免干擾頂部選單)
            var mousePos = e.GetPosition(WpfPlot1);
            if (mousePos.X < 0 || mousePos.Y < 0 || mousePos.X > WpfPlot1.ActualWidth || mousePos.Y > WpfPlot1.ActualHeight)
                return;

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                var mousePixel = new Pixel((float)mousePos.X, (float)mousePos.Y);
                
                // 尊重工具列選取，僅偵測當前啟用的游標 (不再自動切換 A/B)
                if (_viewModel.IsHitOnActiveCursor(mousePixel))
                {
                    // 禁用 ScottPlot 內建互動
                    try { ((dynamic)WpfPlot1).Interaction.Disable(); } catch { }

                    if (_viewModel.ActiveCursorIndex == 0) _viewModel.IsDraggingCursor1 = true;
                    else _viewModel.IsDraggingCursor2 = true;

                    // 紀錄當前邊界並強制鎖定
                    _lockedLimits = WpfPlot1.Plot.Axes.GetLimits();
                    
                    WpfPlot1.CaptureMouse();
                    Mouse.OverrideCursor = Cursors.SizeAll;
                    
                    e.Handled = true;
                }
            }
        }

        private void WpfPlot1_MouseMove(object sender, MouseEventArgs e)
        {
            if (_viewModel == null) return;

            var mousePos = e.GetPosition(WpfPlot1);
            var mousePixel = new Pixel((float)mousePos.X, (float)mousePos.Y);

            // --- 狀態 A: 正在拖拽中 ---
            if (_viewModel.IsDraggingCursor1 || _viewModel.IsDraggingCursor2)
            {
                var xAxis = WpfPlot1.Plot.Axes.Bottom;
                var yAxis = (_viewModel.SelectedSignal?.UseRightAxis == true) 
                    ? WpfPlot1.Plot.Axes.Right 
                    : WpfPlot1.Plot.Axes.Left;

                var coords = WpfPlot1.Plot.GetCoordinates(mousePixel, xAxis, yAxis);

                if (_viewModel.IsDraggingCursor1)
                {
                    _viewModel.UpdateCursor1(coords.X, coords.Y);
                }
                else
                {
                    _viewModel.UpdateCursor2(coords.X, coords.Y);
                }

                WpfPlot1.Plot.Axes.SetLimits(_lockedLimits); // 強制鎖定
                WpfPlot1.Refresh();
                e.Handled = true;
                return;
            }

            // --- 狀態 B: 未拖拽，執行懸停偵測 (改善手感) ---
            if (_viewModel.AreMarkersVisible)
            {
                // 如果滑鼠超出繪圖區，清除 OverideCursor
                if (mousePos.X < 0 || mousePos.Y < 0 || mousePos.X > WpfPlot1.ActualWidth || mousePos.Y > WpfPlot1.ActualHeight)
                {
                    if (Mouse.OverrideCursor != null) Mouse.OverrideCursor = null;
                    return;
                }

                if (_viewModel.IsHitOnActiveCursor(mousePixel))
                {
                    if (Mouse.OverrideCursor != Cursors.Hand) Mouse.OverrideCursor = Cursors.Hand;
                }
                else
                {
                    if (Mouse.OverrideCursor != null) Mouse.OverrideCursor = null;
                }
            }
        }

        private void WpfPlot1_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel != null)
            {
                _viewModel.IsDraggingCursor1 = false;
                _viewModel.IsDraggingCursor2 = false;
            }
            WpfPlot1.ReleaseMouseCapture();
            Mouse.OverrideCursor = null;
            
            // 恢復 ScottPlot 內建互動
            try { ((dynamic)WpfPlot1).Interaction.Enable(); } catch { }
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