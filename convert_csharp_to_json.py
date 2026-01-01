#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
將 G8xxxRegsiters.cs 轉換為 GXXXX.json 格式
"""

import re
import json
from typing import Dict, List, Any, Optional


def count_bits(mask: int) -> int:
    """計算 mask 的位元寬度"""
    if mask == 0:
        return 0
    count = 0
    while mask:
        count += 1
        mask >>= 1
    return count


def parse_hex(value: str) -> int:
    """解析十六進位字串"""
    if isinstance(value, int):
        return value
    value = value.strip().upper()
    if value.startswith('0X'):
        return int(value, 16)
    return int(value)


def extract_chip_name(line: str) -> Optional[str]:
    """從定義行提取晶片名稱"""
    match = re.search(r'public static RegisterCollectionModel\s+(\w+)', line)
    if match:
        return match.group(1)
    return None


def parse_field(field_text: str) -> Optional[Dict[str, Any]]:
    """解析 field 定義 (VariableModel 或 BitModel)"""
    field = {}

    # 判斷是 VariableModel 還是 BitModel
    is_bit_model = 'BitModel' in field_text

    # 提取 Name
    name_match = re.search(r'Name\s*=\s*["\']([^"\']+)["\']', field_text)
    if name_match:
        field['name'] = name_match.group(1)
        field['tag'] = name_match.group(1)
    else:
        return None

    # 提取 Description
    desc_match = re.search(r'Description\s*=\s*["\']([^"\']+)["\']', field_text)
    if desc_match:
        field['description'] = desc_match.group(1)
    else:
        field['description'] = ""

    # 提取 Index (bitOffset)
    index_match = re.search(r'Index\s*=\s*(\d+)', field_text)
    if index_match:
        field['bitOffset'] = int(index_match.group(1))

    # 提取 Mask (用於計算 bitWidth)
    if is_bit_model:
        field['bitWidth'] = 1
    else:
        mask_match = re.search(r'Mask\s*=\s*(0[xX][0-9a-fA-F]+)', field_text)
        if mask_match:
            mask_value = parse_hex(mask_match.group(1))
            field['bitWidth'] = count_bits(mask_value)
        else:
            field['bitWidth'] = 1

    # 提取 ItemList (options) - 改進的正則表達式
    # 先嘗試匹配簡單的字串列表格式
    itemlist_match = re.search(r'ItemList\s*=\s*new\(\)\s*\{([^}]+)\}', field_text, re.DOTALL)
    if itemlist_match:
        items_str = itemlist_match.group(1)
        # 提取字串列表（包含多行的情況）
        items = re.findall(r'["\']([^"\']+)["\']', items_str)
        if items:
            field['options'] = items

    # 也嘗試匹配 List<object?> 格式
    itemlist_list_match = re.search(r'ItemList\s*=\s*new\s+List<object\?>\(\)\s*\{([^}]+)\}', field_text, re.DOTALL)
    if itemlist_list_match:
        items_str = itemlist_list_match.group(1)
        items = re.findall(r'["\']([^"\']+)["\']', items_str)
        if items:
            field['options'] = items

    # 檢查是否有 Enumerable.Range (需要轉換為 optionsFormula)
    enumerable_match = re.search(r'Enumerable\s*\.Range\((\d+),\s*(\d+)\)', field_text)
    if enumerable_match and 'Select' in field_text:
        # 有 Enumerable.Range 並且有 Select，需要解析 optionsFormula
        start = int(enumerable_match.group(1))
        count = int(enumerable_match.group(2))

        # 嘗試提取 Select 中的公式
        # 格式如: .Select(i => (i * 0.032 + 7).ToString("F3") + "V")
        select_match = re.search(r'\.Select\(i\s*=>\s*\(i\s*\*\s*([\d.]+)\s*\+\s*([\d.]+)\)', field_text)
        if select_match:
            step = float(select_match.group(1))
            offset = float(select_match.group(2))

            # 提取格式字串
            format_match = re.search(r'ToString\("([^"]+)"\)', field_text)
            format_str = format_match.group(1) if format_match else "F0"

            field['optionsFormula'] = {
                'start': start,
                'count': count,
                'step': step,
                'offset': offset,
                'format': format_str
            }

    return field


def parse_register(register_text: str) -> Optional[Dict[str, Any]]:
    """解析 register 定義"""
    register = {}

    # 提取 Address
    addr_match = re.search(r'Address\s*=\s*(0[xX][0-9a-fA-F]+)', register_text)
    if addr_match:
        register['addressOffset'] = parse_hex(addr_match.group(1))
    else:
        return None

    # 提取 Name
    name_match = re.search(r'Name\s*=\s*["\']([^"\']+)["\']', register_text)
    if name_match:
        register['name'] = name_match.group(1)
        register['tag'] = name_match.group(1)
        register['displayName'] = name_match.group(1)
    else:
        return None

    # 提取 Description
    desc_match = re.search(r'Description\s*=\s*["\']([^"\']+)["\']', register_text)
    if desc_match:
        register['description'] = desc_match.group(1)
    else:
        register['description'] = register['name']

    # 提取 PorValue (resetValue)
    por_match = re.search(r'PorValue\s*=\s*(0[xX][0-9a-fA-F]+)', register_text)
    if por_match:
        register['resetValue'] = parse_hex(por_match.group(1))
    else:
        register['resetValue'] = 0

    # 判斷 access 權限
    ro_match = re.search(r'RoMask\s*=\s*(0[xX][0-9a-fA-F]+)', register_text)
    if ro_match and ro_match.group(1) == '0XFF':
        register['access'] = 'read-only'
    else:
        register['access'] = 'read-write'

    # 提取 Fields
    register['fields'] = []

    # 查找 Fields 區塊 - 使用更精確的匹配
    # 尋找 Fields = new() { ... }，但要正確處理巢狀括號
    fields_start = register_text.find('Fields = new()')
    if fields_start == -1:
        fields_start = register_text.find('Fields = new List<')

    if fields_start != -1:
        # 找到 Fields 開始位置後面的第一個 {
        brace_start = register_text.find('{', fields_start)
        if brace_start != -1:
            # 使用括號計數找到對應的結束括號
            brace_count = 1
            current_pos = brace_start + 1
            fields_end = -1

            while current_pos < len(register_text) and brace_count > 0:
                if register_text[current_pos] == '{':
                    brace_count += 1
                elif register_text[current_pos] == '}':
                    brace_count -= 1
                    if brace_count == 0:
                        fields_end = current_pos
                        break
                current_pos += 1

            if fields_end != -1:
                fields_text = register_text[brace_start+1:fields_end]

                # 分割每個 field (使用 new VariableModel 或 new BitModel 作為分隔)
                field_blocks = re.split(r'(?=new\s+(?:Variable|Bit)Model)', fields_text)

                for field_block in field_blocks:
                    if not field_block.strip() or 'Model' not in field_block:
                        continue
                    field = parse_field(field_block)
                    if field:
                        register['fields'].append(field)

    return register


def convert_csharp_to_json(cs_file_path: str, output_json_path: str):
    """轉換 C# 檔案為 JSON"""
    with open(cs_file_path, 'r', encoding='utf-8') as f:
        content = f.read()

    # 建立 JSON 結構
    json_data = {
        "devices": []
    }

    # 找出所有晶片定義
    chip_pattern = r'public static RegisterCollectionModel\s+(\w+)\s*\{\s*get;\s*set;\s*\}\s*=\s*new[^{]*\{(.*?)(?=public static RegisterCollectionModel|\Z)'
    chip_matches = re.finditer(chip_pattern, content, re.DOTALL)

    for chip_match in chip_matches:
        chip_name = chip_match.group(1)
        chip_content = chip_match.group(2)

        print(f"處理晶片: {chip_name}")

        # 建立 device
        device = {
            "name": chip_name.replace('L', '').replace('P', ''),  # 移除後綴
            "chips": [
                {
                    "name": chip_name,
                    "protocol": "uart",  # 預設使用 UART
                    "chainId": 0,
                    "address": "0x00",
                    "hardwareVersion": chip_name[-1] if chip_name[-1].isalpha() else "",
                    "registerVersion": "0",
                    "description": chip_name,
                    "addressSize": 8,
                    "valueSize": 8,
                    "peripherals": []
                }
            ]
        }

        chip_obj = device["chips"][0]

        # 解析 General 區塊
        general_match = re.search(r'General\s*=\s*new\(\)\s*\{(.*?)(?=BackDoor\s*=|$)', chip_content, re.DOTALL)
        if general_match:
            general_content = general_match.group(1)

            peripheral_general = {
                "name": "General",
                "tag": "General",
                "description": "common registers",
                "groupName": "General",
                "baseAddress": 0,
                "registers": []
            }

            # 分割每個 register
            register_blocks = re.split(r'(?=new\(\)\s*\{[^}]*Address)', general_content)

            for reg_block in register_blocks:
                if not reg_block.strip() or 'Address' not in reg_block:
                    continue
                register = parse_register(reg_block)
                if register:
                    peripheral_general['registers'].append(register)

            if peripheral_general['registers']:
                chip_obj['peripherals'].append(peripheral_general)

        # 解析 BackDoor 區塊
        backdoor_match = re.search(r'BackDoor\s*=\s*new\(\)\s*\{(.*?)(?=\};|\Z)', chip_content, re.DOTALL)
        if backdoor_match:
            backdoor_content = backdoor_match.group(1)

            peripheral_backdoor = {
                "name": "BackDoor",
                "tag": "BackDoor",
                "description": "backdoor registers",
                "groupName": "BackDoor",
                "baseAddress": 0,
                "registers": []
            }

            # 分割每個 register
            register_blocks = re.split(r'(?=new\(\)\s*\{[^}]*Address)', backdoor_content)

            for reg_block in register_blocks:
                if not reg_block.strip() or 'Address' not in reg_block:
                    continue
                register = parse_register(reg_block)
                if register:
                    peripheral_backdoor['registers'].append(register)

            if peripheral_backdoor['registers']:
                chip_obj['peripherals'].append(peripheral_backdoor)

        json_data['devices'].append(device)

    # 寫入 JSON 檔案
    with open(output_json_path, 'w', encoding='utf-8') as f:
        json.dump(json_data, f, indent=2, ensure_ascii=False)

    print(f"轉換完成！已生成: {output_json_path}")


if __name__ == "__main__":
    cs_file = r"D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\GXXXX\G8xxxRegsiters.cs"
    json_file = r"D:\github\Motor_Test_APP\GmtTestToolV1\GXXXX.json"

    convert_csharp_to_json(cs_file, json_file)
