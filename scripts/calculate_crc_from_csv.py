#!/usr/bin/env python3
"""
Calculate CRC-16 (Modbus) from Register CSV Export

This script reads a CSV file exported from the Register View
and calculates the CRC-16 checksum using the Modbus standard.

Usage:
    python calculate_crc_from_csv.py [csv_file]

    If no file is specified, a file dialog will open to select the CSV file.

CSV Format (expected):
    Address,Value,Size
    0x00,0x5A,8
    0x01,0x3C,8
    ...

Author: GmtTestTool Development Team
Date: 2026-02-06
"""

import sys
import csv
from pathlib import Path
import tkinter as tk
from tkinter import filedialog


def calculate_crc16_ccitt(data: bytes) -> int:
    """
    Calculate CRC-16-CCITT checksum (matches C# CrcHelper.cs).

    This implementation matches the C# version in Helpers/CrcHelper.cs:
    - Initial CRC: 0xFFFF
    - Polynomial: 0x1021 (CRC-16-CCITT)
    - Processing: MSB first with lookup table

    Args:
        data: Byte array to calculate CRC for

    Returns:
        CRC-16 value (0x0000 - 0xFFFF)
    """
    # Build CRC-16-CCITT lookup table
    crc16_table = []
    polynomial = 0x1021

    for i in range(256):
        crc = i << 8
        for j in range(8):
            if crc & 0x8000:
                crc = ((crc << 1) ^ polynomial) & 0xFFFF
            else:
                crc = (crc << 1) & 0xFFFF
        crc16_table.append(crc)

    # Calculate CRC using lookup table
    crc = 0xFFFF
    for byte in data:
        table_index = ((crc >> 8) ^ byte) & 0xFF
        crc = ((crc << 8) ^ crc16_table[table_index]) & 0xFFFF

    return crc


def parse_hex_value(value_str: str) -> int:
    """
    Parse hexadecimal value from string.

    Supports formats: 0x5A, 5A, 0X5A

    Args:
        value_str: String containing hex value

    Returns:
        Integer value

    Raises:
        ValueError: If value cannot be parsed
    """
    value_str = value_str.strip()
    if value_str.lower().startswith('0x'):
        return int(value_str, 16)
    else:
        return int(value_str, 16)


def append_value_bytes(payload: bytearray, val: int, size: int):
    """
    Append value bytes based on register size (matches C# CrcHelper.AppendValueBytes).

    Args:
        payload: Byte array to append to
        val: Register value
        size: Register size in bits
    """
    if size <= 8:
        payload.append(val & 0xFF)
    elif size <= 16:
        payload.append((val >> 8) & 0xFF)  # High byte first
        payload.append(val & 0xFF)         # Then low byte
    elif size <= 24:
        payload.append((val >> 16) & 0xFF)
        payload.append((val >> 8) & 0xFF)
        payload.append(val & 0xFF)
    else:  # 32-bit
        payload.append((val >> 24) & 0xFF)
        payload.append((val >> 16) & 0xFF)
        payload.append((val >> 8) & 0xFF)
        payload.append(val & 0xFF)


def read_csv_registers(csv_path: Path) -> list[tuple[int, int, int]]:
    """
    Read register address, value, and size from CSV file.

    Args:
        csv_path: Path to CSV file

    Returns:
        List of (address, value, size) tuples, sorted by address

    Raises:
        FileNotFoundError: If CSV file doesn't exist
        ValueError: If CSV format is invalid
    """
    if not csv_path.exists():
        raise FileNotFoundError(f"CSV file not found: {csv_path}")

    registers = []

    # Try UTF-8 with BOM first, then regular UTF-8
    encodings = ['utf-8-sig', 'utf-8']

    for encoding in encodings:
        try:
            with open(csv_path, 'r', encoding=encoding) as f:
                reader = csv.DictReader(f)

                # Normalize field names (strip whitespace)
                if reader.fieldnames:
                    normalized_fieldnames = [field.strip() for field in reader.fieldnames]
                    print(f"DEBUG: CSV columns detected: {normalized_fieldnames}")
                    print(f"DEBUG: Using encoding: {encoding}")

                    # Check if required columns exist (case-insensitive and whitespace-tolerant)
                    has_address = any(field.strip().lower() == 'address' for field in reader.fieldnames)
                    has_value = any(field.strip().lower() == 'value' for field in reader.fieldnames)
                    has_size = any(field.strip().lower() == 'size' for field in reader.fieldnames)
                else:
                    has_address = has_value = has_size = False

                if not has_address or not has_value:
                    if encoding == encodings[-1]:  # Last encoding attempt
                        available_cols = ', '.join(normalized_fieldnames) if reader.fieldnames else 'None'
                        raise ValueError(f"CSV must have 'Address' and 'Value' columns. Found: {available_cols}")
                    else:
                        continue  # Try next encoding

                # Find the actual column names (case-insensitive)
                address_col = next((field for field in reader.fieldnames if field.strip().lower() == 'address'), 'Address')
                value_col = next((field for field in reader.fieldnames if field.strip().lower() == 'value'), 'Value')
                size_col = next((field for field in reader.fieldnames if field.strip().lower() == 'size'), None) if has_size else None

                for row_num, row in enumerate(reader, start=2):  # start=2 because row 1 is header
                    try:
                        address = parse_hex_value(row[address_col])
                        value = parse_hex_value(row[value_col])

                        # Size column is optional (default to 8-bit for backward compatibility)
                        if has_size and size_col:
                            size = int(row[size_col].strip())
                        else:
                            size = 8  # Default to 8-bit if Size column missing

                        registers.append((address, value, size))
                    except ValueError as e:
                        raise ValueError(f"Invalid data at row {row_num}: {e}")

                # If we got here, parsing was successful
                break

        except Exception as e:
            if encoding == encodings[-1]:  # Last encoding attempt
                raise
            continue  # Try next encoding

    # Sort by address
    registers.sort(key=lambda x: x[0])

    return registers


