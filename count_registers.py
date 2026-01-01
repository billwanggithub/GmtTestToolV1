#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
統計原始 C# 檔案中每個晶片的暫存器數量
"""

import re


def count_registers(cs_file_path: str):
    with open(cs_file_path, 'r', encoding='utf-8') as f:
        content = f.read()

    # 找出所有晶片定義
    chip_pattern = r'public\s+static\s+RegisterCollectionModel\s+(\w+)\s*\{'
    chip_matches = list(re.finditer(chip_pattern, content))

    print("=" * 60)
    print("原始 C# 檔案暫存器統計")
    print("=" * 60)

    total_registers = 0

    for i, chip_match in enumerate(chip_matches):
        chip_name = chip_match.group(1)
        chip_start = chip_match.start()

        # 找到這個晶片定義的結束位置
        if i + 1 < len(chip_matches):
            chip_end = chip_matches[i + 1].start()
        else:
            chip_end = len(content)

        chip_content = content[chip_start:chip_end]

        # 計算 General 區塊的暫存器
        general_count = 0
        general_match = re.search(r'General\s*=', chip_content)
        if general_match:
            general_start = general_match.start()
            backdoor_match = re.search(r'BackDoor\s*=', chip_content)
            general_end = backdoor_match.start() if backdoor_match else chip_end

            general_content = chip_content[general_start:general_end]
            general_count = len(re.findall(r'Address\s*=', general_content))

        # 計算 BackDoor 區塊的暫存器
        backdoor_count = 0
        backdoor_match = re.search(r'BackDoor\s*=', chip_content)
        if backdoor_match:
            backdoor_content = chip_content[backdoor_match.start():]
            backdoor_count = len(re.findall(r'Address\s*=', backdoor_content))

        chip_total = general_count + backdoor_count
        total_registers += chip_total

        print(f"\n{chip_name}:")
        print(f"  General:  {general_count:3d} 個暫存器")
        print(f"  BackDoor: {backdoor_count:3d} 個暫存器")
        print(f"  小計:     {chip_total:3d} 個暫存器")

    print("\n" + "=" * 60)
    print(f"總計: {total_registers} 個暫存器")
    print("=" * 60)


if __name__ == "__main__":
    cs_file = r"D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\GXXXX\G8xxxRegsiters.cs"
    count_registers(cs_file)
