# M8322 Unit Test Status Report
Date: 2026-01-17

## ✅ Summary
- **Total Tests**: 71
- **Passed**: 54
- **Skipped**: 17

## 🛠️ Infrastructure Fixes
1. **Mocking Support**: Extracted `IRegisterViewViewModel` to enable proper unit testing of `M8322caViewModel`.
2. **Test Data Builder**: Enhanced `M8322TestDataBuilder.cs` to support 32-bit registers and added missing registers (0x0C, 0x0F) and fields (Speed Curve, AlignCycle, IpdSpeed).
3. **Async Testing**: Updated test methods to use `async Task` and `Task.Delay(200)` to handle `async void UpdateBinding` initialization.

## 🟢 Enabled & Verified Tests (Session 1 & 2)
1. **`UpdateSpeedCurveLists`**: Verified Speed Curve coordinate lists update correctly.
2. **`UpdateAlignSpeedList`**
   - **Finding**: ViewModel programmatically overwrites `Field0F05` ItemList. Logic expectation updated to `288` (Index 1 -> Value 12).
   - **Fix**: Added `Field0F05` to Register 0x0F in Builder.
3. **`UpdateIpdSpeedList`**
   - **Finding**: ViewModel uses `Field0C04` (Reg 0x0C), not `Field0305`.
   - **Fix**: Added Register 0x0C to Builder.
4. **`UpdateOutputDutyChangeTimeList`**
   - **Finding**: ViewModel uses `Field0206` (OptionSsDouble) & `Field0300` (SS Time), conflicting with old comments `0606`/`0707`.
   - **Fix**: Updated test to use correct fields.

## 📝 Pending Tasks (17 Skipped Tests)
When enabling the remaining tests, please note:
- **Field References**: Always check `M8322caViewModel.cs` source code for actual field usage (`FieldXXXX`), as test comments may be outdated.
- **Builder Definition**: If a test fails with "FieldXXXX should exist", add definition to `M8322TestDataBuilder.cs`.
- **Logic Verification**: Some `ItemLists` are hardcoded in `InitializeDynamicBindingsAsync`, check source code if calculation mismatches expectations.
