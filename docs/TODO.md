# TODO

## [X]copy the selectd field object as image to clipboard

## [X] implement rolling plot using ScottPlot 5

## [ ] review missing function in firmware update

## [ ] implement chip specific UI

## [X] Apply c# expression to "optionsFormula" for options or optionsMap in field of register                                    │

```csharp
Enumerable.Range(0, 256).Select(i => (object?)$"{(i < 128 ? i : i - 256)}°C").ToList()  
```

**Usage in JSON:**
```json
"optionsFormula": {
  "expression": "Enumerable.Range(0, 256).Select(i => (object?)$\"{(i < 128 ? i : i - 256)}°C\").ToList()"
}
```

## [X] Usage of peripheral address 

- the address of each peripheral is used as i2c 8 bit device address if the protocol is i2c
- if peripheral address is not defined, use default i2c 8 bit device address 0x90 for write and 0x91 for read
- if peripheral is selected, change the i2c device address accordingly
- if peripheral is not selected, use the tag "General" peripheral

## [X] 根據chip 選擇要load 哪一個json file

## [X] handle Field value Change

- I want to get some of the fields as objects from some registers on specific ViewModel and displayed on the corresponding UserControl View.
- The field objects may come from different registers
- If these field values change, I want to do specific task for each field object
- Identify these field objects by their tag
- *Implemented via `TaggedFieldsViewModel` and `RegisterAction`.*

## [X] HotKey implement

- Add Hot key [CTRL+SHIFT+ALT]F11, [CTRL+SHIFT+ALT]F1
- There are three operation modes: UserMode, BackDoorMode, EngineeringMode
- [CTRL+SHIFT+ALT]F11: switch to BackDoorMode
- [CTRL+SHIFT+ALT]F1: switch to EngineeringMode
- toggle [CTRL+SHIFT+ALT]F11 or [CTRL+SHIFT+ALT]F1 again will switch to UserMode
- the default mode is UserMode
- the mode will memorize in user's registry
- show the operation mode at MainWindow status bar if the Mode is BackDoorMode or EngineeringMode

## [X] Don't use [ObservableProperty] for variables if not binding to GUI or xaml. Use {get;set;} instead

## [X] System.Windows.MessageBox

- refer this project: @D:\github\Motor_Test_APP\GmtTestTool\GmtTestTool to make a custom message box
- make a custom message box to replace System.Windows.MessageBox
- custom message box can set font size, font color, background color, window size, window position etc.
- custom message box can set to be always on top
- custom message box can set to be modeless or modal
- no more System.Windows.MessageBox in the project
- CustomMessageBox will positioned on the middle of MainWindow when popup
- message is editable

## [X] make consolewindow text editable

## [X] avoid system sleep or enter screen saver after APP started

## [X]避免程式重複執行

## [X] Log unexpected exception message to consoleWindow

## [X] HID report monitoring

- don't use polling to read the data from HID report
- use event driven method to read the data from HID report

## [X]mainwindow behavior

- when open a child window from mainwindow, make child window on top 
- if mainwindow is clicked, make mainwindow on top most, activate and focused

## [X] Register and Field object display on GUI

1.how to get one of the register object of the loaded registers from selectd chip  and display on the GUI?
2.how to get one of the field object of the specific register from selectd chip  and display on the GUI?
3.make a usercontrol for test 
