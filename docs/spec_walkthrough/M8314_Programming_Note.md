# M8314 Programming Note

## Dynamic Dropdowns

### REG0x02[5:3] — Startup Speed (RPM)

Dropdown dynamically recalculated when REG0x06[7:5] (cycle count) changes.

**Formula**: `RPM[i] = cycle × 6 × multiplier[i]`

| Parameter  | Values                                |
|------------|---------------------------------------|
| multiplier | 4, 8, 12, 16, 20, 24, 28, 32         |
| cycle      | 8, 12, 16, 20, 24, 28, 32, 36        |

**Example**: cycle=8 → dropdown = [192, 384, 576, 768, 960, 1152, 1344, 1536]

**Implementation**: `M8314aaViewModel.UpdateStartupSpeedList()` subscribes to `Field0605.PropertyChanged`.

---

### Ultra-High Frequency Toggles

Two independent toggles control ultra-high frequency behavior:

- **`IsUltraHighFreqDrive`** (DriveParametersControl) — swaps drive frequency combo options
- **`IsUltraHighFreqOutput`** (OutputPinControl) — swaps SO type combo options

#### 1. Drive Frequency (Field0000 — REG00[1:0]) — ItemList swap (`IsUltraHighFreqDrive`)

| Index | Off (normal) | On (ultra-high) |
|-------|-------------|-----------------|
| 0     | 32k 三角    | 128k 三角       |
| 1     | None        | 64k 三角        |
| 2     | 64k 鋸齒    | 256k 鋸齒       |
| 3     | 32k 鋸齒    | 128k 鋸齒       |

Register value (0-3) unchanged — only display labels swap. No clamping needed.

#### 2. SO Type (Field0300 — REG03[2:0]) — ComboBoxList swap + value clamp (`IsUltraHighFreqOutput`)

| Off (normal)  | On (ultra-high) |
|---------------|-----------------|
| 0 = "4"       | 5 = "2"         |
| 1 = "6"       | 6 = "4"         |
| 2 = "8"       | 7 = "8"         |
| 3 = "10"      |                 |
| 4 = "12"      |                 |

The two modes use **non-overlapping register value ranges** (0-4 vs 5-7), so values are clamped on switch:

- **To ultra-high**: value < 5 → set to 5
- **To normal**: value > 4 → set to 0

**Implementation**: Uses `ComboBoxList` (with explicit `Index` → display `Value` mapping) instead of `ItemList` because the ultra-high options map to non-sequential register values 5-7.
