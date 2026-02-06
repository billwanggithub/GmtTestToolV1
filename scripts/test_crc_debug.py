#!/usr/bin/env python3
"""
Debug CRC calculation to verify algorithm
"""

def calculate_crc16_modbus(data: bytes) -> int:
    """Calculate CRC-16 checksum using Modbus standard."""
    crc = 0xFFFF

    for i, byte in enumerate(data):
        print(f"Byte {i}: 0x{byte:02X}")
        crc ^= byte
        print(f"  After XOR: 0x{crc:04X}")

        for bit in range(8):
            if crc & 0x0001:
                crc = (crc >> 1) ^ 0xA001
                print(f"    Bit {bit}: Shift+XOR -> 0x{crc:04X}")
            else:
                crc >>= 1
                print(f"    Bit {bit}: Shift only -> 0x{crc:04X}")

    return crc & 0xFFFF


# Test data from your CSV
data = bytes([0x80, 0x40, 0x10, 0x20, 0x00, 0x16, 0x0F, 0x8A,
              0x3F, 0x00, 0x40, 0x00, 0x00, 0x01, 0x00, 0x00])

print(f"Input data ({len(data)} bytes):")
print(" ".join(f"0x{b:02X}" for b in data))
print()

crc = calculate_crc16_modbus(data)
print(f"\nFinal CRC-16 (Modbus): 0x{crc:04X} ({crc})")

# Try different interpretations
print("\n" + "="*50)
print("Testing alternative byte orders:")
print("="*50)

# Maybe the GUI is using big-endian?
data_reversed = bytes(reversed(data))
crc_reversed = calculate_crc16_modbus(data_reversed)
print(f"Reversed order CRC: 0x{crc_reversed:04X}")

# Maybe addresses are included?
data_with_addr = bytes()
for i, val in enumerate(data):
    data_with_addr += bytes([i, val])
crc_with_addr = calculate_crc16_modbus(data_with_addr)
print(f"With addresses CRC: 0x{crc_with_addr:04X}")

# Swap bytes in CRC result?
crc_swapped = ((crc & 0xFF) << 8) | ((crc & 0xFF00) >> 8)
print(f"CRC byte-swapped: 0x{crc_swapped:04X}")
