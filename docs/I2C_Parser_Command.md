# I2C over HID Command Reference

This document describes the I2C command formats and parameters sent to the firmware via the USB HID interface.

## Overview

The firmware parses commands starting with `I2C:` in the `ParseI2cCommand` function. Commands are sent in text format, with some write operations (`setb`) followed by binary data.

**Response Format:**
*   **Success:** A USB HID packet containing `ACK`.
*   **Failure:** A USB HID packet containing `NACK`.

**Data Flow Sequence:**
```mermaid
sequenceDiagram
    participant Host as PC Tool (HID)
    participant MCU as Firmware
    participant Device as Target I2C Slave

    Note over Host, MCU: USB HID Interface
    Host->>MCU: I2C:sets:<dd>:<addr>:<count>\n<hex_data>
    
    Note over MCU, Device: I2C Interface (DMA)
    MCU->>Device: Start + Addr + Data (Write)
    Device-->>MCU: ACK/NACK (Hardware)
    
    alt Write Success
        MCU-->>Host: ACK (Report 0xA1)
    else Write Timeout/NACK
        MCU-->>Host: NACK (Report 0xA1)
    end
    
    opt Read Command (get?)
        MCU->>Device: Start + Addr (Read)
        Device-->>MCU: Data Bytes
        MCU-->>Host: ACK (Report 0xA1)
        MCU-->>Host: Data Payload (Report 0xB0)
    end
```

**Handshake Flow (ASCII):**
1.  **Host** sends command to MCU.
2.  **MCU** performs DMA-based I2C transaction.
3.  **MCU** waits for completion or timeout.
4.  **MCU** sends `ACK` (Success) or `NACK` (Error) back to Host via HID Report `0xA1`.
5.  **For Read Commands:** If successful, MCU subsequently sends the read data via HID Report `0xB0`.

---


## 1. Read Register (get?)

Reads data from a specified I2C device register. Supports both 8-bit and 16-bit register addressing.

### Format
`I2C:get?:<dd>:<addr>:<count>:<timeout>`

### Parameters
*   **`dd`**: Device 7-bit address (Hex).
*   **`addr`**: Register address (Hex).
    *   2 digits (e.g., `00`): 8-bit address.
    *   4 digits (e.g., `00FF`): 16-bit address.
*   **`count`**: Number of bytes to read (Dec).
*   **`timeout`**: DMA transfer timeout in ms (Dec, optional, default: 10ms).

### Examples

*   Read 4 bytes from register 0x00 of device 0x50 (8-bit addr):

    `I2C:get?:50:00:4`

*   Read 8 bytes from register 0x01FF of device 0x50 (16-bit addr):

    `I2C:get?:50:01FF:8`



**Response:**

*   **Success:** `ACK` (Report `0xA1`) + Data Payload (Report `0xB0`)

*   **Failure:** `NACK` (Report `0xA1`)



---




## 2. Write Register - Hex String (sets)



Writes data to a device register using a Hex String format.



### Format

```text

I2C:sets:<dd>:<addr>:<count>:<timeout>\n

<yyyyyyyy...>

```



### Parameters



*   **`dd`**: Device 7-bit address (Hex).



*   **`addr`**: Register address (Hex, supports 2 or 4 digits).



*   **`count`**: Number of bytes to write (Dec).



*   **`timeout`**: Write timeout in ms (Dec, optional, default: 10ms).



*   **`yyyyyyyy`**: Hex string data following the command (e.g., `AABB` to write 2 bytes `0xAA 0xBB`).



### Example



*   Write 6 bytes `AABBCCDDEEFF` to register 0x00FF of device 0x50:



    `I2C:sets:50:00FF:6` (followed by string `AABBCCDDEEFF`)



**Response:**



*   **Success:** `ACK`



*   **Failure:** `NACK`



---





## 3. Write Register - Binary (setb)



Writes raw binary data to a device register.



### Format



```text

I2C:setb:<dd>:<addr>:<count>:<timeout>\n

[Binary Data...]

```



### Parameters



*   Same as `sets`, but the command must be followed by exactly **`<count>`** bytes of raw binary data.



### Example

*   Write 4 bytes `0x01 0x02 0x03 0x04` to register 0x00 of device 0x50:

    ```
    I2C:setb:50:00:4\n
    [0x01][0x02][0x03][0x04]
    ```

    Note: The binary data (4 bytes) must immediately follow the command. Unlike `sets`, this is **raw binary**, not a hex string.

**Response:**



*   **Success:** `ACK`



*   **Failure:** `NACK`



---





## 4. Initialize I2C Controller (init)



Reinitializes the I2C peripheral and sets the clock frequency.



### Format

`I2C:init:<clock>`



### Parameters



*   **`clock`**: I2C clock frequency in Hz (Dec, optional, default: 400000).



### Example



*   Set I2C frequency to 400kHz:



    `I2C:init:400000`



**Response:**



*   CDC Output: `I2C clock = <frequency> Hz\n`





---




## Important Notes



1.  **Device Address (dd)**: Use the 7-bit hexadecimal address. The firmware handles the R/W bit internally.



2.  **Register Address Length**: The firmware determines if the address is 8-bit or 16-bit based on the character length of the `addr` parameter. Always use leading zeros if necessary (e.g., `0001` for a 16-bit register at address 1).



3.  **USB HID Limit**: HID reports are typically limited to 64 bytes. Ensure the StreamBuffer has enough capacity when sending large amounts of data.



---




## Command Summary Table



| Command | Sub-Command | Parameters | Description | Response |
| :--- | :--- | :--- | :--- | :--- |
| `get?` | | `dd:addr:count:timeout` | Read data from register | ACK + Data (0xB0) |
| `sets` | | `dd:addr:count:timeout` + `hex_string` | Write data (Hex String format) | ACK/NACK |
| `setb` | | `dd:addr:count:timeout` + `binary` | Write data (Binary format) | ACK/NACK |
| `init` | | `clock` | Initialize I2C peripheral | CDC Output |