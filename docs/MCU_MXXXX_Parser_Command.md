# M8XXX Command Reference

This document describes the M8XXX series motor driver commands sent via the USB HID interface.

## Overview

The firmware parses commands starting with `M8XXX:` in the `ParseMxxxxCommand` function. These commands are used for programming, testing, and configuring M8XXX series chips (e.g., M8322, M8421, M8323).

---

## 1. Programming Mode Control

### Enter Programming Mode (pgm)
Enters the specific programming mode with defined timing parameters.

**Format:**
`M8XXX:pgm:<mode>:<baud>:<high_time>:<low_time>:<tryCount>:<timeout>:<pwmFreq>:<pwmDuty>:<pwmDur>:<exitOnError>`

**Parameters:**
*   **`mode`**: `legacy`, `new`, or `bb` (Burn Box).
*   **`baud`**: Baud rate (e.g., 9600).
*   **`high_time`**: PGM high pulse duration (ms). Note: Executed AFTER low pulse and UART init.
*   **`low_time`**: PGM low pulse duration (ms). Note: Executed BEFORE UART init.
*   **`tryCount`**: Number of retry attempts.
*   **`timeout`**: RX check timeout (ms).
*   **`pwmFreq`**: PWM frequency (Hz) for entry sequence.
*   **`pwmDuty`**: PWM duty cycle (%).
*   **`pwmDur`**: PWM duration (ms).
*   **`exitOnError`**: `0` or `1`. If 1, exits PGM mode automatically on failure.

**Process Detail:**
1.  **PWM Wake-up:** Generates a PWM signal on UART TX with `pwmFreq` and `pwmDuty` for `pwmDur` ms.
2.  **Low Pulse Delay:** Waits for `low_time` ms (executed before UART initialization).
3.  **UART Init:** Re-initializes UART1 with the specified `baud` (8N2).
4.  **High Pulse Delay:** Waits for `high_time` ms (executed after UART initialization).
5.  **Entry Pattern:** Sends a mode-specific byte sequence:
    *   **legacy:** `0x15, 0xFE, 0xF8, 0xFF, 0xA9, 0xAA, 0xA9, 0xA5`
    *   **new:** `0x15, 0xA9, 0xAA, 0xA9, 0x05`
    *   **bb:** `0x15, 0xA9, 0x11`
6.  **Handshake:** Verifies reception of response bytes within `timeout`.
    *   **Logic:**
        *   **legacy/new:** Checks if the *first received byte* matches the *last byte sent*.
        *   **bb:** Checks if *all received bytes* match the *sent sequence* (Full Sequence Match).

    | Mode | Last Sent Byte | Expected Response |
    | :--- | :--- | :--- |
    | **Legacy** | `0xA5` | `0xA5` |
    | **New** | `0x05` | `0x05` |
    | **BB** | `0x11` | `0x15, 0xA9, 0x11` (Full Match) |

**Response:**
*   **Success:** `ACK` (Report `0xA1`)
*   **Failure:** `NACK` (Report `0xA1`)

**Timing Diagram:**
```mermaid
timingDiagram
    title M8XXX Enter PGM Sequence (New Mode Example)
    axisFormat %s ms

    section Host TX Pin
    PWM Wakeup     : 0, 20
    Low Pulse      : 20, 35
    High Pulse     : 35, 50
    Entry Pattern  : 50, 70
    UART Idle      : 70, 90

    section Chip TX Pin
    Idle / Hi-Z    : 0, 75
    Handshake (0x05): 75, 85
    UART Idle      : 85, 90
```

**ASCII Representation:**
```text
Phase:      [ PWM Wakeup ] [ Low ] [ High ] [ Entry Pattern ] [ Handshake ]
            
(Host TX)    _   _   _   _          ______   _   ___   _     __________
Logic 1:   _| |_| |_| |_| |____|   |      |_| |_|   |_| |___|
Logic 0:                       |___|
                                                              _   ___   _
(Chip TX)   _________________________________________________| |_|   |_| |____
Logic 1:                                                     
Logic 0:                                                      (ACK: 0x05)

Step:            1            2      3           4               5
```

**WaveDrom Diagram (VS Code):**
```wavedrom
{ "signal": [
  { "name": "Host TX", "wave": "101010|0...|1...|041041041041041|1....", "data": ["0x15", "0xA9", "0xAA", "0xA9", "0x05"], "node": ".a.b.c.d.........e" },
  { "name": "Chip TX", "wave": "1...  |....|....|...............|1.041", "data": ["0x05"], "node": ".................................f.g" }
],
 "edge": [
   "a<->b pwmDur",
   "c<->d low_time",
   "e<->f Handshake Timeout (pgmCheckTimeout)",
   "g ACK Received (0x05)"
 ],
 "head": {
   "text": "M8XXX Enter PGM Sequence (New Mode Example)",
   "tick": 0
 },
 "foot": {
   "text": "UART Pattern: 0x15, 0xA9, 0xAA, 0xA9, 0x05",
   "tock": 0
 },
 "config": { "hscale": 1.2 }
}
```

### Exit Programming Mode (pgmexit)
Sends the exit command (`0xA5`) to the chip.

**Format:**
`M8XXX:pgmexit`

**Response:**
*   N/A (No explicit HID handshake, prints to console)

### M8323 Specific PGM Entry (m8323)
Special entry sequence for M8323 chips.

