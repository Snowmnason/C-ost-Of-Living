// ────────────────────────────────────────────────────────────────────────────────
// Table Utilities - Shared logic for State and County analysis tables
// ────────────────────────────────────────────────────────────────────────────────
// This module consolidates calculation, formatting, and sorting logic used by both
// State and County views to eliminate code duplication. Functions are parameterized
// with row key properties (stateFips vs msaCode) to work with both data sources.

function escHtml(s) {
    // Escape HTML special characters to prevent injection vulnerabilities
    return String(s ?? '').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;').replace(/'/g,'&#39;');
}

function fmtCurrency(v) {
    // Format numeric value as USD with commas and 2 decimal places. Returns '-' for nullish values.
    if (v === null || v === undefined) return '-';
    return '$' + Number(v).toFixed(2).replace(/\B(?=(\d{3})+(?!\d))/g, ',');
}

// ── Calculations ──────────────────────────────────────────────────────────────────
// Helper to extract the wage value for a given percentile from OEWS wage data
function getHourlyForPercentile(wageRow, percentile) {
    if (percentile === 'pct10')  return wageRow.hourlyPct10;
    if (percentile === 'pct25')  return wageRow.hourlyPct25;
    if (percentile === 'pct75')  return wageRow.hourlyPct75;
    if (percentile === 'pct90')  return wageRow.hourlyPct90;
    return wageRow.hourlyMedian;
}

// Calculate gross monthly income: use selected job wage if available, otherwise state/county default
function tableUtilsGetGrossIncome(row, selectedJob, jobWages, selectedPercentile, rowKeyProp) {
    if (!selectedJob || !jobWages) return row.grossIncome;
    const wageRow = jobWages[row[rowKeyProp]];
    if (!wageRow) return row.grossIncome;
    const hourly = getHourlyForPercentile(wageRow, selectedPercentile);
    if (!hourly) return row.grossIncome;
    return Math.round(hourly * 160 * 100) / 100;  // 160 hours/month (20 work days × 8 hours)
}

// Look up housing cost by region (state or county via rowKeyProp) and household type
// Returns null if data unavailable (ZORI/FMR costs should exist, but handle gracefully)
function tableUtilsGetHousingCost(row, profile, housingMap, rowKeyProp) {
    const householdType = profile.householdType || '1 Adult, 0 Kids';
    if (!row[rowKeyProp]) return null;
    const costByHouseholdType = housingMap[row[rowKeyProp]];
    if (!costByHouseholdType) return null;
    return costByHouseholdType[householdType] ?? costByHouseholdType['1 Adult, 0 Kids'] ?? null;
}

// Look up food cost by region and household type, default to 0 if unavailable
function tableUtilsGetFoodCost(row, profile, foodMap, rowKeyProp) {
    const householdType = profile.householdType || '1 Adult, 0 Kids';
    if (!row[rowKeyProp]) return 0;
    const costByHouseholdType = foodMap[row[rowKeyProp]];
    if (!costByHouseholdType) return 0;
    return costByHouseholdType[householdType] ?? costByHouseholdType['1 Adult, 0 Kids'] ?? 0;
}

function tableUtilsGetNetIncome(row, profile, selectedJob, jobWages, selectedPercentile, housingMap, foodMap, rowKeyProp) {
    const filingStatus = profile.filingStatus;
    if (!filingStatus) return null;
    const gross = tableUtilsGetGrossIncome(row, selectedJob, jobWages, selectedPercentile, rowKeyProp);
    const contrib401k = (profile.contribution401k || 0) / 100;
    return calculateNetIncome(gross, row.stateAbbr, filingStatus, contrib401k);
}

function tableUtilsGetTotalExpenses(row, profile, selectedJob, jobWages, selectedPercentile, housingMap, foodMap, rowKeyProp) {
    return Math.round(((tableUtilsGetHousingCost(row, profile, housingMap, rowKeyProp) ?? 0)
        + (row.electricCost ?? 0)
        + (row.internetCost ?? 0)
        + (row.phoneCost    ?? 0)
        + (row.carInsuranceCost ?? 0)
        + tableUtilsGetFoodCost(row, profile, foodMap, rowKeyProp)) * 100) / 100;
}

function tableUtilsGetMonthlyRemaining(row, profile, selectedJob, jobWages, selectedPercentile, housingMap, foodMap, rowKeyProp) {
    const net = tableUtilsGetNetIncome(row, profile, selectedJob, jobWages, selectedPercentile, housingMap, foodMap, rowKeyProp);
    if (net === null) return null;
    return Math.round((net - tableUtilsGetTotalExpenses(row, profile, selectedJob, jobWages, selectedPercentile, housingMap, foodMap, rowKeyProp)) * 100) / 100;
}

// ── Sort ──────────────────────────────────────────────────────────────────────────
function tableUtilsSortBy(col, sortLabels, sortState, onRender) {
    const { sortCol, sortDir } = sortState;
    // Toggle direction if clicking the same column, otherwise start ascending
    if (sortCol === col) sortState.sortDir = sortDir === 'asc' ? 'desc' : 'asc';
    else { sortState.sortCol = col; sortState.sortDir = 'asc'; }
    
    // Update column headers to show which column is sorted and in what direction
    Object.keys(sortLabels).forEach(columnName => {
        const headerElement = document.getElementById('th-' + columnName);
        if (!headerElement) return;
        const isActive = columnName === sortState.sortCol;
        headerElement.style.color = isActive ? '#c084fc' : 'rgba(232,222,255,0.75)';
        headerElement.style.backgroundColor = isActive ? 'rgba(124,58,237,0.25)' : '';
        headerElement.innerHTML = sortLabels[columnName] + (isActive ? (sortState.sortDir === 'asc' ? ' &#9650;' : ' &#9660;') : '');
    });
    onRender();
}

function tableUtilsApplySort(rows, sortCol, sortDir, rowGetters) {
    if (!sortCol || !rowGetters[sortCol]) return rows;
    
    // Sort rows by the selected column, handling both numeric and string comparisons
    rows.sort((rowA, rowB) => {
        const valueA = rowGetters[sortCol](rowA);
        const valueB = rowGetters[sortCol](rowB);
        const comparison = typeof valueA === 'string' ? valueA.localeCompare(valueB) : valueA - valueB;
        return sortDir === 'asc' ? comparison : -comparison;
    });
    return rows;
}
