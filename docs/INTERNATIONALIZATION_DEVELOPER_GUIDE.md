# Internationalization (i18n) Developer Guide

## Quick Reference for Adding Localized Strings

---

## 📚 Table of Contents

1. [Quick Start](#quick-start)
2. [Adding New Strings](#adding-new-strings)
3. [XAML Usage](#xaml-usage)
4. [Code-Behind Usage](#code-behind-usage)
5. [Best Practices](#best-practices)
6. [String Naming Conventions](#string-naming-conventions)
7. [Testing New Strings](#testing-new-strings)

---

## 🚀 Quick Start

### Architecture Overview

```
User clicks language menu
    ↓
LanguageService.CurrentLanguage = Language.English
    ↓
RegistryCache saves preference
    ↓
Remove old ResourceDictionary
    ↓
Load new ResourceDictionary (Strings.en-US.xaml)
    ↓
Fire PropertyChanged event
    ↓
UI updates (DynamicResource bindings refresh)
```

### Key Files

| File | Purpose |
|------|---------|
| `Services/Interfaces/ILanguageService.cs` | Interface definition |
| `Services/Infrastructure/LanguageService.cs` | Core implementation |
| `Resources/Languages/Strings.en-US.xaml` | English strings |
| `Resources/Languages/Strings.zh-TW.xaml` | Traditional Chinese (繁體中文) |
| `Resources/Languages/Strings.zh-CN.xaml` | Simplified Chinese (简体中文) - Default |

---

## ➕ Adding New Strings

### Step 1: Add to All Language Files

You **MUST** add the same key to all 3 language files.

**Strings.en-US.xaml**:
```xml
<sys:String x:Key="Settings_Theme">Theme</sys:String>
<sys:String x:Key="Settings_DarkMode">Dark Mode</sys:String>
```

**Strings.zh-TW.xaml**:
```xml
<sys:String x:Key="Settings_Theme">主題</sys:String>
<sys:String x:Key="Settings_DarkMode">深色模式</sys:String>
```

**Strings.zh-CN.xaml**:
```xml
<sys:String x:Key="Settings_Theme">主题</sys:String>
<sys:String x:Key="Settings_DarkMode">深色模式</sys:String>
```

### Step 2: Use in XAML or Code

**XAML**:
```xml
<TextBlock Text="{DynamicResource Settings_Theme}"/>
```

**Code**:
```csharp
var theme = _languageService.GetString("Settings_Theme");
```

---

## 🎨 XAML Usage

### Basic Binding

```xml
<!-- ✅ Correct: DynamicResource for runtime updates -->
<TextBlock Text="{DynamicResource Button_Save}"/>

<!-- ❌ Wrong: StaticResource won't update on language change -->
<TextBlock Text="{StaticResource Button_Save}"/>
```

### MenuItem Headers

```xml
<MenuItem Header="{DynamicResource Menu_File}">
    <MenuItem Header="{DynamicResource Menu_SaveConfig}" Command="{Binding SaveCommand}"/>
    <MenuItem Header="{DynamicResource Menu_LoadConfig}" Command="{Binding LoadCommand}"/>
</MenuItem>
```

### Button Content

```xml
<!-- Simple button -->
<Button Content="{DynamicResource Button_Apply}" Command="{Binding ApplyCommand}"/>

<!-- Button with icon -->
<Button Command="{Binding SaveCommand}">
    <StackPanel Orientation="Horizontal">
        <TextBlock FontFamily="Segoe MDL2 Assets" Text="&#xE74E;" Margin="0,0,5,0"/>
        <TextBlock Text="{DynamicResource Button_Save}"/>
    </StackPanel>
</Button>
```

### TextBlock Text

```xml
<!-- Label -->
<TextBlock Text="{DynamicResource Label_DeviceAddress}"/>

<!-- With formatting -->
<TextBlock>
    <Run Text="{DynamicResource Label_Status}"/>
    <Run Text=": "/>
    <Run Text="{Binding StatusText}"/>
</TextBlock>
```

### ToolTip

```xml
<Button ToolTip="{DynamicResource Tooltip_RefreshDevices}"
        Command="{Binding RefreshCommand}">
    <TextBlock FontFamily="Segoe MDL2 Assets" Text="&#xE72C;"/>
</Button>
```

### Window Title

```xml
<Window Title="{DynamicResource Window_Settings_Title}">
```

### Placeholder Text (Watermark)

```xml
<!-- Using attached property (if available) -->
<TextBox helpers:TextBoxHelper.Watermark="{DynamicResource Placeholder_EnterAddress}"/>
```

---

## 💻 Code-Behind Usage

### In ViewModels

#### 1. Inject ILanguageService

```csharp
public partial class MyViewModel : ObservableObject
{
    private readonly ILanguageService _languageService;

    public MyViewModel(ILanguageService languageService)
    {
        _languageService = languageService;
    }
}
```

#### 2. Get Simple String

```csharp
string message = _languageService.GetString("Message_SaveSuccess");
CustomMessageBox.Show(message, "Information", MsgBoxButton.OK, MsgBoxImage.Information);
```

#### 3. Get Formatted String

```csharp
// Resource file contains: "File saved successfully to: {0}"
string message = _languageService.GetString("Message_FileSaved", filePath);

// With multiple parameters: "Processed {0} items in {1} seconds"
string status = _languageService.GetString("Status_ProcessingComplete", count, elapsedSeconds);
```

#### 4. Get String for Property Binding

```csharp
// ❌ Wrong: Static property won't update on language change
public string StatusText => _languageService.GetString("Status_Ready");

// ✅ Correct: Subscribe to language change and update property
[ObservableProperty]
private string _statusText;

public MyViewModel(ILanguageService languageService)
{
    _languageService = languageService;
    UpdateLocalizedStrings();

    // Subscribe to language changes
    _languageService.PropertyChanged += (s, e) =>
    {
        if (e.PropertyName == nameof(ILanguageService.CurrentLanguage))
        {
            UpdateLocalizedStrings();
        }
    };
}

private void UpdateLocalizedStrings()
{
    StatusText = _languageService.GetString("Status_Ready");
    // Update other localized properties...
}
```

### In MessageBox Calls

#### Before (Hard-coded)
```csharp
CustomMessageBox.Show("沒有符合條件的訊息可複製", "提示", MsgBoxButton.OK, MsgBoxImage.Information);
```

#### After (Localized)
```csharp
CustomMessageBox.Show(
    _languageService.GetString("Message_NoMatchingMessages"),
    _languageService.GetString("Dialog_Information"),
    MsgBoxButton.OK,
    MsgBoxImage.Information);
```

### Error Handling with Localization

```csharp
try
{
    await SaveFileAsync(filePath);
    _logger.Information(_languageService.GetString("Info_FileSavedSuccessfully", filePath));
}
catch (IOException ex)
{
    _logger.Exception(_languageService.GetString("Error_FileSaveFailed"), ex);
    CustomMessageBox.Show(
        _languageService.GetString("Error_FileSaveFailed"),
        _languageService.GetString("Dialog_Error"),
        MsgBoxButton.OK,
        MsgBoxImage.Error);
}
```

---

## 📏 Best Practices

### 1. Always Use DynamicResource in XAML

```xml
<!-- ✅ Correct -->
<TextBlock Text="{DynamicResource Label_Name}"/>

<!-- ❌ Wrong -->
<TextBlock Text="{StaticResource Label_Name}"/>
```

**Why?** StaticResource is resolved once at load time. DynamicResource updates when the resource changes (language switch).

### 2. Group Related Strings

Organize strings by category using comments:

```xml
<!-- ========================================
     I2C Configuration
     ======================================== -->
<sys:String x:Key="I2C_Title">I2C Configuration</sys:String>
<sys:String x:Key="I2C_Clock">Clock (Hz)</sys:String>
<sys:String x:Key="I2C_DeviceAddress">Device Address</sys:String>
```

### 3. Use Consistent Key Naming

See [String Naming Conventions](#string-naming-conventions) below.

### 4. Handle Missing Translations Gracefully

The LanguageService already implements fallback:

```csharp
public string GetString(string key)
{
    if (_strings.TryGetValue(key, out var value))
        return value;

    // Fallback: return key in brackets for debugging
    _logger.Warning($"Missing translation key: {key}");
    return $"[{key}]";
}
```

If you see `[KeyName]` in the UI, it means the key is missing from the current language file.

### 5. Test All Languages

After adding new strings, test in all 3 languages:
1. Switch to English - verify text appears correctly
2. Switch to Traditional Chinese - verify text appears correctly
3. Switch to Simplified Chinese - verify text appears correctly

---

## 🏷️ String Naming Conventions

### Pattern: `Category_Subcategory_Element`

| Category | Usage | Example Keys |
|----------|-------|--------------|
| **Menu_** | Main menu items | `Menu_File`, `Menu_Tools`, `Menu_Language` |
| **Button_** | Button labels | `Button_OK`, `Button_Cancel`, `Button_Apply` |
| **Label_** | Form labels | `Label_Name`, `Label_Value`, `Label_Address` |
| **Dialog_** | Dialog titles | `Dialog_Error`, `Dialog_Warning`, `Dialog_Success` |
| **Message_** | User messages | `Message_SaveSuccess`, `Message_NoResults` |
| **Error_** | Error messages | `Error_ConnectionFailed`, `Error_FileNotFound` |
| **Info_** | Information messages | `Info_ConnectedSuccessfully`, `Info_ProcessComplete` |
| **Status_** | Status bar text | `StatusBar_Ready`, `StatusBar_Loading` |
| **Tooltip_** | Tooltips | `Tooltip_Refresh`, `Tooltip_Save` |
| **Placeholder_** | Textbox watermarks | `Placeholder_EnterName`, `Placeholder_Search` |

### Feature-Specific Prefixes

| Feature | Prefix | Example Keys |
|---------|--------|--------------|
| I2C Configuration | `I2C_` | `I2C_Clock`, `I2C_DeviceAddress` |
| UART Configuration | `UART_` | `UART_BaudRate`, `UART_DataBits` |
| PWM Configuration | `PWM_` | `PWM_Frequency`, `PWM_DutyCycle` |
| GPIO Configuration | `GPIO_` | `GPIO_Pin`, `GPIO_Direction` |
| Register View | `RegisterView_` | `RegisterView_Peripheral`, `RegisterView_Register` |
| USB Connection | `USB_` | `USB_Device`, `USB_Status` |
| Firmware Update | `Firmware_` | `Firmware_Update`, `Firmware_CurrentVersion` |
| Console Window | `Console_` | `Console_Clear`, `Console_Filter` |

### Examples

```xml
<!-- Good: Clear hierarchy -->
<sys:String x:Key="I2C_Configuration_Title">I2C Configuration</sys:String>
<sys:String x:Key="I2C_Basic_Settings">Basic Settings</sys:String>
<sys:String x:Key="I2C_Advanced_Settings">Advanced Settings</sys:String>

<!-- Good: Consistent button naming -->
<sys:String x:Key="Button_Save">Save</sys:String>
<sys:String x:Key="Button_Load">Load</sys:String>
<sys:String x:Key="Button_Apply">Apply</sys:String>

<!-- Bad: Inconsistent naming -->
<sys:String x:Key="SaveBtn">Save</sys:String>
<sys:String x:Key="load_button">Load</sys:String>
<sys:String x:Key="APPLY">Apply</sys:String>
```

---

## 🧪 Testing New Strings

### Step 1: Add String to Resource Files

Add to all 3 files with appropriate translations.

### Step 2: Rebuild Project

```bash
dotnet build
```

Check for XAML compilation errors.

### Step 3: Test in Application

1. Run application
2. Switch to each language
3. Verify string appears correctly in all languages
4. Check for `[KeyName]` placeholders (indicates missing translation)

### Step 4: Test Edge Cases

- **Long text**: Does it overflow the UI?
- **Special characters**: Test with accents, symbols, CJK characters
- **Formatting**: Test with {0}, {1} parameters
- **Empty strings**: What happens if translation is empty?

---

## 🔧 Troubleshooting

### Issue: String Shows as `[KeyName]`

**Cause**: Key missing from current language file

**Solution**:
1. Check all 3 resource files have the key
2. Verify spelling matches exactly (case-sensitive)
3. Rebuild project

### Issue: String Doesn't Update When Switching Languages

**Cause**: Using `StaticResource` instead of `DynamicResource`

**Solution**:
```xml
<!-- Change from StaticResource -->
<TextBlock Text="{StaticResource Label_Name}"/>

<!-- To DynamicResource -->
<TextBlock Text="{DynamicResource Label_Name}"/>
```

### Issue: Format String Throws Exception

**Cause**: Mismatch between format parameters and arguments

**Solution**:
```csharp
// ❌ Wrong: Resource has {0}, but no argument provided
_languageService.GetString("Message_FileSaved") // Exception!

// ✅ Correct: Provide matching arguments
_languageService.GetString("Message_FileSaved", filePath)
```

---

## 📊 Current Localization Coverage

### ✅ Fully Localized (200+ strings)

- Main menu (File, Tools, View, Help, Language)
- Common buttons (OK, Cancel, Apply, Save, Load, Delete, etc.)
- Common labels (Name, Value, Address, Type, Status)
- Dialog titles (Error, Warning, Information, Success)
- Status bar text
- Register view terminology
- I2C/UART/PWM/GPIO configuration labels
- Console window
- USB connection
- Firmware update
- Error messages
- Operation modes
- Language names

### ⏳ Not Yet Localized

These areas still have hard-coded text:

- Most RegisterViewUserControl UI elements
- Dialog window content (edit dialogs, confirmation messages)
- Chip-specific views (M8322CA, G8202P, etc.)
- Test view specific controls
- MessageBox content in ViewModels (partially done)
- Validation error messages
- Tooltip text (mostly not yet done)

---

## 🎯 Adding a Complete Feature (Example)

Let's add localization for a new "Settings" window:

### Step 1: Plan String Keys

```
Settings_Title
Settings_General
Settings_Appearance
Settings_Theme
Settings_Language
Settings_DarkMode
Settings_AutoSave
Button_ResetDefaults
Message_SettingsSaved
```

### Step 2: Add to en-US

```xml
<!-- Settings Window -->
<sys:String x:Key="Settings_Title">Settings</sys:String>
<sys:String x:Key="Settings_General">General</sys:String>
<sys:String x:Key="Settings_Appearance">Appearance</sys:String>
<sys:String x:Key="Settings_Theme">Theme</sys:String>
<sys:String x:Key="Settings_Language">Language</sys:String>
<sys:String x:Key="Settings_DarkMode">Dark Mode</sys:String>
<sys:String x:Key="Settings_AutoSave">Auto Save</sys:String>
<sys:String x:Key="Button_ResetDefaults">Reset to Defaults</sys:String>
<sys:String x:Key="Message_SettingsSaved">Settings saved successfully</sys:String>
```

### Step 3: Add to zh-TW

```xml
<!-- 設定視窗 -->
<sys:String x:Key="Settings_Title">設定</sys:String>
<sys:String x:Key="Settings_General">一般</sys:String>
<sys:String x:Key="Settings_Appearance">外觀</sys:String>
<sys:String x:Key="Settings_Theme">主題</sys:String>
<sys:String x:Key="Settings_Language">語言</sys:String>
<sys:String x:Key="Settings_DarkMode">深色模式</sys:String>
<sys:String x:Key="Settings_AutoSave">自動儲存</sys:String>
<sys:String x:Key="Button_ResetDefaults">重設為預設值</sys:String>
<sys:String x:Key="Message_SettingsSaved">設定已成功儲存</sys:String>
```

### Step 4: Add to zh-CN

```xml
<!-- 设置窗口 -->
<sys:String x:Key="Settings_Title">设置</sys:String>
<sys:String x:Key="Settings_General">常规</sys:String>
<sys:String x:Key="Settings_Appearance">外观</sys:String>
<sys:String x:Key="Settings_Theme">主题</sys:String>
<sys:String x:Key="Settings_Language">语言</sys:String>
<sys:String x:Key="Settings_DarkMode">深色模式</sys:String>
<sys:String x:Key="Settings_AutoSave">自动保存</sys:String>
<sys:String x:Key="Button_ResetDefaults">重置为默认值</sys:String>
<sys:String x:Key="Message_SettingsSaved">设置已成功保存</sys:String>
```

### Step 5: Use in XAML

```xml
<Window Title="{DynamicResource Settings_Title}">
    <TabControl>
        <TabItem Header="{DynamicResource Settings_General}">
            <!-- General settings -->
        </TabItem>
        <TabItem Header="{DynamicResource Settings_Appearance}">
            <StackPanel>
                <TextBlock Text="{DynamicResource Settings_Theme}"/>
                <ComboBox/>

                <CheckBox Content="{DynamicResource Settings_DarkMode}"/>
                <CheckBox Content="{DynamicResource Settings_AutoSave}"/>
            </StackPanel>
        </TabItem>
    </TabControl>

    <Button Content="{DynamicResource Button_ResetDefaults}"
            Command="{Binding ResetCommand}"/>
</Window>
```

### Step 6: Use in ViewModel

```csharp
[RelayCommand]
private async Task SaveSettings()
{
    try
    {
        await _settingsService.SaveAsync();
        CustomMessageBox.Show(
            _languageService.GetString("Message_SettingsSaved"),
            _languageService.GetString("Dialog_Success"),
            MsgBoxButton.OK,
            MsgBoxImage.Information);
    }
    catch (Exception ex)
    {
        _logger.Exception("Failed to save settings", ex);
    }
}
```

---

## 📞 Need Help?

1. **Check existing strings**: Look at `Strings.en-US.xaml` for examples
2. **Follow naming conventions**: Use consistent prefixes
3. **Test in all languages**: Verify translations are correct
4. **Use fallback**: Missing keys will show as `[KeyName]` for debugging

---

**Last Updated**: 2026-02-03
**Version**: 1.0.9530.464
**Author**: Development Team
