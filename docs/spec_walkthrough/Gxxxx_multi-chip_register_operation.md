# GXXXX multi-chip register operation

## Decription
This document describes how to operate multiple chips register view in GXXXX application.

#### GXXXX multi-chip register operation
- For multiple chips view control, each chip has its own register set. 
- Each chip has two synchronized register views : one is on the chip tab, the other one can be open as register view window using "open register" button on GXXXX view left navigation panel
![Gxxxx Open Register Button](assets/gxxxx_open_register_button.png)
![Registerview On Chip Tabcontrol](assets/registerview_on_chip_tabcontrol.png)
- these two register views are synchronized, any change on one view will be reflected on the other view.

#### G8202P specific register operation
- The objects in Controls tabitem of G8202P are binded to field objects or combination of field objects of G8202P resister set, any change on these objects of Control TabItem will refelected to the fileds of G8202P register set.
![G8202 P Controls Tab](assets/G8202P_Controls_tab.png)

## Note

- How synchronization is implemented => register view of the same chip shares the same register set 
