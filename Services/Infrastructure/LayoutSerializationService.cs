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

            // Find parents to check for hierarchy
            Viewbox? rootViewbox = FindParent<Viewbox>(container);
            Grid? parentGrid = FindParent<Grid>(container);

            if (rootViewbox != null)
            {
                sb.AppendFormat("<Viewbox xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"\n");
                sb.AppendFormat("         xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"\n");
                sb.AppendFormat("         Stretch=\"{0}\">\n", rootViewbox.Stretch);
            }
            else
            {
                sb.AppendLine("<Canvas xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"");
                sb.AppendLine("        xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"");
                sb.AppendFormat("        Width=\"{0}\" Height=\"{1}\">\n", container.ActualWidth, container.ActualHeight);
            }

            if (parentGrid != null)
            {
                sb.AppendFormat("    <Grid Width=\"{0}\" Height=\"{1}\" Background=\"{2}\">\n", 
                    parentGrid.ActualWidth > 0 ? parentGrid.ActualWidth : parentGrid.Width, 
                    parentGrid.ActualHeight > 0 ? parentGrid.ActualHeight : parentGrid.Height,
                    parentGrid.Background);
            }

            if (container is ItemsControl itemsControl)
            {
                sb.AppendFormat("        <{0} x:Name=\"{1}\">\n", container.GetType().Name, container.Name);
                foreach (var item in itemsControl.Items)
                {
                    FrameworkElement? target;
                    if (item is FrameworkElement directElement)
                    {
                        // 直接加入 XAML 的 ListBoxItem — 不需要 ContainerFromItem
                        target = directElement;
                    }
                    else
                    {
                        // 資料繫結項目 — 透過 ContainerFromItem 取得容器
                        target = itemsControl.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
                    }

                    if (target != null)
                    {
                        bool isDeleted = target.Visibility == Visibility.Collapsed;
                        AppendElementXaml(sb, target, "            ", isDeleted);
                    }
                }
                sb.AppendLine("        </" + container.GetType().Name + ">");
            }
            else
            {
                int count = VisualTreeHelper.GetChildrenCount(container);
                for (int i = 0; i < count; i++)
                {
                    if (VisualTreeHelper.GetChild(container, i) is FrameworkElement child)
                    {
                        AppendElementXaml(sb, child, "    ");
                    }
                }
            }

            if (parentGrid != null) sb.AppendLine("    </Grid>");
            if (rootViewbox != null) sb.AppendLine("</Viewbox>");
            else if (rootViewbox == null) sb.AppendLine("</Canvas>");

            return sb.ToString();
        }

        private T? FindParent<T>(DependencyObject child) where T : DependencyObject
        {
            DependencyObject parentObject = VisualTreeHelper.GetParent(child);
            if (parentObject == null) return null;
            if (parentObject is T parent) return parent;
            return FindParent<T>(parentObject);
        }

        private void AppendElementXaml(StringBuilder sb, FrameworkElement element, string indent, bool isDeleted = false)
        {
            double left = Canvas.GetLeft(element);
            double top = Canvas.GetTop(element);
            double width = element.ActualWidth;
            double height = element.ActualHeight;

            if (double.IsNaN(left)) left = 0;
            if (double.IsNaN(top)) top = 0;
            if (width <= 0) width = element.Width;
            if (height <= 0) height = element.Height;

            string typeName = element.GetType().Name;
            string explicitName = element.Name;
            string comment = "";

            // Try to find a meaningful description for the comment
            RegisterItemViewModel? rivm = element.DataContext as RegisterItemViewModel;
            if (rivm == null && element is ContentControl cc)
            {
                rivm = cc.Content as RegisterItemViewModel;
            }

            if (rivm != null)
            {
                if (rivm.Type == RegisterItemViewModel.ItemType.Field && rivm.Field != null)
                {
                    uint regAddr = (rivm.Register?.ParentPeripheral?.BaseAddress ?? 0) + (rivm.Register?.AddressOffset ?? 0);
                    comment = $" <!-- Field: {rivm.Field.Name} (Addr: [{regAddr:X2}:{rivm.Field.BitOffset:X2}]) -->";
                }
                else
                {
                    comment = $" <!-- Content: {rivm.DisplayName} -->";
                }
            }
            else
            {
                var namedChild = FindNamedChild(element);
                if (namedChild != null)
                {
                    comment = " <!-- Content: " + namedChild.GetType().Name + " -->";
                }
            }

            // Use the explicit x:Name from XAML if available, otherwise generate one
            string safeName = !string.IsNullOrEmpty(explicitName) ? explicitName : SanitizeName(typeName) + "_Container";

            string deleteNote = (isDeleted || element.Visibility == Visibility.Collapsed)
                ? " <!-- DELETED: remove this item from XAML -->" : "";

            sb.Append(indent + "<" + typeName + " x:Name=\"" + safeName + "\"");
            sb.Append(" Canvas.Left=\"" + left.ToString("F1") + "\"");
            sb.Append(" Canvas.Top=\"" + top.ToString("F1") + "\"");
            sb.Append(" Width=\"" + width.ToString("F1") + "\"");
            sb.Append(" Height=\"" + height.ToString("F1") + "\" />");
            sb.Append(comment);
            sb.Append(deleteNote);
            sb.AppendLine();
        }

        private FrameworkElement? FindNamedChild(DependencyObject parent)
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