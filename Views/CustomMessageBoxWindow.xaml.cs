using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GmtTestTool.Services;

namespace GmtTestTool.Views
{
    public partial class CustomMessageBoxWindow : Window, INotifyPropertyChanged
    {
        public MsgBoxResult Result { get; private set; } = MsgBoxResult.None;

        public string Message { get; set; }
        public new string Title { get; }
        public string IconData { get; private set; } = "";
        public Brush IconColor { get; private set; } = Brushes.Transparent;
        public Visibility IconVisibility { get; private set; } = Visibility.Collapsed;

        public Visibility OKVisibility { get; private set; } = Visibility.Collapsed;
        public Visibility CancelVisibility { get; private set; } = Visibility.Collapsed;
        public Visibility YesVisibility { get; private set; } = Visibility.Collapsed;
        public Visibility NoVisibility { get; private set; } = Visibility.Collapsed;

#pragma warning disable CS0067 // The event 'CustomMessageBoxWindow.PropertyChanged' is never used
        public event PropertyChangedEventHandler? PropertyChanged;
#pragma warning restore CS0067

        public CustomMessageBoxWindow(string message, string title, MsgBoxButton buttons, MsgBoxImage image)
        {
            InitializeComponent();
            DataContext = this;

            Message = message;
            Title = title;

            SetupButtons(buttons);
            SetupImage(image);
        }

        private void SetupButtons(MsgBoxButton buttons)
        {
            switch (buttons)
            {
                case MsgBoxButton.OK:
                    OKVisibility = Visibility.Visible;
                    break;
                case MsgBoxButton.OKCancel:
                    OKVisibility = Visibility.Visible;
                    CancelVisibility = Visibility.Visible;
                    break;
                case MsgBoxButton.YesNo:
                    YesVisibility = Visibility.Visible;
                    NoVisibility = Visibility.Visible;
                    break;
                case MsgBoxButton.YesNoCancel:
                    YesVisibility = Visibility.Visible;
                    NoVisibility = Visibility.Visible;
                    CancelVisibility = Visibility.Visible;
                    break;
            }
        }

        private void SetupImage(MsgBoxImage image)
        {
            if (image == MsgBoxImage.None)
            {
                IconVisibility = Visibility.Collapsed;
                return;
            }

            IconVisibility = Visibility.Visible;
            switch (image)
            {
                case MsgBoxImage.Information:
                    IconData = "M12,2C6.48,2,2,6.48,2,12s4.48,10,10,10,10-4.48,10-10S17.52,2,12,2zm1,15h-2v-6h2v6zm0-8h-2V7h2v2z";
                    IconColor = new SolidColorBrush(Color.FromRgb(33, 150, 243)); // Blue
                    break;
                case MsgBoxImage.Question:
                    IconData = "M12,2C6.48,2,2,6.48,2,12s4.48,10,10,10,10-4.48,10-10S17.52,2,12,2zm1,17h-2v-2h2v2zm2.07-7.75l-0.9,0.92C13.45,12.9,13,13.5,13,15h-2v-0.5c0-1.1,0.45-2.1,1.17-2.83l1.24-1.26C13.73,10.1,14,9.58,14,9c0-1.1-0.9-2-2-2s-2,0.9-2,2H8c0-2.21,1.79-4,4-4s4,1.79,4,4c0,0.88-0.36,1.68-0.93,2.25z";
                    IconColor = new SolidColorBrush(Color.FromRgb(33, 150, 243)); // Blue
                    break;
                case MsgBoxImage.Warning:
                    IconData = "M1,21h22L12,2L1,21zm12-3h-2v-2h2v2zm0-4h-2v-4h2v4z";
                    IconColor = new SolidColorBrush(Color.FromRgb(255, 152, 0)); // Orange
                    break;
                case MsgBoxImage.Error:
                    IconData = "M12,2C6.47,2,2,6.47,2,12s4.47,10,10,10,10-4.47,10-10S17.53,2,12,2zm5,13.59L15.59,17,12,13.41,8.41,17,7,15.59,10.59,12,7,8.41,8.41,7,12,10.59,15.59,7,17,8.41,13.41,12,17,15.59z";
                    IconColor = new SolidColorBrush(Color.FromRgb(244, 67, 54)); // Red
                    break;
            }
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            DragMove();
        }

        private void OK_Click(object sender, RoutedEventArgs e)
        {
            Result = MsgBoxResult.OK;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Result = MsgBoxResult.Cancel;
            Close();
        }

        private void Yes_Click(object sender, RoutedEventArgs e)
        {
            Result = MsgBoxResult.Yes;
            Close();
        }

        private void No_Click(object sender, RoutedEventArgs e)
        {
            Result = MsgBoxResult.No;
            Close();
        }
    }
}