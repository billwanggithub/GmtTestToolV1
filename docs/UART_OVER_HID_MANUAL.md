# UART over HID 測試工具使用手冊

## 簡介 (Introduction)
本工具旨在透過 USB HID 介面與硬體進行 UART 通訊測試。它允許使用者配置 UART 參數，並透過 USB 橋接器發送與接收原始 UART 資料 (Raw Data)。適用於韌體開發、Loopback 測試與通訊除錯。

## 啟動方式 (Getting Started)
1. 開啟 **GmtTestTool** 主程式。
2. 在主視窗上方選單列點選 **ToolBox**。
3. 選擇 **UART 測試** (UART Test) 以開啟獨立視窗。

## 介面功能說明 (Interface Overview)

介面設計分為左側的「參數配置區」與右側的「資料測試區」。

### 1. 左側：通訊配置 (Configuration)
此區域用於設定 UART 的物理層通訊參數。

*   **Init (初始化)**: 設定好參數後，**必須**點擊此按鈕發送初始化命令序列 (`UART:deinit` -> `UART:handle:0` -> `UART:init`)，以確保硬體套用新設定。
*   **Baud Rate (鮑率)**: 輸入通訊速度，例如 9600, 115200 等。
*   **Parity (校驗位)**: 下拉選擇校驗模式 (None, Odd, Even)。
*   **Stop Bits (停止位)**: 下拉選擇停止位長度 (1, 2)。
*   **Apply Config (應用配置)**: 發送 `UART:config` 命令，僅更新參數而不完全重置介面（視韌體實作而定）。
*   **Deinit (反初始化)**: 發送 `UART:deinit` 命令，關閉 UART 功能。

**進階與檔案功能**
*   **Addr Size / Val Size**: 設定底層暫存器操作的位元寬度（預設 8 bits），主要影響透過 UART 進行暫存器讀寫時的格式。
*   **Load/Save Config**: 手動載入或儲存目前的設定值到 `uartconfig.json`。

### 2. 右側：測試區 (Test Area)

測試區分為左右兩欄，分別處理資料的發送與接收。

#### 發送區 (Write / Send) - 左欄
*   **輸入框**: 在此輸入要發送的資料內容。
*   **Hex 模式 (Hex Checkbox)**:
    *   **勾選 (Checked)**: 輸入內容將被視為十六進位字串 (例如 `48656C6C6F`)。程式會自動過濾非 Hex 字元 (0-9, A-F)。
    *   **取消 (Unchecked)**: 輸入內容視為純文字 (ASCII/UTF-8)，直接發送字元編碼 (例如輸入 `Hello` 發送 `0x48 0x65 0x6C 0x6C 0x6F`)。
*   **Write (發送按鈕)**: 點擊後將資料透過 USB HID 封包送出，底層會轉換為 `UART:setb` 命令。

#### 接收監控區 (Receive Monitor) - 右欄
*   **顯示框**: 即時顯示從 UART RX 接收到的資料 (對應 HID Report ID `0xA3`)。
*   **Hex 顯示**:
    *   **勾選**: 以十六進位格式顯示接收到的位元組 (例如 `AA BB CC`)。
    *   **取消**: 嘗試以 UTF-8 文字格式解碼並顯示。
*   **Time (時間戳記)**: 勾選後，每一筆接收到的資料封包前會加上時間標記 `[HH:mm:ss.fff]`。
*   **Refresh (自動捲動)**: 收到新資料時自動捲動視窗到底部。
*   **Clear**: 清空接收顯示區的所有內容。

## 快速操作流程 (Quick Start Guide)
1. 確認 USB 設備已連接到電腦。
2. 開啟 **UART 測試**視窗。
3. 在左側設定目標 **Baud Rate** (例如 115200)。
4. 點擊左上角的 **Init** 按鈕，並確認狀態列顯示綠色的「初始化成功」。
5. 在右側發送區輸入測試文字 (如 `Test`) 並點擊 **Write**。
6. 觀察右側接收區是否有回應資料 (若進行 Loopback 測試，應收到相同資料)。

## 設定檔說明
*   本工具會自動讀取與儲存設定至程式目錄下的 `uartconfig.json`。
*   儲存的參數包含：鮑率、校驗位、停止位以及各項延遲/超時設定。

---
*文件建立日期：2026-01-02*
