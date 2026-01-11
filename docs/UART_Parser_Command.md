# UART over HID Command Reference

This document describes the UART command formats and parameters sent to the firmware via the USB HID interface.

## Overview

The firmware parses commands starting with `UART:` in the `ParseUartCommand` function.
Commands are used to configure the UART peripheral, send data, and control related GPIOs (Power/Polarity).

**Target UART:**
Most commands operate on the currently selected UART port (default UART1). Use `UART:select` to switch between UART1 and UART2.

---

## Response & Handshake

**Important:** UART commands execute silently without ACK/NACK responses. Only UART RX data is automatically forwarded to the host.

**Response Format:**
*   **Command Execution:** No response (commands execute silently).
*   **UART RX Data:** Automatically forwarded via USB HID packet (Report `0xA3`).

**Data Flow Sequence:**
```mermaid
sequenceDiagram
    participant Host as PC Tool (HID)
    participant MCU as Firmware
    participant Device as Target Motor IC

    Note over Host, MCU: USB HID Interface
    Host->>MCU: UART:setb:<count>\n<hex_data>

    Note over MCU, Device: UART Interface
    MCU->>Device: Serial Data (TX)
    Note over MCU: Command executes silently (no ACK)

    Device->>MCU: Response Data (RX)
    MCU-->>Host: Binary Data (Report 0xA3)
```

**Handshake Flow (ASCII):**
1.  **Host** sends command string to MCU via HID.
2.  **MCU** parses command. If data is involved, MCU waits for payload.
3.  **MCU** executes UART transmission (silently, no response).
4.  **Target Device** responds on UART.
5.  **MCU** captures UART data and forwards it to Host via HID Report `0xA3`.

---

## 1. Initialization & Configuration

### Initialize (init)
Initializes the UART with specified parameters.

**Format:**
`UART:init:<baud>:<parity>:<stops>`

**Parameters:**
*   **`baud`**: Baud rate (e.g., 9600, 115200).
*   **`parity`**:
    *   `0`: None
    *   `1`: Odd
    *   `2`: Even
*   **`stops`**:
    *   `0`: 1 Stop Bit
    *   `1`: 2 Stop Bits

**Example:**
*   Init 9600 8N1: `UART:init:9600:0:0`
*   Init 115200 8E2: `UART:init:115200:2:1`

**Response:**
*   CDC Output: `Baud rate = <baud>, Parity = <parity>, Stop bit = <stops>`

### Configure (config)
Similar to init but allows partial updates (implementation re-initializes).

**Format:**
`UART:config:<baud>:<parity>:<stops>`

**Response:**
*   CDC Output: `Baud rate = <baud>, Parity = <parity>, Stops = <stops>`

### Deinitialize (deinit)
Deinitializes the UART peripheral.

**Format:**
`UART:deinit`

**Response:**
*   None (executes silently)

---

## 2. Port Selection

### Select Port (select / handle)
Selects the active UART instance for subsequent commands.

**Format:**
`UART:select:<port>` or `UART:handle:<port>`

**Parameters:**
*   **`port`**:
    *   `0`: UART1
    *   `1`: UART2

**Response:**
*   None (executes silently)

---

## 3. Data Transmission

### Send Hex String (setb / sendb)
Sends binary data provided as a hex string.

**Format:**
```text
UART:setb:<count>\n
<hex_string>
```

**Parameters:**
*   **`count`**: Number of bytes to send (Decimal).
*   **`hex_string`**: Data in hex format (e.g., `AABBCC`).

**Example:**
*   Send `0xAA 0xBB`:
    `UART:setb:2` (followed by `AABB`)

**Response:**
*   None (executes silently)

**Note:** This command sets UART output format to TEXT mode.

### Send Text/Raw Data (set / send)
Sends raw characters/bytes.

**Format:**
```text
UART:set:<count>\n
<data>
```

**Parameters:**
*   **`count`**: Number of bytes to send.
*   **`data`**: Raw ASCII/Binary data.

**Example:**
*   Send "HELLO":
    `UART:set:5` (followed by `HELLO`)

**Response:**
*   CDC Output: `Send <count> characters to UART`

**Note:** This command sets UART output format to BINARY mode.

---

## 4. Hardware Control

### Polarity Control (polarity)
Controls external inverter logic (if hardware supported).

**Format:**
`UART:polarity:<mode>`

