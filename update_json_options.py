"""
自動更新 MXXXX.json，添加從 MxxxxModel.cs 提取的選項列表
作者: Claude Code
日期: 2025-12-25
"""

import json
import re
import shutil
from datetime import datetime
from typing import Dict, List, Any, Optional


class OptionsExtractor:
    """從 MxxxxModel.cs 提取選項資料"""

    def __init__(self, cs_file_path: str):
        self.cs_file_path = cs_file_path
        self.options_map = {}  # {chip_name: {register_name: {field_tag: options_data}}}

    def extract_all_options(self):
        """提取所有選項資料"""
        print("開始從 MxxxxModel.cs 提取選項資料...")

        with open(self.cs_file_path, 'r', encoding='utf-8') as f:
            content = f.read()

        # 提取 M8322caRegisters (行 4201-5177)
        self._extract_register_options(content, "M8322CA", 4201, 5177)

        # 提取 M8421baRegisters (行 5980-6850)
        self._extract_register_options(content, "M8421BA", 5980, 6850)

        print(f"提取完成！共找到 {sum(len(regs) for chip in self.options_map.values() for regs in chip.values())} 個暫存器的選項資料")

    def _extract_register_options(self, content: str, chip_name: str, start_line: int, end_line: int):
        """提取特定範圍內的暫存器選項"""
        lines = content.split('\n')
        target_lines = lines[start_line-1:end_line]

        # 初始化晶片資料
        if chip_name not in self.options_map:
            self.options_map[chip_name] = {}

        current_register = None
        in_register_block = False
        in_fields_block = False
        register_lines = []
        bracket_depth = 0
        fields_start_depth = 0
        register_count = 0

        for i, line in enumerate(target_lines):
            if not in_register_block:
                # 檢測暫存器名稱（向後看幾行確認這是一個暫存器區塊）
                if 'Name = "REG' in line:
                    match = re.search(r'Name\s*=\s*"(REG\d+)"', line)
                    if match:
                        current_register = match.group(1)
                        # 向前找到 new() 開始
                        start_idx = i
                        while start_idx > 0 and 'new()' not in target_lines[start_idx]:
                            start_idx -= 1

                        # 從 new() 開始收集
                        in_register_block = True
                        register_lines = target_lines[start_idx:i+1]
                        # 計算到目前為止的 bracket_depth
                        bracket_depth = sum(l.count('{') - l.count('}') for l in register_lines)
                        continue

            if in_register_block:
                register_lines.append(line)

                # 追蹤大括號深度
                bracket_depth += line.count('{') - line.count('}')

                # 檢測 Fields 區塊開始
                if 'Fields = new()' in line:
                    in_fields_block = True
                    fields_start_depth = bracket_depth

                # 檢查是否到達暫存器結束（回到初始深度或負數）
                if bracket_depth <= 0 and len(register_lines) > 3:
                    # 解析這個暫存器的 Fields
                    if in_fields_block and current_register:
                        register_count += 1
                        # print(f"    [PARSE] 解析暫存器: {current_register}")
                        register_content = '\n'.join(register_lines)
                        self._parse_fields(chip_name, current_register, register_content)

                    # 重置
                    in_register_block = False
                    in_fields_block = False
                    current_register = None
                    register_lines = []
                    bracket_depth = 0

        print(f"  {chip_name}: 找到 {register_count} 個暫存器")

    def _parse_fields(self, chip_name: str, register_name: str, fields_block: str):
        """解析 Fields 區塊中的選項"""
        # 使用更穩健的方法：逐行解析，追蹤大括號
        lines = fields_block.split('\n')

        current_field = None
        current_field_lines = []
        in_field = False
        bracket_depth = 0
        base_depth = 0
        field_count = 0

        for line in lines:
            # 檢測 field 開始
            if re.search(r'new\s+(BitModel|VariableModel)\(\)', line):
                in_field = True
                current_field_lines = [line]
                bracket_depth = line.count('{') - line.count('}')
                base_depth = bracket_depth
                field_count += 1
                continue

            if in_field:
                current_field_lines.append(line)
                bracket_depth += line.count('{') - line.count('}')

                # 檢查是否完成一個 field（回到基準深度以下）
                if bracket_depth < base_depth or (bracket_depth == 0 and '}' in line):
                    # 解析這個 field
                    field_content = '\n'.join(current_field_lines)
                    self._parse_single_field(chip_name, register_name, field_content)

                    # 重置
                    in_field = False
                    current_field_lines = []
                    bracket_depth = 0

        # if register_name == "REG00":
        #     print(f"      [DEBUG] REG00 找到 {field_count} 個 fields")

    def _parse_single_field(self, chip_name: str, register_name: str, field_content: str):
        """解析單一 field"""
        # 提取 Tag 或 Name
        tag_match = re.search(r'Tag\s*=\s*"([^"]+)"', field_content)
        if tag_match:
            tag = tag_match.group(1)
        else:
            # 如果沒有 Tag，使用 Name
            name_match = re.search(r'Name\s*=\s*"([^"]+)"', field_content)
            if not name_match:
                return
            tag = name_match.group(1)

        # # 調試：檢查特定 field
        # if tag == "Align Current(mA)":
        #     print(f"\n[DEBUG] 找到 Align Current(mA) field:")
        #     print(f"  內容長度: {len(field_content)} 字元")
        #     print(f"  包含 ComboBoxList: {'ComboBoxList' in field_content}")
        #     print(f"  包含 ItemList: {'ItemList' in field_content}")

        # 檢查是否有 ItemList, ComboBoxList 或 Enumerable.Range
        # 優先順序: ComboBoxList > Enumerable.Range > ItemList
        # 因為 ComboBoxList 提供了索引映射，更精確
        options_data = None

        # 1. 檢查 ComboBoxList (優先處理)
        if not options_data:
            # 使用大括號平衡來捕獲整個 ComboBoxList
            combobox_start = field_content.find('ComboBoxList = new()')
            if combobox_start != -1:
                # 從 ComboBoxList 開始位置後的第一個 { 開始計數
                start_brace_idx = field_content.find('{', combobox_start)
                if start_brace_idx != -1:
                    bracket_count = 0
                    end_idx = start_brace_idx
                    for i in range(start_brace_idx, len(field_content)):
                        if field_content[i] == '{':
                            bracket_count += 1
                        elif field_content[i] == '}':
                            bracket_count -= 1
                            if bracket_count == 0:
                                end_idx = i
                                break

                    items_str = field_content[start_brace_idx+1:end_idx]
                    # print(f"      [COMBO] {register_name}.{tag}: 找到 ComboBoxList")
                    options_data = self._parse_comboboxlist(items_str)
                    # if options_data:
                    #     print(f"      [COMBO] 解析成功: {options_data['values']}")
                    # else:
                    #     print(f"      [COMBO] 解析失敗")

        # 2. 檢查 Enumerable.Range
        if not options_data:
            enumerable_match = re.search(
                r'ItemList\s*=\s*Enumerable\.Range\((\d+),\s*(\d+)\)\.Select\(i\s*=>\s*\$?"?\{?i\s*\*\s*([\d.]+)(.*?)\}?"?\)\.Cast<object\?\>\(\)\.ToList\(\)',
                field_content
            )
            if enumerable_match:
                start = int(enumerable_match.group(1))
                count = int(enumerable_match.group(2))
                step = float(enumerable_match.group(3))
                format_part = enumerable_match.group(4).strip()

                # 提取格式字串
                format_str = "F3"  # 預設
                if ':' in format_part:
                    format_match = re.search(r':([A-Z]\d+)', format_part)
                    if format_match:
                        format_str = format_match.group(1)

                options_data = {
                    'type': 'formula',
                    'start': start,
                    'count': count,
                    'step': step,
                    'offset': 0,
                    'format': format_str
                }

        # 3. 檢查 ItemList（最後處理，因為可能被註解掉）
        if not options_data:
            # 先嘗試多行匹配（包含換行）
            itemlist_match = re.search(r'ItemList\s*=\s*new\(\)\s*\{((?:[^{}]|\{[^{}]*\})*)\}', field_content, re.DOTALL)
            if itemlist_match:
                items_str = itemlist_match.group(1)
                # 檢查是否包含多行（可能有巢狀結構）
                if '\n' in items_str and ('SpeedProfile' in items_str or items_str.count('"') > 4):
                    # 多行 ItemList
                    options_data = self._parse_multiline_itemlist(items_str)
                else:
                    # 單行 ItemList
                    options_data = self._parse_itemlist(items_str)

        # 儲存選項資料
        if options_data:
            if register_name not in self.options_map[chip_name]:
                self.options_map[chip_name][register_name] = {}
            self.options_map[chip_name][register_name][tag] = options_data
            # print(f"    [DEBUG] 儲存選項: {chip_name}.{register_name}.{tag} = {options_data['type']}")

    def _parse_itemlist(self, items_str: str) -> Optional[Dict[str, Any]]:
        """解析 ItemList（單行）"""
        # 分割項目
        items = []
        parts = re.split(r',\s*(?![^{]*\})', items_str)

        for part in parts:
            part = part.strip()
            if not part:
                continue

            # 處理 SpeedProfile.XXX
            if 'SpeedProfile.' in part:
                profile_match = re.search(r'SpeedProfile\.(\w+)', part)
                if profile_match:
                    items.append(profile_match.group(1))
                continue

            # 處理字串
            string_match = re.search(r'"([^"]*)"', part)
            if string_match:
                items.append(string_match.group(1))
                continue

            # 處理數字
            try:
                # 嘗試轉換為整數
                if '.' not in part:
                    items.append(int(part))
                else:
                    items.append(float(part))
            except ValueError:
                # 如果無法轉換，保持原樣
                items.append(part)

        if items:
            return {'type': 'options', 'values': items}
        return None

    def _parse_multiline_itemlist(self, items_str: str) -> Optional[Dict[str, Any]]:
        """解析 ItemList（多行）"""
        items = []
        lines = items_str.split('\n')

        for line in lines:
            line = line.strip()
            if not line or line == ',':
                continue

            # 移除尾隨的逗號
            line = line.rstrip(',')

            # 處理 SpeedProfile.XXX
            if 'SpeedProfile.' in line:
                profile_match = re.search(r'SpeedProfile\.(\w+)', line)
                if profile_match:
                    items.append(profile_match.group(1))
                continue

            # 處理字串
            string_match = re.search(r'"([^"]*)"', line)
            if string_match:
                items.append(string_match.group(1))
                continue

            # 處理數字
            number_match = re.search(r'^([\d.]+)$', line)
            if number_match:
                try:
                    if '.' in line:
                        items.append(float(line))
                    else:
                        items.append(int(line))
                except ValueError:
                    pass

        if items:
            return {'type': 'options', 'values': items}
        return None

    def _parse_comboboxlist(self, items_str: str) -> Optional[Dict[str, Any]]:
        """解析 ComboBoxList"""
        # 提取所有 new() { Index = X, Value = Y }
        pattern = r'new\(\)\s*\{\s*Index\s*=\s*(\d+)\s*,\s*Value\s*=\s*([\d.]+)\s*\}'
        matches = re.finditer(pattern, items_str)

        options_map = []
        for match in matches:
            index = int(match.group(1))
            value_str = match.group(2)

            # 判斷是整數還是浮點數
            if '.' in value_str:
                value = float(value_str)
            else:
                value = int(value_str)

            options_map.append({'index': index, 'value': value})

        if options_map:
            return {'type': 'optionsMap', 'values': options_map}
        return None


