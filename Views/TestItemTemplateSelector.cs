using GmtTestTool.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace GmtTestTool.Views
{
    public class TestItemTemplateSelector : DataTemplateSelector
    {
        public DataTemplate? RegisterTemplate { get; set; }
        public DataTemplate? FieldTemplate { get; set; }
        public DataTemplate? ImageTemplate { get; set; }
        public DataTemplate? PlotTemplate { get; set; }

        public override DataTemplate SelectTemplate(object item, DependencyObject container)
        {
            if (item is RegisterItemViewModel viewModel)
            {
                switch (viewModel.Type)
                {
                    case RegisterItemViewModel.ItemType.Register:
                        return RegisterTemplate ?? base.SelectTemplate(item, container);
                    case RegisterItemViewModel.ItemType.Field:
                        return FieldTemplate ?? base.SelectTemplate(item, container);
                    case RegisterItemViewModel.ItemType.Image:
                        return ImageTemplate ?? base.SelectTemplate(item, container);
                    case RegisterItemViewModel.ItemType.Plot:
                        return PlotTemplate ?? base.SelectTemplate(item, container);
                }
            }
            return base.SelectTemplate(item, container);
        }
    }
}
