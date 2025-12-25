#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""為 MXXXX.json 的所有 chip 加入 chainId 屬性"""

import json

json_path = 'D:/github/Motor_Test_APP/GmtTestToolV1/MXXXX.json'

# 讀取 JSON 檔案
with open(json_path, 'r', encoding='utf-8') as f:
    data = json.load(f)

# 為每個 device 的每個 chip 加入 chainId
for device in data['devices']:
    for chip in device['chips']:
        # 如果還沒有 chainId 屬性，就加入預設值 0
        if 'chainId' not in chip:
            # 在 protocol 之後插入 chainId（保持屬性順序）
            chip_copy = chip.copy()
            chip.clear()

            # 按照理想順序重新組織屬性
            if 'name' in chip_copy:
                chip['name'] = chip_copy['name']
            if 'protocol' in chip_copy:
                chip['protocol'] = chip_copy['protocol']

            # 加入新的 chainId 屬性
            chip['chainId'] = 0

            # 加入其他屬性
            if 'address' in chip_copy:
                chip['address'] = chip_copy['address']
            if 'hardwareVersion' in chip_copy:
                chip['hardwareVersion'] = chip_copy['hardwareVersion']
            if 'registerVersion' in chip_copy:
                chip['registerVersion'] = chip_copy['registerVersion']
            if 'description' in chip_copy:
                chip['description'] = chip_copy['description']
            if 'peripherals' in chip_copy:
                chip['peripherals'] = chip_copy['peripherals']

            print(f"已為 {device['name']}/{chip['name']} 加入 chainId=0")

# 寫回 JSON 檔案
with open(json_path, 'w', encoding='utf-8') as f:
    json.dump(data, f, indent=2, ensure_ascii=False)

print("\n✓ 所有 chip 都已加入 chainId 屬性")
