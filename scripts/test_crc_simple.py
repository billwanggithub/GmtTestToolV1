#!/usr/bin/env python3
"""
Simple CRC test with your exact data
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


# Your exact data from CSV
data = bytes([0x80, 0x40, 0x10, 0x20, 0x00, 0x16, 0x0F, 0x8A,
              0x3F, 0x00, 0x40, 0x00, 0x00, 0x01, 0x00, 0x00])

print(f"Data ({len(data)} bytes):")
print(" ".join(f"0x{b:02X}" for b in data))
print()

crc = calculate_crc16_modbus(data)
print(f"CRC-16 (Modbus): 0x{crc:04X} ({crc})")

# Check if GUI shows bytes swapped
crc_lo = crc & 0xFF
crc_hi = (crc >> 8) & 0xFF
crc_swapped = (crc_lo << 8) | crc_hi
print(f"CRC byte-swapped: 0x{crc_swapped:04X} ({crc_swapped})")

# Expected GUI value
expected_gui = 0xC381
print(f"\nExpected GUI CRC: 0x{expected_gui:04X} ({expected_gui})")
print(f"Match: {crc == expected_gui or crc_swapped == expected_gui}")

# Try to work backwards - what data would give 0xC381?
print("\n" + "="*50)
print("Checking if GUI CRC matches with byte-swapped input:")
print("="*50)

# Maybe the register values themselves are in wrong byte order?
# Let's try reading them as little-endian 16-bit values
if len(data) == 16:
    # Try treating as 8 x 16-bit values (little-endian)
    data_16bit_le = bytes()
    for i in range(0, 16, 2):
        # Swap each pair
        data_16bit_le += bytes([data[i+1], data[i]])

    crc_16bit_le = calculate_crc16_modbus(data_16bit_le)
    print(f"CRC with 16-bit LE swap: 0x{crc_16bit_le:04X}")

    # Try as big-endian
    data_16bit_be = bytes()
    for i in range(0, 16, 2):
        data_16bit_be += bytes([data[i], data[i+1]])
    crc_16bit_be = calculate_crc16_modbus(data_16bit_be)
    print(f"CRC with 16-bit BE: 0x{crc_16bit_be:04X}")
