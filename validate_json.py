#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
驗證生成的 GXXXX.json 格式並顯示統計資訊
"""

import json
from collections import Counter


def validate_and_analyze(json_file_path: str):
    """驗證並分析 JSON 檔案"""
    try:
        with open(json_file_path, 'r', encoding='utf-8') as f:
            data = json.load(f)

        print("=" * 60)
        print(f"JSON 檔案驗證: {json_file_path}")
        print("=" * 60)

        # 檢查基本結構
        if 'devices' not in data:
            print("[ERROR] 缺少 'devices' 欄位")
            return False

        devices = data['devices']
        print(f"\n[OK] 成功載入 JSON 檔案")
        print(f"   - 設備數量: {len(devices)}")

        total_chips = 0
        total_peripherals = 0
        total_registers = 0
        total_fields = 0
        total_options = 0
        total_formulas = 0

        # 分析每個設備
        for device in devices:
            device_name = device.get('name', 'Unknown')
            chips = device.get('chips', [])
            total_chips += len(chips)

            print(f"\n[DEVICE] {device_name}")
            print(f"   - 晶片數量: {len(chips)}")

            for chip in chips:
                chip_name = chip.get('name', 'Unknown')
                protocol = chip.get('protocol', 'Unknown')
                peripherals = chip.get('peripherals', [])
                total_peripherals += len(peripherals)

                print(f"\n   [CHIP] {chip_name} (協議: {protocol})")
                print(f"      - 周邊數量: {len(peripherals)}")

                for peripheral in peripherals:
                    peripheral_name = peripheral.get('name', 'Unknown')
                    registers = peripheral.get('registers', [])
                    total_registers += len(registers)

                    print(f"      - {peripheral_name}: {len(registers)} 個暫存器")

                    for register in registers:
                        fields = register.get('fields', [])
                        total_fields += len(fields)

                        for field in fields:
                            if 'options' in field:
                                total_options += 1
                            if 'optionsFormula' in field:
                                total_formulas += 1

        # 顯示總計
        print("\n" + "=" * 60)
        print("[STATISTICS] 統計總計:")
        print("=" * 60)
        print(f"   設備總數:     {len(devices)}")
        print(f"   晶片總數:     {total_chips}")
        print(f"   周邊總數:     {total_peripherals}")
        print(f"   暫存器總數:   {total_registers}")
        print(f"   欄位總數:     {total_fields}")
        print(f"   Options數:    {total_options}")
        print(f"   Formulas數:   {total_formulas}")
        print("=" * 60)

        # 驗證必要欄位
        print("\n[VALIDATE] 驗證必要欄位...")
        errors = []

        for device in devices:
            for chip in chip.get('chips', []):
                for peripheral in chip.get('peripherals', []):
                    for register in peripheral.get('registers', []):
                        # 檢查必要欄位
                        required_fields = ['name', 'tag', 'displayName', 'addressOffset', 'access', 'resetValue', 'fields']
                        for req_field in required_fields:
                            if req_field not in register:
                                errors.append(f"暫存器 '{register.get('name', 'Unknown')}' 缺少欄位: {req_field}")

                        for field in register.get('fields', []):
                            # 檢查 field 必要欄位
                            field_required = ['name', 'tag', 'bitOffset', 'bitWidth']
                            for req_field in field_required:
                                if req_field not in field:
                                    errors.append(f"欄位 '{field.get('name', 'Unknown')}' 缺少: {req_field}")

        if errors:
            print(f"[ERROR] 發現 {len(errors)} 個錯誤:")
            for error in errors[:10]:  # 只顯示前 10 個錯誤
                print(f"   - {error}")
            if len(errors) > 10:
                print(f"   ... 還有 {len(errors) - 10} 個錯誤")
        else:
            print("[OK] 所有必要欄位驗證通過！")

        print("\n" + "=" * 60)
        print("[OK] JSON 格式驗證完成！")
        print("=" * 60)

        return len(errors) == 0

    except json.JSONDecodeError as e:
        print(f"[ERROR] JSON 解析錯誤: {e}")
        return False
    except Exception as e:
        print(f"[ERROR] 驗證過程發生錯誤: {e}")
        import traceback
        traceback.print_exc()
        return False


if __name__ == "__main__":
    json_file = r"D:\github\Motor_Test_APP\GmtTestToolV1\GXXXX.json"
    success = validate_and_analyze(json_file)

    if success:
        print("\n[SUCCESS] 驗證成功！JSON 檔案格式正確。")
    else:
        print("\n[WARNING] 驗證失敗，請檢查錯誤訊息。")
