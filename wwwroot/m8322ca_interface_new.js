/**
 * M8322CA Interface - JavaScript SignalR Client
 * Bidirectional sync with WPF Application
 */

// SignalR Connection
let connection = null;
let isConnected = false;

// Field mapping between HTML IDs and WPF field names
const fieldMappings = {
    // Header controls
    'configMode': 'Field0500',
    'soType': 'Field0400',
    'openLoopSetting': 'RpmSettingOpenLoopSelectedIndex',
    'cursorCheck': 'IsShowCursor',

    // COO Profile
    'coo-yp2': 'Field0800',
    'coo-close-loop-speed': 'RpmSettingCloseLoopSelectedIndex',
    'coo-min-duty': 'Field0700',
    'coo-rp1-field': 'Field0900',
    'coo-rp1-rpm': 'Rpm1Setting',
    'coo-xp1-shutdown': 'Field0604',
    'coo-xp1-mode': 'Field0806',
    'coo-xp1': 'Field0502',
    'coo-xp2': 'Field0600',
    'coo-start-point': 'RunStartPoint',
    'coo-stop-point': 'RunStopPoint',
    'coo-close-to-open': 'Close2OpenPoint',
    'coo-open-to-close': 'Open2ClosePoint',

    // CCO Profile
    'cco-yp2': 'Field0800',
    'cco-rp2-field': 'Field0A00',
    'cco-rp2-rpm': 'Rpm2Setting',
    'cco-close-loop-speed': 'RpmSettingCloseLoopSelectedIndex',
    'cco-min-duty': 'Field0700',
    'cco-rp1-field': 'Field0900',
    'cco-rp1-rpm': 'Rpm1Setting',
    'cco-xp1-shutdown': 'Field0604',
    'cco-xp1-mode': 'Field0806',
    'cco-xp1': 'Field0502',
    'cco-xp2': 'Field0600',
    'cco-start-point': 'RunStartPoint',
    'cco-stop-point': 'RunStopPoint',
    'cco-close-to-open': 'Close2OpenPoint',
    'cco-open-to-close': 'Open2ClosePoint',

    // OOO Profile
    'ooo-yp3': 'Field0A00',
    'ooo-yp2': 'Field0800',
    'ooo-yp1': 'Field0700',
    'ooo-xp1-shutdown': 'Field0604',
    'ooo-xp1-mode': 'Field0806',
    'ooo-xp1': 'Field0502',
    'ooo-xp2': 'Field0600',
    'ooo-xp3': 'Field0900',
    'ooo-start-point': 'RunStartPoint',
    'ooo-stop-point': 'RunStopPoint',
    'ooo-close-to-open': 'Close2OpenPoint',
    'ooo-open-to-close': 'Open2ClosePoint',

    // COP Profile
    'cop-yp2': 'Field0800',
    'cop-rpm-limit': 'Field0B00',
    'cop-rpm-limit-latch': 'Field0104',
    'cop-rp2-field': 'Field0A00',
    'cop-rp2-rpm': 'Rpm2Setting',
    'cop-close-loop-speed': 'RpmSettingCloseLoopSelectedIndex',
    'cop-min-duty': 'Field0700',
    'cop-rp1-field': 'Field0900',
    'cop-rp1-rpm': 'Rpm1Setting',
    'cop-xp1-shutdown': 'Field0604',
    'cop-xp1-mode': 'Field0806',
    'cop-xp1': 'Field0502',
    'cop-xp2': 'Field0600',
    'cop-start-point': 'RunStartPoint',
    'cop-stop-point': 'RunStopPoint',
    'cop-close-to-open': 'Close2OpenPoint',
    'cop-open-to-close': 'Open2ClosePoint',

    // Output Driver
    'floating-degree': 'Field0205',
    'floating-phase': 'FloatingPhase',
    'modulation-bit': 'Field0D06',
    'direction-bit': 'Field0405',
    'pwm-frequency': 'PwmFrequency',
    'complementary-bit': 'Field0403',
    'option-off-bit': 'Field0207',
    'six-floating-bit': 'Field0201'
};

