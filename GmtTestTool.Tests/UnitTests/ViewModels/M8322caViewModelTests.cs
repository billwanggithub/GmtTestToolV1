using CommunityToolkit.Mvvm.Messaging;
using FluentAssertions;
using GmtTestTool.Interfaces;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Infrastructure;
using GmtTestTool.Services.Interfaces;
using GmtTestTool.Tests.TestHelpers;
using GmtTestTool.ViewModels;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Moq;
using Xunit;
using Xunit.Abstractions;

namespace GmtTestTool.Tests.UnitTests.ViewModels
{
    /// <summary>
    /// M8322caViewModel 單元測試 - 基於 M8322_Dynamic_Binding_Analysis.md
    /// 
    /// 測試範圍:
    /// 1. 動態 ItemList 更新 (Speed Curve, AlignSpeed, IpdSpeed, OutputDutyChangeTime)
    /// 2. 雙向位元映射 (PWM Frequency, Kp, FloatingPhase, AccelerationStability, IpdDetectionCurrent, IpdClLevel)
    /// 3. UI 屬性依賴 (Calculated RPM, Speed Curve Points)
    /// 4. 無限迴圈防護 (Guard Flags)
    /// 5. WPF-HTML 同步廣播機制
    /// 
    /// 注意事項:
    /// - M8322caViewModel 強依賴 RegisterViewViewModel 與完整的 ChipInfo 樹狀結構
    /// - 需先完成 M8322TestDataBuilder 的完整實作才能啟用測試
    /// - 目前所有測試皆標記為 Skip，待測試資料建置完成後移除
    /// </summary>
    public class M8322caViewModelTests : IDisposable
    {
        private readonly ITestOutputHelper _output;
        private readonly Mock<ILogger> _mockLogger;
        private readonly Mock<IRegisterViewViewModel> _mockRegisterView;
        private readonly Mock<IMessenger> _mockMessenger;
        private readonly Mock<IOperationModeService> _mockOperationModeService;
        private readonly Mock<IWebViewMessagingService> _mockSpeedCurveWebService;
        private readonly M8322caViewModel _viewModel;

        public M8322caViewModelTests(ITestOutputHelper output)
        {
            _output = output;
            _mockLogger = new Mock<ILogger>();
            
            // Redirect logs to TestOutput
            void Log(string level, string msg) => _output.WriteLine($"[{level}] {msg}");
            
            _mockLogger.Setup(x => x.Information(It.IsAny<string>(), It.IsAny<bool>()))
                .Callback<string, bool>((m, _) => Log("INFO", m));
            _mockLogger.Setup(x => x.Debug(It.IsAny<string>(), It.IsAny<bool>()))
                .Callback<string, bool>((m, _) => Log("DEBUG", m));
            _mockLogger.Setup(x => x.Warning(It.IsAny<string>(), It.IsAny<bool>()))
                .Callback<string, bool>((m, _) => Log("WARN", m));
            _mockLogger.Setup(x => x.Error(It.IsAny<string>(), It.IsAny<bool>()))
                .Callback<string, bool>((m, _) => Log("ERROR", m));
            _mockLogger.Setup(x => x.Notice(It.IsAny<string>(), It.IsAny<bool>()))
                .Callback<string, bool>((m, _) => Log("NOTICE", m));
            _mockLogger.Setup(x => x.Exception(It.IsAny<string>(), It.IsAny<Exception>(), It.IsAny<bool>()))
                .Callback<string, Exception, bool>((m, ex, _) => Log("EX", $"{m} {ex}"));
            _mockRegisterView = new Mock<IRegisterViewViewModel>();
            _mockMessenger = new Mock<IMessenger>();
            _mockOperationModeService = new Mock<IOperationModeService>();
            _mockSpeedCurveWebService = new Mock<IWebViewMessagingService>();

            // 1. 建立測試資料 (ChipModel)
            var chipModel = M8322TestDataBuilder.CreateMinimalM8322ChipModel();

            // 2. 轉換為 ViewModel Tree
            var registerTree = CreateRegisterTree(chipModel);

            // 3. 設定 Mock RegisterView
            _mockRegisterView.Setup(x => x.RegisterTree).Returns(registerTree);
            _mockRegisterView.Setup(x => x.SelectedChip).Returns(new ChipInfo { Name = "M8322CA" });
            _mockRegisterView.Setup(x => x.IsLinkageEnabled).Returns(true);

            // 4. 實例化 ViewModel
            _viewModel = new M8322caViewModel(
                _mockLogger.Object,
                _mockRegisterView.Object,
                _mockMessenger.Object,
                _mockOperationModeService.Object,
                _mockSpeedCurveWebService.Object);

            // 5. 手動觸發綁定 (模擬 Application.Current.Dispatcher 行為)
            // 由於 UpdateBinding 是 async void，我們直接呼叫並假設同步部分能完成關鍵初始化
            _viewModel.UpdateBinding("M8322CA");
        }

