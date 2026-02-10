# M8314 Programming Note

## Dropdown list(RPM) of REG0x02[5:3]

the dropdown list(RPM) of REG0x02[5:3] is changed  dynamiclly by the selected value(cycle) in the dropdownlist of 0x06[7:5]

 Formula: RPM[i] = cycle × 6 × multiplier[i]
 - multiplier = {4, 8, 12, 16, 20, 24, 28, 32} (8 options, one per dropdown index)
 - cycle comes from Field0605's ItemList: {8, 12, 16, 20, 24, 28, 32, 36}

 Example: When cycle=8 (Field0605 index 0), Field0203 dropdown shows: [192, 384, 576, 768, 960, 1152, 1344, 1536]
