using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;

namespace GmtTestTool.ViewModels.Base
{
    /// <summary>
    /// Base class for the M8160 chip family.
    /// </summary>
    public abstract partial class M8160ViewModelBase : SpecificChipViewModelBase
    {
        public override IDictionary<string, object?> GetExtendedAttributes()
        {
            return base.GetExtendedAttributes();
        }

        public override void ApplyExtendedAttributes(IDictionary<string, object?> attributes)
        {
            base.ApplyExtendedAttributes(attributes);
        }
    }
}
