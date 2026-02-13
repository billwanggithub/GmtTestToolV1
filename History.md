# History

## V2.0.9540.843

[GXXXX]
 - 修改I2C 测试中的I2C 地址不影響其他晶片
 - 在每個chip的暫存器視圖可修改I2C 地址,並且會記錄在appsettings.json中
 - 修正I2C  address客製化 bug
 - Add VDD control to G8202P GUI
 - 修正Enter backdoor I2c Address by the override setting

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