        public void Dispose()
        {
            _viewModel?.Dispose();
        }

        #region Helper Methods

        private ObservableCollection<RegisterItemViewModel> CreateRegisterTree(ChipModel chipModel)
        {
            var tree = new ObservableCollection<RegisterItemViewModel>();
            foreach (var p in chipModel.Peripherals)
            {
                var pVm = RegisterItemViewModel.FromPeripheral(p, chipModel.AddressSize, _mockLogger.Object);
                tree.Add(pVm);
            }
            return tree;
        }

        #endregion

        #region 1. 動態 ItemList 更新測試 (Dynamic ItemList Updates)

        [Fact(DisplayName = "UpdateSpeedCurveLists: ConfigMode 變更時應更新 Xp/Yp/Rp 列表與名稱")]
        public async Task UpdateSpeedCurveLists_WhenConfigModeChanges_ShouldUpdateCoordinateLists()
        {
            // 等待 async void UpdateBinding 完成
            await Task.Delay(200);

            // Arrange
            // 確保已綁定
            _viewModel.HasFields.Should().BeTrue("ViewModel應該已成功綁定欄位");

            var field0500 = _viewModel.Field0500?.Field; // FanCurveModeVar
            field0500.Should().NotBeNull();

            // Act: 設定 Mode = 0 (RPM Mode / Config Mode CCO/COP)
            field0500!.NumericValue = 0;
            // 注意: ViewModel 內部會監聽變更並觸發 UpdateSpeedCurveLists
            
            // Assert: 檢查 Xp1Name 等屬性
            // 由於這些名稱是動態透過 NotifyPropertyChanged 更新的 UI 屬性，
            // 我們可以檢查 ViewModel 的特定集合屬性，例如 Xp1Setting（如果有的話）
            // M8322caViewModel 應該有 Xp1Name 屬性嗎？
            // 看代碼，它似乎直接修改 Field 的 ItemList。
            
            var field0502 = _viewModel.Field0502?.Field; // Xp1
            field0502.Should().NotBeNull();
            
            // 驗證 ItemList 是否已更新 (這裡需要根據邏輯知道預期值)
            // 當 Mode=0, Xp1 的 ItemList 應該是非空的
            field0502!.Options.Should().NotBeNullOrEmpty();
        }

        [Fact(DisplayName = "UpdateAlignSpeedList: AlignCycle 變更時應重新計算 TargetRpmSpeedList")]
        public async Task UpdateAlignSpeedList_WhenAlignCycleChanges_ShouldRecalculate()
        {
            await Task.Delay(200);

            // Arrange
            _viewModel.HasFields.Should().BeTrue();
            var alignCycleField = _viewModel.Field0F05?.Field;
            var alignSpeedField = _viewModel.Field0303?.Field;
            
            alignCycleField.Should().NotBeNull("Field0F05 (AlignCycle) 應存在");
            alignSpeedField.Should().NotBeNull("Field0303 (AlignSpeed) 應存在");

            // Act: Set AlignCycle to index 1 (Value: 20 based on test data {10, 20, 30, 40})
            alignCycleField!.NumericValue = 1;

            // Wait for PropertyChanged propagation (usually synchronous but via event)
            
            // Assert: Calculate expected value
            // Logic: The ViewModel OVERWRITES the ItemList in InitializeDynamicBindingsAsync to { 8, 12, 16, 20, 24, 28, 32, 4 }.
            // We selected index 1 => Value 12.
            // First item = cycle * 6 * 4 = 12 * 24 = 288.
            var expectedFirst = 288;

            alignSpeedField!.ItemList.Should().NotBeNull();
            // Convert first item to int for comparison
            var firstItem = Convert.ToInt32(alignSpeedField.ItemList![0]);
            firstItem.Should().Be(expectedFirst);
        }