**Format:**
`M8XXX:m8323:pgm:<baud>:<low_time>:<high_time>:<tryCount>:<timeout>:<wdt>`

**Note:** ⚠️ Parameter order differs from main `pgm` command (this uses `low:high`, main `pgm` uses `high:low`).

**Parameters:**
*   **`baud`**: Baud rate (e.g., 9600).
*   **`low_time`**: Low pulse duration (ms) - executed before UART init.
*   **`high_time`**: High pulse duration (ms) - executed after UART init.
*   **`tryCount`**: Number of retry attempts.
*   **`timeout`**: RX check timeout (ms).
*   **`wdt`**: Watchdog timer value (currently parsed but not used in implementation).

**Response:**
*   **Success:** `ACK`
*   **Failure:** `NACK`

---

## 2. Register Operations

### Write Register (write)
Writes a single byte to a register.

**Format:**
`M8XXX:write:<addr>:<data>`

**Parameters:**
*   **`addr`**: Register address (Hex).
*   **`data`**: Data byte (Hex).

**Response:**
*   N/A (No explicit HID handshake)

### Read Register (read)
Reads a single byte from a register.

**Format:**
`M8XXX:read:<addr>`

**Parameters:**
*   **`addr`**: Register address (Hex).

**Response:**
*   N/A (No explicit HID handshake, data returned via UART/Console)

### Blind Write (bwrite)
Writes a single raw byte to the bus (Address 0x00 context).

**Format:**
`M8XXX:bwrite:<byte>`

**Parameters:**
*   **`byte`**: Byte value (Hex).

**Response:**
*   N/A (No explicit HID handshake)

---

## 3. Configuration Management

### Get Configuration (get? config)
Reads the current `MxxxxConfigStruct` from flash and sends it to the host.

**Format:**
`M8XXX:get?:config`

**Response:**
*   HID Report `0xA1` containing the binary structure.

### Save Configuration (set config)
Saves the data currently in the global buffer to flash memory as the new configuration.

**Format:**
`M8XXX:set:config`

**Response:**
*   `ACK`

### Watchdog Timer (wdt)
Sets the chip's watchdog timer.

**Format:**
`M8XXX:wdt:set:<timeout>`

**Parameters:**
*   **`timeout`**: WDT timeout value (Hex).

**Response:**
*   N/A (No explicit HID handshake)

---

## 4. Task & System Control

### Task Control (task)
Manages the FreeRTOS task responsible for M8XXX operations.

**Format:**
`M8XXX:task:<action>`

**Parameters:**
*   **`action`**:
    *   `create`: Creates `M8xxxTask`.
    *   `delete`: Deletes `M8xxxTask` and LED tasks.

**Response:**
*   N/A

### Initialization (init)
Initializes system components.

**Format:**
`M8XXX:init:<target>`

**Parameters:**
*   **`target`**:
    *   `task`: Reloads config and initializes the task loop.
    *   `gpio`: Re-initializes GPIO pins.

**Response:**
*   N/A

---

## 5. Burn Box (Daisy Chain) Commands (bb)

Commands for controlling multiple boards in a daisy-chain configuration.

### Discover (discover)
Sets the board's ID and broadcasts discovery packet to the next board.

**Format:**
`M8XXX:bb:discover:<id>`

**Response:**
*   N/A (Prints to console)

### Execute Command (execute)
Executes a command on a specific board ID.

**Format:**
`M8XXX:bb:execute:<id>:<command>`

**Parameters:**
*   **`id`**: Target Board ID.
*   **`command`**: Command string (e.g., `burn`).
    *   Special case: `data` subcommand implies extra payload follows: `M8XXX:bb:execute:<id>:data:<payload>`

**Response:**
*   N/A (Prints to console, forwards response via BB protocol)

### Get Data (get?)
Requests data from a specific board.

**Format:**
`M8XXX:bb:get?:<id>:data`

**Response:**
*   N/A (Prints to console, forwards response via BB protocol)

---

## Command Summary Table

| Command | Sub-Command | Parameters | Description | Response |
| :--- | :--- | :--- | :--- | :--- |
| `pgm` | | `mode:baud:high:low:retry:to:freq:duty:dur:exit` | Enter programming mode | ACK/NACK |
| `pgmexit` | | | Exit programming mode | Console Output |
| `m8323` | `pgm` | `baud:low:high:retry:to:wdt` | Enter M8323 PGM mode | ACK/NACK |
| `write` | | `addr:data` | Write register (single byte) | None |
| `read` | | `addr` | Read register (single byte) | UART/Console |
| `bwrite` | | `byte` | Blind write (raw byte) | None |
| `get?` | `config` | | Get configuration struct | HID Report 0xA1 |
| `set` | `config` | | Save configuration to flash | ACK |
| `wdt` | `set` | `timeout` | Set Watchdog Timer | None |
| `task` | `create` | | Create M8XXX task | None |
| `task` | `delete` | | Delete M8XXX task | None |
| `init` | `task` | | Initialize task components | None |
| `init` | `gpio` | | Initialize GPIOs | None |
| `bb` | `discover` | `id` | Daisy-chain discovery | Console + UART2 |
| `bb` | `execute` | `id:cmd` | Execute command on target ID | BB Protocol |
| `bb` | `get?` | `id:data` | Get data from target ID | BB Protocol |
