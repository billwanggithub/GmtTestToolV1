using GmtTestTool.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace GmtTestTool.Views
{
    public class TestItemTemplateSelector : DataTemplateSelector
    {
        public required DataTemplate RegisterTemplate { get; set; }
        public required DataTemplate FieldTemplate { get; set; }
        public required DataTemplate ImageTemplate { get; set; }

        public override DataTemplate SelectTemplate(object item, DependencyObject container)
        {
            if (item is RegisterItemViewModel viewModel)
            {
                switch (viewModel.Type)
                {
                    case RegisterItemViewModel.ItemType.Register:
                        return RegisterTemplate;
                    case RegisterItemViewModel.ItemType.Field:
                        return FieldTemplate;
                    case RegisterItemViewModel.ItemType.Image:
                        return ImageTemplate;
                }
            }
            return base.SelectTemplate(item, container);
        }
    }
}