// Reverse mapping: WPF Field Name -> HTML Element ID(s)
const reverseFieldMappings = {};
for (const [htmlId, wpfField] of Object.entries(fieldMappings)) {
    if (!reverseFieldMappings[wpfField]) {
        reverseFieldMappings[wpfField] = [];
    }
    reverseFieldMappings[wpfField].push(htmlId);
}

// Tab switching functionality
document.addEventListener('DOMContentLoaded', function () {
    initializeTabs();
    initializeSpeedCurveProfiles();
    initializePlots();
    initializeEventListeners();
    initializeSignalR();
});

// Tab Management
function initializeTabs() {
    const tabButtons = document.querySelectorAll('.tab-btn');
    const tabPanes = document.querySelectorAll('.tab-pane');

    tabButtons.forEach(button => {
        button.addEventListener('click', function () {
            const targetTab = this.getAttribute('data-tab');

            // Remove active class from all buttons and panes
            tabButtons.forEach(btn => btn.classList.remove('active'));
            tabPanes.forEach(pane => pane.classList.remove('active'));

            // Add active class to clicked button and corresponding pane
            this.classList.add('active');
            document.getElementById(targetTab).classList.add('active');
        });
    });
}

// Speed Curve Profile Management
function initializeSpeedCurveProfiles() {
    const configModeSelect = document.getElementById('configMode');
    const profiles = document.querySelectorAll('.curve-profile');

    if (configModeSelect) {
        configModeSelect.addEventListener('change', function () {
            const selectedMode = parseInt(this.value);

            // Hide all profiles
            profiles.forEach(profile => profile.classList.remove('active'));

            // Show selected profile
            switch (selectedMode) {
                case 0:
                    document.getElementById('profile-coo').classList.add('active');
                    break;
                case 1:
                    document.getElementById('profile-cco').classList.add('active');
                    break;
                case 2:
                    document.getElementById('profile-ooo').classList.add('active');
                    break;
                case 3:
                    document.getElementById('profile-cop').classList.add('active');
                    break;
            }

            // Redraw the active plot
            redrawActivePlot();

            // Notify WPF of the change
            onUserInputChange('configMode', selectedMode);
        });
    }
}

// Initialize all plots
function initializePlots() {
    drawSpeedCurvePlot('plot-coo', 'COO');
    drawSpeedCurvePlot('plot-cco', 'CCO');
    drawSpeedCurvePlot('plot-ooo', 'OOO');
    drawSpeedCurvePlot('plot-cop', 'COP');
}

// Draw speed curve plot
function drawSpeedCurvePlot(canvasId, profileType) {
    const canvas = document.getElementById(canvasId);
    if (!canvas) return;

    const ctx = canvas.getContext('2d');
    const width = canvas.width;
    const height = canvas.height;

    // Clear canvas
    ctx.clearRect(0, 0, width, height);

    // Set background
    ctx.fillStyle = '#FFFFFF';
    ctx.fillRect(0, 0, width, height);

    // Draw grid
    drawGrid(ctx, width, height);

    // Draw axes
    drawAxes(ctx, width, height);

    // Draw speed curve based on profile type
    drawCurve(ctx, width, height, profileType);

    // Draw labels
    drawLabels(ctx, width, height, profileType);
}

// Draw grid
function drawGrid(ctx, width, height) {
    ctx.strokeStyle = '#E0E0E0';
    ctx.lineWidth = 0.5;

    // Vertical lines
    for (let x = 0; x <= width; x += width / 10) {
        ctx.beginPath();
        ctx.moveTo(x, 0);
        ctx.lineTo(x, height);
        ctx.stroke();
    }

    // Horizontal lines
    for (let y = 0; y <= height; y += height / 10) {
        ctx.beginPath();
        ctx.moveTo(0, y);
        ctx.lineTo(width, y);
        ctx.stroke();
    }
}

// Draw axes
function drawAxes(ctx, width, height) {
    const padding = 40;

    ctx.strokeStyle = '#333';
    ctx.lineWidth = 2;

    // X-axis
    ctx.beginPath();
    ctx.moveTo(padding, height - padding);
    ctx.lineTo(width - padding, height - padding);
    ctx.stroke();

    // Y-axis
    ctx.beginPath();
    ctx.moveTo(padding, padding);
    ctx.lineTo(padding, height - padding);
    ctx.stroke();

    // Axis labels
    ctx.fillStyle = '#333';
    ctx.font = '12px Arial';
    ctx.textAlign = 'center';

    // X-axis label
    ctx.fillText('Input (%)', width / 2, height - 10);

    // Y-axis label
    ctx.save();
    ctx.translate(15, height / 2);
    ctx.rotate(-Math.PI / 2);
    ctx.fillText('Duty (%)', 0, 0);
    ctx.restore();
}

