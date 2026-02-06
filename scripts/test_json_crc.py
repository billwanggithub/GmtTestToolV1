#!/usr/bin/env python3
"""
Test CRC calculation using exact data from JSON file
"""

def calculate_crc16_modbus(data: bytes) -> int:
    """Calculate CRC-16 checksum using Modbus standard."""
    crc = 0xFFFF
    for byte in data:
        crc ^= byte
        for _ in range(8):
            if crc & 0x0001:
                crc = (crc >> 1) ^ 0xA001
            else:
                crc >>= 1
    return crc & 0xFFFF


def append_value_bytes(payload: bytearray, val: int, size: int):
    """Append value bytes based on register size."""
    if size <= 8:
        payload.append(val & 0xFF)
    elif size <= 16:
        payload.append((val >> 8) & 0xFF)
        payload.append(val & 0xFF)
    elif size <= 24:
        payload.append((val >> 16) & 0xFF)
        payload.append((val >> 8) & 0xFF)
        payload.append(val & 0xFF)
    else:
        payload.append((val >> 24) & 0xFF)
        payload.append((val >> 16) & 0xFF)
        payload.append((val >> 8) & 0xFF)
        payload.append(val & 0xFF)


# From JSON file - exact values
registers = [
    (0, 128, 8),   # REG00
    (1, 64, 8),    # REG01
    (2, 16, 8),    # REG02
    (3, 32, 8),    # REG03
    (4, 0, 8),     # REG04
    (5, 22, 8),    # REG05
    (6, 15, 8),    # REG06
    (7, 138, 8),   # REG07
    (8, 63, 8),    # REG08
    (9, 0, 8),     # REG09
    (10, 64, 8),   # REG0A
    (11, 0, 8),    # REG0B
    (12, 0, 8),    # REG0C
    (13, 1, 8),    # REG0D
    (14, 0, 8),    # REG0E
    (15, 0, 8),    # REG0F
]

# Build byte array
data = bytearray()
for addr, val, size in registers:
    append_value_bytes(data, val, size)

print(f"Total registers: {len(registers)}")
print(f"Total bytes: {len(data)}")
print(f"Byte stream: {' '.join(f'0x{b:02X}' for b in data)}")
print()

# Calculate CRC
crc = calculate_crc16_modbus(bytes(data))
print(f"Calculated CRC: 0x{crc:04X} ({crc})")
print(f"Expected CRC from JSON: 0xC381 (50049)")
print(f"Match: {crc == 0xC381}")
print()

# Also try in hex format (like CSV shows)
hex_values = [0x80, 0x40, 0x10, 0x20, 0x00, 0x16, 0x0F, 0x8A,
              0x3F, 0x00, 0x40, 0x00, 0x00, 0x01, 0x00, 0x00]
crc_hex = calculate_crc16_modbus(bytes(hex_values))
print(f"CRC from hex values: 0x{crc_hex:04X} ({crc_hex})")
