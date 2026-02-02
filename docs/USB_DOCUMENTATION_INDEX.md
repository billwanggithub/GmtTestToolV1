# USB Documentation Index

**Last Updated**: 2026-02-02

This index organizes all USB-related documentation in the project.

## 📚 Core Documentation (Start Here)

### 1. **USB_ARCHITECTURE_SIMPLIFICATION.md** ⭐ PRIMARY
**Purpose**: Complete architecture guide for the simplified USB system
**Audience**: Developers working on USB features
**Topics**:
- New modular architecture (40% complexity reduction)
- Component hierarchy and responsibilities
- Code comparison (before/after)
- Benefits and design patterns

**When to read**: First time understanding the USB system, or implementing new USB features

---

### 2. **USB_MIGRATION_CHECKLIST.md**
**Purpose**: Step-by-step migration guide
**Audience**: Developers migrating from original to simplified architecture
**Topics**:
- 3 migration options (immediate/gradual/parallel)
- Verification checklist
- Rollback plan
- Common issues and solutions

**When to read**: When ready to migrate to simplified architecture

---

### 3. **USB_SIMPLIFICATION_SUMMARY.md**
**Purpose**: Executive summary and quick reference
**Audience**: Team leads, reviewers, quick overview
**Topics**:
- Metrics and achievements
- File list and line counts
- Next steps
- Success criteria

**When to read**: Quick overview or status check

---

## 🔧 Technical Specifications

### 4. **HID_REPORT_PARSER_實作說明.md**
**Purpose**: HID report parser implementation details
**Status**: ✅ Current (Updated for new architecture)
**Topics**:
- Report parsing logic
- Queue system (Command/I2C/UART/Flash)
- Event-driven architecture
- Usage examples

**When to read**: Working with HID report parsing or queue system

---

### 5. **spec_walkthrough/USB_HID自動偵測與讀寫流程.md**
**Purpose**: USB HID auto-detection and communication flows
**Status**: ⚠️ Needs update for simplified architecture
**Topics**:
- Auto-detection mechanism
- Connection flow
- Hot-plug monitoring
- Read/write operations
- Boot mode protection

**When to read**: Understanding the full connection lifecycle

---

### 6. **USB_COMMUNICATION_FLOW_DIAGRAMS.md**
**Purpose**: Visual flow diagrams
**Status**: ⚠️ Needs update for simplified architecture
**Topics**:
- Mermaid diagrams
- Layer architecture
- Protocol combinations
- Design principles

**When to read**: Visual learners or onboarding new developers

---

## 🛠️ User Manuals

### 7. **UART_OVER_HID_MANUAL.md**
**Purpose**: User manual for UART testing tool
**Status**: ✅ Current (End-user focused)
**Topics**:
- Interface overview
- Configuration steps
- Send/receive operations
- Loopback testing

**When to read**: Using the UART test tool

---

## 🐛 Bug Fixes & Historical Documents

### 8. **THREAD_SAFETY_FIX_USBDEVICEMANAGER.md**
**Purpose**: Thread safety fix documentation
**Status**: 📦 **ARCHIVE** (Fixed in simplification)
**Topics**:
- TOCTOU error explanation
- Snapshot pattern solution
- Race condition analysis

**When to read**: Historical reference only (issue resolved in new architecture)

---

### 9. **MCU_PWM_API_And_USB_Handshake.md**
**Purpose**: Firmware PWM API and USB handshake details
**Status**: ✅ Current (Firmware-specific)
**Topics**:
- PWM API in firmware
- HID/CDC handshake mechanism
- Memory and task allocation
- Protocol details

**When to read**: Working with firmware or understanding low-level protocols

---

## 📋 Document Status Legend

- ⭐ **PRIMARY**: Start here
- ✅ **CURRENT**: Up-to-date with latest architecture
- ⚠️ **NEEDS UPDATE**: References old architecture, still useful
- 📦 **ARCHIVE**: Historical reference only

---

## 🗺️ Reading Paths by Role

### New Developer Onboarding
1. **USB_SIMPLIFICATION_SUMMARY.md** (15 min)
2. **USB_ARCHITECTURE_SIMPLIFICATION.md** (60 min)
3. **HID_REPORT_PARSER_實作說明.md** (30 min)
4. **USB_COMMUNICATION_FLOW_DIAGRAMS.md** (visual reference)

### Implementing New USB Feature
1. **USB_ARCHITECTURE_SIMPLIFICATION.md** (architecture overview)
2. **HID_REPORT_PARSER_實作說明.md** (parser details)
3. **spec_walkthrough/USB_HID自動偵測與讀寫流程.md** (flows)

### Migrating to New Architecture
1. **USB_MIGRATION_CHECKLIST.md** (complete guide)
2. **USB_ARCHITECTURE_SIMPLIFICATION.md** (reference)
3. **USB_SIMPLIFICATION_SUMMARY.md** (verification)

### Debugging USB Issues
1. **HID_REPORT_PARSER_實作說明.md** (parser behavior)
2. **spec_walkthrough/USB_HID自動偵測與讀寫流程.md** (connection flow)
3. **USB_ARCHITECTURE_SIMPLIFICATION.md** (component responsibilities)

### Working with Firmware
1. **MCU_PWM_API_And_USB_Handshake.md** (firmware details)
2. **HID_REPORT_PARSER_實作說明.md** (report format)
3. **spec_walkthrough/USB_HID自動偵測與讀寫流程.md** (protocol)

---

## 📦 Archived Documents

Documents to be moved to `docs/archive/`:

1. **THREAD_SAFETY_FIX_USBDEVICEMANAGER.md**
   - Reason: Issue fixed in architecture simplification
   - Historical value: Explains snapshot pattern
   - Keep for: Reference on thread safety patterns

---

## 🔄 Maintenance Plan

### Documents Needing Updates

| Document | Priority | Update Required |
|----------|----------|-----------------|
| USB_HID自動偵測與讀寫流程.md | Medium | Update class names to simplified versions |
| USB_COMMUNICATION_FLOW_DIAGRAMS.md | Low | Add diagrams for new architecture |

### Update Schedule

- **After migration to simplified architecture**: Update all ⚠️ documents
- **Quarterly**: Review all documents for accuracy
- **After major changes**: Update PRIMARY document first, then propagate

---

## 🆘 Quick Links

### I need to...

- **Understand the USB architecture** → [USB_ARCHITECTURE_SIMPLIFICATION.md](USB_ARCHITECTURE_SIMPLIFICATION.md)
- **Migrate to new architecture** → [USB_MIGRATION_CHECKLIST.md](USB_MIGRATION_CHECKLIST.md)
- **See a quick overview** → [USB_SIMPLIFICATION_SUMMARY.md](USB_SIMPLIFICATION_SUMMARY.md)
- **Work with HID reports** → [HID_REPORT_PARSER_實作說明.md](HID_REPORT_PARSER_實作說明.md)
- **Test UART** → [UART_OVER_HID_MANUAL.md](UART_OVER_HID_MANUAL.md)
- **Understand firmware** → [MCU_PWM_API_And_USB_Handshake.md](MCU_PWM_API_And_USB_Handshake.md)

---

## 📧 Feedback

Found an issue with documentation? Please update this index and the relevant document.

**Index Maintainer**: Development Team
**Last Review**: 2026-02-02
