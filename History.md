# History


[GXXXX]
 - 在多芯片模式下，I2C 测试视图中I2C 地址可改

## V2.0.9538.806

[GXXXX]
- I2C  address可客製化(7-bit)
**_修改appsettings.json_**
```
  "multiChipView": {
    "enabled": true,
    "chipNames": [
      "G8201:0x48",
      "G8203:0x48",
      "G8202P:0x48",
      "G8202L:0x72"
    ]
  },
```
- 舊檔轉新檔時,檔名沿用舊檔
- 修正I2C test的register address輸入為HEX格式


## V2.0.9538.799

[MXXXX]
- M8314AA GUI first draft

[GXXXX]
- initial release
