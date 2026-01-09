using System;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GmtTestTool.ViewModels;

namespace GmtTestTool.Services.Infrastructure
{
    public class LayoutSerializationService
    {
        public string SerializeToXaml(FrameworkElement container)
        {
            if (container == null) return string.Empty;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<!-- GmtTestTool Layout Export -->");
            sb.AppendLine("<Canvas xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation");
            sb.AppendLine("        xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml");
            sb.AppendLine("        Width=\"" + container.ActualWidth + "\" Height=\"" + container.ActualHeight + ">");
            sb.AppendLine();

            if (container is ItemsControl itemsControl)
            {
                foreach (var item in itemsControl.Items)
                {
                    var containerItem = itemsControl.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
                    if (containerItem != null)
                    {
                        AppendElementXaml(sb, containerItem);
                    }
                }
            }
            else
            {
                int count = VisualTreeHelper.GetChildrenCount(container);
                for (int i = 0; i < count; i++)
                {
                    if (VisualTreeHelper.GetChild(container, i) is FrameworkElement child)
                    {
                        AppendElementXaml(sb, child);
                    }
                }
            }

            sb.AppendLine("</Canvas>");
            return sb.ToString();
        }

        private void AppendElementXaml(StringBuilder sb, FrameworkElement element)
        {
            double left = Canvas.GetLeft(element);
            double top = Canvas.GetTop(element);

            if (double.IsNaN(left)) left = 0;
            if (double.IsNaN(top)) top = 0;

            string typeName = element.GetType().Name;
            string displayName = "Unknown";
            string comment = "";

            if (element.DataContext is RegisterItemViewModel rivm)
            {
                displayName = rivm.Field?.Name ?? rivm.DisplayName ?? "Item";
                comment = " <!-- Field: " + displayName + " (Addr: " + rivm.AddressInfo + ") -->";
            }
            else if (element.DataContext != null)
            {
                displayName = element.DataContext.GetType().Name;
            }

            string safeName = SanitizeName(displayName);

            sb.Append("    <" + typeName + " x:Name=\"" + safeName + "_Container\" Canvas.Left=\"" + left.ToString("F1") + "\" Canvas.Top=\"" + top.ToString("F1") + "\" />" + comment);
            sb.AppendLine();
        }

        private string SanitizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Element";
            
            StringBuilder sbName = new StringBuilder();
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c) || c == '_')
                {
                    sbName.Append(c);
                }
                else
                {
                    sbName.Append('_');
                }
            }
            
            string result = sbName.ToString().Trim('_');
            if (string.IsNullOrEmpty(result)) return "Element";
            return char.IsDigit(result[0]) ? "ID_" + result : result;
        }
    }
}