// Draw curve based on profile type
function drawCurve(ctx, width, height, profileType) {
    const padding = 40;
    const plotWidth = width - 2 * padding;
    const plotHeight = height - 2 * padding;

    ctx.strokeStyle = '#667eea';
    ctx.lineWidth = 3;
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';

    // Define curve points based on profile type
    let points = window.currentChartPoints || [];

    if (points.length === 0) {
        switch (profileType) {
            case 'COO':
                points = [{ x: 0, y: 0 }, { x: 25, y: 20 }, { x: 50, y: 50 }, { x: 75, y: 80 }, { x: 100, y: 100 }];
                break;
            case 'CCO':
                points = [{ x: 0, y: 0 }, { x: 25, y: 30 }, { x: 50, y: 60 }, { x: 75, y: 85 }, { x: 100, y: 100 }];
                break;
            case 'OOO':
                points = [{ x: 0, y: 0 }, { x: 30, y: 40 }, { x: 60, y: 70 }, { x: 100, y: 100 }];
                break;
            case 'COP':
                points = [{ x: 0, y: 0 }, { x: 20, y: 25 }, { x: 40, y: 45 }, { x: 60, y: 65 }, { x: 80, y: 85 }, { x: 100, y: 100 }];
                break;
        }
    }

    // Draw piece-wise linear curve
    ctx.beginPath();
    points.forEach((point, index) => {
        const x = padding + (point.x / 100) * plotWidth;
        const y = height - padding - (point.y / 100) * plotHeight;

        if (index === 0) {
            ctx.moveTo(x, y);
        } else {
            ctx.lineTo(x, y);
        }
    });
    ctx.stroke();

    // Draw points
    ctx.fillStyle = '#667eea';
    points.forEach(point => {
        const x = padding + (point.x / 100) * plotWidth;
        const y = height - padding - (point.y / 100) * plotHeight;

        ctx.beginPath();
        ctx.arc(x, y, 5, 0, 2 * Math.PI);
        ctx.fill();
    });
}

// Draw labels
function drawLabels(ctx, width, height, profileType) {
    const padding = 40;

    ctx.fillStyle = '#666';
    ctx.font = '11px Arial';
    ctx.textAlign = 'center';

    // X-axis tick labels
    for (let i = 0; i <= 10; i++) {
        const x = padding + (i / 10) * (width - 2 * padding);
        const label = (i * 10).toString();
        ctx.fillText(label, x, height - padding + 20);
    }

    // Y-axis tick labels
    ctx.textAlign = 'right';
    for (let i = 0; i <= 10; i++) {
        const y = height - padding - (i / 10) * (height - 2 * padding);
        const label = (i * 10).toString();
        ctx.fillText(label, padding - 10, y + 4);
    }

    // Profile type label
    ctx.fillStyle = '#667eea';
    ctx.font = 'bold 16px Arial';
    ctx.textAlign = 'left';
    ctx.fillText(`Profile: ${profileType}`, padding + 10, padding + 20);
}

// Redraw active plot
function redrawActivePlot() {
    const activeProfile = document.querySelector('.curve-profile.active');
    if (!activeProfile) return;

    const profileId = activeProfile.id;
    const canvasId = profileId.replace('profile-', 'plot-');
    const profileType = profileId.replace('profile-', '').toUpperCase();

    drawSpeedCurvePlot(canvasId, profileType);
}

// Initialize event listeners
function initializeEventListeners() {
    // Refresh button
    const refreshBtn = document.getElementById('refreshBtn');
    if (refreshBtn) {
        refreshBtn.addEventListener('click', function () {
            console.log('Refreshing all fields...');
            requestFullState();
        });
    }

    // Cursor checkbox
    const cursorCheck = document.getElementById('cursorCheck');
    const cursorStatus = document.getElementById('cursorStatus');
    if (cursorCheck && cursorStatus) {
        cursorCheck.addEventListener('change', function () {
            if (this.checked) {
                cursorStatus.textContent = 'Cursor: ON';
            } else {
                cursorStatus.textContent = '';
            }
            onUserInputChange('cursorCheck', this.checked);
        });
    }

    // Add change listeners to all input fields and selects
    addFieldChangeListeners();
}