        [Fact(DisplayName = "UpdateIpdSpeedList: AlignSpeed 變更時應基於 Divisors 更新 ItemList")]
        public async Task UpdateIpdSpeedList_WhenAlignSpeedChanges_ShouldUpdateItemList()
        {
            await Task.Delay(200);

            // Arrange
            _viewModel.HasFields.Should().BeTrue();
            var alignSpeedField = _viewModel.Field0303?.Field; // AlignSpeed
            var ipdSpeedField = _viewModel.Field0C04?.Field;   // IpdSpeedVar (Corrected)

            alignSpeedField.Should().NotBeNull("Field0303 should exist");
            ipdSpeedField.Should().NotBeNull("Field0C04 should exist");

            // Act
            // Trigger update by setting AlignSpeed index
            alignSpeedField!.NumericValue = 0; // Value: 192 (Default AlignCycle=8 -> 192)

            // Assert
            // Expected: 192 / {4, 8, 16, 32} = {48, 24, 12, 6}
            ipdSpeedField!.ItemList.Should().NotBeNullOrEmpty();
            ipdSpeedField.ItemList.Should().HaveCount(4);
            
            // Allow loose type comparison (decimal vs int)
            Convert.ToDouble(ipdSpeedField.ItemList![0]).Should().Be(48.0);
        }

        [Fact(DisplayName = "UpdateOutputDutyChangeTimeList: OptionSsDouble 雙字組模式應選擇不同列表")]
        public async Task UpdateOutputDutyChangeTimeList_WhenSsDoubleChanges_ShouldSwitchList()
        {
            await Task.Delay(200);

            // Arrange
            _viewModel.HasFields.Should().BeTrue();
            var ssDoubleField = _viewModel.Field0206?.Field; // OptionSsDouble (as per ViewModel logic)
            var ssTimeField = _viewModel.Field0300?.Field;   // SS Time / OutputDuty (as per ViewModel logic)

            ssDoubleField.Should().NotBeNull("Field0206 should exist");
            ssTimeField.Should().NotBeNull("Field0300 should exist");

            // Act
            // Set SsDouble = 1
            ssDoubleField!.NumericValue = 1;

            // Assert
            // Should select list { 1, 2, 4... }
            ssTimeField!.ItemList.Should().NotBeNull();
            Convert.ToDouble(ssTimeField.ItemList![0]).Should().Be(1.0);

            // Act
            // Set SsDouble = 0
            ssDoubleField.NumericValue = 0;

            // Assert
            // Should select list { 0.5, 1, 2... }
            ssTimeField.ItemList.Should().NotBeNull();
            Convert.ToDouble(ssTimeField.ItemList![0]).Should().Be(0.5);
        }

        #endregion

        #region 2. 雙向位元映射測試 (Bidirectional Bit Mapping)

        [Fact(DisplayName = "PwmFrequency: UI 變更應正確更新 Field0406[6] 與 Field0107[7]")]
        public async Task PwmFrequency_WhenSetFromUI_ShouldUpdateBothBits()
        {
            await Task.Delay(200); // Wait for binding

            // Arrange
            _viewModel.HasFields.Should().BeTrue();
            var field0406 = _viewModel.Field0406?.Field;
            var field0107 = _viewModel.Field0107?.Field;
            
            field0406.Should().NotBeNull("Field0406 should exist");
            field0107.Should().NotBeNull("Field0107 should exist");

            // Act - Set UI value (0-3)
            // Binary 10 => Bit1=1, Bit0=0. Value=2.
            _viewModel.PwmFrequency = 2; 

            // Assert
            field0406!.NumericValue.Should().Be(1u); // Bit1
            field0107!.NumericValue.Should().Be(0u); // Bit0
        }

