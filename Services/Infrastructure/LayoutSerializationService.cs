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
            sb.AppendLine("        xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"");
            sb.AppendLine("        Width=\"" + container.ActualWidth + "\" Height=\"" + container.ActualHeight + "\">");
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
            double width = element.ActualWidth;
            double height = element.ActualHeight;

            if (double.IsNaN(left)) left = 0;
            if (double.IsNaN(top)) top = 0;

            string typeName = element.GetType().Name;
            string displayName = "Unknown";
            string comment = "";

            // Try to find a meaningful name
            // 1. Check DataContext or Content for RegisterItemViewModel
            RegisterItemViewModel rivm = element.DataContext as RegisterItemViewModel;
            if (rivm == null && element is ContentControl cc)
            {
                rivm = cc.Content as RegisterItemViewModel;
            }

            if (rivm != null)
            {
                displayName = rivm.Field?.Name ?? rivm.DisplayName ?? "Item";
                comment = " <!-- Field: " + displayName + " (Addr: " + rivm.AddressInfo + ") -->";
            }
            else
            {
                // 2. Try to see if there is a named functional child inside (e.g., WpfPlot)
                var namedChild = FindNamedChild(element);
                if (namedChild != null)
                {
                    displayName = namedChild.Name;
                    comment = " <!-- Content: " + namedChild.GetType().Name + " -->";
                }
                else
                {
                    // 3. Fallback
                    displayName = typeName;
                }
            }

            string safeName = SanitizeName(displayName);

            sb.Append("    <" + typeName + " x:Name=\"" + safeName + "_Container\"");
            sb.Append(" Canvas.Left=\"" + left.ToString("F1") + "\"");
            sb.Append(" Canvas.Top=\"" + top.ToString("F1") + "\"");
            sb.Append(" Width=\"" + width.ToString("F1") + "\"");
            sb.Append(" Height=\"" + height.ToString("F1") + "\" />");
            sb.Append(comment);
            sb.AppendLine();
        }

        private FrameworkElement FindNamedChild(DependencyObject parent)
        {
            if (parent == null) return null;

            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is FrameworkElement fe && !string.IsNullOrEmpty(fe.Name))
                {
                    // Ignore internal template parts and generic names
                    if (fe.Name != "OuterBorder" && 
                        fe.Name != "ResizeThumb" && 
                        fe.Name != "ContentPresenter" && 
                        fe.Name != "templateRoot" &&
                        !fe.Name.StartsWith("PART_"))
                    {
                        return fe;
                    }
                }
                
                var found = FindNamedChild(child);
                if (found != null) return found;
            }
            return null;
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