**Parameters:**
*   **`mode`**:
    *   `0`: Normal (Inverter pins HIGH)
    *   `1`: Inverted (Inverter pins LOW)

**Example:**
*   Set normal polarity: `UART:polarity:0`
*   Set inverted polarity: `UART:polarity:1`

**Response:**
*   None (executes silently)

### ISP Power Control (isppwr)
Controls the ISP Power pin.

**Format:**
`UART:isppwr:<state>`

**Parameters:**
*   **`state`**:
    *   `0`: Off
    *   `1`: On

**Example:**
*   Turn on ISP power: `UART:isppwr:1`
*   Turn off ISP power: `UART:isppwr:0`

**Response:**
*   None (executes silently)

---

## 5. Console & Debug

### Console Mode (console)
Enables or disables console forwarding for a specific port.

**Format:**
`UART:console:<port>:<enable>`

**Parameters:**
*   **`port`**: `0` (UART1) or `1` (UART2).
*   **`enable`**: `0` (Disable) or `1` (Enable).

**Example:**
*   Enable console for UART1: `UART:console:0:1`
*   Disable console for UART2: `UART:console:1:0`

**Response:**
*   None (executes silently)

### Output Format (format)
Sets the format for received data echoing.

**Format:**
`UART:format:<mode>`

**Parameters:**
*   **`mode`**:
    *   `0`: NONE
    *   `1`: BIN (Binary)
    *   `2`: TEXT (ASCII)

**Example:**
*   Set binary format: `UART:format:1`
*   Set text format: `UART:format:2`

**Response:**
*   None (executes silently)

### Debug Info (get? regs)
Prints UART register values and baud rate calculation details to USB CDC.

**Format:**
`UART:get?:regs`

**Response:**
*   N/A (Outputs to CDC console only)

### Test (test)
Sends a test string to the UART.

**Format:**
`UART:test:<format>`

**Parameters:**
*   **`format`**: `text` (optional) to set output format to text, otherwise defaults to binary.

**Example:**
*   Run test with binary format: `UART:test`
*   Run test with text format: `UART:test:text`

**Response:**
*   None (executes silently)

**Note:** This command modifies the UART output format (binary or text).

---

## Command Summary Table

| Command | Sub-Command | Parameters | Description | Response |
| :--- | :--- | :--- | :--- | :--- |
| `init` | | `baud:parity:stops` | Initialize UART | CDC Output |
| `config` | | `baud:parity:stops` | Configure UART (partial) | CDC Output |
| `deinit` | | | Deinitialize UART | None |
| `select` / `handle` | | `port` | Select active UART (0/1) | None |
| `setb` / `sendb` | | `count` + `hex_string` | Send binary data (Hex String) | None |
| `set` / `send` | | `count` + `data` | Send raw text/data | CDC Output |
| `polarity` | | `mode` | Set IO polarity (0:Normal, 1:Inv) | None |
| `isppwr` | | `state` | Control ISP Power (0:Off, 1:On) | None |
| `console` | | `port:enable` | Enable/Disable console mode | None |
| `format` | | `mode` | Set CDC output format | None |
| `get?` | `regs` | | Print debug registers | CDC Output |
| `test` | | `format` | Run loopback test | None |

---

## Important Notes

### Command Execution Behavior
- **No ACK/NACK Responses:** UART commands execute silently without confirmation. The firmware does not send ACK or NACK responses via HID.
- **UART RX Data:** Any data received on the UART RX line is automatically forwarded to the host via HID Report `0xA3`.

### Output Format Side Effects
Several commands modify the UART output format, affecting how subsequent UART RX data is displayed:
- **`setb` / `sendb`:** Sets output format to **TEXT** mode
- **`set` / `send`:** Sets output format to **BINARY** mode
- **`test`:** Sets output format to **BINARY** (default) or **TEXT** (if parameter is `text`)
- **`format`:** Explicitly sets output format (0=NONE, 1=BIN, 2=TEXT)

### Hardware Configuration Requirements
1. **Polarity:** Must be set **before** sending data to devices requiring inverted UART signals
2. **ISP Power:** Must be enabled **before** attempting UART communication with target devices
3. **Port Selection:** Use `select` or `handle` to switch between UART1 and UART2 before sending commands

### Best Practices
- Always check hardware connections before sending data
- Use appropriate polarity settings for your target device
- Enable ISP power when programming motor ICs
- Monitor the CDC console for debug information (`get? regs` command)
