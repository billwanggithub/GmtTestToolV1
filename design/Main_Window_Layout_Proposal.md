# Main Window Layout Proposal

## Main Window layout

![mainwindow](mainwindow.png)

- The top is toolbar area
- The bottom is status bar area. It can show the USB status and others.
- there is a logo on right of toolbar area in main window\
- the center panel is Main Content[MC]

## Main Content[MC]

- Top panel for menu and toolbar, for example chip selection, popup register view window, etc.
- Left panel for tools and others
- Right panel for chip content
- Main Content[MC] is a UserControl, binding to a ViewModel.
- The ViewModel is defined at the chipFamily in system.json.
  - chipFamily : "MXXXX" => MxxxxViewModel
  - chipFamily : "GXXXX" => GxxxxViewModel

```json
{
  "firmwareVersion": "26010200",
  "chipFamily": "MXXXX", , <= define ViewModel
  "_chipName": "M8322CA",
  "mxxxx": {
    "cascade": 0,
    "factory": 0
  },
  "checkAppUpdate": 0
}
```

## Chip Content

- Chip Content binds to specific chip ViewModel, for  example M8322CaViewModel, M8421BaViewModel
- There are tabcontrol to switch different view

