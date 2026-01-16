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
    }
}
