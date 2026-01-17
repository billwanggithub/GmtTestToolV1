/**
 * Speed Curve Control - JavaScript SignalR Client
 * Bidirectional sync with WPF RegisterTreeView
 * Simplified for Direct Matching (HTML ID == WPF Property Name)
 */

// SignalR Connection
let connection = null;
let chart = null;
let isConnected = false;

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

        // 1. First Pass: Populate all Dropdown Lists
        for (const [key, value] of Object.entries(fields)) {
            if (key.endsWith('List')) {
                // Remove "List" suffix to get the Target HTML ID
                // e.g. "Field0800List" -> "Field0800"
                const htmlId = key.slice(0, -4);
                populateDropdown(htmlId, value);
            }
        }

        // 2. Second Pass: Update all Values
        for (const [key, value] of Object.entries(fields)) {
            if (!key.endsWith('List')) {
                updateFieldValue(key, value);
            }
        }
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

    // Direct mapping: WPF Field ID == HTML Element ID
    const element = document.getElementById(fieldId);
    if (element) {
        if (element.tagName === 'SELECT') {
            element.value = value;
            // For Mode selection, update the chart header text
            if (fieldId === 'Field0500') { // Field0500 is ConfigMode
                const modeText = element.options[element.selectedIndex]?.text || '--';
                const header = document.getElementById('currentLoopMode');
                if (header) header.innerText = modeText;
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
            option.value = item; // Fallback
            option.text = item;
        }
        select.appendChild(option);
    });
    // Restore value if possible, checking if the old value exists in new options
    // Otherwise the first option is selected by default which is fine, 
    // the subsequent value update will set the correct selected option.
    if (currentVal) select.value = currentVal;
}

function updateChart(points) {
    if (!chart || !points) return;
    chart.data.datasets[0].data = points;
    chart.update();
}

function onUserInputChange(fieldId, value) {
    if (!isConnected) return;
    // Send directly using the HTML ID as the WPF Field ID
    connection.invoke('UpdateField', fieldId, value).catch(console.error);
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