// Add change listeners to input fields
function addFieldChangeListeners() {
    document.querySelectorAll('.input-field, .select-field, .select-control').forEach(el => {
        const eventType = el.type === 'checkbox' ? 'click' : 'change';
        el.addEventListener(eventType, (e) => {
            const val = el.type === 'checkbox' ? el.checked : e.target.value;
            onUserInputChange(e.target.id, val);
        });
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

        // Populate dropdown lists for all speed curve fields

        // YP2 (%) - Field0800 - All profiles
        if (fields.Field0800List) {
            populateDropdown('coo-yp2', fields.Field0800List);
            populateDropdown('cco-yp2', fields.Field0800List);
            populateDropdown('ooo-yp2', fields.Field0800List);
            populateDropdown('cop-yp2', fields.Field0800List);
        }

        // XP1 (%) - Field0502 - All profiles
        if (fields.Field0502List) {
            populateDropdown('coo-xp1', fields.Field0502List);
            populateDropdown('cco-xp1', fields.Field0502List);
            populateDropdown('ooo-xp1', fields.Field0502List);
            populateDropdown('cop-xp1', fields.Field0502List);
        }

        // XP2 (%) - Field0600 - All profiles
        if (fields.Field0600List) {
            populateDropdown('coo-xp2', fields.Field0600List);
            populateDropdown('cco-xp2', fields.Field0600List);
            populateDropdown('ooo-xp2', fields.Field0600List);
            populateDropdown('cop-xp2', fields.Field0600List);
        }

        // RP1 (%) - Field0900 - COO, CCO, COP profiles (NOT OOO)
        // OOO XP3 also uses Field0900
        if (fields.Field0900List) {
            populateDropdown('coo-rp1-field', fields.Field0900List);
            populateDropdown('cco-rp1-field', fields.Field0900List);
            populateDropdown('cop-rp1-field', fields.Field0900List);
            populateDropdown('ooo-xp3', fields.Field0900List);
        }

        // RP2 (%) - Field0A00 - CCO, COP profiles
        // YP3 (%) - Field0A00 - OOO profile
        if (fields.Field0A00List) {
            populateDropdown('cco-rp2-field', fields.Field0A00List);
            populateDropdown('cop-rp2-field', fields.Field0A00List);
            populateDropdown('ooo-yp3', fields.Field0A00List);
        }

        // YP1 (%) - Field0700 - OOO profile only
        // Min. Duty also uses Field0700
        if (fields.Field0700List) {
            populateDropdown('ooo-yp1', fields.Field0700List);
            populateDropdown('coo-min-duty', fields.Field0700List);
            populateDropdown('cco-min-duty', fields.Field0700List);
            populateDropdown('cop-min-duty', fields.Field0700List);
        }

        // Close Loop Speed - COO, CCO, COP profiles (NOT OOO)
        if (fields.RpmSettingCloseLoopList) {
            populateDropdown('coo-close-loop-speed', fields.RpmSettingCloseLoopList);
            populateDropdown('cco-close-loop-speed', fields.RpmSettingCloseLoopList);
            populateDropdown('cop-close-loop-speed', fields.RpmSettingCloseLoopList);
        }

        // Open Loop Setting - Header control
        if (fields.RpmSettingOpenLoopList) {
            populateDropdown('openLoopSetting', fields.RpmSettingOpenLoopList);
        }

        // Config Mode and SO Type - Header controls
        if (fields.Field0500List) populateDropdown('configMode', fields.Field0500List);
        if (fields.Field0400List) populateDropdown('soType', fields.Field0400List);

        // XP1 Shutdown/M - Field0604
        if (fields.Field0604List) {
            populateDropdown('coo-xp1-shutdown', fields.Field0604List);
            populateDropdown('cco-xp1-shutdown', fields.Field0604List);
            populateDropdown('ooo-xp1-shutdown', fields.Field0604List);
            populateDropdown('cop-xp1-shutdown', fields.Field0604List);
        }

        // Output Driver dropdown population
        if (fields.Field0205List) populateDropdown('floating-degree', fields.Field0205List);
        if (fields.FloatingPhaseList) populateDropdown('floating-phase', fields.FloatingPhaseList);
        if (fields.Field0D06List) populateDropdown('modulation-bit', fields.Field0D06List);
        if (fields.Field0405List) populateDropdown('direction-bit', fields.Field0405List);
        // PwmFrequency is a composite property, keep hardcoded options or add backend list if needed
        if (fields.Field0403List) populateDropdown('complementary-bit', fields.Field0403List);
        if (fields.Field0207List) populateDropdown('option-off-bit', fields.Field0207List);
        if (fields.Field0201List) populateDropdown('six-floating-bit', fields.Field0201List);

        // Update values
        isSyncing = true;
        try {
            for (const [fieldId, value] of Object.entries(fields)) {
                if (fieldId.endsWith('List')) continue;

                // Find HTML element(s) for this WPF field
                const htmlIds = reverseFieldMappings[fieldId];
                if (htmlIds) {
                    htmlIds.forEach(htmlId => {
                        const element = document.getElementById(htmlId);
                        if (element) {
                            if (element.tagName === 'SELECT') {
                                // Special handling for composite properties that use index
                                if (fieldId === 'PwmFrequency' || fieldId === 'FloatingPhase') {
                                    if (element.selectedIndex !== value) {
                                        element.selectedIndex = value;
                                    }
                                } else {
                                    // Normal select: match by value
                                    if (String(element.value) !== String(value)) {
                                        element.value = value;
                                        // Trigger change for configMode to refresh profile display
                                        if (htmlId === 'configMode') {
                                            element.dispatchEvent(new Event('change'));
                                        }
                                    }
                                }
                            } else if (element.type === 'checkbox') {
                                element.checked = !!value;
                            } else {
                                element.value = value;
                            }
                        }
                    });
                }
            }
        } finally {
            isSyncing = false;
        }

        // 重要：在所有資料載入後，顯式觸發一次佈局重新渲染
        setTimeout(() => {
            const configMode = document.getElementById('configMode');
            if (configMode) {
                configMode.dispatchEvent(new Event('change'));
            }
            if (fields.ChartPoints) updateChart(fields.ChartPoints);
        }, 100);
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
        updateConnectionStatus('disconnected');
        setTimeout(startConnection, 5000);
    }
}

async function requestFullState() {
    if (connection && connection.state === signalR.HubConnectionState.Connected) {
        try {
            await connection.invoke('RequestFullState');
        } catch (err) {
            console.error('[SignalR] Request failed:', err);
        }
    }
}

function updateConnectionStatus(status) {
    // Update UI to show connection status
    console.log(`[SignalR] Status: ${status}`);
    isConnected = (status === 'connected');

    // You can add a visual indicator here if needed
    const refreshBtn = document.getElementById('refreshBtn');
    if (refreshBtn) {
        if (isConnected) {
            refreshBtn.disabled = false;
            refreshBtn.textContent = '讀取所有欄位';
        } else {
            refreshBtn.disabled = true;
            refreshBtn.textContent = status === 'connecting' ? '連接中...' : '未連接';
        }
    }
}

let isSyncing = false;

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
    // 如果已有值，設回原本的值；否則恢復為同步過的值
    if (currentVal !== "" && currentVal !== null) {
        select.value = currentVal;
    }
}

function updateChart(points) {
    if (!points) return;
    window.currentChartPoints = points;
    console.log('[Chart] Updated points from WPF:', points);
    redrawActivePlot();
}

function onUserInputChange(htmlId, value) {
    if (!isConnected || isSyncing) return;

    const wpfFieldId = fieldMappings[htmlId];
    if (wpfFieldId) {
        console.log(`[SignalR] Sending update: ${wpfFieldId} = ${value}`);
        connection.invoke('UpdateField', wpfFieldId, value).catch(console.error);
    }
}

// Export functions for external use
window.M8322CA = {
    redrawActivePlot: redrawActivePlot,
    updateChart: updateChart,
    drawSpeedCurvePlot: drawSpeedCurvePlot,
    requestFullState: requestFullState
};
