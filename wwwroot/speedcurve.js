/**
 * Speed Curve Control - JavaScript SignalR Client
 * Bidirectional sync with WPF RegisterTreeView
 */

// SignalR Connection
let connection = null;
let chart = null;
let isConnected = false;

// Field mapping between HTML IDs and WPF field names
const fieldMappings = {
    // Editable fields (HTML → WPF sync)
    'field0800': 'Field0800',
    'field0A00': 'Field0A00',
    'field0700': 'Field0700',
    'field0900': 'Field0900',
    'field0604': 'Field0604',
    'field0806': 'Field0806',
    'field0502': 'Field0502',
    'field0600': 'Field0600',

    // Readonly fields (WPF → HTML sync only)
    'rpm2Setting': 'Rpm2Setting',
    'rpm1Setting': 'Rpm1Setting',
    'runStartPoint': 'RunStartPoint',
    'runStopPoint': 'RunStopPoint',
    'close2OpenPoint': 'Close2OpenPoint',
    'open2ClosePoint': 'Open2ClosePoint',

    // List selection
    'rpmSettingCloseLoopSelectedIndex': 'RpmSettingCloseLoopSelectedIndex'
};

// Initialize Chart.js
function initializeChart() {
    const ctx = document.getElementById('speedCurveChart').getContext('2d');
    chart = new Chart(ctx, {
        type: 'scatter',
        data: {
            datasets: [{
                label: 'Speed Curve',
                data: [], // Will be populated from WPF
                borderColor: '#9b59b6',
                backgroundColor: 'rgba(155, 89, 182, 0.2)',
                borderWidth: 2,
                showLine: true,
                tension: 0, // Straight lines (piece-wise linear)
                pointRadius: 4,
                pointHoverRadius: 6
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            animation: false, // Performance optimization
            plugins: {
                legend: {
                    display: false
                },
                tooltip: {
                    backgroundColor: '#333',
                    titleFont: { size: 14 },
                    bodyFont: { size: 12 },
                    padding: 12,
                    cornerRadius: 8
                }
            },
            scales: {
                x: {
                    title: {
                        display: true,
                        text: 'PWM Duty (%)',
                        font: { size: 14, weight: 'bold' }
                    },
                    grid: {
                        color: 'rgba(0, 0, 0, 0.1)'
                    }
                },
                y: {
                    title: {
                        display: true,
                        text: 'Output Duty (%)',
                        font: { size: 14, weight: 'bold' }
                    },
                    min: 0,
                    max: 100,
                    grid: {
                        color: 'rgba(0, 0, 0, 0.1)'
                    }
                }
            },
            interaction: {
                intersect: false,
                mode: 'index'
            }
        }
    });
}

/**
 * Initialize SignalR connection
 */
function initializeSignalR() {
    updateConnectionStatus('connecting');

    connection = new signalR.HubConnectionBuilder()
        .withUrl('/speedcurvehub', {
            skipNegotiation: false,
            transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.ServerSentEvents | signalR.HttpTransportType.LongPolling
        })
        .withAutomaticReconnect([0, 1000, 2000]) // 減少重試次數，更快放棄
        .configureLogging(signalR.LogLevel.Information)
        .build();

    // 設定較短的 serverTimeout 以更快偵測斷線
    connection.serverTimeoutInMilliseconds = 10000; // 10 秒（預設 30 秒）
    connection.keepAliveIntervalInMilliseconds = 5000; // 5 秒心跳（預設 15 秒）

    // Handle field updates from WPF
    connection.on('FieldUpdated', (fieldId, value) => {
        console.log(`[SignalR] Field updated: ${fieldId} = ${value}`);
        updateFieldValue(fieldId, value);
    });

    // Handle full state sync
    connection.on('FullStateUpdated', (fields) => {
        console.log('[SignalR] Full state received:', fields);

        // First, populate dropdown lists if available
        if (fields.RpmSettingCloseLoopList) {
            populateDropdown('rpmSettingCloseLoopSelectedIndex', fields.RpmSettingCloseLoopList);
        }
        if (fields.ShutdownModeList) {
            populateDropdown('field0806', fields.ShutdownModeList);
        }

        // Populate field ItemLists (dropdown options for each field)
        if (fields.Field0800List) {
            populateDropdown('field0800', fields.Field0800List);
        }
        if (fields.Field0A00List) {
            populateDropdown('field0A00', fields.Field0A00List);
        }
        if (fields.Field0900List) {
            populateDropdown('field0900', fields.Field0900List);
        }
        if (fields.Field0700List) {
            populateDropdown('field0700', fields.Field0700List);
        }
        if (fields.Field0502List) {
            populateDropdown('field0502', fields.Field0502List);
        }
        if (fields.Field0600List) {
            populateDropdown('field0600', fields.Field0600List);
        }

        // Then update field values (selected index)
        for (const [fieldId, value] of Object.entries(fields)) {
            // Skip list data (already handled above)
            if (fieldId.endsWith('List')) continue;
            updateFieldValue(fieldId, value);
        }

        // Update Chart Data if available
        if (fields.ChartPoints) {
            updateChart(fields.ChartPoints);
        }

        // Remove loading state
        document.body.classList.remove('loading');
    });

    // 重連中狀態
    connection.onreconnecting((error) => {
        updateConnectionStatus('connecting');
        console.warn('[SignalR] Reconnecting...', error);
    });

    // 重連成功
    connection.onreconnected(() => {
        updateConnectionStatus('connected');
        requestFullState();
        console.log('[SignalR] Reconnected successfully');

        // 移除斷線遮罩（如果存在）
        const overlay = document.getElementById('disconnect-overlay');
        if (overlay) {
            overlay.remove();
            document.body.style.overflow = '';
        }
    });

    // 連線關閉（最終斷線）
    connection.onclose((e) => {
        const msg = e ? `Connection Lost: ${e.message}` : 'Connection Closed (Normal)';
        updateConnectionStatus('disconnected', msg);
        console.log(`[SignalR] Disconnected: ${msg}`);

        // Show disconnected overlay
        if (document.getElementById('disconnect-overlay')) return;

        const overlay = document.createElement('div');
        overlay.id = 'disconnect-overlay';
        overlay.style.cssText = 'position:fixed;top:0;left:0;width:100%;height:100%;background:rgba(0,0,0,0.85);color:#e0e0e0;display:flex;justify-content:center;align-items:center;flex-direction:column;z-index:9999;backdrop-filter:blur(5px);font-family:"Segoe UI",sans-serif;text-align:center;';

        overlay.innerHTML = `
            <div style="font-size:48px;margin-bottom:20px">🔌</div>
            <h1 style="margin:0 0 10px 0;font-weight:300">已斷線 / Disconnected</h1>
            <p style="opacity:0.7;font-size:18px">WPF 應用程式連線已中斷</p>
            <p style="opacity:0.5;font-size:14px;margin-top:10px">${msg}</p>
            <div style="margin-top:30px;display:flex;gap:15px">
                <button onclick="window.location.reload()" style="padding:10px 20px;background:#0078d4;color:white;border:none;border-radius:4px;cursor:pointer;font-size:14px;transition:opacity 0.2s" onmouseover="this.style.opacity=0.8" onmouseout="this.style.opacity=1">重新載入 / Reload</button>
                <button onclick="window.close()" style="padding:10px 20px;background:#d32f2f;color:white;border:none;border-radius:4px;cursor:pointer;font-size:14px;transition:opacity 0.2s" onmouseover="this.style.opacity=0.8" onmouseout="this.style.opacity=1">關閉 / Close</button>
            </div>
        `;

        document.body.appendChild(overlay);
        document.body.style.overflow = 'hidden';
    });

    // Start connection
    startConnection();
}

/**
 * Start SignalR connection with retry
 */
async function startConnection() {
    try {
        await connection.start();
        const transport = connection.transport ? connection.transport.name : 'Unknown';
        console.log(`[SignalR] Connected via ${transport}`);
        updateConnectionStatus('connected');
        requestFullState();
    } catch (err) {
        console.error('[SignalR] Connection failed:', err);
        updateConnectionStatus('disconnected', err.toString());
        setTimeout(startConnection, 5000);
    }
}

/**
 * Request full state from WPF
 */
async function requestFullState() {
    if (connection && connection.state === signalR.HubConnectionState.Connected) {
        try {
            await connection.invoke('RequestFullState');
        } catch (err) {
            console.error('[SignalR] Failed to request full state:', err);
        }
    }
}

/**
 * Update connection status indicator
 */
function updateConnectionStatus(status, errorMsg) {
    const indicator = document.getElementById('status-indicator');
    const text = document.getElementById('status-text');

    if (status === 'connected') {
        indicator.className = 'status-dot connected';
        text.innerText = 'Connected';
        isConnected = true;
    } else if (status === 'connecting') {
        indicator.className = 'status-dot connecting';
        text.innerText = 'Connecting...';
        isConnected = false;
    } else {
        indicator.className = 'status-dot disconnected';
        text.innerText = errorMsg ? `Error: ${errorMsg}` : 'Disconnected';
        isConnected = false;
    }
}

/**
 * Update a specific field value in the UI
 */
function updateFieldValue(fieldId, value) {
    if (fieldId === 'ChartPoints') {
        updateChart(value);
        return;
    }

    // Find HTML elements mapped to this field
    // Reverse lookup: Find HTML ID for this WPF Field Name
    const htmlId = Object.keys(fieldMappings).find(key => fieldMappings[key] === fieldId);

    if (htmlId) {
        const element = document.getElementById(htmlId);
        if (element) {
            if (element.tagName === 'SELECT') {
                // For dropdowns, value might be index or string
                element.value = value;
            } else if (element.tagName === 'INPUT' || element.tagName === 'SPAN') {
                if (htmlId.startsWith('xp') || htmlId.startsWith('yp') || htmlId.startsWith('rp')) {
                    // Keep format if needed, but usually raw value is fine for inputs
                    element.value = value;
                    element.innerText = value; // For spans
                } else {
                    element.value = value;
                    element.innerText = value;
                }
            }
        }
    }
}

/**
 * Populate a dropdown with items
 */
function populateDropdown(htmlId, items) {
    const select = document.getElementById(htmlId);
    if (!select) return;

    // Save current selection if possible
    const currentVal = select.value;

    select.innerHTML = ''; // Clear existing

    if (Array.isArray(items)) {
        items.forEach(item => {
            const option = document.createElement('option');
            // Assuming item is { index: 0, value: "Text" } or just "Text"
            if (typeof item === 'object' && item !== null) {
                option.value = item.index;
                option.text = item.value;
            } else {
                option.value = item; // Index implicitly matches if array order is preserved
                option.text = item; // Should handle index if needed
                // If simple string array, index is the index
            }
            select.appendChild(option);
        });

        // Restore selection if valid, else default to 0
        // (WPF will send the actual selected index later anyway)
    }
}

/**
 * Update Chart.js data
 */
function updateChart(points) {
    if (!chart || !points) return;

    // Points expected format: [{x:0, y:0}, {x:10, y:10}, ...]
    chart.data.datasets[0].data = points;
    chart.update();
}

/**
 * Handle user input change -> Send to WPF
 */
function onUserInputChange(htmlId, value) {
    if (!isConnected) return;

    const wpfFieldId = fieldMappings[htmlId];
    if (wpfFieldId) {
        console.log(`Sending update: ${wpfFieldId} = ${value}`);
        connection.invoke('UpdateField', wpfFieldId, value)
            .catch(err => console.error(err));
    }
}

// Initialize on load
document.addEventListener('DOMContentLoaded', () => {
    // Check dependencies
    if (typeof Chart === 'undefined') {
        updateConnectionStatus('disconnected', 'Chart.js failed to load (Check Internet)');
        console.error('Chart.js not loaded');
        // Don't return, try SignalR anyway? No, let's try.
    }

    if (typeof signalR === 'undefined') {
        updateConnectionStatus('disconnected', 'SignalR lib failed to load (Check Internet)');
        console.error('SignalR not loaded');
        return;
    }

    try {
        if (typeof Chart !== 'undefined') initializeChart();
    } catch (e) {
        console.error('Chart init failed', e);
    }

    try {
        initializeSignalR();
    } catch (e) {
        console.error('SignalR init failed', e);
        updateConnectionStatus('disconnected', 'Init failed: ' + e.message);
    }

    // Attach event listeners to inputs
    document.querySelectorAll('input, select').forEach(el => {
        // Skip readonly
        if (el.readOnly) return;

        el.addEventListener('change', (e) => {
            onUserInputChange(e.target.id, e.target.value);
        });
    });
});