def display_register_data(registers: list[tuple[int, int, int]], max_display: int = 20):
    """
    Display register data in formatted table.

    Args:
        registers: List of (address, value, size) tuples
        max_display: Maximum number of registers to display
    """
    print(f"\n{'='*60}")
    print(f"Register Data ({len(registers)} total registers)")
    print(f"{'='*60}")
    print(f"{'Address':<12} {'Value':<12} {'Size':<8} {'Binary':<12}")
    print(f"{'-'*60}")

    display_count = min(len(registers), max_display)

    for i, (addr, val, size) in enumerate(registers[:display_count]):
        if size <= 8:
            binary_str = f"{val:08b}"
            val_str = f"0x{val:02X}"
        elif size <= 16:
            binary_str = f"{val:016b}"
            val_str = f"0x{val:04X}"
        else:
            binary_str = f"{val:032b}"
            val_str = f"0x{val:08X}"

        print(f"0x{addr:04X}       {val_str:<12} {size:<8} {binary_str}")

    if len(registers) > max_display:
        print(f"... ({len(registers) - max_display} more registers)")

    print(f"{'='*60}\n")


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


def main():
    """Main entry point."""
    csv_file = None

    # Check if file provided as command-line argument
    if len(sys.argv) >= 2:
        csv_file = Path(sys.argv[1])
        print(f"Using file from command line: {csv_file}")
    else:
        # No argument provided - open file dialog
        print("No file specified. Opening file dialog...")
        csv_file = select_csv_file()

        if csv_file is None:
            print("No file selected. Exiting.")
            sys.exit(0)

    print(f"\nReading CSV file: {csv_file}")

    try:
        # Read register data
        registers = read_csv_registers(csv_file)

        if not registers:
            print("Error: No register data found in CSV file")
            sys.exit(1)

        # Display register data (first 20 entries)
        display_register_data(registers, max_display=20)

        # Build byte array using register size (matches C# CrcHelper.AppendValueBytes)
        data_to_hash = bytearray()
        for addr, val, size in registers:
            append_value_bytes(data_to_hash, val, size)

        print(f"DEBUG: Total bytes for CRC calculation: {len(data_to_hash)}")
        print(f"DEBUG: Byte stream (first 32 bytes): {' '.join(f'0x{b:02X}' for b in data_to_hash[:32])}")
        if len(data_to_hash) > 32:
            print(f"       ... ({len(data_to_hash) - 32} more bytes)")
        print()

        # Calculate CRC-16-CCITT (matches C# implementation)
        crc = calculate_crc16_ccitt(bytes(data_to_hash))

        # Display results
        print(f"{'='*60}")
        print(f"CRC-16-CCITT Calculation Results")
        print(f"{'='*60}")
        print(f"Total Registers:  {len(registers)}")
        print(f"Address Range:    0x{registers[0][0]:04X} - 0x{registers[-1][0]:04X}")
        print(f"Total Bytes:      {len(data_to_hash)}")
        print(f"CRC-16-CCITT:     0x{crc:04X} ({crc})")
        print(f"{'='*60}\n")

        # Verification instructions
        print("Verification:")
        print("  Compare this CRC value with the one displayed in the")
        print("  Register View (GUI CRC display) or Programming Mode Window.")
        print()

    except FileNotFoundError as e:
        print(f"Error: {e}")
        sys.exit(1)
    except ValueError as e:
        print(f"Error: {e}")
        sys.exit(1)
    except Exception as e:
        print(f"Unexpected error: {e}")
        sys.exit(1)


if __name__ == "__main__":
    main()
