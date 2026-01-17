import json
import sys
import os

def inspect_json(file_path):
    if not os.path.exists(file_path):
        print(f"File not found: {file_path}")
        return

    try:
        with open(file_path, 'r', encoding='utf-8') as f:
            data = json.load(f)
        
        print(f"Inspecting: {os.path.basename(file_path)}")
        print("=" * 40)
        
        # Heuristic for GmtTestTool chip definitions
        if 'devices' in data:
            print(f"Found {len(data['devices'])} device definition(s).")
            for i, device in enumerate(data['devices']):
                dev_name = device.get('name', 'N/A')
                print(f"[{i}] Device: {dev_name}")
                
                chips = device.get('chips', [])
                if not chips:
                    print("    No chips defined.")
                else:
                    for j, chip in enumerate(chips):
                        chip_name = chip.get('name', 'N/A')
                        chip_tag = chip.get('tag', 'N/A')
                        print(f"    - Chip: {chip_name:<10} | Tag: {chip_tag}")
                print("-" * 20)
        else:
            # Fallback for generic JSON
            print("Root Keys:", list(data.keys()))

    except json.JSONDecodeError as e:
        print(f"JSON Error: {e}")
    except Exception as e:
        print(f"Error: {e}")

if __name__ == "__main__":
    if len(sys.argv) < 2:
        print("Usage: python inspect_json.py <path_to_json_file>")
    else:
        inspect_json(sys.argv[1])
