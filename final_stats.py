#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
最終統計報告
"""

import json

with open('GXXXX.json', encoding='utf-8') as f:
    data = json.load(f)

devices = data['devices']

total_regs = sum(len(p['registers']) for d in devices for c in d['chips'] for p in c['peripherals'])
total_fields = sum(len(r['fields']) for d in devices for c in d['chips'] for p in c['peripherals'] for r in p['registers'])
fields_with_options = sum(1 for d in devices for c in d['chips'] for p in c['peripherals'] for r in p['registers'] for f in r['fields'] if 'options' in f)
fields_with_formulas = sum(1 for d in devices for c in d['chips'] for p in c['peripherals'] for r in p['registers'] for f in r['fields'] if 'optionsFormula' in f)

print('=' * 60)
print('轉換結果統計')
print('=' * 60)
print(f'設備數量: {len(devices)}')
print(f'晶片數量: {sum(len(d["chips"]) for d in devices)}')
print(f'周邊數量: {sum(len(c["peripherals"]) for d in devices for c in d["chips"])}')
print(f'暫存器總數: {total_regs}')
print(f'欄位總數: {total_fields}')
print(f'有 options 的欄位: {fields_with_options}')
print(f'有 optionsFormula 的欄位: {fields_with_formulas}')
print()

print('各晶片暫存器數量:')
for d in devices:
    for c in d['chips']:
        gen_regs = sum(len(p['registers']) for p in c['peripherals'] if p['name'] == 'General')
        bd_regs = sum(len(p['registers']) for p in c['peripherals'] if p['name'] == 'BackDoor')
        print(f'  {c["name"]}: General={gen_regs}, BackDoor={bd_regs}, 小計={gen_regs+bd_regs}')

print()
print('=' * 60)
print('轉換完成！')
print('=' * 60)
