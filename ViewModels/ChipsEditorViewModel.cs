using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Views.Dialogs;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace GmtTestTool.ViewModels;

/// <summary>
/// 晶片編輯器的主 ViewModel
/// </summary>
public partial class ChipsEditorViewModel : ObservableObject
{
    private readonly ILogger _logger;

    /// <summary>
    /// TreeView 根節點集合
    /// </summary>
    public ObservableCollection<ChipTreeItemViewModel> TreeRoot { get; set; } = new();

    /// <summary>
    /// Devices 資料（Model 層）
    /// </summary>
    public ObservableCollection<DeviceModel> Devices { get; set; } = new();

    /// <summary>
    /// 當前選中的項目
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditSelectedItemCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectedItemCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddPeripheralCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddRegisterCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddFieldCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveDownCommand))]
    [NotifyCanExecuteChangedFor(nameof(SortByNameCommand))]
    [NotifyCanExecuteChangedFor(nameof(SortByAddressCommand))]
    private ChipTreeItemViewModel? _selectedItem;

    /// <summary>
    /// 當前載入的檔案路徑
    /// </summary>
    [ObservableProperty]
    private string _currentFilePath = string.Empty;

    /// <summary>
    /// 狀態訊息
    /// </summary>
    [ObservableProperty]
    private string _statusMessage = "就緒";

    /// <summary>
    /// 建構子
    /// </summary>
    public ChipsEditorViewModel(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 載入 JSON 檔案
    /// </summary>
    [RelayCommand]
    private void LoadJsonFile()
    {
        string chipsFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips");
        var dialog = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            Title = "選擇 JSON 檔案",
            InitialDirectory = Directory.Exists(chipsFolder) ? chipsFolder : AppDomain.CurrentDomain.BaseDirectory
        };

        if (dialog.ShowDialog() == true)
        {
            LoadFromFile(dialog.FileName);
        }
    }

    /// <summary>
    /// 從檔案載入
    /// </summary>
    private void LoadFromFile(string filePath)
    {
        try
        {
            var jsonText = File.ReadAllText(filePath);
            var deviceData = JsonConvert.DeserializeObject<DeviceData>(jsonText);

            if (deviceData?.Devices == null || deviceData.Devices.Count == 0)
            {
                // 嘗試單一晶片格式
                var singleChip = JsonConvert.DeserializeObject<ChipData>(jsonText);
                if (singleChip != null)
                {
                    deviceData = new DeviceData
                    {
                        Devices = new System.Collections.Generic.List<DeviceInfo>
                        {
                            new DeviceInfo
                            {
                                Name = "DefaultDevice",
                                Chips = new System.Collections.Generic.List<ChipData> { singleChip }
                            }
                        }
                    };
                }
            }

            if (deviceData == null)
            {
                StatusMessage = "無法解析 JSON 檔案";
                return;
            }

            // 清空現有資料
            Devices.Clear();
            TreeRoot.Clear();

            // 載入資料
            foreach (var deviceInfo in deviceData.Devices)
            {
                var device = ConvertFromJsonDeviceInfo(deviceInfo);
                Devices.Add(device);
                TreeRoot.Add(ChipTreeItemViewModel.FromDevice(device));
            }

            CurrentFilePath = filePath;
            StatusMessage = $"成功載入 {Devices.Count} 個 Device";
            _logger.Information($"載入 JSON 檔案: {filePath}");
        }
        catch (Exception ex)
        {
            StatusMessage = $"載入失敗: {ex.Message}";
            _logger.Error($"載入 JSON 檔案失敗: {ex.Message}");
        }
    }

    /// <summary>
    /// 儲存 JSON 檔案
    /// </summary>
    [RelayCommand]
    private void SaveJsonFile()
    {
        if (string.IsNullOrEmpty(CurrentFilePath))
        {
            SaveAsJsonFile();
            return;
        }

        SaveToFile(CurrentFilePath);
    }

    /// <summary>
    /// 另存為 JSON 檔案
    /// </summary>
    [RelayCommand]
    private void SaveAsJsonFile()
    {
        string chipsFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips");
        var dialog = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            Title = "儲存 JSON 檔案",
            InitialDirectory = Directory.Exists(chipsFolder) ? chipsFolder : AppDomain.CurrentDomain.BaseDirectory,
            FileName = string.IsNullOrEmpty(CurrentFilePath) ? "output.json" : Path.GetFileName(CurrentFilePath)
        };

        if (dialog.ShowDialog() == true)
        {
            SaveToFile(dialog.FileName);
        }
    }

    /// <summary>
    /// 儲存到檔案
    /// </summary>
    private void SaveToFile(string filePath)
    {
        try
        {
            var deviceData = ConvertToJsonDeviceData();

            var jsonSettings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver(),
                NullValueHandling = NullValueHandling.Ignore
            };

            var jsonText = JsonConvert.SerializeObject(deviceData, jsonSettings);
            File.WriteAllText(filePath, jsonText);

            CurrentFilePath = filePath;
            StatusMessage = $"成功儲存到 {Path.GetFileName(filePath)}";
            _logger.Information($"儲存 JSON 檔案: {filePath}");
        }
        catch (Exception ex)
        {
            StatusMessage = $"儲存失敗: {ex.Message}";
            _logger.Error($"儲存 JSON 檔案失敗: {ex.Message}");
        }
    }

    // ===== CRUD 命令 =====

    /// <summary>
    /// 新增 Device
    /// </summary>
    [RelayCommand]
    private void AddDevice()
    {
        var viewModel = new DeviceEditDialogViewModel();
        var dialog = new DeviceEditDialog(viewModel) { Owner = System.Windows.Application.Current.MainWindow };

        if (dialog.ShowDialog() == true)
        {
            var device = new DeviceModel();
            viewModel.ApplyTo(device);

            Devices.Add(device);
            TreeRoot.Add(ChipTreeItemViewModel.FromDevice(device));

            StatusMessage = $"新增 Device: {device.Name}";
            _logger.Information($"新增 Device: {device.Name}");
        }
    }

    /// <summary>
    /// 新增 Chip
    /// </summary>
    [RelayCommand]
    private void AddChip()
    {
        if (SelectedItem == null) return;

        // 找到所屬的 Device
        DeviceModel? targetDevice = null;
        if (SelectedItem.Type == ChipTreeItemViewModel.ItemType.Device)
        {
            targetDevice = SelectedItem.Device;
        }
        else if (SelectedItem.Type == ChipTreeItemViewModel.ItemType.Chip)
        {
            targetDevice = SelectedItem.Chip?.ParentDevice;
        }

        if (targetDevice == null)
        {
            StatusMessage = "請選擇 Device 或 Chip 節點";
            return;
        }

        var viewModel = new ChipEditDialogViewModel();
        var dialog = new ChipEditDialog(viewModel) { Owner = System.Windows.Application.Current.MainWindow };

        if (dialog.ShowDialog() == true)
        {
            var chip = new ChipModel { ParentDevice = targetDevice };
            viewModel.ApplyTo(chip);

            targetDevice.Chips.Add(chip);

            // 重建 TreeView
            RebuildTree();

            StatusMessage = $"新增 Chip: {chip.Name}";
            _logger.Information($"新增 Chip: {chip.Name}");
        }
    }

    /// <summary>
    /// 新增 Peripheral
    /// </summary>
    [RelayCommand]
    private void AddPeripheral()
    {
        if (SelectedItem == null) return;

        // 找到所屬的 Chip
        ChipModel? targetChip = null;
        if (SelectedItem.Type == ChipTreeItemViewModel.ItemType.Chip)
        {
            targetChip = SelectedItem.Chip;
        }
        else if (SelectedItem.Type == ChipTreeItemViewModel.ItemType.Peripheral)
        {
            targetChip = FindParentChip(SelectedItem);
        }

        if (targetChip == null)
        {
            StatusMessage = "請選擇 Chip 或 Peripheral 節點";
            return;
        }

        var viewModel = new PeripheralEditDialogViewModel();
        var dialog = new PeripheralEditDialog(viewModel) { Owner = System.Windows.Application.Current.MainWindow };

        if (dialog.ShowDialog() == true)
        {
            var peripheral = new PeripheralModel();
            viewModel.ApplyTo(peripheral);

            targetChip.Peripherals.Add(peripheral);

            // 重建 TreeView
            RebuildTree();

            StatusMessage = $"新增 Peripheral: {peripheral.Name}";
            _logger.Information($"新增 Peripheral: {peripheral.Name}");
        }
    }

    /// <summary>
    /// 新增 Register
    /// </summary>
    [RelayCommand]
    private void AddRegister()
    {
        if (SelectedItem == null) return;

        PeripheralModel? targetPeripheral = null;
        if (SelectedItem.Type == ChipTreeItemViewModel.ItemType.Peripheral)
        {
            targetPeripheral = SelectedItem.Peripheral;
        }
        else if (SelectedItem.Type == ChipTreeItemViewModel.ItemType.Register)
        {
            targetPeripheral = FindParentPeripheral(SelectedItem);
        }

        if (targetPeripheral == null)
        {
            StatusMessage = "請選擇 Peripheral 或 Register 節點";
            return;
        }

        var viewModel = new RegisterEditDialogViewModel();
        var dialog = new RegisterEditDialog(viewModel) { Owner = System.Windows.Application.Current.MainWindow };

        if (dialog.ShowDialog() == true)
        {
            var register = new RegisterModel();
            viewModel.ApplyTo(register);

            targetPeripheral.Registers.Add(register);

            // 重建 TreeView
            RebuildTree();

            StatusMessage = $"新增 Register: {register.Name}";
            _logger.Information($"新增 Register: {register.Name}");
        }
    }

    /// <summary>
    /// 新增 Field
    /// </summary>
    [RelayCommand]
    private void AddField()
    {
        if (SelectedItem == null) return;

        RegisterModel? targetRegister = null;
        if (SelectedItem.Type == ChipTreeItemViewModel.ItemType.Register)
        {
            targetRegister = SelectedItem.Register;
        }
        else if (SelectedItem.Type == ChipTreeItemViewModel.ItemType.Field)
        {
            targetRegister = SelectedItem.Register;
        }

        if (targetRegister == null)
        {
            StatusMessage = "請選擇 Register 或 Field 節點";
            return;
        }

        var viewModel = new FieldEditDialogViewModel();
        var dialog = new FieldEditDialog(viewModel) { Owner = System.Windows.Application.Current.MainWindow };

        if (dialog.ShowDialog() == true)
        {
            var field = new FieldModel();
            viewModel.ApplyTo(field);

            targetRegister.Fields.Add(field);

            // 重建 TreeView
            RebuildTree();

            StatusMessage = $"新增 Field: {field.Name}";
            _logger.Information($"新增 Field: {field.Name}");
        }
    }

    /// <summary>
    /// 編輯選中項目
    /// </summary>
    [RelayCommand]
    private void EditSelectedItem()
    {
        if (SelectedItem == null) return;

        switch (SelectedItem.Type)
        {
            case ChipTreeItemViewModel.ItemType.Device:
                EditDevice();
                break;
            case ChipTreeItemViewModel.ItemType.Chip:
                EditChip();
                break;
            case ChipTreeItemViewModel.ItemType.Peripheral:
                EditPeripheral();
                break;
            case ChipTreeItemViewModel.ItemType.Register:
                EditRegister();
                break;
            case ChipTreeItemViewModel.ItemType.Field:
                EditField();
                break;
        }
    }

    private void EditDevice()
    {
        if (SelectedItem?.Device == null) return;

        var viewModel = new DeviceEditDialogViewModel(SelectedItem.Device);
        var dialog = new DeviceEditDialog(viewModel) { Owner = System.Windows.Application.Current.MainWindow };

        if (dialog.ShowDialog() == true)
        {
            viewModel.ApplyTo(SelectedItem.Device);
            StatusMessage = $"已編輯 Device: {SelectedItem.Device.Name}";
            _logger.Information($"編輯 Device: {SelectedItem.Device.Name}");
        }
    }

    private void EditChip()
    {
        if (SelectedItem?.Chip == null) return;

        var viewModel = new ChipEditDialogViewModel(SelectedItem.Chip);
        var dialog = new ChipEditDialog(viewModel) { Owner = System.Windows.Application.Current.MainWindow };

        if (dialog.ShowDialog() == true)
        {
            viewModel.ApplyTo(SelectedItem.Chip);
            StatusMessage = $"已編輯 Chip: {SelectedItem.Chip.Name}";
            _logger.Information($"編輯 Chip: {SelectedItem.Chip.Name}");
        }
    }

    private void EditPeripheral()
    {
        if (SelectedItem?.Peripheral == null) return;

        var viewModel = new PeripheralEditDialogViewModel(SelectedItem.Peripheral);
        var dialog = new PeripheralEditDialog(viewModel) { Owner = System.Windows.Application.Current.MainWindow };

        if (dialog.ShowDialog() == true)
        {
            viewModel.ApplyTo(SelectedItem.Peripheral);
            StatusMessage = $"已編輯 Peripheral: {SelectedItem.Peripheral.Name}";
            _logger.Information($"編輯 Peripheral: {SelectedItem.Peripheral.Name}");
        }
    }

    private void EditRegister()
    {
        if (SelectedItem?.Register == null) return;

        var viewModel = new RegisterEditDialogViewModel(SelectedItem.Register);
        var dialog = new RegisterEditDialog(viewModel) { Owner = System.Windows.Application.Current.MainWindow };

        if (dialog.ShowDialog() == true)
        {
            viewModel.ApplyTo(SelectedItem.Register);
            StatusMessage = $"已編輯 Register: {SelectedItem.Register.Name}";
            _logger.Information($"編輯 Register: {SelectedItem.Register.Name}");
        }
    }

    private void EditField()
    {
        if (SelectedItem?.Field == null) return;

        var viewModel = new FieldEditDialogViewModel(SelectedItem.Field);
        var dialog = new FieldEditDialog(viewModel) { Owner = System.Windows.Application.Current.MainWindow };

        if (dialog.ShowDialog() == true)
        {
            viewModel.ApplyTo(SelectedItem.Field);
            StatusMessage = $"已編輯 Field: {SelectedItem.Field.Name}";
            _logger.Information($"編輯 Field: {SelectedItem.Field.Name}");
        }
    }

    /// <summary>
    /// 刪除選中項目
    /// </summary>
    [RelayCommand]
    private void DeleteSelectedItem()
    {
        if (SelectedItem == null) return;

        var itemType = SelectedItem.Type.ToString();
        var itemName = SelectedItem.DisplayName;
        var itemDescription = SelectedItem.Description;

        var dialog = new DeleteConfirmationDialog(itemType, itemName, itemDescription)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (dialog.ShowDialog() == true)
        {
            PerformDelete();
        }
    }

    private void PerformDelete()
    {
        if (SelectedItem == null) return;

        var itemName = SelectedItem.DisplayName;

        switch (SelectedItem.Type)
        {
            case ChipTreeItemViewModel.ItemType.Device:
                if (SelectedItem.Device != null)
                {
                    Devices.Remove(SelectedItem.Device);
                    RebuildTree();
                }
                break;

            case ChipTreeItemViewModel.ItemType.Chip:
                if (SelectedItem.Chip?.ParentDevice != null)
                {
                    SelectedItem.Chip.ParentDevice.Chips.Remove(SelectedItem.Chip);
                    RebuildTree();
                }
                break;

            case ChipTreeItemViewModel.ItemType.Peripheral:
                if (SelectedItem.Peripheral != null)
                {
                    var chip = FindParentChip(SelectedItem);
                    chip?.Peripherals.Remove(SelectedItem.Peripheral);
                    RebuildTree();
                }
                break;

            case ChipTreeItemViewModel.ItemType.Register:
                if (SelectedItem.Register != null)
                {
                    var peripheral = FindParentPeripheral(SelectedItem);
                    peripheral?.Registers.Remove(SelectedItem.Register);
                    RebuildTree();
                }
                break;

            case ChipTreeItemViewModel.ItemType.Field:
                if (SelectedItem.Field != null && SelectedItem.Register != null)
                {
                    SelectedItem.Register.Fields.Remove(SelectedItem.Field);
                    RebuildTree();
                }
                break;
        }

        StatusMessage = $"已刪除: {itemName}";
        _logger.Information($"刪除項目: {itemName}");
        SelectedItem = null;
    }

    // ===== 移動與排序命令 =====

    /// <summary>
    /// 上移選中項目
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp()
    {
        if (SelectedItem == null) return;

        switch (SelectedItem.Type)
        {
            case ChipTreeItemViewModel.ItemType.Register:
                MoveRegisterUp();
                break;
            case ChipTreeItemViewModel.ItemType.Field:
                MoveFieldUp();
                break;
        }
    }

    private bool CanMoveUp()
    {
        if (SelectedItem == null) return false;

        switch (SelectedItem.Type)
        {
            case ChipTreeItemViewModel.ItemType.Register:
                var peripheral = FindParentPeripheral(SelectedItem);
                if (peripheral == null || SelectedItem.Register == null) return false;
                int regIndex = peripheral.Registers.IndexOf(SelectedItem.Register);
                return regIndex > 0;

            case ChipTreeItemViewModel.ItemType.Field:
                if (SelectedItem.Register == null || SelectedItem.Field == null) return false;
                int fieldIndex = SelectedItem.Register.Fields.IndexOf(SelectedItem.Field);
                return fieldIndex > 0;

            default:
                return false;
        }
    }

    private void MoveRegisterUp()
    {
        var peripheral = FindParentPeripheral(SelectedItem!);
        if (peripheral == null || SelectedItem!.Register == null) return;

        int index = peripheral.Registers.IndexOf(SelectedItem.Register);
        if (index > 0)
        {
            var registerName = SelectedItem.Register.Name; // 保存名稱
            peripheral.Registers.RemoveAt(index);
            peripheral.Registers.Insert(index - 1, SelectedItem.Register);
            RebuildTree();
            StatusMessage = $"已上移 Register: {registerName}";
            _logger.Information($"上移 Register: {registerName}");
        }
    }

    private void MoveFieldUp()
    {
        if (SelectedItem?.Register == null || SelectedItem.Field == null) return;

        int index = SelectedItem.Register.Fields.IndexOf(SelectedItem.Field);
        if (index > 0)
        {
            var fieldName = SelectedItem.Field.Name; // 保存名稱
            SelectedItem.Register.Fields.RemoveAt(index);
            SelectedItem.Register.Fields.Insert(index - 1, SelectedItem.Field);
            RebuildTree();
            StatusMessage = $"已上移 Field: {fieldName}";
            _logger.Information($"上移 Field: {fieldName}");
        }
    }

    /// <summary>
    /// 下移選中項目
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown()
    {
        if (SelectedItem == null) return;

        switch (SelectedItem.Type)
        {
            case ChipTreeItemViewModel.ItemType.Register:
                MoveRegisterDown();
                break;
            case ChipTreeItemViewModel.ItemType.Field:
                MoveFieldDown();
                break;
        }
    }

    private bool CanMoveDown()
    {
        if (SelectedItem == null) return false;

        switch (SelectedItem.Type)
        {
            case ChipTreeItemViewModel.ItemType.Register:
                var peripheral = FindParentPeripheral(SelectedItem);
                if (peripheral == null || SelectedItem.Register == null) return false;
                int regIndex = peripheral.Registers.IndexOf(SelectedItem.Register);
                return regIndex < peripheral.Registers.Count - 1;

            case ChipTreeItemViewModel.ItemType.Field:
                if (SelectedItem.Register == null || SelectedItem.Field == null) return false;
                int fieldIndex = SelectedItem.Register.Fields.IndexOf(SelectedItem.Field);
                return fieldIndex < SelectedItem.Register.Fields.Count - 1;

            default:
                return false;
        }
    }

    private void MoveRegisterDown()
    {
        var peripheral = FindParentPeripheral(SelectedItem!);
        if (peripheral == null || SelectedItem!.Register == null) return;

        int index = peripheral.Registers.IndexOf(SelectedItem.Register);
        if (index < peripheral.Registers.Count - 1)
        {
            var registerName = SelectedItem.Register.Name; // 保存名稱
            peripheral.Registers.RemoveAt(index);
            peripheral.Registers.Insert(index + 1, SelectedItem.Register);
            RebuildTree();
            StatusMessage = $"已下移 Register: {registerName}";
            _logger.Information($"下移 Register: {registerName}");
        }
    }

    private void MoveFieldDown()
    {
        if (SelectedItem?.Register == null || SelectedItem.Field == null) return;

        int index = SelectedItem.Register.Fields.IndexOf(SelectedItem.Field);
        if (index < SelectedItem.Register.Fields.Count - 1)
        {
            var fieldName = SelectedItem.Field.Name; // 保存名稱
            SelectedItem.Register.Fields.RemoveAt(index);
            SelectedItem.Register.Fields.Insert(index + 1, SelectedItem.Field);
            RebuildTree();
            StatusMessage = $"已下移 Field: {fieldName}";
            _logger.Information($"下移 Field: {fieldName}");
        }
    }

    /// <summary>
    /// 按名稱排序
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSort))]
    private void SortByName()
    {
        if (SelectedItem == null) return;

        switch (SelectedItem.Type)
        {
            case ChipTreeItemViewModel.ItemType.Peripheral:
                SortRegistersByName();
                break;
            case ChipTreeItemViewModel.ItemType.Register:
                SortFieldsByName();
                break;
        }
    }

    private bool CanSort()
    {
        if (SelectedItem == null) return false;
        return SelectedItem.Type == ChipTreeItemViewModel.ItemType.Peripheral ||
               SelectedItem.Type == ChipTreeItemViewModel.ItemType.Register;
    }

    private void SortRegistersByName()
    {
        var peripheral = SelectedItem?.Peripheral;
        if (peripheral == null) return;

        var sortedRegisters = peripheral.Registers.OrderBy(r => r.Name).ToList();
        peripheral.Registers.Clear();
        foreach (var register in sortedRegisters)
        {
            peripheral.Registers.Add(register);
        }
        RebuildTree();
        StatusMessage = $"已按名稱排序 Peripheral '{peripheral.Name}' 的 Registers";
        _logger.Information($"按名稱排序 Peripheral: {peripheral.Name}");
    }

    private void SortFieldsByName()
    {
        var register = SelectedItem?.Register;
        if (register == null) return;

        var sortedFields = register.Fields.OrderBy(f => f.Name).ToList();
        register.Fields.Clear();
        foreach (var field in sortedFields)
        {
            register.Fields.Add(field);
        }
        RebuildTree();
        StatusMessage = $"已按名稱排序 Register '{register.Name}' 的 Fields";
        _logger.Information($"按名稱排序 Register: {register.Name}");
    }

    /// <summary>
    /// 按位址排序
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSort))]
    private void SortByAddress()
    {
        if (SelectedItem == null) return;

        switch (SelectedItem.Type)
        {
            case ChipTreeItemViewModel.ItemType.Peripheral:
                SortRegistersByAddress();
                break;
            case ChipTreeItemViewModel.ItemType.Register:
                SortFieldsByBitOffset();
                break;
        }
    }

    private void SortRegistersByAddress()
    {
        var peripheral = SelectedItem?.Peripheral;
        if (peripheral == null) return;

        var sortedRegisters = peripheral.Registers.OrderBy(r => r.AddressOffset).ToList();
        peripheral.Registers.Clear();
        foreach (var register in sortedRegisters)
        {
            peripheral.Registers.Add(register);
        }
        RebuildTree();
        StatusMessage = $"已按位址排序 Peripheral '{peripheral.Name}' 的 Registers";
        _logger.Information($"按位址排序 Peripheral: {peripheral.Name}");
    }

    private void SortFieldsByBitOffset()
    {
        var register = SelectedItem?.Register;
        if (register == null) return;

        var sortedFields = register.Fields.OrderBy(f => f.BitOffset).ToList();
        register.Fields.Clear();
        foreach (var field in sortedFields)
        {
            register.Fields.Add(field);
        }
        RebuildTree();
        StatusMessage = $"已按位元偏移排序 Register '{register.Name}' 的 Fields";
        _logger.Information($"按位元偏移排序 Register: {register.Name}");
    }

    // ===== 輔助方法 =====

    /// <summary>
    /// 重建 TreeView
    /// </summary>
    private void RebuildTree()
    {
        TreeRoot.Clear();
        foreach (var device in Devices)
        {
            TreeRoot.Add(ChipTreeItemViewModel.FromDevice(device));
        }
    }

    /// <summary>
    /// 找到父級 Chip
    /// </summary>
    private ChipModel? FindParentChip(ChipTreeItemViewModel item)
    {
        foreach (var device in Devices)
        {
            foreach (var chip in device.Chips)
            {
                if (item.Peripheral != null && chip.Peripherals.Contains(item.Peripheral))
                {
                    return chip;
                }
            }
        }
        return null;
    }

    /// <summary>
    /// 找到父級 Peripheral
    /// </summary>
    private PeripheralModel? FindParentPeripheral(ChipTreeItemViewModel item)
    {
        foreach (var device in Devices)
        {
            foreach (var chip in device.Chips)
            {
                foreach (var peripheral in chip.Peripherals)
                {
                    if (item.Register != null && peripheral.Registers.Contains(item.Register))
                    {
                        return peripheral;
                    }
                }
            }
        }
        return null;
    }

    // ===== JSON 轉換方法 =====

    private DeviceModel ConvertFromJsonDeviceInfo(DeviceInfo deviceInfo)
    {
        var device = new DeviceModel(deviceInfo.Name);

        foreach (var chipData in deviceInfo.Chips)
        {
            var chip = new ChipModel
            {
                Name = chipData.Name,
                Tag = chipData.Tag ?? string.Empty,
                Protocol = chipData.Protocol ?? "uart",
                Address = chipData.Address ?? "0x00",
                HardwareVersion = chipData.HardwareVersion ?? string.Empty,
                RegisterVersion = chipData.RegisterVersion,
                IsUartPolarityLatched = chipData.IsUartPolarityLatched,
                Description = chipData.Description ?? string.Empty,
                AddressSize = chipData.AddressSize,
                ValueSize = chipData.ValueSize,
                PgmOptions = chipData.PgmOptions,
                ParentDevice = device
            };

            if (chipData.Peripherals != null)
            {
                foreach (var peripheralData in chipData.Peripherals)
                {
                    var peripheral = ConvertFromJsonPeripheral(peripheralData, chipData.ValueSize);
                    chip.Peripherals.Add(peripheral);
                }
            }

            device.Chips.Add(chip);
        }

        return device;
    }

    private PeripheralModel ConvertFromJsonPeripheral(PeripheralData data, uint valueSize)
    {
        var peripheral = new PeripheralModel
        {
            Name = data.Name,
            Tag = data.Tag ?? string.Empty,
            GroupName = data.GroupName ?? string.Empty,
            BaseAddress = data.BaseAddress,
            I2cDeviceAddress = data.I2cDeviceAddress,
            Description = data.Description ?? string.Empty
        };

        if (data.Registers != null)
        {
            foreach (var registerData in data.Registers)
            {
                var register = ConvertFromJsonRegister(registerData, valueSize);
                peripheral.Registers.Add(register);
            }
        }

        return peripheral;
    }

    private RegisterModel ConvertFromJsonRegister(RegisterData data, uint valueSize)
    {
        var register = new RegisterModel
        {
            Name = data.Name,
            Tag = data.Tag ?? string.Empty,
            DisplayName = data.DisplayName ?? string.Empty,
            AddressOffset = data.AddressOffset,
            Size = valueSize, // 從 chip 層級的 valueSize 取得
            Access = data.Access ?? "read-write",
            ResetValue = data.ResetValue,
            Description = data.Description ?? string.Empty
        };

        if (data.Fields != null)
        {
            foreach (var fieldData in data.Fields)
            {
                var field = new FieldModel
                {
                    Name = fieldData.Name,
                    Tag = fieldData.Tag ?? string.Empty,
                    BitOffset = fieldData.BitOffset,
                    BitWidth = fieldData.BitWidth == 0 ? 1 : fieldData.BitWidth,
                    Description = fieldData.Description ?? string.Empty,
                    Options = fieldData.Options,
                    OptionsMap = fieldData.OptionsMap,
                    OptionsFormula = fieldData.OptionsFormula
                };
                register.Fields.Add(field);
            }
        }

        return register;
    }

    private DeviceData ConvertToJsonDeviceData()
    {
        var deviceData = new DeviceData
        {
            Devices = new System.Collections.Generic.List<DeviceInfo>()
        };

        foreach (var device in Devices)
        {
            var deviceInfo = new DeviceInfo
            {
                Name = device.Name,
                Chips = new System.Collections.Generic.List<ChipData>()
            };

            foreach (var chip in device.Chips)
            {
                var chipData = new ChipData
                {
                    Name = chip.Name,
                    Tag = chip.Tag,
                    Protocol = chip.Protocol,
                    Address = chip.Address,
                    HardwareVersion = chip.HardwareVersion,
                    RegisterVersion = chip.RegisterVersion,
                    IsUartPolarityLatched = chip.IsUartPolarityLatched,
                    Description = chip.Description,
                    AddressSize = chip.AddressSize,
                    ValueSize = chip.ValueSize,
                    PgmOptions = chip.PgmOptions,
                    Peripherals = chip.Peripherals.Select(ConvertToJsonPeripheral).ToList()
                };

                deviceInfo.Chips.Add(chipData);
            }

            deviceData.Devices.Add(deviceInfo);
        }

        return deviceData;
    }

    private PeripheralData ConvertToJsonPeripheral(PeripheralModel peripheral)
    {
        return new PeripheralData
        {
            Name = peripheral.Name,
            Tag = peripheral.Tag,
            GroupName = peripheral.GroupName,
            BaseAddress = peripheral.BaseAddress,
            I2cDeviceAddress = peripheral.I2cDeviceAddress,
            Description = peripheral.Description,
            Registers = peripheral.Registers.Select(ConvertToJsonRegister).ToList()
        };
    }

    private RegisterData ConvertToJsonRegister(RegisterModel register)
    {
        return new RegisterData
        {
            Name = register.Name,
            Tag = register.Tag,
            DisplayName = register.DisplayName,
            AddressOffset = register.AddressOffset,
            // Size 由 chip 層級的 valueSize 決定，不需序列化
            Access = register.Access,
            ResetValue = register.ResetValue,
            Description = register.Description,
            Fields = register.Fields.Select(f => new FieldData
            {
                Name = f.Name,
                Tag = f.Tag,
                BitOffset = f.BitOffset,
                BitWidth = f.BitWidth,
                Description = f.Description,
                Options = f.Options,
                OptionsMap = f.OptionsMap,
                OptionsFormula = f.OptionsFormula
            }).ToList()
        };
    }
}
