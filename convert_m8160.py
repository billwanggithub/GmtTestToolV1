import pandas as pd
import json
import re
import os

# Configuration
INPUT_FILE = r'docs/chips/M8160 register table.xlsx'
OUTPUT_FILE = r'chips/M8160.json'

def parse_hex(val):
    if pd.isna(val): return 0
    val = str(val).strip()
    # Handle 8'hXX
    m = re.search(r"8'h([0-9A-Fa-f]+)", val)
    if m:
        return int(m.group(1), 16)
    # Handle 0xXX
    if val.startswith('0x'):
        return int(val, 16)
    # Handle int
    try:
        return int(val)
    except:
        return 0

def clean_field_name(raw_name):
    # Remove [x:y] or [x]
    return re.sub(r'\[.*?\]', '', str(raw_name)).strip()

def get_bit_width(raw_name):
    m_range = re.search(r'\[(\d+):(\d+)\]', str(raw_name))
    if m_range:
        return int(m_range.group(1)) - int(m_range.group(2)) + 1
    m_bit = re.search(r'\[(\d+)\]', str(raw_name))
    if m_bit:
        return 1
    return 1

def parse_comment_for_field(comment, field_name):
    """
    Attempts to extract description and options from the comment text.
    Comment format often: "1. name : description / option1 / option2"
    """
    if pd.isna(comment):
        return "", []
    
    lines = str(comment).split('\n')
    # Try to find the line starting with field name or containing it
    # Normalize field name (remove array index)
    base_name = clean_field_name(field_name)
    
    target_line = ""
    for line in lines:
        if base_name in line:
            target_line = line
            break
    
    if not target_line:
        # Fallback: if single line comment and only one field, use it
        if len(lines) == 1: 
             target_line = lines[0]
        else:
            return "", []

    # Extract description part (after header like "1. name :")
    # Remove leading number and name
    # Regex: ^\d*\.?\s*name\s*[:]\s*(.*)
    # Note: escape base_name for regex
    pattern = re.compile(r'^\d*\.?\s*' + re.escape(base_name) + r'\s*(?:\[.*?\])?\s*[:]\s*(.*)', re.IGNORECASE)
    m = pattern.search(target_line)
    
    desc_part = target_line
    if m:
        desc_part = m.group(1).strip()
    else:
        # split by colon if present
        if ':' in target_line:
            desc_part = target_line.split(':', 1)[1].strip()

    # Parse options: check for slashes " / "
    # But distinguish between "unit / step" and "Opt1 / Opt2"
    # Heuristic: if description contains "/", treat as options if they look short?
    # Or just store everything as description for now?
    # User sample: "4.fan curve : COO/CCO/OOO/COP"
    options = []
    if '/' in desc_part:
        # Check if it looks like options
        parts = [p.strip() for p in desc_part.split('/')]
        # if parts are short
        if all(len(p) < 20 for p in parts):
            options = parts
            desc_part = "" # Move to options
        else:
            # Maybe mixed "Desc : Opt1 / Opt2"
            pass

    return desc_part, options

def process():
    if not os.path.exists(INPUT_FILE):
        print(f"Input file not found: {INPUT_FILE}")
        return

    df = pd.read_excel(INPUT_FILE)
    
    registers = []
    
    for idx, row in df.iterrows():
        # Address
        addr_str = str(row.get('Address[7:0]', '0')).strip()
        addr = int(addr_str, 16) if len(addr_str) <= 2 else 0 # Simple hex parse
        
        # Name
        reg_name = f"REG{addr:02X}"
        def_str = str(row.get('Definition', ''))
        
        # Initial Value
        init_val = parse_hex(row.get('Initial Value', 0))
        
        # Fields
        fields = []
        comment_blob = row.get('Comment', '')
        
        # Iterate bits 7 down to 0
        skip_count = 0
        for b in range(7, -1, -1):
            if skip_count > 0:
                skip_count -= 1
                continue
            
            col_name = f"bit{b}"
            val = row.get(col_name)
            
            if pd.isna(val) or str(val).strip() == '' or str(val).lower() == 'nan':
                # Empty bit, create a reserved field? Or just skip?
                # Usually we skip unless it's a hole.
                continue
            
            field_raw = str(val).strip()
            width = get_bit_width(field_raw)
            clean_name = clean_field_name(field_raw)
            
            # Start bit (Offset) is current bit 'b' minus width + 1?
            # E.g. bit 4, width 2. Offset = 3. Range [4:3].
            offset = b - width + 1
            if offset < 0:
                print(f"Warning: Field {field_raw} at bit {b} has invalid width {width}")
                offset = 0
            
            # Skip used bits
            skip_count = width - 1
            
            # Parse Desc/Options
            desc, opts = parse_comment_for_field(comment_blob, clean_name)
            
            field_obj = {
                "name": clean_name,
                "tag": clean_name,
                "description": desc,
                "bitOffset": offset,
                "bitWidth": width
            }
            if opts:
                field_obj["options"] = opts
                
            fields.append(field_obj)
            
        # Register Object
        reg_obj = {
            "name": reg_name,
            "tag": reg_name,
            "displayName": reg_name,
            "description": def_str, # Use definition as description
            "addressOffset": addr,
            "access": "read-write", # Default
            "resetValue": init_val,
            "fields": fields
        }
        
        registers.append(reg_obj)

    # Construct final JSON
    json_structure = {
        "devices": [
            {
                "name": "M8160",
                "chips": [
                    {
                        "name": "M8160",
                        "protocol": "i2c", # Assumption
                        "chainId": 0,
                        "address": "0xA0", # Default assumption
                        "hardwareVersion": "A0",
                        "registerVersion": "0",
                        "description": "M8160 Chip",
                        "addressSize": 8,
                        "valueSize": 8,
                        "peripherals": [
                            {
                                "name": "General",
                                "tag": "General",
                                "description": "common registers",
                                "groupName": "General",
                                "baseAddress": 0,
                                "registers": registers
                            }
                        ]
                    }
                ]
            }
        ]
    }
    
    with open(OUTPUT_FILE, 'w', encoding='utf-8') as f:
        json.dump(json_structure, f, indent=2, ensure_ascii=False)
    
    print(f"Conversion complete. Saved to {OUTPUT_FILE}")

if __name__ == '__main__':
    process()
