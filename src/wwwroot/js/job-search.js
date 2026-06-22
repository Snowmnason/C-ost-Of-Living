// Job search dropdown handler - shared between State and County views
// Sets selectedJob and selectedPercentile global variables

function initializeJobSearch(allJobs, onRender) {
    const jobInput   = document.getElementById('job-search-input');
    const jobDrop    = document.getElementById('job-dropdown');
    const jobChip    = document.getElementById('job-chip');
    const jobInputW  = document.getElementById('job-input-wrap');
    const jobDefault = document.getElementById('job-default-label');
    const pctRow     = document.getElementById('percentile-row');
    
    // Search input: filter jobs by title (minimum 2 characters)
    jobInput.addEventListener('input', function() {
        const query = this.value.trim().toLowerCase();
        if (query.length < 2) {
            jobDrop.classList.add('hidden');
            return;
        }
        
        const matches = allJobs.filter(job => 
            job.occTitle.toLowerCase().includes(query)
        ).slice(0, 15);
        
        jobDrop.innerHTML = matches.map(job =>
            `<button class="w-full text-left px-3 py-2 text-sm flex items-center justify-between gap-2"
                     style="color:#e8deff"
                     onmouseenter="this.style.backgroundColor='rgba(124,58,237,0.25)'"
                     onmouseleave="this.style.backgroundColor='transparent'"
                     onmousedown="selectJob(${escHtml(JSON.stringify(job.occCode))},${escHtml(JSON.stringify(job.occTitle))})"
            ><span>${escHtml(job.occTitle)}</span><span style="color:rgba(232,222,255,0.4);font-size:.75rem;flex-shrink:0">${escHtml(job.occCode)}</span></button>`
        ).join('');
        
        jobDrop.classList.toggle('hidden', matches.length === 0);
    });
    
    // Close dropdown when clicking outside
    document.addEventListener('mousedown', function(e) {
        const container = document.getElementById('job-search-container');
        if (container && !container.contains(e.target)) {
            jobDrop.classList.add('hidden');
        }
    });
    
    // Clear selected job
    document.getElementById('job-clear-btn').addEventListener('click', function() {
        selectedJob = null;
        jobWages = null;  // Will be refetched when job is selected again
        jobChip.style.display = 'none';
        jobChip.classList.add('hidden');
        jobInputW.style.display = '';
        jobDefault.style.display = '';
        pctRow.classList.add('hidden');
        pctRow.style.display = 'none';
        jobInput.value = '';
        onRender();
    });
    
    // Switch between wage percentiles (median, 10th, 25th, 75th, 90th)
    document.querySelectorAll('input[name="percentile"]').forEach(radio =>
        radio.addEventListener('change', function() {
            selectedPercentile = this.value;
            onRender();
        })
    );
}

// Called when user selects a job from dropdown
function selectJob(occCode, occTitle) {
    selectedJob = { occCode: occCode, occTitle: occTitle };
    
    const jobChip = document.getElementById('job-chip');
    const jobInputW = document.getElementById('job-input-wrap');
    const jobDefault = document.getElementById('job-default-label');
    const pctRow = document.getElementById('percentile-row');
    const jobDrop = document.getElementById('job-dropdown');
    const jobInput = document.getElementById('job-search-input');
    
    // Show job chip, hide input/default
    document.getElementById('job-chip-title').textContent = occTitle;
    document.getElementById('job-chip-code').textContent  = occCode;
    jobChip.style.display = 'flex';
    jobChip.classList.remove('hidden');
    jobInputW.style.display = 'none';
    jobDefault.style.display = 'none';
    pctRow.style.display = 'flex';
    pctRow.classList.remove('hidden');
    jobDrop.classList.add('hidden');
    
    // Trigger render while wages load
    if (window.renderTable) window.renderTable();
    
    // Fetch wage data for this OCC code (endpoint path set by view: /State/JobWages or /County/JobWages)
    jobWages = null;
    const endpoint = window.jobWagesEndpoint || '/State/JobWages';
    fetch(endpoint + '?occCode=' + encodeURIComponent(occCode))
        .then(r => r.json())
        .then(data => {
            jobWages = data;
            if (window.renderTable) window.renderTable();
        })
        .catch(() => {
            jobWages = {};
            if (window.renderTable) window.renderTable();
        });
}