        [Fact(DisplayName = "PwmFrequency: 欄位變更應正確合成 UI 值")]
        public async Task PwmFrequency_WhenBitsChange_ShouldComposeUIValue()
        {
            await Task.Delay(200);

            // Arrange
            var field0406 = _viewModel.Field0406?.Field;
            var field0107 = _viewModel.Field0107?.Field;
            field0406.Should().NotBeNull();
            field0107.Should().NotBeNull();

            // Act
            // Set Bit1=1, Bit0=1 => Binary 11 => Value 3
            field0406!.NumericValue = 1; 
            field0107!.NumericValue = 1; 
            
            // Assert
            _viewModel.PwmFrequency.Should().Be(3);
        }

        [Fact(DisplayName = "Kp: UI 變更應正確更新 Field0407[7] 與 Field0A07[7]")]
        public async Task Kp_WhenSetFromUI_ShouldUpdateBothBits()
        {
            await Task.Delay(200);

            // Arrange
            var field0407 = _viewModel.Field0407?.Field; // Bit1
            var field0A07 = _viewModel.Field0A07?.Field; // Bit0
            field0407.Should().NotBeNull("Field0407 should exist");
            field0A07.Should().NotBeNull("Field0A07 should exist");

            // Act
            // Set UI Value = 1 => Binary 01 => Bit1=0, Bit0=1.
            _viewModel.Kp = 1; 

            // Assert
            field0407!.NumericValue.Should().Be(0u); // Bit1
            field0A07!.NumericValue.Should().Be(1u); // Bit0
        }

        [Fact(DisplayName = "FloatingPhase: 雙向映射應保持一致性")]
        public async Task FloatingPhase_BidirectionalMapping_ShouldBeConsistent()
        {
            await Task.Delay(200);

            // Arrange
            _viewModel.HasFields.Should().BeTrue();
            var field0205 = _viewModel.Field0205?.Field;
            var field0B01 = _viewModel.Field0B01?.Field;
            
            field0205.Should().NotBeNull();
            field0B01.Should().NotBeNull();

            // Act - UI -> Bits (Set 3 => 11)
            _viewModel.FloatingPhase = 3;

            // Assert
            field0205!.NumericValue.Should().Be(1u);
            field0B01!.NumericValue.Should().Be(1u);

            // Act - Bits -> UI (Set 10 => 2) 
            // Note: Assuming Field0205=Bit1, Field0B01=Bit0
            field0205.NumericValue = 1;
            field0B01.NumericValue = 0;
            
            // Assert
            _viewModel.FloatingPhase.Should().Be(2);
        }

        [Fact(DisplayName = "AccelerationStability: 映射到 Field0F03[3] 與 Field0507[7]")]
        public async Task AccelerationStability_ShouldMapToCorrectBits()
        {
            await Task.Delay(200);

            // Arrange
            var field0F03 = _viewModel.Field0F03?.Field;
            var field0507 = _viewModel.Field0507?.Field;
            field0F03.Should().NotBeNull();
            field0507.Should().NotBeNull();

            // Act - Set UI=3 (11)
            _viewModel.AccelerationStability = 3;

            // Assert
            field0F03!.NumericValue.Should().Be(1u);
            field0507!.NumericValue.Should().Be(1u);
        }

        [Fact(DisplayName = "IpdDetectionCurrent: 映射到 Field0D03[3] 與 Field0C00[0]")]
        public async Task IpdDetectionCurrent_ShouldMapToCorrectBits()
        {
            await Task.Delay(200);

            // Arrange
            var field0D03 = _viewModel.Field0D03?.Field;
            var field0C00 = _viewModel.Field0C00?.Field;
            field0D03.Should().NotBeNull();
            field0C00.Should().NotBeNull();

            // Act - Set UI=1 (01) => Bit1=0, Bit0=1
            _viewModel.IpdDetectionCurrent = 1;

            // Assert
            field0D03!.NumericValue.Should().Be(0u);
            field0C00!.NumericValue.Should().Be(1u);
        }



