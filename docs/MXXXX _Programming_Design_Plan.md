# MXXXX chip Programming Plan
  
## Goal : design three button to switch one of the modes: Exit,Programming,Online
  
## Operation Senerio

### Exit -> Programming

- send programming pattern
- start watchdog task
- start read and update registers task

### Exit -> Online

- send programming pattern
- start monitor RPM and other tasks, for example rpm plot, log rpm to file

### Programming -> Online

- stop read and update registers task
- stop watchdog task
- start monitor RPM and other tasks, for example rpm plot, log rpm to file.

### Online -> programming

- stop monitor RPM and other tasks, for example rpm plot, log rpm to file
- start watchdog task
- start read and update registers task

### Online => Exit

- stop monitor RPM and other tasks, for example rpm plot, log rpm to file.
- send Exit PGM command

### Programming => Exit

- start watchdog task
- start read and update registers task
- send Exit PGM command

## Note

- send programming pattern: depends on programming pattern and Chainable setting per chip
  