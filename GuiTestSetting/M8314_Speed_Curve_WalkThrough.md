# M8314 Speed Curve WalkThrough

---
- [M8314 Speed Curve WalkThrough](#m8314-speed-curve-walkthrough)
  - [OOO](#ooo)
    - [Shutdown](#shutdown)
      - [XP1 ShutDown(%) > 0](#xp1-shutdown-0)
      - [XP1 ShutDown(%) = 0](#xp1-shutdown-0)
    - [Minmum](#minmum)
  - [COO](#coo)
    - [Shutdown](#shutdown)
      - [XP1 ShutDown(%) > 0](#xp1-shutdown-0)
      - [XP1 ShutDown(%) = 0, XP1 > 0](#xp1-shutdown-0-xp1-0)
      - [XP1 ShutDown(%) = 0, XP1 = 0](#xp1-shutdown-0-xp1-0)
    - [Minmum](#minmum)
  - [CCO](#cco)
    - [Shutdown](#shutdown)
      - [XP1 ShutDown(%) > 0](#xp1-shutdown-0)
      - [XP1 ShutDown(%) = 0](#xp1-shutdown-0)
    - [Minmum](#minmum)
  - [CCC](#ccc)
  - [COP](#cop)
    - [Shutdown](#shutdown)
      - [XP1 ShutDown(%) > 0](#xp1-shutdown-0)
      - [XP1 ShutDown(%) = 0, XP1 > 0](#xp1-shutdown-0-xp1-0)
      - [XP1 ShutDown(%) = 0, XP1 = 0](#xp1-shutdown-0-xp1-0)
    - [Minmum](#minmum)
---

## OOO

### Shutdown

#### XP1 ShutDown(%) > 0
```
起轉點 = XP1 ShutDown(%)+ 1.2
停轉點 = XP1 ShutDown(%)
```
![m8314_ooo_shutdown_xp1_10.948](assets/m8314_ooo_shutdown_xp1_10.948.png)

#### XP1 ShutDown(%) = 0
```
起轉點 = 0
```
![m8314_ooo_shutdown_xp1shutdown_0](assets/m8314_ooo_shutdown_xp1shutdown_0.png)


### Minmum

```
起轉點 = 0
```
![m8314_ooo_minmum](assets/m8314_ooo_minmum.png)


## COO

### Shutdown

#### XP1 ShutDown(%) > 0
```
起轉點 = XP1 ShutDown(%)+ 1.2			
停轉點 = XP1 ShutDown(%)			
Close loop -> Open loop = XP1 + 1.2			
Open loop -> Close loop = XP1			
```
![m8314_coo_shutdown_xp1mode_4.984_xp1_10.984](assets/m8314_coo_shutdown_xp1mode_4.984_xp1_10.984.png)

#### XP1 ShutDown(%) = 0, XP1 > 0
```
起轉點 = 0			
Close loop -> Open loop = XP1 + 1.2			
Open loop -> Close loop = XP1	
```
![m8314_coo_shutdown_xp1mode_0_xp1_4.692](assets/m8314_coo_shutdown_xp1mode_0_xp1_4.692.png)

#### XP1 ShutDown(%) = 0, XP1 = 0
```
起轉點 = 0
Close loop -> Open loop = 0
```
![m8314_coo_shutdown_xp1mode_0_xp1_0](assets/m8314_coo_shutdown_xp1mode_0_xp1_0.png)


### Minmum

```
起轉點 = 0			
Close loop -> Open loop = XP1 + 1.2			
Open loop -> Close loop = XP1			
```
![m8314_coo_minmum](assets/m8314_coo_minmum.png)

## CCO

### Shutdown

#### XP1 ShutDown(%) > 0
```
起轉點 = XP1 ShutDown(%)+ 1.2			
停轉點 = XP1 ShutDown(%)			
Close loop -> Open loop = XP2 + 1.2			
Open loop -> Close loop = XP2			

```
![m8314_cco_shutdown_xp1shutdown_10.957](assets/m8314_cco_shutdown_xp1shutdown_10.957.png)


#### XP1 ShutDown(%) = 0
```
起轉點 = 0
Close loop -> Open loop = XP2 + 1.2			
Open loop -> Close loop = XP2				

```
![m83414_cco_shutdown_xp1shutdown_0](assets/m83414_cco_shutdown_xp1shutdown_0.png)

### Minmum

```
起轉點 = 0				
Close loop -> Open loop = XP2 + 1.2			
Open loop -> Close loop = XP2	
```
![m8314_cco_minmumpng](assets/m8314_cco_minmumpng.png)


## CCC

![m8314_ccc](assets/m8314_ccc.png)



## COP

### Shutdown

#### XP1 ShutDown(%) > 0
```
起轉點 = XP1 ShutDown(%)+ 1.2			
停轉點 = XP1 ShutDown(%)			
Close loop -> Open loop = XP1 + 1.2			
Open loop -> Close loop = XP1	
```

#### XP1 ShutDown(%) = 0, XP1 > 0
```
起轉點 = 0
Close loop -> Open loop = XP1 + 1.2			
Open loop -> Close loop = XP1	
```

#### XP1 ShutDown(%) = 0, XP1 = 0
```
起轉點 = 0
Close loop -> Open loop = 0
```

### Minmum

```
起轉點 = 0
Close loop -> Open loop = XP1 + 1.2			
Open loop -> Close loop = XP1	
```