class JsonUpdater:
    """更新 MXXXX.json"""

    def __init__(self, json_file_path: str, options_map: Dict):
        self.json_file_path = json_file_path
        self.options_map = options_map

        # 統計資料
        self.stats = {
            'total_fields': 0,
            'added_options': 0,
            'added_optionsMap': 0,
            'added_optionsFormula': 0,
            'skipped_existing': 0,
            'not_matched': 0,
            'errors': []
        }

    def update_json(self):
        """更新 JSON 檔案"""
        print("\n開始更新 MXXXX.json...")

        # 備份原檔案
        backup_path = self.json_file_path + '.backup'
        shutil.copy2(self.json_file_path, backup_path)
        print(f"已備份原檔案至: {backup_path}")

        # 讀取 JSON
        with open(self.json_file_path, 'r', encoding='utf-8') as f:
            data = json.load(f)

        # 遍歷所有 devices
        for device in data.get('devices', []):
            device_name = device.get('name', '')

            for chip in device.get('chips', []):
                chip_name = chip.get('name', '')

                # 檢查是否有對應的選項資料
                if chip_name not in self.options_map:
                    continue

                print(f"\n處理晶片: {chip_name}")

                # 遍歷所有 peripherals
                for peripheral in chip.get('peripherals', []):
                    for register in peripheral.get('registers', []):
                        register_name = register.get('name', '')

                        # 檢查是否有對應的暫存器選項
                        if register_name not in self.options_map[chip_name]:
                            continue

                        # 遍歷所有 fields
                        for field in register.get('fields', []):
                            self.stats['total_fields'] += 1
                            field_tag = field.get('tag', '')

                            # 檢查是否有對應的選項
                            if field_tag not in self.options_map[chip_name][register_name]:
                                continue

                            options_data = self.options_map[chip_name][register_name][field_tag]

                            # 檢查是否已存在選項（不覆蓋）
                            if ('options' in field or 'optionsMap' in field or 'optionsFormula' in field):
                                self.stats['skipped_existing'] += 1
                                continue

                            # 添加選項
                            self._add_options_to_field(field, options_data, chip_name, register_name, field_tag)

        # 寫回 JSON（保持縮排格式）
        with open(self.json_file_path, 'w', encoding='utf-8') as f:
            json.dump(data, f, indent=2, ensure_ascii=False)

        print(f"\n更新完成！已儲存至: {self.json_file_path}")
        self._print_stats()

    def _add_options_to_field(self, field: Dict, options_data: Dict, chip_name: str, register_name: str, field_tag: str):
        """添加選項到 field"""
        try:
            if options_data['type'] == 'options':
                field['options'] = options_data['values']
                self.stats['added_options'] += 1
                print(f"  [+] 添加 options 到 {register_name}.{field_tag}")

            elif options_data['type'] == 'optionsMap':
                field['optionsMap'] = options_data['values']
                self.stats['added_optionsMap'] += 1
                print(f"  [+] 添加 optionsMap 到 {register_name}.{field_tag}")

            elif options_data['type'] == 'formula':
                field['optionsFormula'] = {
                    'start': options_data['start'],
                    'count': options_data['count'],
                    'step': options_data['step'],
                    'offset': options_data['offset'],
                    'format': options_data['format']
                }
                self.stats['added_optionsFormula'] += 1
                print(f"  [+] 添加 optionsFormula 到 {register_name}.{field_tag}")

        except Exception as e:
            error_msg = f"添加選項失敗 ({chip_name}.{register_name}.{field_tag}): {str(e)}"
            self.stats['errors'].append(error_msg)
            print(f"  [錯誤] {error_msg}")

    def _print_stats(self):
        """輸出統計報告"""
        print("\n" + "="*60)
        print("統計報告")
        print("="*60)
        print(f"總共處理的 fields:          {self.stats['total_fields']}")
        print(f"新增 options:               {self.stats['added_options']}")
        print(f"新增 optionsMap:            {self.stats['added_optionsMap']}")
        print(f"新增 optionsFormula:        {self.stats['added_optionsFormula']}")
        print(f"跳過已存在的:               {self.stats['skipped_existing']}")
        print(f"無法匹配的:                 {self.stats['not_matched']}")
        print(f"錯誤數量:                   {len(self.stats['errors'])}")

        if self.stats['errors']:
            print("\n錯誤詳情:")
            for error in self.stats['errors']:
                print(f"  - {error}")

        print("="*60)


def main():
    """主程式"""
    cs_file = r"D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool\MXXXXV1\Models\MxxxxModel.cs"
    json_file = r"D:\github\Motor_Test_APP\GmtTestToolV1\MXXXX.json"

    print("MXXXX.json 選項更新工具")
    print(f"時間: {datetime.now().strftime('%Y-%m-%d %H:%M:%S')}")
    print("="*60)

    # 提取選項
    extractor = OptionsExtractor(cs_file)
    extractor.extract_all_options()

    # 更新 JSON
    updater = JsonUpdater(json_file, extractor.options_map)
    updater.update_json()

    print("\n[完成] 所有操作完成！")


if __name__ == "__main__":
    main()
