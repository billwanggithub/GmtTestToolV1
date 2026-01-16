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
    'rpmSettingCloseLoopSelectedIndex': 'RpmSettingCloseLoopSelectedIndex',

    // Readonly fields (WPF → HTML sync only)
    'rpm1Setting': 'Rpm1Setting',
    'rpm2Setting': 'Rpm2Setting',
    'runStartPoint': 'RunStartPoint',
    'runStopPoint': 'RunStopPoint',
    'close2OpenPoint': 'Close2OpenPoint',
    'open2ClosePoint': 'Open2ClosePoint',

    // Percentage display fields
    'xp1Setting': 'Xp1Setting',
    'xp2Setting': 'Xp2Setting',
    'yp1Setting': 'Yp1Setting',
    'yp2Setting': 'Yp2Setting'
};

// Reverse mapping for WPF → HTML
const reverseFieldMappings = {};
for (const [htmlId, wpfId] of Object.entries(fieldMappings)) {
    reverseFieldMappings[wpfId] = htmlId;
}

// Initialize on page load
document.addEventListener('DOMContentLoaded', () => {
    initializeChart();
    initializeSignalR();
    setupFieldListeners();
});

/**
 * Initialize Chart.js for speed curve visualization
 */
function initializeChart() {
    const ctx = document.getElementById('speedCurveChart').getContext('2d');

    chart = new Chart(ctx, {
        type: 'line',
        data: {
            labels: ['0%', 'XP1', 'XP2', '100%'],
            datasets: [{
                label: 'Speed Curve',
                data: [0, 0, 100, 100],
                borderColor: '#A080D0',
                backgroundColor: 'rgba(160, 128, 208, 0.1)',
                borderWidth: 3,
                fill: true,
                tension: 0, // Piece-wise linear (straight lines)
                pointBackgroundColor: '#A080D0',
                pointBorderColor: '#FFF',
                pointBorderWidth: 2,
                pointRadius: 6,
                pointHoverRadius: 8
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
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
        .withUrl('/speedcurvehub')
        .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
        .configureLogging(signalR.LogLevel.Information)
        .build();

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

        // Update chart
        updateChart();
    });

    // Connection events
    connection.onreconnecting(() => {
        updateConnectionStatus('connecting');
    });

    connection.onreconnected(() => {
        updateConnectionStatus('connected');
        requestFullState();
    });

    connection.onclose(() => {
        updateConnectionStatus('disconnected');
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
        console.log('[SignalR] Connected');
        updateConnectionStatus('connected');
        requestFullState();
    } catch (err) {
        console.error('[SignalR] Connection failed:', err);
        updateConnectionStatus('disconnected');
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
 * Setup event listeners for editable fields
 */
function setupFieldListeners() {
    // Number input fields (only Shutdown Min remains as input)
    const inputFields = ['field0604'];

    inputFields.forEach(id => {
        const element = document.getElementById(id);
        if (element) {
            // Send update on blur (lost focus) or Enter key
            element.addEventListener('blur', () => sendFieldUpdate(id));
            element.addEventListener('keydown', (e) => {
                if (e.key === 'Enter') {
                    element.blur();
                }
            });
        }
    });

    // Select elements (dropdowns)
    const selectFields = [
        'field0800', 'field0A00', 'field0700', 'field0900',
        'field0502', 'field0600', 'field0806', 'rpmSettingCloseLoopSelectedIndex'
    ];
    selectFields.forEach(id => {
        const element = document.getElementById(id);
        if (element) {
            element.addEventListener('change', () => sendFieldUpdate(id));
        }
    });
}

/**
 * Send field update to WPF via SignalR
 */
async function sendFieldUpdate(htmlId) {
    const element = document.getElementById(htmlId);
    if (!element || !connection || connection.state !== signalR.HubConnectionState.Connected) {
        return;
    }

    const wpfFieldId = fieldMappings[htmlId];
    if (!wpfFieldId) {
        console.warn(`[SignalR] No mapping for HTML field: ${htmlId}`);
        return;
    }

    let value = element.value;

    // Convert to appropriate type
    if (element.type === 'number') {
        value = parseFloat(value) || 0;
    } else if (element.tagName === 'SELECT') {
        value = parseInt(element.value, 10) || 0;
    }

    try {
        await connection.invoke('UpdateField', wpfFieldId, value);
        console.log(`[SignalR] Sent: ${wpfFieldId} = ${value}`);
    } catch (err) {
        console.error(`[SignalR] Failed to send field update:`, err);
    }
}

/**
 * Update HTML field with value from WPF
 */
function updateFieldValue(wpfFieldId, value) {
    const htmlId = reverseFieldMappings[wpfFieldId];
    if (!htmlId) {
        console.warn(`[SignalR] No HTML mapping for WPF field: ${wpfFieldId}`);
        return;
    }

    const element = document.getElementById(htmlId);
    if (!element) {
        console.warn(`[SignalR] HTML element not found: ${htmlId}`);
        return;
    }

    // Update value based on element type
    if (element.tagName === 'INPUT') {
        element.value = value ?? '';
    } else if (element.tagName === 'SELECT') {
        element.value = value ?? 0;
    } else if (element.tagName === 'SPAN') {
        element.textContent = value ?? '--';
    }

    // Visual feedback
    element.classList.add('field-updated');
    setTimeout(() => element.classList.remove('field-updated'), 500);

    // Update chart if relevant fields changed
    if (['Field0502', 'Field0600', 'Field0700', 'Field0800'].includes(wpfFieldId)) {
        updateChart();
    }
}

/**
 * Update chart based on current field values
 */
function updateChart() {
    const xp1 = parseFloat(document.getElementById('field0502')?.value) || 0;
    const xp2 = parseFloat(document.getElementById('field0600')?.value) || 0;
    const yp1 = parseFloat(document.getElementById('field0700')?.value) || 0;
    const yp2 = parseFloat(document.getElementById('field0800')?.value) || 0;

    // Calculate percentages using formulas from WPF
    const xp1Pct = xp1 * 1.564;
    const xp2Pct = xp2 * 3.128 + 53.08;
    const yp1Pct = yp1 * 0.782;
    const yp2Pct = yp2 * 0.782 + 50.734;

    // Update chart data
    if (chart) {
        chart.data.labels = ['0%', `${xp1Pct.toFixed(1)}%`, `${xp2Pct.toFixed(1)}%`, '100%'];
        chart.data.datasets[0].data = [0, yp1Pct, yp2Pct, 100];
        chart.update('none');
    }
}

/**
 * Update connection status indicator
 */
function updateConnectionStatus(status) {
    const indicator = document.getElementById('status-indicator');
    const text = document.getElementById('status-text');

    indicator.className = 'status-dot ' + status;

    switch (status) {
        case 'connected':
            text.textContent = 'Connected';
            isConnected = true;
            break;
        case 'connecting':
            text.textContent = 'Connecting...';
            isConnected = false;
            break;
        case 'disconnected':
            text.textContent = 'Disconnected';
            isConnected = false;
            break;
    }
}

/**
 * Populate a dropdown (select) element with list data from WPF
 * @param {string} elementId - HTML element ID
 * @param {Array} listData - Array of {index, value} objects
 */
function populateDropdown(elementId, listData) {
    const select = document.getElementById(elementId);
    if (!select || !listData) return;

    // Store current selection
    const currentValue = select.value;

    // Clear existing options
    select.innerHTML = '';

    // Add new options
    listData.forEach(item => {
        const option = document.createElement('option');
        option.value = item.index;
        option.textContent = item.value;
        select.appendChild(option);
    });

    // Restore selection if possible
    if (currentValue) {
        select.value = currentValue;
    }

    console.log(`[Dropdown] Populated ${elementId} with ${listData.length} items`);
}
