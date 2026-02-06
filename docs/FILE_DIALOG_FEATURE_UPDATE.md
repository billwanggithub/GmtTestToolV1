# File Dialog Feature for CRC Calculator

**Date**: 2026-02-06
**Feature**: Added file dialog support to `calculate_crc_from_csv.py`

## Overview

The CRC calculation script now supports interactive file selection through a GUI file dialog, making it easier to use without having to type long file paths.

## Changes Made

### 1. Python Script Enhancement

**File**: `scripts/calculate_crc_from_csv.py`

**Added Dependencies**:
```python
import tkinter as tk
from tkinter import filedialog
```

**New Function**:
```python
def select_csv_file() -> Path:
    """
    Open a file dialog to select CSV file.

    Returns:
        Path to selected CSV file, or None if cancelled
    """
    # Create root window and hide it
    root = tk.Tk()
    root.withdraw()
    root.attributes('-topmost', True)

    # Get script directory as initial directory
    script_dir = Path(__file__).parent

    # Open file dialog
    file_path = filedialog.askopenfilename(
        title="Select Register CSV File",
        initialdir=script_dir,
        filetypes=[
            ("CSV files", "*.csv"),
            ("All files", "*.*")
        ]
    )

    root.destroy()

    if not file_path:
        return None

    return Path(file_path)
```

**Updated Main Function**:
- Checks if file provided as command-line argument
- If no argument, opens file dialog
- Maintains backward compatibility with command-line mode

## Usage

### Interactive Mode (New)

```bash
cd scripts
python calculate_crc_from_csv.py
```

**Behavior**:
1. Script prints: "No file specified. Opening file dialog..."
2. File dialog opens with:
   - Title: "Select Register CSV File"
   - Initial directory: scripts folder
   - Filters: CSV files (*.csv) and All files (*.*)
3. User selects CSV file
4. Script processes the file and displays CRC results

**User Experience**:
- No need to remember file names
- Visual file browser
- Filter by file type
- Can navigate to any location

### Command-Line Mode (Preserved)

```bash
cd scripts
python calculate_crc_from_csv.py M8322CA_registers_20260206_143025.csv
```

**Behavior**:
- Same as before
- Script prints: "Using file from command line: ..."
- Processes the specified file

## Benefits

1. **Easier to Use**: No need to type or copy/paste long file names
2. **Visual Selection**: Browse and see available CSV files
3. **Backward Compatible**: Command-line mode still works for scripts/automation
4. **Better UX**: File dialog starts in scripts directory by default
5. **Type Filtering**: Shows only CSV files by default (can switch to "All files")

## Requirements

- **Python**: 3.7 or higher (unchanged)
- **Dependencies**: tkinter (included in standard Python installation on Windows)
- **OS**: Works on Windows, Linux, and macOS

## Documentation Updates

Updated the following documentation files to reflect the new feature:

1. **docs/CSV_REGISTER_EXPORT_FEATURE.md**:
   - Added "方式 1: 使用檔案選擇對話框（推薦）"
   - Kept command-line mode as "方式 2"

2. **docs/SCRIPTS_TERMINAL_FEATURE.md**:
   - Updated Step 3 to show both methods
   - Recommends file dialog method

3. **scripts/README.md**:
   - Added "Interactive Mode (Recommended)" section
   - Updated examples to show both modes
   - Clarified usage instructions

## Testing

**Test Case 1: File Dialog Mode**
```bash
python calculate_crc_from_csv.py
```
✅ File dialog opens
✅ Default directory is scripts folder
✅ CSV file filter works
✅ Selected file is processed correctly

**Test Case 2: Command-Line Mode**
```bash
python calculate_crc_from_csv.py test_sample.csv
```
✅ File is processed without dialog
✅ Output matches expected format
✅ CRC calculation is correct (0xDF01 for test data)

**Test Case 3: Cancel Dialog**
```bash
python calculate_crc_from_csv.py
# User clicks Cancel in dialog
```
✅ Script prints "No file selected. Exiting."
✅ Exits gracefully with code 0

## Example Output

**Interactive Mode:**
```
No file specified. Opening file dialog...
[File dialog opens]
Reading CSV file: M8322CA_registers_20260206_143025.csv

==================================================
Register Data (45 total registers)
==================================================
[... register data ...]

==================================================
CRC-16 Calculation Results
==================================================
Total Registers:  45
Address Range:    0x0000 - 0x002C
CRC-16 (Modbus):  0x1A3F (6719)
==================================================
```

**Command-Line Mode:**
```
Using file from command line: test_sample.csv

Reading CSV file: test_sample.csv

==================================================
Register Data (5 total registers)
==================================================
[... register data ...]

==================================================
CRC-16 Calculation Results
==================================================
Total Registers:  5
Address Range:    0x0000 - 0x0004
CRC-16 (Modbus):  0xDF01 (57089)
==================================================
```

## Notes

- **tkinter Availability**: tkinter is included in the standard Python installation on Windows. On Linux, it may need to be installed separately (e.g., `sudo apt-get install python3-tk`).
- **File Dialog Behavior**: The dialog window is set to always appear on top (`-topmost`) to ensure visibility.
- **Initial Directory**: The dialog opens in the scripts directory, making it easy to find recently exported CSV files.
- **File Filters**: Default filter shows only `.csv` files, but users can switch to "All files" if needed.

## Related Features

- **CSV Export**: Register View → Right-click → "Dump Registers to CSV"
- **Scripts Terminal**: Tools → System → Scripts Terminal
- **CRC Verification**: Compare calculated CRC with Programming Mode Window

## Future Enhancements (Optional)

Potential improvements for future versions:

1. **Recent Files**: Remember and show recently used CSV files
2. **Drag & Drop**: Support drag-and-drop of CSV files onto the script
3. **Batch Mode**: Process multiple CSV files at once
4. **GUI Application**: Full GUI wrapper with file list and CRC history

---

**Status**: ✅ Implemented and Tested
**Build Status**: ✅ Script runs successfully
**Documentation**: ✅ Updated
**User Experience**: ✅ Improved
