using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GmtTestTool.ViewModels.Base
{
    /// <summary>
    /// Base class for the M8314 chip family.
    /// </summary>
    public abstract partial class M8314ViewModelBase : SpecificChipViewModelBase
    {
        // Add M8314 specific extended attributes here if needed in the future
        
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