        #endregion

        #region 3. UI 屬性依賴測試 (Calculated Properties)

        [Fact(Skip = "TODO: 待 M8322TestDataBuilder 完成後啟用", DisplayName = "UpdateRpmSettings: 應根據 Field0900/Field0A00 與 CloseLoopRpm 計算")]
        public void UpdateRpmSettings_ShouldCalculateBasedOnFieldValues()
        {
            // Arrange
            // TODO: 設定 Field0900.NumericValue, Field0A00.NumericValue, CloseLoopRpm

            // Act
            // _viewModel.UpdateRpmSettings();

            // Assert - 驗證 Rpm1Setting, Rpm2Setting 格式與數值
            // _viewModel.Rpm1Setting.Should().MatchRegex(@"^\d+\.\d$"); // F1 格式
        }

        [Fact(Skip = "TODO: 待 M8322TestDataBuilder 完成後啟用", DisplayName = "UpdateSpeedCurvePoints: 應根據 Xp/Yp 計算百分比字串")]
        public void UpdateSpeedCurvePoints_ShouldCalculatePercentageStrings()
        {
            // Arrange
            // TODO: 設定 Xp1, Xp2, Yp1, Yp2 的數值

            // Act
            // _viewModel.UpdateSpeedCurvePoints();

            // Assert - 驗證計算公式 (例: xp1 * 1.564)
            // _viewModel.Xp1Setting.Should().EndWith("%");
            // decimal xp1Value = decimal.Parse(_viewModel.Xp1Setting.TrimEnd('%'));
            // xp1Value.Should().BeApproximately(expectedValue, 0.1m);
        }

        [Fact(Skip = "TODO: 待 M8322TestDataBuilder 完成後啟用", DisplayName = "UpdateSpeedCurveStartStopInfo: MinMode 應清除 RunStartPoint/RunStopPoint")]
        public void UpdateSpeedCurveStartStopInfo_InMinMode_ShouldClearPoints()
        {
            // Arrange
            // TODO: 設定 FanCurveMode 為 MinMode (例如 0 或 1)

            // Act
            // _viewModel.UpdateSpeedCurveStartStopInfo();

            // Assert
            // _viewModel.RunStartPoint.Should().BeNull();
            // _viewModel.RunStopPoint.Should().BeNull();
        }

        [Fact(Skip = "TODO: 待 M8322TestDataBuilder 完成後啟用", DisplayName = "UpdateSpeedCurveStartStopInfo: 非 MinMode 應計算 Xp1 + 1.2")]
        public void UpdateSpeedCurveStartStopInfo_InNonMinMode_ShouldCalculateFromXp1()
        {
            // Arrange
            // TODO: 設定 FanCurveMode, Xp1

            // Act
            // _viewModel.UpdateSpeedCurveStartStopInfo();

            // Assert
            // _viewModel.RunStartPoint.Should().NotBeNull();
            // _viewModel.RunStartPoint.Value.Should().BeApproximately(expectedXp1 + 1.2m, 0.001m);
        }

        #endregion

        #region 4. 無限迴圈防護測試 (Guard Flag Tests)

        [Fact(Skip = "TODO: 待 M8322TestDataBuilder 完成後啟用", DisplayName = "PwmFrequency: 使用 Guard Flag 防止無限迴圈")]
        public void PwmFrequency_ShouldUseGuardFlagToPreventInfiniteLoop()
        {
            // Arrange - 監控 PropertyChanged 觸發次數
            // int changeCount = 0;
            // _viewModel.PropertyChanged += (s, e) =>
            // {
            //     if (e.PropertyName == nameof(_viewModel.PwmFrequency))
            //         changeCount++;
            // };

            // Act - 連續設定相同值
            // _viewModel.PwmFrequency = 2;
            // _viewModel.PwmFrequency = 2;

            // Assert - 應只觸發一次 (或有 Guard 保護)
            // changeCount.Should().BeLessOrEqualTo(2); // 首次設定 + 可能的內部同步
        }

