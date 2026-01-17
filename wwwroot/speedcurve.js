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
    'configMode': 'Field0500',
    'soType': 'Field0400',
    'rpmSettingOpenLoopSelectedIndex': 'RpmSettingOpenLoopSelectedIndex',
    'cursorCheck': 'IsShowCursor',

    // Readonly fields (WPF → HTML sync only)
    'rpm2Setting': 'Rpm2Setting',
    'rpm1Setting': 'Rpm1Setting',
    'runStartPoint': 'RunStartPoint',
    'runStopPoint': 'RunStopPoint',
    'close2OpenPoint': 'Close2OpenPoint',
    'open2ClosePoint': 'Open2ClosePoint',
    'xp1Setting': 'Xp1Setting',
    'xp2Setting': 'Xp2Setting',
    'yp1Setting': 'Yp1Setting',
    'yp2Setting': 'Yp2Setting',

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
                borderColor: '#667eea',
                backgroundColor: 'rgba(102, 126, 234, 0.2)',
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
                legend: { display: false },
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
                        text: 'XP (%)',
                        font: { size: 14, weight: 'bold' }
                    },
                    min: 0,
                    max: 100,
                    grid: { color: 'rgba(0, 0, 0, 0.1)' }
                },
                y: {
                    title: {
                        display: true,
                        text: 'YP (%)',
                        font: { size: 14, weight: 'bold' }
                    },
                    min: 0,
                    max: 100,
                    grid: { color: 'rgba(0, 0, 0, 0.1)' }
                }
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
        .withAutomaticReconnect()
        .build();

    // Handle field updates from WPF
    connection.on('FieldUpdated', (fieldId, value) => {
        console.log(`[SignalR] Field updated: ${fieldId} = ${value}`);
        updateFieldValue(fieldId, value);
    });

    // Handle full state sync
    connection.on('FullStateUpdated', (fields) => {
        console.log('[SignalR] Full state received:', fields);

        // Populate dropdown lists
        if (fields.RpmSettingCloseLoopList) populateDropdown('rpmSettingCloseLoopSelectedIndex', fields.RpmSettingCloseLoopList);
        if (fields.RpmSettingOpenLoopList) populateDropdown('rpmSettingOpenLoopSelectedIndex', fields.RpmSettingOpenLoopList);
        if (fields.ShutdownModeList) populateDropdown('field0806', fields.ShutdownModeList);
        if (fields.Field0800List) populateDropdown('field0800', fields.Field0800List);
        if (fields.Field0A00List) populateDropdown('field0A00', fields.Field0A00List);
        if (fields.Field0900List) populateDropdown('field0900', fields.Field0900List);
        if (fields.Field0700List) populateDropdown('field0700', fields.Field0700List);
        if (fields.Field0502List) populateDropdown('field0502', fields.Field0502List);
        if (fields.Field0600List) populateDropdown('field0600', fields.Field0600List);
        if (fields.Field0500List) populateDropdown('configMode', fields.Field0500List);
        if (fields.Field0400List) populateDropdown('soType', fields.Field0400List);

        // Update values
        for (const [fieldId, value] of Object.entries(fields)) {
            if (fieldId.endsWith('List')) continue;
            updateFieldValue(fieldId, value);
        }

        if (fields.ChartPoints) updateChart(fields.ChartPoints);
    });

    connection.onreconnecting(() => updateConnectionStatus('connecting'));
    connection.onreconnected(() => {
        updateConnectionStatus('connected');
        requestFullState();
    });
    connection.onclose(() => updateConnectionStatus('disconnected'));

    startConnection();
}

async function startConnection() {
    try {
        await connection.start();
        updateConnectionStatus('connected');
        requestFullState();
    } catch (err) {
        console.error('[SignalR] Connection failed:', err);
        setTimeout(startConnection, 5000);
    }
}

async function requestFullState() {
    if (connection && connection.state === signalR.HubConnectionState.Connected) {
        try {
            await connection.invoke('RequestFullState');
        } catch (err) {
            console.error(err);
        }
    }
}

function updateConnectionStatus(status) {
    const indicator = document.getElementById('status-indicator');
    const text = document.getElementById('status-text');
    if (!indicator || !text) return;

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
        text.innerText = 'Disconnected';
        isConnected = false;
    }
}

function updateFieldValue(fieldId, value) {
    if (fieldId === 'ChartPoints') {
        updateChart(value);
        return;
    }

    const htmlId = Object.keys(fieldMappings).find(key => fieldMappings[key] === fieldId);
    if (htmlId) {
        const element = document.getElementById(htmlId);
        if (element) {
            if (element.tagName === 'SELECT') {
                element.value = value;
                // For Mode selection, update the chart header text
                if (htmlId === 'configMode') {
                    const modeText = element.options[element.selectedIndex]?.text || '--';
                    document.getElementById('currentLoopMode').innerText = modeText;
                }
            } else if (element.tagName === 'SPAN') {
                element.innerText = value;
                // Add highlight effect
                element.classList.add('value-update');
                setTimeout(() => element.classList.remove('value-update'), 800);
            } else if (element.type === 'checkbox') {
                element.checked = !!value;
            } else {
                element.value = value;
            }
        }
    }
}

function populateDropdown(htmlId, items) {
    const select = document.getElementById(htmlId);
    if (!select || !items) return;
    const currentVal = select.value;
    select.innerHTML = '';
    items.forEach(item => {
        const option = document.createElement('option');
        if (typeof item === 'object') {
            option.value = item.index;
            option.text = item.value;
        } else {
            option.value = item;
            option.text = item;
        }
        select.appendChild(option);
    });
    if (currentVal) select.value = currentVal;
}

function updateChart(points) {
    if (!chart || !points) return;
    chart.data.datasets[0].data = points;
    chart.update();
}

function onUserInputChange(htmlId, value) {
    if (!isConnected) return;
    const wpfFieldId = fieldMappings[htmlId];
    if (wpfFieldId) {
        connection.invoke('UpdateField', wpfFieldId, value).catch(console.error);
    }
}

document.addEventListener('DOMContentLoaded', () => {
    initializeChart();
    initializeSignalR();

    document.querySelectorAll('input, select').forEach(el => {
        const eventType = el.type === 'checkbox' ? 'click' : 'change';
        el.addEventListener(eventType, (e) => {
            const val = el.type === 'checkbox' ? el.checked : e.target.value;
            onUserInputChange(e.target.id, val);
        });
    });
});
