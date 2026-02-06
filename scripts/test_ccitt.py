#!/usr/bin/env python3
"""
Test CRC-16-CCITT with exact JSON data
"""

def calculate_crc16_ccitt(data: bytes) -> int:
    """Calculate CRC-16-CCITT (matches C# implementation)."""
    # Build lookup table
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

    # Calculate CRC
    crc = 0xFFFF
    for byte in data:
        table_index = ((crc >> 8) ^ byte) & 0xFF
        crc = ((crc << 8) ^ crc16_table[table_index]) & 0xFFFF

    return crc


# Your exact 16 registers from JSON/CSV
data = bytes([0x80, 0x40, 0x10, 0x20, 0x00, 0x16, 0x0F, 0x8A,
              0x3F, 0x00, 0x40, 0x00, 0x00, 0x01, 0x00, 0x00])

print(f"Data ({len(data)} bytes):")
print(" ".join(f"0x{b:02X}" for b in data))
print()

crc = calculate_crc16_ccitt(data)
print(f"CRC-16-CCITT: 0x{crc:04X} ({crc})")
print(f"Expected:     0xC381 ({0xC381})")
print(f"Match: {crc == 0xC381}")