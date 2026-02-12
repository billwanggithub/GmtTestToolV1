using CommunityToolkit.Mvvm.ComponentModel;
using GmtTestTool.Interfaces;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels.Base
{
    /// <summary>
    /// Abstract base class for specific chip ViewModels, providing basic 
    /// implementations for ISpecificChipViewModel and IChipSnapshotExtender.
    /// </summary>
    public abstract partial class SpecificChipViewModelBase : ObservableObject, ISpecificChipViewModel, IChipSnapshotExtender
    {
        public abstract string ChipName { get; }

        [ObservableProperty]
        private IRegisterViewViewModel? _registerView;

        /// <summary>
        /// Proxy for RegisterView.AllowEditReadOnly so that RegisterTemplates
        /// can resolve it via DataContext.AllowEditReadOnly on ancestor UserControl.
        /// </summary>
        public bool AllowEditReadOnly => RegisterView?.AllowEditReadOnly ?? true;

        [ObservableProperty]
        private int _selectedInnerTabIndex;

        [ObservableProperty]
        private bool _isFaultFlagsExpanded;

        [ObservableProperty]
        private bool _isBypassFlagsExpanded;

        [ObservableProperty]
        private bool _isPgSelExpanded;

        [ObservableProperty]
        private bool _isVddExpanded;

        public virtual IDictionary<string, object?> GetExtendedAttributes()
        {
            return new Dictionary<string, object?>();
        }

        public virtual void ApplyExtendedAttributes(IDictionary<string, object?> attributes)
        {
        }

        public virtual Task OnPostLoadActionAsync()
        {
            return Task.CompletedTask;
        }

        public virtual IDictionary<string, string> GetExtendedAttributeDefinitions()
        {
            return new Dictionary<string, string>();
        }

        /// <summary>
        /// Force RegisterView property change notification
        /// (Used when becoming active tab in multi-chip mode to refresh DataTemplate binding)
        /// </summary>
        public void NotifyRegisterViewChanged()
        {
            OnPropertyChanged(nameof(RegisterView));
        }
    }
}