        [Fact(Skip = "TODO: 待 M8322TestDataBuilder 完成後啟用", DisplayName = "Kp: 雙向更新應使用 _isUpdatingKp 旗標")]
        public void Kp_BidirectionalUpdate_ShouldUseGuardFlag()
        {
            // Arrange
            // TODO: 建立 Field0407, Field0A07 並監控更新次數

            // Act - UI -> Bits -> UI
            // _viewModel.Kp = 1;
            // _viewModel.UpdateKp(); // 從 Bits 讀回

            // Assert - 驗證不會進入無限迴圈
            // (需要檢查內部 _isUpdatingKp 旗標，或監控事件觸發次數)
        }

        #endregion

        #region 5. WPF-HTML 同步廣播測試 (Web Sync Broadcast)

        [Fact(Skip = "TODO: 待 M8322TestDataBuilder 完成後啟用", DisplayName = "SetupOutputDriverFieldWatchers: 應訂閱關鍵欄位的 PropertyChanged")]
        public void SetupOutputDriverFieldWatchers_ShouldSubscribeToKeyFields()
        {
            // Arrange - 模擬 Field0205, Field0D06, Field0405, Field0403, Field0207, Field0201

            // TODO: 呼叫 SetupOutputDriverFieldWatchers()

            // Act - 觸發欄位變更
            // Field0205.Field.NumericValue = 1;

            // Assert - 驗證是否呼叫 ThrottleBroadcastFullStateToWeb()
            // (需要 Mock IWebSyncService 或監控日誌)
        }

        [Fact(Skip = "TODO: 待 M8322TestDataBuilder 完成後啟用", DisplayName = "UpdateSpeedCurveLists: 應在 finally 區塊觸發 Web 廣播")]
        public void UpdateSpeedCurveLists_ShouldTriggerWebBroadcastInFinally()
        {
            // Arrange
            // TODO: Mock Web Sync Service

            // Act
            // _viewModel.UpdateSpeedCurveLists();

            // Assert - 驗證 ThrottleBroadcastFullStateToWeb() 被呼叫
            // _mockWebSyncService.Verify(x => x.BroadcastState(...), Times.Once);
        }

        [Fact(Skip = "TODO: 待 M8322TestDataBuilder 完成後啟用", DisplayName = "PwmFrequency: 複合屬性變更應在 OnChanged 處理器中廣播")]
        public void PwmFrequency_OnChanged_ShouldBroadcastToWeb()
        {
            // Arrange
            // TODO: Mock Web Sync

            // Act
            // _viewModel.PwmFrequency = 3;

            // Assert - 驗證 partial void OnPwmFrequencyChanged() 觸發廣播
            // _mockWebSyncService.Verify(...);
        }

        [Fact(Skip = "TODO: 待 M8322TestDataBuilder 完成後啟用", DisplayName = "FloatingPhase: HTML 應使用 selectedIndex 而非 value")]
        public void FloatingPhase_WebSyncPayload_ShouldUseSelectedIndex()
        {
            // Arrange
            // TODO: 設定 FloatingPhase = 2

            // Act - 觸發廣播並擷取 Payload
            // var payload = CaptureWebSyncPayload();

            // Assert - 驗證 JSON 包含 "floatingPhase_selectedIndex": 2 (而非 value)
            // payload["floatingPhase_selectedIndex"].Should().Be(2);
        }

        #endregion

        #region Helper Methods

        // /// <summary>
        // /// 建立模擬的 FieldViewModel
        // /// </summary>
        // private FieldViewModel CreateMockFieldViewModel(string name)
        // {
        //     var fieldModel = new FieldModel
        //     {
        //         Name = name,
        //         StartBit = 0,
        //         BitSize = 1
        //     };
        //
        //     return new FieldViewModel(fieldModel, null!, _mockLogger.Object);
        // }

        // TODO: 實作建立測試用欄位的 Helper 方法
        // 注意: 專案中沒有 FieldViewModel，需要改用 RegisterItemViewModel 或 FieldModel

        #endregion
    }
}
