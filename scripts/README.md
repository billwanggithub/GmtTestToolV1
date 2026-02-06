# Register CRC Verification Scripts

This directory contains utility scripts for working with register data exported from GmtTestTool.

## calculate_crc_from_csv.py

Calculate CRC-16 (Modbus) checksum from register CSV exports.

### Purpose

This script allows you to verify the register polling CRC values displayed in the Programming Mode Window by:
1. Exporting register data to CSV from the Register View
2. Calculating the CRC-16 checksum offline
3. Comparing with the real-time CRC displayed in the application

### Usage

The script supports two modes:

**Interactive Mode (Recommended)**

```bash
python calculate_crc_from_csv.py
```

When run without arguments, the script will open a file dialog to let you select the CSV file.

**Command-Line Mode**

```bash
python calculate_crc_from_csv.py <csv_file>
```

You can also specify the CSV file path directly as an argument.

### Example

**Using File Dialog:**

```bash
# Export registers using Register View context menu: "Dump Registers to CSV"
# Then run the script
python calculate_crc_from_csv.py
# A file dialog will open - select your exported CSV file
```

**Using Command Line:**

```bash
# Export registers using Register View context menu: "Dump Registers to CSV"
# This creates a file like: M8322CA_registers_20260206_143025.csv

# Calculate CRC by specifying the file
python calculate_crc_from_csv.py M8322CA_registers_20260206_143025.csv
```

### Output

```
Reading CSV file: M8322CA_registers_20260206_143025.csv

==================================================
Register Data (45 total registers)
==================================================
Address      Value        Binary
--------------------------------------------------
0x0000       0x5A         01011010
0x0001       0x3C         00111100
0x0002       0xFF         11111111
...
==================================================

==================================================
CRC-16 Calculation Results
==================================================
Total Registers:  45
Address Range:    0x0000 - 0x002C
CRC-16 (Modbus):  0x1A3F (6719)
==================================================

Verification:
  Compare this CRC value with the one displayed in the
  Programming Mode Window during register polling.
```

### How to Use for Verification

#### Step 1: Export Registers to CSV

1. Open Register View in GmtTestTool
2. Load a chip definition (e.g., M8322CA)
3. Right-click on the register tree view
4. Select **"Dump Registers to CSV"** from the context menu
5. Choose a location to save the CSV file

The CSV file will contain:
```csv
Address,Value
0x00,0x5A
0x01,0x3C
0x02,0xFF
...
```

#### Step 2: Calculate CRC

Run the Python script (using file dialog is easier):
```bash
python calculate_crc_from_csv.py
```

Or specify the file directly:
```bash
python calculate_crc_from_csv.py M8322CA_registers_20260206_143025.csv
```

#### Step 3: Compare with Real-Time CRC

1. In GmtTestTool, enter **Programming Mode** for MXXXX chip
2. Enable **Register Polling** in Programming Mode Window
3. Observe the **Register CRC** value displayed in the UI
4. Compare this value with the CRC calculated by the script

If the values match, the register polling is working correctly!

### CRC-16 Algorithm Details

The script uses the **CRC-16 Modbus** standard, which matches the implementation in `MxxxxOperationService.cs`:

- **Initial Value**: 0xFFFF
- **Polynomial**: 0xA001 (reversed)
- **Processing**: LSB first
- **Output**: 16-bit value (0x0000 - 0xFFFF)

### CSV File Format

The script expects a CSV file with two columns:

| Column | Format | Description |
|--------|--------|-------------|
| Address | `0x00` - `0xFFFF` | Register address (hex) |
| Value | `0x00` - `0xFF` | Register value (hex, 8-bit) |

**Example:**
```csv
Address,Value
0x00,0x5A
0x01,0x3C
0x84,0x0A
```

### Requirements

- Python 3.7 or higher
- No external dependencies (uses only standard library)

### Troubleshooting

#### Error: "CSV must have 'Address' and 'Value' columns"

Make sure the CSV file was exported from GmtTestTool using the "Dump Registers to CSV" feature. Manual CSV files must have exactly these column names.

#### Warning: "Value exceeds byte range"

Register values should be 8-bit (0x00 - 0xFF). If a value is larger, it will be truncated to 8 bits automatically.

#### CRC Mismatch

If the calculated CRC doesn't match the real-time value:
1. Ensure the CSV was exported **before** entering Programming Mode
2. Make sure all registers are included in the export
3. Check that the chip definition matches (e.g., same "General" peripheral tag)
4. Verify that register polling is reading the same address range

### Related Code

- **CSV Export**: `ViewModels/RegisterViewViewModel.cs` (DumpRegistersToCsvCommand)
- **CRC Calculation**: `Services/Hardware/MxxxxOperationService.cs` (CalculateCrc16)
- **Register Polling**: `Services/Hardware/MxxxxOperationService.cs` (WatchdogAndRegisterPollingLoop)

---

**Created**: 2026-02-06
**Author**: GmtTestTool Development Team
