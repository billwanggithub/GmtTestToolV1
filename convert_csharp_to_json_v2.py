#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
將 G8xxxRegsiters.cs 轉換為 GXXXX.json 格式 (改進版)
"""

import re
import json
from typing import Dict, List, Any, Optional, Tuple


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


def find_balanced_braces(text: str, start_pos: int) -> Tuple[int, int]:
    """
    從 start_pos 開始找到第一個 '{' 並找到對應的 '}'
    返回 ('{' 位置, '}' 位置)
    """
    brace_start = text.find('{', start_pos)
    if brace_start == -1:
        return (-1, -1)

    brace_count = 1
    current_pos = brace_start + 1

    while current_pos < len(text) and brace_count > 0:
        if text[current_pos] == '{':
            brace_count += 1
        elif text[current_pos] == '}':
            brace_count -= 1
        current_pos += 1

    if brace_count == 0:
        return (brace_start, current_pos - 1)
    return (-1, -1)


def extract_registers_from_collection(collection_text: str, debug=False) -> List[str]:
    """
    從 General 或 BackDoor 集合中提取所有 register 區塊
    改進版：先找出所有 register 的起始位置，再根據位置切分
    """
    # 第一步：找出所有可能的 register 起始位置
    register_positions = []
    pos = 0

    while True:
        # 尋找下一個 new() 模式
        new_match = re.search(r'new\s*(?:RegisterModel)?\s*(?:\(\))?\s*\{', collection_text[pos:])
        if not new_match:
            break

        new_start = pos + new_match.start()
        brace_pos = collection_text.find('{', new_start)

        if brace_pos == -1:
            pos = new_start + 1
            continue

        # 檢查在下一個 { 之前（在同一行或接下來幾行）是否有 Address =
        # 限制搜尋範圍在下一個 new() 之前，避免重複匹配
        next_new_pos = collection_text.find('new', brace_pos + 1)
        if next_new_pos == -1:
            next_new_pos = len(collection_text)

        # 只在第一層大括號內搜尋 Address（限制範圍到 200 字元或下一個 new）
        search_end = min(brace_pos + 200, next_new_pos)
        lookahead_text = collection_text[brace_pos:search_end]

        # 檢查是否包含 Address =（且不在巢狀的 new() 中）
        addr_match = re.search(r'Address\s*=\s*(0[xX][0-9a-fA-F]+)', lookahead_text)

        # 確保 Address 在第一個 Fields 之前（避免匹配到 field 內的內容）
        if addr_match:
            addr_pos = addr_match.start()
            fields_pos = lookahead_text.find('Fields')

            # Address 必須在 Fields 之前，或者沒有 Fields
            if fields_pos == -1 or addr_pos < fields_pos:
                addr_value = addr_match.group(1)
                # 避免重複添加相同位置
                if not any(pos == brace_pos for pos, _ in register_positions):
                    register_positions.append((brace_pos, addr_value))
                    if debug:
                        print(f"  [DEBUG] Found register start at pos {brace_pos}, address: {addr_value}")

        pos = new_start + 1

    if debug:
        print(f"  [DEBUG] Total register positions found: {len(register_positions)}")

    # 第二步：根據位置切分 register 區塊
    registers = []
    for i, (start_pos, addr_value) in enumerate(register_positions):
        # 確定這個 register 的結束位置
        # 如果有下一個 register，結束位置就是下一個的開始位置之前
        # 否則就是整個 collection 的結束
        if i + 1 < len(register_positions):
            end_pos = register_positions[i + 1][0]
            # 向前找到最後一個 },
            # 從 end_pos 往前找，找到第一個 },
            search_start = max(start_pos, end_pos - 50)
            temp_text = collection_text[search_start:end_pos]
            # 找最後一個 },
            last_brace_comma = temp_text.rfind('},')
            if last_brace_comma != -1:
                end_pos = search_start + last_brace_comma + 1  # 包含 }
            else:
                # 如果找不到 },，就找最後一個 }
                last_brace = temp_text.rfind('}')
                if last_brace != -1:
                    end_pos = search_start + last_brace + 1
        else:
            # 最後一個 register，找到對應的結束括號
            brace_start, brace_end = find_balanced_braces(collection_text, start_pos)
            if brace_end != -1:
                end_pos = brace_end + 1
            else:
                end_pos = len(collection_text)

        block_text = collection_text[start_pos:end_pos]
        registers.append(block_text)

        if debug:
            print(f"  [DEBUG] Register {i+1} at {addr_value}: block length = {len(block_text)}")

    return registers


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
        start = int(enumerable_match.group(1))
        count = int(enumerable_match.group(2))

        # 嘗試提取 Select 中的公式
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
    if ro_match and ro_match.group(1).upper() == '0XFF':
        register['access'] = 'read-only'
    else:
        register['access'] = 'read-write'

    # 提取 Fields
    register['fields'] = []

    # 找到 Fields 定義
    fields_match = re.search(r'Fields\s*=\s*new(?:\s+List<\w+>)?\s*\(\)', register_text)
    if fields_match:
        fields_start_pos = fields_match.end()
        brace_start, brace_end = find_balanced_braces(register_text, fields_start_pos)

        if brace_start != -1:
            fields_text = register_text[brace_start+1:brace_end]

            # 提取所有 field 定義
            field_pos = 0
            while True:
                field_match = re.search(r'new\s+(?:Variable|Bit)Model\s*(?:\(\))?\s*\{', fields_text[field_pos:])
                if not field_match:
                    break

                field_start = field_pos + field_match.start()
                field_brace_start, field_brace_end = find_balanced_braces(fields_text, field_start)

                if field_brace_start == -1:
                    break

                field_block = fields_text[field_brace_start:field_brace_end+1]
                field = parse_field(field_block)
                if field:
                    register['fields'].append(field)

                field_pos = field_brace_end + 1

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
    # 使用更精確的方法找到每個 RegisterCollectionModel
    chip_pattern = r'public\s+static\s+RegisterCollectionModel\s+(\w+)\s*\{\s*get;\s*set;\s*\}\s*='
    chip_matches = list(re.finditer(chip_pattern, content))

    for i, chip_match in enumerate(chip_matches):
        chip_name = chip_match.group(1)
        chip_start = chip_match.end()

        # 找到這個晶片定義的結束位置（下一個晶片開始或檔案結束）
        if i + 1 < len(chip_matches):
            chip_end = chip_matches[i + 1].start()
        else:
            chip_end = len(content)

        chip_content = content[chip_start:chip_end]

        print(f"處理晶片: {chip_name}")

        # 建立 device
        device = {
            "name": chip_name.rstrip('LP'),  # 移除 L 或 P 後綴
            "chips": [
                {
                    "name": chip_name,
                    "protocol": "i2c",
                    "chainId": 0,
                    "address": "0x00",
                    "hardwareVersion": chip_name[-1] if chip_name[-1] in ['L', 'P'] else "",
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
        general_match = re.search(r'General\s*=\s*new(?:\s+List<RegisterModel>)?\s*(?:\(\))?', chip_content)
        if general_match:
            general_start = general_match.end()
            general_brace_start, general_brace_end = find_balanced_braces(chip_content, general_start)

            if general_brace_start != -1:
                general_content = chip_content[general_brace_start:general_brace_end+1]

                peripheral_general = {
                    "name": "General",
                    "tag": "General",
                    "description": "common registers",
                    "groupName": "General",
                    "baseAddress": 0,
                    "registers": []
                }

                # 提取所有 register
                register_blocks = extract_registers_from_collection(general_content)
                print(f"  General: 找到 {len(register_blocks)} 個暫存器")

                for reg_block in register_blocks:
                    register = parse_register(reg_block)
                    if register:
                        peripheral_general['registers'].append(register)

                if peripheral_general['registers']:
                    chip_obj['peripherals'].append(peripheral_general)

        # 解析 BackDoor 區塊
        backdoor_match = re.search(r'BackDoor\s*=\s*new(?:\s+List<RegisterModel>)?\s*(?:\(\))?', chip_content)
        if backdoor_match:
            backdoor_start = backdoor_match.end()
            backdoor_brace_start, backdoor_brace_end = find_balanced_braces(chip_content, backdoor_start)

            if backdoor_brace_start != -1:
                backdoor_content = chip_content[backdoor_brace_start:backdoor_brace_end+1]

                peripheral_backdoor = {
                    "name": "BackDoor",
                    "tag": "BackDoor",
                    "description": "backdoor registers",
                    "groupName": "BackDoor",
                    "baseAddress": 0,
                    "registers": []
                }

                # 提取所有 register
                debug_mode = (chip_name == "G8200")
                if debug_mode:
                    print("  [DEBUG] Starting G8200 BackDoor extraction...")
                register_blocks = extract_registers_from_collection(backdoor_content, debug=debug_mode)
                print(f"  BackDoor: 找到 {len(register_blocks)} 個暫存器")

                # 調試：顯示每個 register 的地址
                if chip_name == "G8200":
                    debug_addrs = []
                    for reg_block in register_blocks:
                        addr_match = re.search(r'Address\s*=\s*(0[xX][0-9a-fA-F]+)', reg_block)
                        if addr_match:
                            debug_addrs.append(addr_match.group(1))
                    print(f"  G8200 BackDoor addresses: {debug_addrs}")

                for reg_block in register_blocks:
                    register = parse_register(reg_block)
                    if register:
                        peripheral_backdoor['registers'].append(register)

                if peripheral_backdoor['registers']:
                    chip_obj['peripherals'].append(peripheral_backdoor)

        json_data['devices'].append(device)

    # 寫入 JSON 檔案
    with open(output_json_path, 'w', encoding='utf-8') as f:
        json.dump(json_data, f, indent=2, ensure_ascii=False)

    print(f"\n轉換完成！已生成: {output_json_path}")


if __name__ == "__main__":
    cs_file = r"D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\GXXXX\G8xxxRegsiters.cs"
    json_file = r"D:\github\Motor_Test_APP\GmtTestToolV1\GXXXX.json"

    convert_csharp_to_json(cs_file, json_file)
