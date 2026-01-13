I have fixed the crash when clicking the "Registers" tab.

**Cause:**
The `RegisterViewUserControl.xaml` (used by the Registers tab) was referencing a StaticResource named `TreeViewItemStyle`, but this style was missing from the `Resources/ControlStyles.xaml` file (it had a placeholder comment but no definition). This caused a `System.Windows.StaticResourceExtension.ProvideValue` exception at runtime.

**Fix:**
I added a complete definition for `TreeViewItemStyle` and its dependency `ExpandCollapseToggleStyle` to `Resources/ControlStyles.xaml`.

**Verification:**
The project builds successfully. You should now be able to open the Registers tab without crashing.