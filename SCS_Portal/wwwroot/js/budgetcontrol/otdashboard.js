// OTDashboard — page script (moved out of Views/BudgetControl/OTDashboard.cshtml).
// Values Razor still has to render are read off window.BcPage, set inline by the view.

// No permission flags here on purpose: reaching this page already requires
// BudgetControl.AFAuth, so every tool renders for everyone who gets in. What a user may
// actually write is decided server-side ([RequireAccounting] / HasPermission on each POST).
// Frozen periods still hide the edit triggers — that check is about state, not permission.
const MONTH_NAMES   = ['January','February','March','April','May','June','July','August','September','October','November','December'];
const MONTH_SHORT   = ['Jan','Feb','Mar','Apr','May','Jun','Jul','Aug','Sep','Oct','Nov','Dec'];

// Every editable figure accepts up to 4 decimal places. Rows print rounded to whole
// numbers; totals are summed from these raw values and only then rounded, so the
// fractions never silently vanish from the roll-up.
const DEC_RE = /^\d*(\.\d{0,4})?$/;
// Man / Man-Plan-OT are headcount — whole numbers only (inputs tagged .hc-int).
const INT_RE = /^\d*$/;


// The four figures the KPI strip opens on, and where a user's own choice is remembered.
const KPI_STORAGE_KEY  = 'OTDashboardKpiCols';
const KPI_DEFAULT_COLS = ['planMan', 'actHrs', 'actBaht', 'pctBaht'];
// ── Fixed org structure — row order, department labels and subtotal captions all
// mirror the "OT yy" sheet of the budget workbook exactly (rows 5–31), so the table
// can be read side by side with the Excel it is imported from.
const DEPT_GROUPS = [
    { key: 'officeAdmin', name: 'Office', totalName: 'Total Office-Admin', depts: [
        { code: '02AF', name: 'AF' },
        { code: '03HR', name: 'HR' },
        { code: '04GA', name: 'GA' },
        { code: '05SE', name: 'SE' },
        { code: '06IT', name: 'IT' },
        { code: '07PU', name: 'PU' },
        { code: '08MK', name: 'MK' },
        { code: '09WH', name: 'WH' },
    ]},
    { key: 'officeFactory', name: 'Indirect', totalName: 'Total Office-Factory', depts: [
        { code: '10PN', name: 'PN' },
        { code: '11EN', name: 'EN' },
        { code: '12TL', name: 'TL' },
        { code: '13TC', name: 'TC' },
        { code: '14MN', name: 'MN' },
        { code: '16QA', name: 'QA' },
        { code: '15QC', name: 'QC' },
        { code: '17PD', name: 'PD (Office)' },
    ]},
    { key: 'direct', name: 'Direct', totalName: 'Total Direct', depts: [
        { code: '18FM', name: 'FM' },
        { code: '19TP', name: 'TP' },
        { code: '20CT', name: 'CT' },
        { code: '21FI', name: 'FI' },
    ]},
];
const DEPT_CODE_TO_GROUP = {};
DEPT_GROUPS.forEach(g => g.depts.forEach(d => { DEPT_CODE_TO_GROUP[d.code] = g.key; }));


const OTDash = {
    state: {
        year         : BcPage.year,
        month        : BcPage.month,
        tab          : 'overview', // 'overview' | 'weekly'
        week         : 0,          // 1, 2, 3, 4 (0 = monthly) — must match the 'overview' tab's monthly scope on first load
        data         : null,
        isEditActual : false,
        isEditPlan   : false,
        collapsed    : {},         // { groupKey: true/false }
        cmtResizeTimer: null,      // debounce handle for the window-resize comment re-measure
        token        : document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '',
        kpiCols      : KPI_DEFAULT_COLS.slice()   // a copy — onKpiColChange writes into this array
    },

    // `sub` returns a class, not a hex — see OTDash.util.pctClass. `mainColored` tints the big
    // number by the same bands.
    // Every card's second line is built by kpiSubLine, so the strip reads the same way
    // left to right. The cards used to phrase it four different ways — "Actual
    // attendance 52", "Plan 52", "/ plan 1,240 · 87%", "Actual 1,080 / Plan 1,240" —
    // and comparing two of them meant re-parsing each one first.
    //
    // Each card prints only the side its big number is NOT already showing: an Actual
    // card gives the plan it is measured against, a Plan card gives the actual run up
    // against it, and the two percentage cards give both because the number above them
    // is neither. Same reason the % itself is dropped from those two.
    kpiDefs: {
        planMan: {
            label: 'Planned Headcount (Man)',
            value: c => c.planMan,
            sub: c => {
                const p = OTDash.util.pct(c.actMan, c.planMan);
                return { text: OTDash.util.kpiSubLine(c.actMan, c.planMan, p, 'actual'), cls: OTDash.util.pctClass(p) };
            }
        },
        actMan: {
            label: 'Actual Headcount (Man)',
            value: c => c.actMan,
            sub: c => {
                const p = OTDash.util.pct(c.actMan, c.planMan);
                return { text: OTDash.util.kpiSubLine(c.actMan, c.planMan, p, 'plan'), cls: OTDash.util.pctClass(p) };
            }
        },
        planHrs: {
            label: 'Planned Hours (Hrs)',
            value: c => c.planHrs,
            sub: c => ({ text: OTDash.util.kpiSubLine(c.actHrs, c.planHrs, c.hp, 'actual'), cls: OTDash.util.pctClass(c.hp) })
        },
        actHrs: {
            label: 'Working Hours (Hrs)',
            value: c => c.actHrs,
            sub: c => ({ text: OTDash.util.kpiSubLine(c.actHrs, c.planHrs, c.hp, 'plan'), cls: OTDash.util.pctClass(c.hp) })
        },
        planBaht: {
            label: 'Planned Budget (Baht)',
            value: c => c.planAmt,
            sub: c => ({ text: OTDash.util.kpiSubLine(c.actAmt, c.planAmt, c.bp, 'actual'), cls: OTDash.util.pctClass(c.bp) })
        },
        actBaht: {
            label: 'Hour Budget (Baht)',
            value: c => c.actAmt,
            sub: c => ({ text: OTDash.util.kpiSubLine(c.actAmt, c.planAmt, c.bp, 'plan'), cls: OTDash.util.pctClass(c.bp) })
        },
        pctHrs: {
            label: '% Hrs of Plan',
            value: c => c.hp, isPct: true, mainColored: true,
            sub: c => ({ text: OTDash.util.kpiSubLine(c.actHrs, c.planHrs, null, 'both'), cls: '' })
        },
        pctBaht: {
            label: 'Total % per Plan (Baht)',
            value: c => c.bp, isPct: true, mainColored: true,
            // Going over plan used to repaint the whole card magenta. It says so in words
            // instead, so the strip keeps one colour family end to end.
            sub: c => {
                const line = OTDash.util.kpiSubLine(c.actAmt, c.planAmt, null, 'both');
                return (c.bp !== null && c.bp !== undefined && c.bp > 100)
                    ? { text: `${line} · ⚠ Over plan`, cls: 'is-bad' }
                    : { text: line, cls: '' };
            }
        }
    },

    // ── util — pure helpers: formatting, maths, validation. No DOM, no fetch. ──
    util: {

        esc(str) {
            if (!str) return '';
            return str
                .replace(/&/g, '&amp;')
                .replace(/</g, '&lt;')
                .replace(/>/g, '&gt;')
                .replace(/"/g, '&quot;')
                .replace(/'/g, '&#039;');
        },

        // Prints a figure using the same rounding rule the roll-ups sum with (r0), so what
        // the eye adds up and what the Total row shows can never drift apart.
        n(v) {
            if (v === null || v === undefined) return '–';
            const num = Number(v);
            if (isNaN(num) || num === 0) return '–';
            return OTDash.util.r0(num).toLocaleString('en-US');
        },

        // Rounds an Hrs/Baht figure to a whole number, half away from zero: a first decimal
        // of 5 or more goes up, anything less goes down. Math.round alone rounds -2.5 to -2
        // (it breaks ties toward +∞), which would understate the negative deltas on the
        // Changes tab — hence the sign/abs dance.
        r0(v) {
            const num = Number(v);
            if (isNaN(num)) return 0;
            return Math.sign(num) * Math.round(Math.abs(num));
        },

        pct(part, whole) {
            return whole > 0 ? Math.round(part / whole * 100) : null;
        },

        pctText(p) {
            return (p === null || p === undefined || isNaN(p)) ? '–' : p + '%';
        },

        // Same bands as pctColor, but as a class — the KPI cards need it that way because the
        // readable shade depends on whether the card behind the text is pale or navy, which
        // only the stylesheet knows. pctColor stays for the table, where the background is
        // always white.
        pctClass(p) {
            if (p === null || p === undefined || isNaN(p)) return 'is-none';
            if (p >= 90 && p <= 110) return 'is-ok';
            if ((p >= 75 && p < 90) || (p > 110 && p <= 125)) return 'is-warn';
            return 'is-bad';
        },

        // ── Helper functions ──────────────────────────────────────────────────
        pctColor(p) {
            if (p === null || p === undefined || isNaN(p)) return '#9aa6b8';
            if (p >= 90 && p <= 110) return '#1B7F4B'; // green (near budget target)
            if ((p >= 75 && p < 90) || (p > 110 && p <= 125)) return '#B9770D'; // orange
            return '#C0392B'; // red
        },

        // Single source of truth for every roll-up on the page (KPI strip + Grand Total).
        // Hrs/Baht are summed RAW and rounded only where they are printed — the same thing the
        // "OT yy" sheet does (its cells are #,##0 over full-precision values, and every Total is
        // a SUM of those raw values). Rounding per row first would drift: Aug'26 has enough .5s
        // (TL 186.5, QC 277.5, WH 74.7 …) to push the month to 6,880 against the workbook's
        // 6,879, and to make the four weekly totals stop adding up to the monthly one.
        // A printed column can therefore look one off its own total; that is Excel's behaviour
        // too, and matching the workbook wins. Man/Man-Plan-OT are whole numbers already, and
        // AvgMan is deliberately kept at 1 decimal, so neither is touched.
        computeTotals(rows) {
            const t = {
                planMan: 0, planOtMan: 0, planHrs: 0, planAmt: 0,
                actMan: 0, actHrs: 0, actAmt: 0, avgMan: 0
            };
            (rows || []).forEach(r => {
                t.planMan     += (r.planMan     || 0);
                t.planOtMan   += (r.planOtMan   || 0);
                t.planHrs     += (r.planHours   || 0);
                t.planAmt     += (r.planAmount  || 0);
                t.actMan      += (r.actualMan   || 0);
                t.actHrs      += (r.actualHours || 0);
                t.actAmt      += (r.actualAmount|| 0);
                t.avgMan      += (r.avgMan      || 0);
            });
            return t;
        },

        // Reads an inline-edit input as a non-negative number — never lets a blank,
        // negative, or malformed value slip through into a save payload. Snapped to 4
        // decimals so binary-float noise (0.1 + 0.2) can't reach the decimal(18,4) column.
        numVal(el) {
            const n = +el?.value;
            if (!el || isNaN(n) || n < 0) return 0;
            return Math.round(n * 10000) / 10000;
        },

        // Man / Man-Plan-OT are headcount — read as a non-negative whole number so the
        // payload binds to the int DTO fields (a fractional value would 400 the request).
        numValInt(el) {
            const n = Math.round(+el?.value);
            if (!el || isNaN(n) || n < 0) return 0;
            return n;
        },

        // True when an inline-edit input's current value differs from what it was loaded
        // with (data-orig, set at render time). Reuses numVal/numValInt so formatting noise
        // ("5" vs "5.0000") never counts as a change — only used to decide which department
        // rows belong in a save payload, so unedited departments are never resent.
        fieldChanged(el) {
            if (!el) return false;
            const isInt = el.matches('.hc-int');
            const cur  = isInt ? OTDash.util.numValInt(el) : OTDash.util.numVal(el);
            const orig = isInt ? OTDash.util.numValInt({ value: el.dataset.orig }) : OTDash.util.numVal({ value: el.dataset.orig });
            return cur !== orig;
        },

        anyFieldChanged(...els) {
            return els.some(el => OTDash.util.fieldChanged(el));
        },

        // Strips anything that isn't a digit or a single dot, then caps the fraction at
        // 4 digits. Only ever called on a value that already failed DEC_RE.
        scrubDecimal(value) {
            let v = value.replace(/[^\d.]/g, '');
            const dot = v.indexOf('.');
            if (dot !== -1) v = v.slice(0, dot + 1) + v.slice(dot + 1).replace(/\./g, '').slice(0, 4);
            return v;
        },

        // Inclusive day count; 0 when either date is missing or the range is inverted.
        dayCount(startStr, endStr) {
            if (!startStr || !endStr) return 0;
            const start = new Date(startStr), end = new Date(endStr);
            if (isNaN(start) || isNaN(end) || end < start) return 0;
            return Math.round((end - start) / 86400000) + 1;
        },

        // "2026-06-01T00:00:00" → "2026-06-01" (what <input type="date"> expects)
        dateInputValue(iso) {
            return iso ? String(iso).slice(0, 10) : '';
        },

        // Last calendar day of the currently-selected month (day 0 of the next month).
        monthLastDay() {
            return new Date(OTDash.state.year, OTDash.state.month, 0).getDate();
        },

        validateWeekConfig(rows) {
            for (const r of rows) {
                if (!r.StartDate && !r.EndDate) continue;
                if (!r.StartDate || !r.EndDate) return `Wk${r.WeekNo}: both a start and an end date are required`;
                if (OTDash.util.dayCount(r.StartDate, r.EndDate) === 0) return `Wk${r.WeekNo}: the end date must not be before the start date`;
            }

            const filled = rows.filter(r => r.StartDate && r.EndDate)
                               .sort((a, b) => a.StartDate.localeCompare(b.StartDate));
            for (let i = 1; i < filled.length; i++) {
                if (filled[i].StartDate <= filled[i - 1].EndDate) {
                    return `Wk${filled[i - 1].WeekNo} and Wk${filled[i].WeekNo} overlap`;
                }
            }
            return null;
        },

        /// The second line of a KPI card: the comparison its big number can't give on its
        /// own. `side` names the figure to print — 'plan' and 'actual' leave out the one the
        /// number above already shows, 'both' is for the percentage cards, where neither is
        /// a repeat. The % drops itself when there is no plan to divide by, since "· – of
        /// plan" reads as a figure rather than as its absence.
        kpiSubLine(actual, plan, p, side) {
            const pctPart = (p === null || p === undefined || isNaN(p)) ? '' : ` · ${p}% of plan`;

            if (side === 'plan')   return `/ Plan ${OTDash.util.n(plan)}${pctPart}`;
            if (side === 'actual') return `Actual ${OTDash.util.n(actual)}${pctPart}`;

            return `Actual ${OTDash.util.n(actual)} / Plan ${OTDash.util.n(plan)}${pctPart}`;
        },

        // The two Monthly Overview comment columns, captioned the way the workbook captions
        // them ("Comment Actual Jul", "Comment Jul vs Jun revised") — the same headers the
        // Excel import matches on, so a reader can line the two up column for column.
        commentActualLabel() {
            return `Comment Actual ${MONTH_SHORT[OTDash.state.month - 1]}`;
        },

        commentCompareLabel() {
            const m = OTDash.state.month;
            const prevM = m === 1 ? 12 : m - 1;
            return `Comment ${MONTH_SHORT[m - 1]} vs ${MONTH_SHORT[prevM - 1]} revised`;
        },

        // The covered range comes from the week dates Accounting configured; with none set
        // there is nothing honest to print, so the caption stays bare.
        actualLabel() {
            const cfgs = (OTDash.state.data?.weekConfigs || []).filter(c => c.startDate && c.endDate);
            if (cfgs.length === 0) return 'ACTUAL';

            const starts = cfgs.map(c => String(c.startDate).slice(0, 10)).sort();
            const ends   = cfgs.map(c => String(c.endDate).slice(0, 10)).sort();
            const fmt = iso => {
                const [yy, mm, dd] = iso.split('-');
                return `${+dd}/${mm}/${yy}`;
            };
            return `Actual (${+starts[0].slice(8)}-${fmt(ends[ends.length - 1])})`;
        },

        toast(icon, title) {
            Swal.fire({
                icon,
                title,
                toast: true,
                position: 'top-end',
                timer: 2000,
                showConfirmButton: false
            });
        },

        // Non-blocking toast for invalid keystrokes/paste — doesn't interrupt typing.
        toastError(text) {
            OTDash.util.toast('error', text);
        },
    },

    // ── render — everything that writes to the DOM. No fetch, no state changes. ──
    render: {

        uiShow(mode) {
            document.getElementById('loadingState').style.display = (mode === 'loading') ? 'block' : 'none';
            document.getElementById('emptyState').style.display = (mode === 'empty') ? 'block' : 'none';
            document.getElementById('tableWrap').style.display = (mode === 'table') ? 'block' : 'none';

            // load() renders the table while tableWrap is still display:none, so the comment
            // boxes could not be measured then (a hidden element has no height). This is the
            // first moment they are on screen — size them here.
            if (mode === 'table') OTDash.render.autoSizeAllComments();
        },

        // ── Render Top Indicators & Buttons ───────────────────────────────────
        summary(data) {
            // Same rounded roll-up the Grand Total row uses — the server's raw totals are
            // deliberately ignored here so the KPI strip and the table can't disagree.
            const t = OTDash.util.computeTotals(data.rows);
            const hp = OTDash.util.pct(t.actHrs, t.planHrs);
            const bp = OTDash.util.pct(t.actAmt, t.planAmt);
            const ctx = {
                planMan: t.planMan, actMan: t.actMan,
                planHrs: t.planHrs, actHrs: t.actHrs,
                planAmt: t.planAmt, actAmt: t.actAmt,
                hp, bp
            };

            OTDash.state.kpiCols.forEach((key, i) => {
                const slot = i + 1;
                const def = OTDash.kpiDefs[key];
                const labelEl = document.getElementById(`kpiLabel${slot}`);
                const mainEl = document.getElementById(`kpiMain${slot}`);
                const subEl = document.getElementById(`kpiSub${slot}`);

                labelEl.textContent = def.label;

                const val = def.value(ctx);
                mainEl.textContent = def.isPct ? OTDash.util.pctText(val) : OTDash.util.n(val);

                const sub = def.sub(ctx);
                subEl.textContent = sub.text;

                // Colours live in the stylesheet: the card keeps the shade of the slot it sits
                // in (k1–k4), and only the status class changes here. Setting hexes inline was
                // what let the "% per Plan" card repaint itself out of the blue theme.
                mainEl.className = `ot-k-main ${def.mainColored ? OTDash.util.pctClass(val) : ''}`.trim();
                subEl.className  = `ot-k-sub ${sub.cls || ''}`.trim();

                OTDash.render.kpiSelect(slot);
            });
        },

        kpiSelect(slot) {
            const cols = OTDash.state.kpiCols;
            const current = cols[slot - 1];
            const usedElsewhere = new Set(cols.filter((_, idx) => idx !== slot - 1));
            const sel = document.getElementById(`kpiSelect${slot}`);
            sel.innerHTML = Object.keys(OTDash.kpiDefs)
                .filter(k => k === current || !usedElsewhere.has(k))
                .map(k => `<option value="${k}"${k === current ? ' selected' : ''}>${OTDash.kpiDefs[k].label}</option>`)
                .join('');
        },

        /// Puts the two Period <select>s back on the period state is holding. Only needed
        /// when a period change is refused (an edit is in progress): the control has already
        /// moved by then, and leaving it on a month the table is not showing is the exact
        /// mismatch syncPeriodFromSelects exists to prevent.
        periodSelects() {
            const fMonth = document.getElementById('fMonth');
            const fYear  = document.getElementById('fYear');
            if (fMonth) fMonth.value = OTDash.state.month;
            if (fYear)  fYear.value  = OTDash.state.year;
        },

        headerControls(data) {
            // Status Freeze toggle
            const frozen = data.isFrozen;

            // Built from state, not from the <select>s — state is what the fetch was keyed
            // on, so a stamp that disagrees with the Period control is the mismatch showing
            // rather than hiding.
            const stamp = document.getElementById('periodStamp');
            if (stamp) {
                const scope = OTDash.state.tab === 'weekly' ? `Wk${OTDash.state.week}` : 'Monthly';
                stamp.textContent = `${MONTH_NAMES[OTDash.state.month - 1]} ${OTDash.state.year} · ${scope} · ${frozen ? 'Period closed' : 'Entering Actual'}`;
            }
            const statusColor = frozen ? '#8a6d15' : '#1B7F4B';
            const statusBg = frozen ? '#fbf3dc' : '#e7f6ec';
            const statusBorder = frozen ? '#cdb36b' : '#bcdcc7';

            const btn = document.getElementById('btnFreezeToggle');
            if (btn) {
                btn.textContent = frozen ? '🔒 Frozen — Click to UnFreeze' : '🔓 Open — Click to Freeze';
                btn.style.color = statusColor;
                btn.style.background = statusBg;
                btn.style.borderColor = statusBorder;
            }

            // Week dates are part of the frozen snapshot — unfreeze before changing them.
            const btnWeeks = document.getElementById('btnSetWeeks');
            if (btnWeeks) {
                btnWeeks.disabled = frozen;
                btnWeeks.title = frozen ? 'UnFreeze the month to change the week dates' : '';
            }

            // Import writes Plan + Actual for the whole period, so it is gated by the same
            // freeze that blocks manual editing.
            const btnImport = document.getElementById('btnImport');
            if (btnImport) {
                btnImport.disabled = frozen;
                btnImport.title = frozen ? 'UnFreeze the month before importing' : '';
            }

            // Edit Hint & Edit Action Buttons (For weekly tab only)
            const isWeekly = OTDash.state.tab === 'weekly';
            if (isWeekly) {
                const hintEl = document.getElementById('editHint');
                if (hintEl) {
                    hintEl.textContent = frozen ? 'Table is locked — UnFreeze to edit' : 'Enter numbers directly · totals roll up automatically';
                    hintEl.style.color = frozen ? '#b9770d' : '#1B7F4B';
                }

                // Edit Plan / Edit Actual are mutually exclusive — hide every
                // "Edit X" trigger while frozen, or while one of them is already active
                // (that one shows its Save/Cancel pair instead — see toggle/cancel fns).
                const showTrigger = (frozen || OTDash.actions.anyEditModeActive()) ? 'none' : 'inline-block';

                ['btnEditPlan', 'btnEditActual'].forEach(id => {
                    const el = document.getElementById(id);
                    if (el) el.style.display = showTrigger;
                });
            }
        },

        // ── Render Dynamic Table ──────────────────────────────────────────────
        table(data) {
            const thead = document.getElementById('otThead');
            const tbody = document.getElementById('otTbody');
            thead.innerHTML = '';
            tbody.innerHTML = '';

            const tab = OTDash.state.tab;
            const frozen = data.isFrozen;

            // The table needs an explicit minimum or the browser squeezes the figure columns
            // to make the comment columns fit. Overview 1730 = 11 figure columns at their
            // 90px minimum + the Department column + two 340px comment columns; weekly 1220
            // is the same sum with one narrow (230px) comment column and no Avg Man.
            document.getElementById('otTable').style.minWidth = (tab === 'weekly') ? '1220px' : '1730px';

            // 1. Group rows by Department Section (fixed dept list, same as OTPlan)
            const groups = {};
            DEPT_GROUPS.forEach(g => { groups[g.key] = []; });
            groups['other'] = [];

            data.rows.forEach(r => {
                const key = DEPT_CODE_TO_GROUP[r.deptCode] || 'other';
                groups[key].push(r);
            });

            // 2. Generate Tab Header — 2-row: a merged group header (PLAN/Changes/ACTUAL)
            // over each set of columns, then the individual column names below it. Both
            // layouts reproduce the workbook's column blocks 1:1 (monthly JJ:JW, weekly HV:ID),
            // with Comment — which the sheet has no equivalent for — appended at the far right.
            if (tab === 'overview') {
                thead.innerHTML = `
                    <tr>
                        <th class="th-base" rowspan="2">Department</th>
                        <th class="th-group" colspan="4" style="background:#1A3FA0;">PLAN</th>
                        <th class="th-group" colspan="6" style="background:#2563C8;">${OTDash.util.esc(OTDash.util.actualLabel())}</th>
                        <th class="th-group" style="background:#3d4a5e; min-width:340px;">${OTDash.util.esc(OTDash.util.commentActualLabel())}</th>
                        <th class="th-group" style="background:#3d4a5e; min-width:340px;">${OTDash.util.esc(OTDash.util.commentCompareLabel())}</th>
                    </tr>
                    <tr>
                        <th class="th-sub">Man</th>
                        <th class="th-sub">Man Plan OT</th>
                        <th class="th-sub">Hrs</th>
                        <th class="th-sub">Baht</th>
                        <th class="th-sub">Avg Man</th>
                        <th class="th-sub">Man</th>
                        <th class="th-sub">Hrs</th>
                        <th class="th-sub">% per plan</th>
                        <th class="th-sub">Baht</th>
                        <th class="th-sub">% per plan</th>
                        <th class="th-sub" style="min-width:340px;">&nbsp;</th>
                        <th class="th-sub" style="min-width:340px;">&nbsp;</th>
                    </tr>
                `;
            } else if (tab === 'weekly') {
                thead.innerHTML = `
                    <tr>
                        <th class="th-base" rowspan="2">Department</th>
                        <th class="th-group" colspan="4" style="background:#1A3FA0;">PLAN</th>
                        <th class="th-group" colspan="5" style="background:#0d2340;">ACTUAL</th>
                        <th class="th-group" style="background:#3d4a5e; min-width:230px;">Comment</th>
                    </tr>
                    <tr>
                        <th class="th-sub">Man</th>
                        <th class="th-sub">Man Plan OT</th>
                        <th class="th-sub">Hrs</th>
                        <th class="th-sub">Baht</th>
                        <th class="th-sub">Man</th>
                        <th class="th-sub">Hrs</th>
                        <th class="th-sub">% per plan</th>
                        <th class="th-sub">Baht</th>
                        <th class="th-sub">% per plan</th>
                        <th class="th-sub" style="min-width:230px;">&nbsp;</th>
                    </tr>
                `;
            }

            // 3. Render Groups & Rows
            let tbodyHtml = '';
            const orderedGroups = [...DEPT_GROUPS, { key: 'other', name: 'Other', depts: [] }];

            orderedGroups.forEach(grpInfo => {
                const grpKey = grpInfo.key;
                const grpName = grpInfo.name;
                const gRows = groups[grpKey] || [];
                if (grpKey === 'other' && gRows.length === 0) return;

                const deptNameByCode = {};
                grpInfo.depts.forEach(d => { deptNameByCode[d.code] = d.name; });
                const displayName = r => deptNameByCode[r.deptCode] || r.deptName;

                const collapsed = !!OTDash.state.collapsed[grpKey];
                const deptCount = grpKey === 'other' ? gRows.length : grpInfo.depts.length;

                // Group header row (matches OTPlan otp-tr-group style)
                // overview = 10 data columns + 2 trailing Comment columns, weekly = 9 + 1
                const spanCol = (tab === 'weekly') ? 11 : 13;
                tbodyHtml += `
                    <tr class="tr-group ${collapsed ? 'collapsed' : ''}" data-group="${grpKey}" onclick="otToggleGroup('${grpKey}')">
                        <td class="td-name"><span class="grp-arrow">▾</span>${grpName}<span class="grp-count">(${deptCount} depts)</span></td>
                        <td colspan="${spanCol - 1}"></td>
                    </tr>
                `;

                let rowsToRender = [];
                if (grpKey !== 'other') {
                    grpInfo.depts.forEach(d => {
                        const found = gRows.find(x => x.deptCode === d.code);
                        if (found) {
                            rowsToRender.push(found);
                        } else {
                            rowsToRender.push({
                                deptCode: d.code,
                                deptName: d.name,
                                planMan: 0, planOtMan: 0, planHours: 0, planAmount: 0,
                                actualMan: 0, actualHours: 0, actualAmount: 0, avgMan: 0,
                                actualHrsPct: null, actualBahtPct: null,
                                remark: null, weekRemark: null,
                                isFrozen: false, otWeekId: null, otMonthId: null
                            });
                        }
                    });
                } else {
                    rowsToRender = gRows;
                }

                // Subtotals: the same raw-sum-then-round roll-up the Grand Total uses, over
                // the rows this group is about to print. Summing here rather than inside the
                // row loop keeps one implementation of the rule — see util.computeTotals for
                // why rounding per row first would drift away from the workbook.
                const sub = OTDash.util.computeTotals(rowsToRender);

                rowsToRender.forEach(r => {
                    // Row output — always rendered into the DOM (never skipped) so that
                    // collapsing a group is a pure CSS show/hide (see render.groupVisibility)
                    // instead of a full re-render that would wipe out in-progress edits.
                    const rowDisplay = collapsed ? 'display:none;' : '';
                    if (tab === 'overview') {
                        const hp = r.actualHrsPct;
                        const bp = r.actualBahtPct;

                        // Comment Actual — every department gets a box; the month row is
                        // auto-created server-side on first comment if it doesn't exist yet.
                        // HR and Accounting both write these, and a frozen month stays
                        // commentable on purpose: freezing locks the figures, not the
                        // explanation of them. maxlength matches ot_month_remark's nvarchar(255).
                        // A <textarea> rather than an <input>: these hold whole sentences and
                        // wrap instead of scrolling sideways. rows="1" is only the floor —
                        // autoSizeComment grows each box to its own text, so a department
                        // with nothing to say costs one line instead of two. The text is
                        // element content here, not a value= attribute.
                        const remark = r.remark || '';
                        const cmtCell = `<textarea class="cmt-in" rows="1" data-dept="${r.deptCode}" data-field="actual" data-orig="${OTDash.util.esc(remark)}" placeholder="Add comment…" maxlength="255">${OTDash.util.esc(remark)}</textarea>`;

                        // Second comment column — same box, same autosave, stored in
                        // ot_month_remark_compare instead (data-field routes it server-side).
                        const remarkCmp = r.remarkCompare || '';
                        const cmpCell = `<textarea class="cmt-in" rows="1" data-dept="${r.deptCode}" data-field="compare" data-orig="${OTDash.util.esc(remarkCmp)}" placeholder="Add comment…" maxlength="255">${OTDash.util.esc(remarkCmp)}</textarea>`;

                        // Either comment tints the whole row (see .has-cmt), so an explained
                        // department is visible while scanning. saveComment() keeps this in
                        // step as boxes are typed into — it doesn't redraw the table.
                        const hasCmt = (remark || remarkCmp) ? ' has-cmt' : '';

                        tbodyHtml += `
                            <tr class="${hasCmt.trim()}" data-dept="${r.deptCode}" data-group="${grpKey}" style="${rowDisplay}">
                                <td class="td-name">${OTDash.util.esc(displayName(r))} ${r.isFrozen ? '<span class="frozen-badge"><i class="bi bi-lock-fill"></i> Frozen</span>' : ''}</td>
                                <td class="td-cell">${OTDash.util.n(r.planMan)}</td>
                                <td class="td-cell">${OTDash.util.n(r.planOtMan)}</td>
                                <td class="td-cell">${OTDash.util.n(r.planHours)}</td>
                                <td class="td-cell">${OTDash.util.n(r.planAmount)}</td>
                                <td class="td-cell">${OTDash.util.n(r.avgMan)}</td>
                                <td class="td-cell">${OTDash.util.n(r.actualMan)}</td>
                                <td class="td-cell">${OTDash.util.n(r.actualHours)}</td>
                                <td class="td-cell" style="color:${OTDash.util.pctColor(hp)}; font-weight:700;">${hp === null || hp === undefined ? '–' : hp + '%'}</td>
                                <td class="td-cell">${OTDash.util.n(r.actualAmount)}</td>
                                <td class="td-cell" style="color:${OTDash.util.pctColor(bp)}; font-weight:700;">${bp === null || bp === undefined ? '–' : bp + '%'}</td>
                                <td class="td-cell td-comment td-comment-lg">${cmtCell}</td>
                                <td class="td-cell td-comment td-comment-lg">${cmpCell}</td>
                            </tr>
                        `;
                    } else if (tab === 'weekly') {
                        const hp = r.actualHrsPct;
                        const bp = r.actualBahtPct;
                        const rowEditable = !frozen && !r.isFrozen;
                        const deptLabel = OTDash.util.esc(displayName(r));

                        const editingActual = OTDash.state.isEditActual && rowEditable && r.otWeekId;
                        const manCell = editingActual
                            ? `<input type="text" inputmode="numeric" class="hc-in hc-int inp-act-man" data-id="${r.otWeekId}" data-orig="${r.actualMan || 0}" value="${r.actualMan || 0}">`
                            : OTDash.util.n(r.actualMan);
                        const hrsCell = editingActual
                            ? `<input type="text" inputmode="decimal" class="hc-in inp-act-hrs" data-id="${r.otWeekId}" data-orig="${r.actualHours || 0}" value="${r.actualHours || 0}">`
                            : OTDash.util.n(r.actualHours);
                        const bahtCell = editingActual
                            ? `<input type="text" inputmode="decimal" class="hc-in inp-act-baht" data-id="${r.otWeekId}" data-orig="${r.actualAmount || 0}" value="${r.actualAmount || 0}">`
                            : OTDash.util.n(r.actualAmount);

                        // Plan — inline-editable (auto-creates the week on save if missing)
                        const editingPlan = OTDash.state.isEditPlan && rowEditable;
                        const planManCell = editingPlan
                            ? `<input type="text" inputmode="numeric" class="hc-in hc-int inp-plan-man" data-dept="${r.deptCode}" data-orig="${r.planMan || 0}" value="${r.planMan || 0}">`
                            : OTDash.util.n(r.planMan);
                        const planOtManCell = editingPlan
                            ? `<input type="text" inputmode="numeric" class="hc-in hc-int inp-plan-otman" data-dept="${r.deptCode}" data-orig="${r.planOtMan || 0}" value="${r.planOtMan || 0}">`
                            : OTDash.util.n(r.planOtMan);
                        const planHrsCell = editingPlan
                            ? `<input type="text" inputmode="decimal" class="hc-in inp-plan-hrs" data-dept="${r.deptCode}" data-orig="${r.planHours || 0}" value="${r.planHours || 0}">`
                            : OTDash.util.n(r.planHours);
                        const planBahtCell = editingPlan
                            ? `<input type="text" inputmode="decimal" class="hc-in inp-plan-baht" data-dept="${r.deptCode}" data-orig="${r.planAmount || 0}" value="${r.planAmount || 0}">`
                            : OTDash.util.n(r.planAmount);

                        // Comment — per (year, month, week, dept); the week row is
                        // auto-created server-side on first comment if it doesn't exist yet.
                        const weekRemark = r.weekRemark || '';
                        // maxlength matches ot_week_remark's nvarchar(255).
                        const wCmtCell = rowEditable
                            ? `<input type="text" class="cmt-in" data-dept="${r.deptCode}" data-orig="${OTDash.util.esc(weekRemark)}" value="${OTDash.util.esc(weekRemark)}" placeholder="Add comment…" maxlength="255">`
                            : (weekRemark ? OTDash.util.esc(weekRemark) : '<span style="color:#c3cbd6">–</span>');

                        tbodyHtml += `
                            <tr data-dept="${r.deptCode}" data-group="${grpKey}" style="${rowDisplay}">
                                <td class="td-name">${deptLabel} ${r.isFrozen ? '<span class="frozen-badge"><i class="bi bi-lock-fill"></i> Frozen</span>' : ''}</td>
                                <td class="td-cell" style="${editingPlan ? 'padding: 3px 6px;' : ''}">${planManCell}</td>
                                <td class="td-cell" style="${editingPlan ? 'padding: 3px 6px;' : ''}">${planOtManCell}</td>
                                <td class="td-cell" style="${editingPlan ? 'padding: 3px 6px;' : ''}">${planHrsCell}</td>
                                <td class="td-cell" style="${editingPlan ? 'padding: 3px 6px;' : ''}">${planBahtCell}</td>
                                <td class="td-cell" style="${editingActual ? 'padding: 3px 6px;' : ''}">${manCell}</td>
                                <td class="td-cell" style="${editingActual ? 'padding: 3px 6px;' : ''}">${hrsCell}</td>
                                <td class="td-cell" style="color:${OTDash.util.pctColor(hp)}; font-weight:700;">${hp === null || hp === undefined ? '–' : hp + '%'}</td>
                                <td class="td-cell" style="${editingActual ? 'padding: 3px 6px;' : ''}">${bahtCell}</td>
                                <td class="td-cell" style="color:${OTDash.util.pctColor(bp)}; font-weight:700;">${bp === null || bp === undefined ? '–' : bp + '%'}</td>
                                <td class="td-cell td-comment">${wCmtCell}</td>
                            </tr>
                        `;
                    }
                });

                // Group subtotal row — captioned exactly as the workbook captions it
                // ("Total Office-Admin" etc.), so a reader can line the two up row for row.
                const subTotalName = grpInfo.totalName || 'Total';
                // No plan to divide by prints "–", exactly as the department rows above do —
                // a subtotal reading 0% used to claim the group had spent none of a budget
                // that was never set.
                const subHp = OTDash.util.pct(sub.actHrs, sub.planHrs);
                const subBp = OTDash.util.pct(sub.actAmt, sub.planAmt);

                if (tab === 'overview') {
                    tbodyHtml += `
                        <tr class="tr-subtotal">
                            <td class="td-name">${OTDash.util.esc(subTotalName)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.planMan)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.planOtMan)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.planHrs)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.planAmt)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.avgMan)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.actMan)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.actHrs)}</td>
                            <td class="td-cell" style="color:${OTDash.util.pctColor(subHp)};">${OTDash.util.pctText(subHp)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.actAmt)}</td>
                            <td class="td-cell" style="color:${OTDash.util.pctColor(subBp)};">${OTDash.util.pctText(subBp)}</td>
                            <td class="td-cell td-comment td-comment-lg"></td>
                            <td class="td-cell td-comment td-comment-lg"></td>
                        </tr>
                    `;
                } else if (tab === 'weekly') {
                    tbodyHtml += `
                        <tr class="tr-subtotal">
                            <td class="td-name">${OTDash.util.esc(subTotalName)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.planMan)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.planOtMan)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.planHrs)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.planAmt)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.actMan)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.actHrs)}</td>
                            <td class="td-cell" style="color:${OTDash.util.pctColor(subHp)};">${OTDash.util.pctText(subHp)}</td>
                            <td class="td-cell">${OTDash.util.n(sub.actAmt)}</td>
                            <td class="td-cell" style="color:${OTDash.util.pctColor(subBp)};">${OTDash.util.pctText(subBp)}</td>
                            <td class="td-cell td-comment"></td>
                        </tr>
                    `;
                }
            });

            // 4. Grand Total Row — rolled up from the same rounded per-row figures the
            // subtotals use, so Grand Total is exactly the sum of the subtotals above it.
            // The server's raw totals (data.totalXxx) are intentionally not used here.
            const gt = OTDash.util.computeTotals(data.rows);
            const ghp = OTDash.util.pctText(OTDash.util.pct(gt.actHrs, gt.planHrs));
            const gbp = OTDash.util.pctText(OTDash.util.pct(gt.actAmt, gt.planAmt));

            if (tab === 'overview') {
                tbodyHtml += `
                    <tr class="tr-grand">
                        <td class="td-name">Total</td>
                        <td class="td-cell">${OTDash.util.n(gt.planMan)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.planOtMan)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.planHrs)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.planAmt)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.avgMan)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.actMan)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.actHrs)}</td>
                        <td class="td-cell">${ghp}</td>
                        <td class="td-cell">${OTDash.util.n(gt.actAmt)}</td>
                        <td class="td-cell">${gbp}</td>
                        <td class="td-cell td-comment td-comment-lg"></td>
                        <td class="td-cell td-comment td-comment-lg"></td>
                    </tr>
                `;
            } else if (tab === 'weekly') {
                tbodyHtml += `
                    <tr class="tr-grand">
                        <td class="td-name">Total</td>
                        <td class="td-cell">${OTDash.util.n(gt.planMan)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.planOtMan)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.planHrs)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.planAmt)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.actMan)}</td>
                        <td class="td-cell">${OTDash.util.n(gt.actHrs)}</td>
                        <td class="td-cell">${ghp}</td>
                        <td class="td-cell">${OTDash.util.n(gt.actAmt)}</td>
                        <td class="td-cell">${gbp}</td>
                        <td class="td-cell td-comment"></td>
                    </tr>
                `;
            }

            tbody.innerHTML = tbodyHtml;

            // A comment already in the portal has to open at its own height. This covers the
            // re-renders that happen with the table already on screen (tab switches, leaving
            // an edit mode); the first render of all is done while tableWrap is still hidden,
            // and uiShow('table') sizes those.
            OTDash.render.autoSizeAllComments();
        },

        // ── Week Date Config (Accounting-owned, month-level) ──────────────────
        // The strip is visible on every tab and to every role; only Accounting gets the
        // "Set Weeks" button next to it.
        weekStrip(cfgs) {
            const strip = document.getElementById('weekStrip');
            if (!strip) return;

            if (!cfgs.some(c => c.label)) {
                strip.innerHTML = `<span class="wk-chip wk-chip-empty">Weeks not configured</span>`;
                return;
            }

            strip.innerHTML = cfgs.map(c => c.label
                ? `<span class="wk-chip"><span class="wk-chip-no">Wk${c.weekNo}</span>${OTDash.util.esc(c.label)} · ${c.days}d</span>`
                : `<span class="wk-chip wk-chip-empty"><span class="wk-chip-no">Wk${c.weekNo}</span>—</span>`
            ).join('');
        },

        weekPills() {
            document.querySelectorAll('.ot-pill').forEach(btn => {
                btn.classList.toggle('active', btn.id === 'btnWk' + OTDash.state.week);
            });
        },

        // ── Group Collapse ────────────────────────────────────────────────────
        // Pure show/hide of already-rendered rows — never re-renders the table, so
        // in-progress edits (Plan / Actual) never get wiped out by collapsing
        // or expanding a department group.
        groupVisibility(key) {
            const collapsed = !!OTDash.state.collapsed[key];
            const tbody = document.getElementById('otTbody');
            const headerRow = tbody.querySelector(`tr.tr-group[data-group="${key}"]`);
            if (headerRow) headerRow.classList.toggle('collapsed', collapsed);
            tbody.querySelectorAll(`tr[data-group="${key}"]:not(.tr-group)`).forEach(tr => {
                tr.style.display = collapsed ? 'none' : '';
            });

            // A hidden box measures as zero height, so any comment box in a group that was
            // collapsed when the table rendered was sized to nothing. Size them now that the
            // group is on screen — this is the first moment the measurement is meaningful.
            if (!collapsed) {
                tbody.querySelectorAll(`tr[data-group="${key}"] textarea.cmt-in`)
                     .forEach(OTDash.render.autoSizeComment);
            }
        },

        /// Grows (or shrinks) a comment box to fit its text, so the row is exactly as tall as
        /// the comment needs and no taller. Height is cleared first because scrollHeight can
        /// only report the content's full height while the element isn't already stretched to
        /// it — without the reset a box that lost a line would keep the taller height forever.
        /// The +2 covers the 1px top and bottom border, which box-sizing includes in height
        /// but scrollHeight leaves out; skipping it costs a permanent 2px of scroll.
        ///
        /// A hidden box measures as zero, and writing that back would flatten it to an
        /// unreadable sliver — so leave it at the height rows="1" gives it and let whoever
        /// reveals it (render.uiShow, render.groupVisibility) measure again for real.
        autoSizeComment(el) {
            el.style.height = 'auto';

            const contentHeight = el.scrollHeight;
            if (contentHeight === 0) return;

            el.style.height = (contentHeight + 2) + 'px';
        },

        autoSizeAllComments() {
            document.querySelectorAll('#otTbody textarea.cmt-in').forEach(OTDash.render.autoSizeComment);
        },

        /// "123 / 255" for the box being typed into. The chip is built on focus and dropped
        /// on blur — one node at a time, so a redrawn table can't leave stale chips behind
        /// and the idle boxes cost nothing.
        showCommentCount(el) {
            const td = el.closest('td');
            if (!td || td.querySelector('.cmt-count')) return;

            const chip = document.createElement('span');
            chip.className = 'cmt-count' + (el.tagName === 'INPUT' ? ' inline' : '');
            td.appendChild(chip);

            OTDash.render.updateCommentCount(el);
            if (el.tagName === 'TEXTAREA') OTDash.render.autoSizeComment(el);
        },

        /// The limit is read off the element, so the box stays the one place it is stated
        /// (maxlength="255", matching ot_month_remark / ot_week_remark's nvarchar(255)).
        updateCommentCount(el) {
            const chip = el.closest('td')?.querySelector('.cmt-count');
            if (!chip) return;

            const max = Number(el.getAttribute('maxlength')) || 255;
            const len = el.value.length;

            chip.textContent = `${len} / ${max}`;
            chip.classList.toggle('warn', len >= max - 25 && len < max);
            chip.classList.toggle('full', len >= max);
        },

        hideCommentCount(el) {
            el.closest('td')?.querySelector('.cmt-count')?.remove();
            if (el.tagName === 'TEXTAREA') OTDash.render.autoSizeComment(el);
        },

        /// Re-tints the Monthly Overview row a comment box belongs to. saveComment() writes
        /// straight to the cached row and deliberately does not redraw the table — redrawing
        /// would tear the focus out of the box being typed in — so the .has-cmt class has to
        /// be kept in step here or the row would only change colour on the next reload.
        /// Both boxes of the row are read: clearing one while the other still carries text
        /// leaves the row highlighted.
        syncCommentHighlight(el) {
            const tr = el.closest('tr');
            if (!tr) return;

            const anyComment = Array.from(tr.querySelectorAll('.cmt-in'))
                .some(box => box.value.trim() !== '');
            tr.classList.toggle('has-cmt', anyComment);
        },

        // ── Edit-trigger visibility (Actual / Plan share one rule) ────────────
        restoreEditTriggers() {
            const frozen = OTDash.state.data?.isFrozen;
            const display = frozen ? 'none' : 'inline-block';
            ['btnEditPlan', 'btnEditActual'].forEach(id => {
                const el = document.getElementById(id);
                if (el) el.style.display = display;
            });
        },

        hideEditTriggers() {
            ['btnEditPlan', 'btnEditActual'].forEach(id => {
                const el = document.getElementById(id);
                if (el) el.style.display = 'none';
            });
        },
    },

    // ── actions — what a click does: state changes, fetches, save/cancel flows. ──
    actions: {

        // ── API Fetch ─────────────────────────────────────────────────────────
        async load() {
            OTDash.render.uiShow('loading');
            try {
                const resp = await fetch(`/api/ot/table?year=${OTDash.state.year}&month=${OTDash.state.month}&week=${OTDash.state.week}`);
                if (!resp.ok) throw new Error('API request failed');

                const data = await resp.json();
                OTDash.state.data = data;

                // Update Week Pill Date Labels — an unconfigured week keeps its bare "Wk n"
                (data.weekConfigs || []).forEach(cfg => {
                    const pillBtn = document.getElementById(`btnWk${cfg.weekNo}`);
                    if (pillBtn) {
                        pillBtn.textContent = cfg.label ? `Wk${cfg.weekNo} · ${cfg.label}` : `Wk${cfg.weekNo}`;
                    }
                });

                OTDash.render.weekStrip(data.weekConfigs || []);
                OTDash.render.summary(data);
                OTDash.render.headerControls(data);
                OTDash.render.table(data);

                OTDash.render.uiShow('table');
            } catch (err) {
                console.error('Error loading dashboard data:', err);
                OTDash.render.uiShow('empty');
            }
        },

        // ── Period Selectors ──────────────────────────────────────────────────
        /// The two <select>s are the single source of truth for the period, not the
        /// Razor-stamped state defaults. Both agree on the first load, but a browser that
        /// restores form state — Back out of this page and in again, or a plain reload —
        /// puts the month the user last picked back into the <select> while state is rebuilt
        /// at today's month. Reading them here keeps the header and the figures on the same
        /// period; without it the strip and the table quietly showed a different month than
        /// the one on screen.
        syncPeriodFromSelects() {
            const month = +document.getElementById('fMonth').value;
            const year  = +document.getElementById('fYear').value;
            if (Number.isFinite(month) && month >= 1 && month <= 12) OTDash.state.month = month;
            if (Number.isFinite(year)  && year  > 0)                 OTDash.state.year  = year;
        },

        /// A period change reloads the whole table, so an unsaved edit has to be dealt with
        /// first. The <select> has already moved by the time this fires, so a refused change
        /// has to put it back on the period the figures on screen actually belong to.
        onPeriodChange() {
            if (!OTDash.actions.guardUnsavedEdits('Change period?')) {
                OTDash.render.periodSelects();
                return;
            }
            OTDash.actions.syncPeriodFromSelects();
            OTDash.actions.load();
        },

        // ── Tabs Switching ────────────────────────────────────────────────────
        switchTab(tabName) {
            if (!OTDash.actions.guardUnsavedEdits('Switch tab?')) return;

            OTDash.state.tab = tabName;
            document.querySelectorAll('.ot-tab').forEach(btn => {
                btn.classList.toggle('active', btn.id === 'tab' + tabName.charAt(0).toUpperCase() + tabName.slice(1));
            });

            if (tabName === 'weekly') {
                document.getElementById('weeklyPills').style.display = 'flex';
                // Reset to week 1 when opening weekly tab
                OTDash.state.week = 1;
                OTDash.render.weekPills();
            } else {
                document.getElementById('weeklyPills').style.display = 'none';
                OTDash.state.week = 0;
            }

            OTDash.actions.load();
        },

        switchWeek(wkNum) {
            if (!OTDash.actions.guardUnsavedEdits('Switch week?')) return;

            OTDash.state.week = wkNum;
            OTDash.render.weekPills();
            OTDash.actions.load();
        },

        toggleGroup(key) {
            OTDash.state.collapsed[key] = !OTDash.state.collapsed[key];
            OTDash.render.groupVisibility(key);
        },

        toggleAllGroups() {
            const anyExpanded = DEPT_GROUPS.some(g => !OTDash.state.collapsed[g.key]);
            DEPT_GROUPS.forEach(g => { OTDash.state.collapsed[g.key] = anyExpanded; });
            DEPT_GROUPS.forEach(g => OTDash.render.groupVisibility(g.key));

            const icon = document.getElementById('btnToggleAllIcon');
            const text = document.getElementById('btnToggleAllText');
            if (icon && text) {
                if (anyExpanded) {
                    icon.className = 'bi bi-arrows-expand';
                    text.textContent = 'Expand All';
                } else {
                    icon.className = 'bi bi-arrows-collapse';
                    text.textContent = 'Collapse All';
                }
            }
        },

        // ── KPI Card column picker ────────────────────────────────────────────
        loadKpiCols() {
            try {
                const raw = localStorage.getItem(KPI_STORAGE_KEY);
                if (raw) {
                    const arr = JSON.parse(raw);
                    if (Array.isArray(arr) && arr.length === 4 &&
                        arr.every(k => OTDash.kpiDefs[k]) &&
                        new Set(arr).size === 4) {
                        return arr;
                    }
                }
            } catch (err) { /* ignore corrupt/blocked storage, fall back to default */ }
            return KPI_DEFAULT_COLS.slice();
        },

        onKpiColChange(slot, newKey) {
            OTDash.state.kpiCols[slot - 1] = newKey;
            try {
                localStorage.setItem(KPI_STORAGE_KEY, JSON.stringify(OTDash.state.kpiCols));
            } catch (err) { /* storage unavailable — selection just won't persist */ }
            if (OTDash.state.data) OTDash.render.summary(OTDash.state.data);
        },

        async openWeekConfig() {
            const cfgs  = OTDash.state.data?.weekConfigs || [];
            const year  = OTDash.state.year;
            const month = OTDash.state.month;
            const pad   = n => String(n).padStart(2, '0');
            const min   = `${year}-${pad(month)}-01`;
            const max   = `${year}-${pad(month)}-${pad(OTDash.util.monthLastDay())}`;

            const rowsHtml = [1, 2, 3, 4].map(no => {
                const c = cfgs.find(x => x.weekNo === no);
                return `
                    <label>Wk${no}</label>
                    <input type="date" id="wkcStart${no}" min="${min}" max="${max}" value="${OTDash.util.dateInputValue(c?.startDate)}">
                    <span class="wkc-arrow">→</span>
                    <input type="date" id="wkcEnd${no}" min="${min}" max="${max}" value="${OTDash.util.dateInputValue(c?.endDate)}">
                    <span class="wkc-days" id="wkcDays${no}">—</span>
                `;
            }).join('');

            const result = await Swal.fire({
                title: `Week dates — ${MONTH_NAMES[month - 1]} ${year}`,
                width: 620,
                html: `
                    <div class="wkc-hint">Set the date range of each week. Ranges must stay inside the month and must not overlap. Leave a week blank to clear it.</div>
                    <div class="wkc-grid">${rowsHtml}</div>
                    <div class="wkc-total" id="wkcTotal"></div>
                `,
                showCancelButton: true,
                confirmButtonColor: '#1A3FA0',
                confirmButtonText: 'Save',
                cancelButtonText: 'Cancel',
                didOpen: () => {
                    const refresh = () => OTDash.actions.refreshWeekConfigDays();
                    [1, 2, 3, 4].forEach(no => {
                        document.getElementById(`wkcStart${no}`).addEventListener('change', refresh);
                        document.getElementById(`wkcEnd${no}`).addEventListener('change', refresh);
                    });
                    refresh();
                },
                preConfirm: () => {
                    const rows = [1, 2, 3, 4].map(no => ({
                        Year: year,
                        Month: month,
                        WeekNo: no,
                        StartDate: document.getElementById(`wkcStart${no}`).value || null,
                        EndDate: document.getElementById(`wkcEnd${no}`).value || null
                    }));

                    // Mirror the server-side rules so the user is corrected before the round-trip.
                    const err = OTDash.util.validateWeekConfig(rows);
                    if (err) { Swal.showValidationMessage(err); return false; }
                    return rows;
                }
            });

            if (!result.isConfirmed) return;
            await OTDash.actions.saveWeekConfig(result.value);
        },

        refreshWeekConfigDays() {
            let total = 0;
            [1, 2, 3, 4].forEach(no => {
                const s = document.getElementById(`wkcStart${no}`).value;
                const e = document.getElementById(`wkcEnd${no}`).value;
                const cell = document.getElementById(`wkcDays${no}`);
                const days = OTDash.util.dayCount(s, e);

                cell.classList.toggle('wkc-days-bad', !!(s && e && days === 0));
                cell.textContent = (s && e) ? (days > 0 ? `${days} d` : 'invalid') : '—';
                total += days;
            });

            const last = OTDash.util.monthLastDay();
            document.getElementById('wkcTotal').innerHTML =
                `Covered: <b>${total}</b> of ${last} days in ${MONTH_NAMES[OTDash.state.month - 1]}`;
        },

        async saveWeekConfig(rows) {
            try {
                const resp = await fetch('/BudgetControl/SaveOtWeekConfig', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': OTDash.state.token
                    },
                    // Week dates live on TrnOTWeek, so the server auto-creates placeholder
                    // month/week rows for the dashboard's full dept list to hold them.
                    body: JSON.stringify({
                        Year: OTDash.state.year,
                        Month: OTDash.state.month,
                        Weeks: rows,
                        DeptCodes: DEPT_GROUPS.flatMap(g => g.depts.map(d => d.code))
                    })
                });
                const res = await resp.json();
                if (res.success) {
                    Swal.fire({ icon: 'success', title: 'Saved!', text: 'Week dates updated', timer: 1500, showConfirmButton: false });
                    await OTDash.actions.load();
                } else {
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message });
                }
            } catch (err) {
                console.error(err);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to save the week dates' });
            }
        },

        // ── Edit-mode helpers (Actual / Plan are mutually exclusive) ──
        anyEditModeActive() {
            return OTDash.state.isEditActual || OTDash.state.isEditPlan;
        },

        /// One gate in front of everything that throws the table away — the week pills, the
        /// tab buttons and the period selects. All three used to behave differently: only
        /// the week pills asked, the other two discarded a half-typed row without a word.
        /// Returns true when the caller may go ahead.
        guardUnsavedEdits(title) {
            if (!OTDash.actions.anyEditModeActive()) return true;

            Swal.fire({
                icon: 'warning',
                title,
                text: 'Please save or cancel your current edits first',
                confirmButtonText: 'OK'
            });
            return false;
        },

        // ── Edit Actions (HR Role) ────────────────────────────────────────────
        // Nothing to edit until a load has succeeded — without this guard the click throws
        // on data.rows inside render.table and leaves the page half-drawn.
        toggleEditActual() {
            if (!OTDash.state.data) return;
            OTDash.state.isEditActual = true;
            OTDash.render.hideEditTriggers();
            document.getElementById('btnSaveActual').style.display = 'inline-block';
            document.getElementById('btnCancelActual').style.display = 'inline-block';
            OTDash.render.table(OTDash.state.data);
        },

        cancelEditActual() {
            OTDash.state.isEditActual = false;
            // Buttons render only for HR/Accounting — absent for anyone else, so guard the
            // writes or this throws and aborts the caller (e.g. onPeriodChange) before load().
            const btnSave = document.getElementById('btnSaveActual');
            if (btnSave) btnSave.style.display = 'none';
            const btnCancel = document.getElementById('btnCancelActual');
            if (btnCancel) btnCancel.style.display = 'none';
            OTDash.render.restoreEditTriggers();

            if (OTDash.state.data) {
                OTDash.render.table(OTDash.state.data);
            }
        },

        async saveActual() {
            if (!OTDash.actions.validateNumericInputs()) return;
            const rows = [];
            document.querySelectorAll('.inp-act-man').forEach(inp => {
                const id      = +inp.dataset.id;
                const hrsEl   = document.querySelector(`.inp-act-hrs[data-id="${id}"]`);
                const bahtEl  = document.querySelector(`.inp-act-baht[data-id="${id}"]`);
                if (!OTDash.util.anyFieldChanged(inp, hrsEl, bahtEl)) return; // unchanged — skip entirely

                rows.push({
                    otWeekId: id,
                    actualMan: OTDash.util.numValInt(inp),
                    actualHours: OTDash.util.numVal(hrsEl),
                    actualAmount: OTDash.util.numVal(bahtEl)
                });
            });

            if (rows.length === 0) {
                OTDash.util.toast('info', 'No changes to save');
                OTDash.actions.cancelEditActual();
                return;
            }

            await OTDash.actions.submitBatch('btnSaveActual', '/BudgetControl/SaveOtWeekActual', rows,
                OTDash.actions.cancelEditActual, 'Actual data updated');
        },

        // ── Edit Plan (HR Role) — inline, auto-creates the week on first save ──
        toggleEditPlan() {
            if (!OTDash.state.data) return;   // same guard as toggleEditActual
            OTDash.state.isEditPlan = true;
            OTDash.render.hideEditTriggers();
            document.getElementById('btnSavePlan').style.display = 'inline-block';
            document.getElementById('btnCancelPlan').style.display = 'inline-block';
            OTDash.render.table(OTDash.state.data);
        },

        cancelEditPlan() {
            OTDash.state.isEditPlan = false;
            const btnSave = document.getElementById('btnSavePlan');
            if (btnSave) btnSave.style.display = 'none';
            const btnCancel = document.getElementById('btnCancelPlan');
            if (btnCancel) btnCancel.style.display = 'none';
            OTDash.render.restoreEditTriggers();

            if (OTDash.state.data) {
                OTDash.render.table(OTDash.state.data);
            }
        },

        async saveOtPlan() {
            if (!OTDash.actions.validateNumericInputs()) return;
            const week = OTDash.state.week;
            const rows = [];
            // The week's date range isn't sent — a newly-created week inherits it server-side
            // from a sibling week row of the same period, which Accounting owns via "Set Weeks".
            document.querySelectorAll('.inp-plan-man').forEach(inp => {
                const deptCode = inp.dataset.dept;
                const otManEl  = document.querySelector(`.inp-plan-otman[data-dept="${deptCode}"]`);
                const hrsEl    = document.querySelector(`.inp-plan-hrs[data-dept="${deptCode}"]`);
                const bahtEl   = document.querySelector(`.inp-plan-baht[data-dept="${deptCode}"]`);
                if (!OTDash.util.anyFieldChanged(inp, otManEl, hrsEl, bahtEl)) return; // unchanged — skip entirely

                rows.push({
                    Year: OTDash.state.year,
                    Month: OTDash.state.month,
                    DeptCode: deptCode,
                    WeekNo: week,
                    PlanMan: OTDash.util.numValInt(inp),
                    PlanOtMan: OTDash.util.numValInt(otManEl),
                    PlanHours: OTDash.util.numVal(hrsEl),
                    PlanAmount: OTDash.util.numVal(bahtEl)
                });
            });

            if (rows.length === 0) {
                OTDash.util.toast('info', 'No changes to save');
                OTDash.actions.cancelEditPlan();
                return;
            }

            await OTDash.actions.submitBatch('btnSavePlan', '/BudgetControl/SaveOtWeekPlan', rows,
                OTDash.actions.cancelEditPlan, 'OT plan saved');
        },

        // ── Shared batch-save submit (Actual / Plan both POST a row array) ────
        async submitBatch(saveBtnId, url, rows, onDone, successText) {
            const btnSave = document.getElementById(saveBtnId);
            const originalText = btnSave.innerHTML;
            btnSave.innerHTML = `<span class="spinner-border spinner-border-sm me-1"></span>Saving…`;
            btnSave.disabled = true;

            try {
                const resp = await fetch(url, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': OTDash.state.token
                    },
                    body: JSON.stringify(rows)
                });
                const res = await resp.json();
                if (res.success) {
                    Swal.fire({
                        icon: 'success',
                        title: 'Saved!',
                        text: successText,
                        timer: 1500,
                        showConfirmButton: false
                    });
                    onDone();
                    await OTDash.actions.load();
                } else {
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message });
                }
            } catch (err) {
                console.error(err);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to save data to the server' });
            } finally {
                btnSave.innerHTML = originalText;
                btnSave.disabled = false;
            }
        },

        // ── Freeze / UnFreeze ─────────────────────────────────────────────────
        async toggleFreeze() {
            const frozen = OTDash.state.data?.isFrozen;
            if (frozen) {
                const conf = await Swal.fire({
                    icon: 'info',
                    title: 'UnFreeze headcount budget?',
                    text: 'Are you sure you want to unlock this data so HR can edit it again?',
                    showCancelButton: true,
                    confirmButtonColor: '#1A3FA0',
                    confirmButtonText: 'UnFreeze',
                    cancelButtonText: 'Cancel'
                });
                if (!conf.isConfirmed) return;
                await OTDash.actions.submitFreezeToggle('/BudgetControl/UnfreezeOt', 'Data unlocked successfully');
            } else {
                const conf = await Swal.fire({
                    icon: 'warning',
                    title: 'Freeze headcount budget?',
                    text: `Lock data for ${MONTH_NAMES[OTDash.state.month - 1]} ${OTDash.state.year}?`,
                    showCancelButton: true,
                    confirmButtonColor: '#b45309',
                    confirmButtonText: 'Freeze',
                    cancelButtonText: 'Cancel'
                });
                if (!conf.isConfirmed) return;
                await OTDash.actions.submitFreezeToggle('/BudgetControl/FreezeOt', 'Data locked successfully');
            }
        },

        async submitFreezeToggle(url, msg) {
            try {
                const resp = await fetch(url, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': OTDash.state.token
                    },
                    body: JSON.stringify({ year: OTDash.state.year, month: OTDash.state.month })
                });
                const res = await resp.json();
                if (res.success) {
                    Swal.fire({
                        icon: 'success',
                        title: 'Success!',
                        text: msg,
                        timer: 1500,
                        showConfirmButton: false
                    });
                    await OTDash.actions.load();
                } else {
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message });
                }
            } catch (err) {
                console.error(err);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to communicate with the server' });
            }
        },

        // ── Comment (Monthly Overview / Weekly) — autosave on blur ────────────
        async saveComment(el) {
            const orig = el.dataset.orig ?? '';
            const val  = el.value.trim();
            if (val === orig) return;

            const isWeekly = OTDash.state.tab === 'weekly';
            // Monthly Overview has two comment columns; data-field says which one the box is.
            const field = el.dataset.field || 'actual';
            const url = isWeekly ? '/BudgetControl/SaveOtWeekRemark' : '/BudgetControl/SaveOtMonthRemark';
            const payload = isWeekly
                ? { Year: OTDash.state.year, Month: OTDash.state.month, DeptCode: el.dataset.dept, WeekNo: OTDash.state.week, Remark: val }
                : { Year: OTDash.state.year, Month: OTDash.state.month, DeptCode: el.dataset.dept, Remark: val, Field: field };

            el.disabled = true;
            try {
                const resp = await fetch(url, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': OTDash.state.token
                    },
                    body: JSON.stringify(payload)
                });
                const res = await resp.json();
                if (res.success) {
                    el.dataset.orig = val;
                    // Keep the cached row in step — render.table() redraws straight from
                    // state.data, so a stale remark here would resurrect the old text.
                    const row = OTDash.state.data?.rows?.find(r => r.deptCode === el.dataset.dept);
                    if (row) {
                        if (isWeekly)                   row.weekRemark    = val || null;
                        else if (field === 'compare')   row.remarkCompare = val || null;
                        else                            row.remark        = val || null;
                    }
                    if (!isWeekly) OTDash.render.syncCommentHighlight(el);
                    OTDash.util.toast('success', 'Comment saved');
                } else {
                    el.value = orig;
                    // Put the box back to the height the restored text needs.
                    if (el.tagName === 'TEXTAREA') OTDash.render.autoSizeComment(el);
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message });
                }
            } catch (err) {
                console.error(err);
                el.value = orig;
                if (el.tagName === 'TEXTAREA') OTDash.render.autoSizeComment(el);
                OTDash.util.toastError('Unable to save the comment');
            } finally {
                el.disabled = false;
            }
        },

        // Hard gate before any save — blocks the request entirely if a "-", a 5th decimal,
        // or other special character somehow made it into a visible edit field (keydown/paste
        // guards should normally prevent this, but this is the last line of defense).
        validateNumericInputs() {
            const invalid = Array.from(document.querySelectorAll('#otTbody .hc-in'))
                .filter(el => !DEC_RE.test(el.value));
            if (invalid.length > 0) {
                invalid[0].focus();
                Swal.fire({
                    icon: 'error',
                    title: 'Invalid Input',
                    text: 'Numbers only — up to 4 decimal places, no "-" or special characters',
                    confirmButtonText: 'OK'
                });
                return false;
            }
            return true;
        },
    },

    // ── Import from the budget workbook ("OT yy" sheet) ───────────────────
    // Two-step: the server parses and echoes back what it found, the user eyes it, then
    // confirms. Nothing is written until the confirm call, so a wrong file or a wrong
    // period costs nothing.
    import: {
        openPicker() {
            if (OTDash.state.data?.isFrozen) return;
            document.getElementById('importFile').click();
        },

        onFilePicked(input) {
            const file = input.files?.[0];
            // Reset first: picking the same file twice must still fire "change".
            input.value = '';
            if (file) OTDash.import.preview(file);
        },

        async preview(file) {
            const fd = new FormData();
            fd.append('file', file);
            fd.append('year', OTDash.state.year);
            fd.append('month', OTDash.state.month);

            Swal.fire({ title: 'Reading file…', allowOutsideClick: false, didOpen: () => Swal.showLoading() });
            try {
                const resp = await fetch('/BudgetControl/PreviewOtImport', {
                    method: 'POST',
                    headers: { 'RequestVerificationToken': OTDash.state.token },
                    body: fd
                });
                const res = await resp.json();
                Swal.close();
                if (!res.success) {
                    Swal.fire({ icon: 'error', title: 'Cannot read file', text: res.message });
                    return;
                }
                await OTDash.import.showPreview(res.preview);
            } catch (err) {
                console.error(err);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to upload the file' });
            }
        },

        // ── Preview modal ────────────────────────────────────────────────
        // Built around one question: what in the portal is about to change? The effects
        // panel answers it row by row — every line maps to a flag the parser resolved and
        // to a branch the write path actually takes — and the table below is only there to
        // check the figures against the workbook.

        // Renders "Wk1-2" / "Wk1, Wk3" from a bool[4], for the effect notes.
        weekList(flags, wanted) {
            const nos = [1, 2, 3, 4].filter(no => !!flags?.[no - 1] === wanted);
            if (nos.length === 0) return '';
            if (nos.length === 4) return 'Wk1-4';
            // Collapse consecutive runs so four weeks never print as a comma soup.
            const runs = [];
            nos.forEach(no => {
                const last = runs[runs.length - 1];
                if (last && no === last[1] + 1) last[1] = no;
                else runs.push([no, no]);
            });
            return runs.map(([a, b]) => a === b ? `Wk${a}` : `Wk${a}-${b}`).join(', ');
        },

        // name · state tag · plain-language note. `state` is 'write' | 'keep' | 'part'.
        effectRow(name, state, label, note) {
            const esc = OTDash.util.esc;
            return `
                <div class="imp-eff-row imp-eff-${state}">
                    <span class="imp-eff-name">${esc(name)}</span>
                    <span class="imp-tag imp-tag-${state}">${esc(label)}</span>
                    <span class="imp-eff-note">${note}</span>
                </div>`;
        },

        // Every line of the effects panel, in the order the write path performs them.
        effectsHtml(p) {
            const esc = OTDash.util.esc, wl = OTDash.import.weekList, row = OTDash.import.effectRow;
            const tag  = p.monthLabel || '';
            const rows = p.rows || [];
            const out  = [];

            // 1. Week dates (SaveOtWeekConfigAsync) — only weeks the sheet dated.
            const dated = (p.weeks || []).filter(w => w.startDate);
            const fixedCount = dated.filter(w => w.correctedFrom).length;
            out.push(dated.length === 0
                ? row('Week dates', 'keep', 'NOT SET', 'the sheet carried no dated week header')
                : row('Week dates', dated.length === 4 ? 'write' : 'part',
                      dated.length === 4 ? 'SET' : `SET ${dated.length}/4`,
                      dated.map(w => `Wk${w.weekNo} ${String(w.startDate).slice(0, 10)}→${String(w.endDate).slice(0, 10)}`).join(' · ')
                      + (fixedCount ? ` · <span class="imp-wk-fixed">${fixedCount} corrected onto ${esc(tag)}</span>` : '')));

            // 2. Weekly Plan — a week the sheet said nothing about is skipped, not zeroed.
            const wkWrite = wl(p.weekPlanProvided, true);
            const wkKeep  = wl(p.weekPlanProvided, false);
            out.push(!wkWrite
                ? row('Weekly Plan', 'keep', 'KEPT', `no weekly Plan figures for ${esc(tag)} in the sheet`)
                : row('Weekly Plan', wkKeep ? 'part' : 'write',
                      wkKeep ? 'PARTIAL' : 'OVERWRITE',
                      `${wkWrite} replaced` + (wkKeep ? ` · ${wkKeep} kept (empty in the sheet)` : '')));

            // 3. Monthly Plan — stamped from the sheet's monthly block; without one the
            //    figures are left to the week roll-up instead of being zeroed.
            out.push(p.hasMonthlyBlock
                ? row('Monthly Plan', 'write', 'OVERWRITE', `Man · Man Plan OT · Hrs · Baht from the ${esc(tag)} block`)
                : row('Monthly Plan', 'keep', 'ROLLED UP', `no monthly block for ${esc(tag)} — Hrs/Baht re-summed from the weeks`));

            // 4-6. Actual — the workbook leaves it blank until the month closes.
            const awWrite = wl(p.weekActualProvided, true);
            const awKeep  = wl(p.weekActualProvided, false);
            out.push(!awWrite
                ? row('Weekly Actual', 'keep', 'KEPT', 'the sheet carried no weekly Actual')
                : row('Weekly Actual', awKeep ? 'part' : 'write',
                      awKeep ? 'PARTIAL' : 'OVERWRITE',
                      `${awWrite} replaced` + (awKeep ? ` · ${awKeep} kept (empty in the sheet)` : '')));

            out.push(p.monthActualManProvided
                ? row('Monthly Actual Man', 'write', 'OVERWRITE', 'Man and Avg Man from the sheet')
                : row('Monthly Actual Man', 'keep', 'KEPT', 'empty in the sheet'));

            out.push(p.monthActualAmountProvided
                ? row('Monthly Actual Hrs / Baht', 'write', 'OVERWRITE', 'from the sheet')
                : row('Monthly Actual Hrs / Baht', 'keep', 'KEPT', 'empty in the sheet'));

            // 7-8. Comments — a blank cell never overwrites what is in the portal.
            const cmtCount = rows.filter(r => (r.comment || '').trim()).length;
            out.push(!p.commentColumnFound
                ? row('Comment Actual', 'keep', 'KEPT', `the sheet has no "Comment Actual ${esc(tag)}" column`)
                : cmtCount === 0
                    ? row('Comment Actual', 'keep', 'KEPT', `"${esc(p.commentColumnHeader)}" is empty for every department`)
                    : row('Comment Actual', cmtCount === rows.length ? 'write' : 'part',
                          cmtCount === rows.length ? 'OVERWRITE' : `${cmtCount}/${rows.length}`,
                          `from "${esc(p.commentColumnHeader)}" · departments with a blank cell keep theirs`));

            const cmpCount = rows.filter(r => (r.commentCompare || '').trim()).length;
            out.push(!p.compareCommentColumnFound
                ? row('Comment vs revised', 'keep', 'KEPT', `the sheet has no "Comment ${esc(tag)} vs … revised" column`)
                : cmpCount === 0
                    ? row('Comment vs revised', 'keep', 'KEPT', `"${esc(p.compareCommentColumnHeader)}" is empty for every department`)
                    : row('Comment vs revised', cmpCount === rows.length ? 'write' : 'part',
                          cmpCount === rows.length ? 'OVERWRITE' : `${cmpCount}/${rows.length}`,
                          `from "${esc(p.compareCommentColumnHeader)}" · departments with a blank cell keep theirs`));

            return `<div class="imp-effects">
                        <div class="imp-effects-title">What this import will change</div>
                        ${out.join('')}
                    </div>`;
        },

        // Button text spells out what is actually replaced, so the last thing read before
        // clicking matches the effects panel rather than promising a blanket overwrite.
        confirmText(p) {
            const parts = [];
            if ((p.weekPlanProvided || []).some(x => x) || p.hasMonthlyBlock) parts.push('Plan');
            if ((p.weekActualProvided || []).some(x => x) || p.monthActualManProvided || p.monthActualAmountProvided) parts.push('Actual');
            const count = (p.rows || []).length;
            return parts.length === 0
                ? 'Import — set week dates only'
                : `Import — overwrite ${parts.join(' + ')} for ${count} dept${count === 1 ? '' : 's'}`;
        },

        async showPreview(p) {
            const esc = OTDash.util.esc, n = OTDash.util.n;
            const rows = p.rows || [];

            const warnings = [...(p.warnings || []),
                ...((p.unmatchedLabels || []).length
                    ? [`Unrecognised department labels: ${p.unmatchedLabels.join(', ')}`] : [])];

            const warnHtml = warnings.length
                ? `<div class="imp-warn"><b>Please review:</b><ul>${warnings.map(w => `<li>${esc(w)}</li>`).join('')}</ul></div>`
                : '';

            // A figure the import will not write is greyed rather than replaced with a word:
            // it is still what the sheet holds, it just isn't going anywhere.
            const wkSkip  = i => (p.weekPlanProvided || [])[i] ? '' : ' imp-col-skip';
            const planSkip = p.hasMonthlyBlock ? '' : ' imp-col-skip';
            const manSkip  = p.monthActualManProvided    ? '' : ' imp-col-skip';
            const amtSkip  = p.monthActualAmountProvided ? '' : ' imp-col-skip';
            const skipNote = cls => cls ? '<span class="imp-skip-note">not written</span>' : '';

            const commentCell = c => (c && c.trim())
                ? `<span class="imp-cmt" title="${esc(c)}">${esc(c)}</span>`
                : `<span class="imp-keep" title="Blank in the sheet — the comment already in the portal is kept">kept</span>`;

            const newCount = rows.filter(r => r.isNew).length;

            const rowsHtml = rows.map(r => `
                <tr>
                    <td>${esc(r.deptLabel)}<span class="imp-badge ${r.isNew ? 'imp-badge-new' : 'imp-badge-ovr'}">${r.isNew ? 'new' : 'overwrite'}</span></td>
                    ${(r.weekPlanHours || []).map((h, i) => `<td class="${wkSkip(i).trim()}">${n(h)}</td>`).join('')}
                    <td class="${planSkip.trim()}">${n(r.monthPlanMan)}</td>
                    <td class="${planSkip.trim()}">${n(r.monthPlanHours)}</td>
                    <td class="${planSkip.trim()}">${n(r.monthPlanAmount)}</td>
                    <td class="${manSkip.trim()}">${n(r.monthActualAvgMan)}</td>
                    <td class="${amtSkip.trim()}">${n(r.monthActualHours)}</td>
                    <td class="${amtSkip.trim()}">${n(r.monthActualAmount)}</td>
                    <td class="imp-cmt-cell">${commentCell(r.comment)}</td>
                </tr>
            `).join('');

            // Totals let the sheet and the preview be compared at a glance. Man is a headcount
            // across departments, which does add up — the same SUM the workbook's Total rows do.
            const sum = pick => rows.reduce((a, r) => a + (Number(pick(r)) || 0), 0);
            const totalHtml = `
                <tr class="imp-total">
                    <td>Total · ${rows.length} dept${rows.length === 1 ? '' : 's'}</td>
                    ${[0, 1, 2, 3].map(i => `<td class="${wkSkip(i).trim()}">${n(sum(r => (r.weekPlanHours || [])[i]))}</td>`).join('')}
                    <td class="${planSkip.trim()}">${n(sum(r => r.monthPlanMan))}</td>
                    <td class="${planSkip.trim()}">${n(sum(r => r.monthPlanHours))}</td>
                    <td class="${planSkip.trim()}">${n(sum(r => r.monthPlanAmount))}</td>
                    <td class="${manSkip.trim()}">${n(sum(r => r.monthActualAvgMan))}</td>
                    <td class="${amtSkip.trim()}">${n(sum(r => r.monthActualHours))}</td>
                    <td class="${amtSkip.trim()}">${n(sum(r => r.monthActualAmount))}</td>
                    <td></td>
                </tr>`;

            const result = await Swal.fire({
                title: `Import ${MONTH_NAMES[OTDash.state.month - 1]} ${OTDash.state.year}`,
                width: 1040,
                html: `
                    <div class="imp-meta">
                        Sheet <b>${esc(p.sheetName)}</b> · block <b>${esc(p.monthLabel)}</b> ·
                        <b>${rows.length}</b> departments
                        (<b>${newCount}</b> new · <b>${rows.length - newCount}</b> existing)
                    </div>
                    ${warnHtml}
                    ${OTDash.import.effectsHtml(p)}
                    <div class="imp-scroll">
                        <table class="imp-table">
                            <thead>
                                <tr>
                                    <th rowspan="2">Department</th>
                                    <th colspan="4">Plan Hrs by week</th>
                                    <th colspan="3" class="${planSkip.trim()}">Month Plan</th>
                                    <th colspan="3">Month Actual</th>
                                    <th rowspan="2">Comment</th>
                                </tr>
                                <tr>
                                    ${[0, 1, 2, 3].map(i => `<th class="${wkSkip(i).trim()}">Wk${i + 1}${skipNote(wkSkip(i))}</th>`).join('')}
                                    <th class="${planSkip.trim()}">Man${skipNote(planSkip)}</th>
                                    <th class="${planSkip.trim()}">Hrs</th>
                                    <th class="${planSkip.trim()}">Baht</th>
                                    <th class="${manSkip.trim()}">Avg Man${skipNote(manSkip)}</th>
                                    <th class="${amtSkip.trim()}">Hrs${skipNote(amtSkip)}</th>
                                    <th class="${amtSkip.trim()}">Baht</th>
                                </tr>
                            </thead>
                            <tbody>${rowsHtml}${totalHtml}</tbody>
                        </table>
                    </div>
                    <div class="imp-legend">
                        <span class="imp-key imp-key-write"><b>Overwrite</b> — the import replaces this value</span>
                        <span class="imp-key imp-key-skip"><b>Not written</b> — greyed columns were empty in the sheet, so the portal value stays</span>
                    </div>
                `,
                showCancelButton: true,
                confirmButtonColor: '#1B7F4B',
                confirmButtonText: OTDash.import.confirmText(p),
                cancelButtonText: 'Cancel'
            });

            if (result.isConfirmed) await OTDash.import.confirm(p);
        },

        async confirm(p) {
            Swal.fire({ title: 'Importing…', allowOutsideClick: false, didOpen: () => Swal.showLoading() });
            try {
                const resp = await fetch('/BudgetControl/ConfirmOtImport', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': OTDash.state.token
                    },
                    body: JSON.stringify(p)
                });
                const res = await resp.json();
                if (res.success) {
                    Swal.fire({ icon: 'success', title: 'Imported!', text: res.message, timer: 1800, showConfirmButton: false });
                    await OTDash.actions.load();
                } else {
                    Swal.fire({ icon: 'error', title: 'Import failed', text: res.message });
                }
            } catch (err) {
                console.error(err);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to import the data' });
            }
        }
    },

    async init() {
        // Delegated listeners (otTbody itself is static; only its innerHTML is
        // re-rendered) — these are inputs of type="text" (not "number"), because a
        // number input silently reports .value as "" for anything it can't parse
        // while still showing the raw invalid keystrokes on screen, which let
        // garbage like "025-455-56" sit there un-caught. With type="text" we get a
        // reliable .value, so we can block bad keys outright instead of cleaning up
        // after the fact.
        const tbody = document.getElementById('otTbody');

        // Test the value the field *would* hold after the keystroke, rather than
        // enumerating allowed keys — this enforces the 4-decimal cap even when the
        // caret sits in the middle of the number or a selection is being replaced.
        tbody.addEventListener('keydown', e => {
            const el = e.target;
            if (!el.matches('.hc-in')) return;
            if (e.ctrlKey || e.metaKey || e.altKey) return;
            if (e.key.length > 1) return;   // Backspace, Tab, arrows, Enter, …
            const re   = el.matches('.hc-int') ? INT_RE : DEC_RE;
            const next = el.value.slice(0, el.selectionStart) + e.key + el.value.slice(el.selectionEnd);
            if (!re.test(next)) e.preventDefault();
        });

        tbody.addEventListener('paste', e => {
            const el = e.target;
            if (!el.matches('.hc-in')) return;
            const isInt = el.matches('.hc-int');
            const re    = isInt ? INT_RE : DEC_RE;
            const text  = (e.clipboardData || window.clipboardData).getData('text');
            const next  = el.value.slice(0, el.selectionStart) + text + el.value.slice(el.selectionEnd);
            if (!re.test(next)) {
                e.preventDefault();
                OTDash.util.toastError(isInt
                    ? 'Whole numbers only — no decimals or special characters'
                    : 'Numbers only — up to 4 decimal places, no "-" or special characters');
            }
        });

        // Fallback scrubber for anything that bypasses keydown/paste (IME, drag-drop).
        tbody.addEventListener('input', e => {
            const el = e.target;
            if (!el.matches('.hc-in')) return;
            if (el.matches('.hc-int')) {
                if (!INT_RE.test(el.value)) el.value = el.value.replace(/[^\d]/g, '');
            } else if (!DEC_RE.test(el.value)) {
                el.value = OTDash.util.scrubDecimal(el.value);
            }
        });

        // Clear a placeholder "0" the moment the field is focused, so typing can
        // start immediately without deleting it first ("focusin" bubbles, "focus" doesn't).
        tbody.addEventListener('focusin', e => {
            const el = e.target;
            if (el.matches('.hc-in') && el.value === '0') {
                el.value = '';
            }
            if (el.matches('.cmt-in')) OTDash.render.showCommentCount(el);
        });

        // Comment Actual (Monthly Overview) — autosaves on blur, no Save button.
        tbody.addEventListener('focusout', e => {
            if (!e.target.matches('.cmt-in')) return;
            // Chip goes first: saveComment can re-measure the box, and it has to measure it
            // without the focus padding the chip sits in.
            OTDash.render.hideCommentCount(e.target);
            OTDash.actions.saveComment(e.target);
        });
        // The Monthly Overview boxes follow their own text as it is typed. "input" also
        // covers paste and undo, which "keydown" would miss.
        tbody.addEventListener('input', e => {
            if (!e.target.matches('.cmt-in')) return;
            if (e.target.tagName === 'TEXTAREA') OTDash.render.autoSizeComment(e.target);
            OTDash.render.updateCommentCount(e.target);
        });
        // Enter saves the Weekly tab's single-line comment box. The Monthly Overview
        // boxes are textareas, where Enter belongs to the text — Ctrl/Cmd+Enter saves
        // those instead, for anyone who reaches for Enter out of habit.
        tbody.addEventListener('keydown', e => {
            if (e.key !== 'Enter' || !e.target.matches('.cmt-in')) return;

            if (e.target.tagName === 'TEXTAREA') {
                if (e.ctrlKey || e.metaKey) e.target.blur();
                return;
            }
            e.target.blur();
        });

        // autoSizeComment measures the text's footprint once, but that footprint still moves
        // after the boxes are sized — and nothing redraws them, so a stale height stays:
        //   · Kanit arrives late (template.css pulls it in through a CSS import, with
        //     display=swap), so the first layout wraps Thai in a wider fallback face than
        //     the one finally shown — the box ends up taller than its own text.
        //   · A narrower or wider window rewraps every comment.
        // 'load' is the backstop for that chained import, whose font request can still be
        // pending when fonts.ready resolves.
        document.fonts?.ready.then(() => OTDash.render.autoSizeAllComments());
        window.addEventListener('load', () => OTDash.render.autoSizeAllComments());
        window.addEventListener('resize', () => {
            clearTimeout(OTDash.state.cmtResizeTimer);
            OTDash.state.cmtResizeTimer = setTimeout(() => OTDash.render.autoSizeAllComments(), 150);
        });

        OTDash.state.kpiCols = OTDash.actions.loadKpiCols();
        OTDash.actions.syncPeriodFromSelects();
        await OTDash.actions.load();
    },
};

// ── Inline-handler wrappers ───────────────────────────────────────────────
// Every on*= in the markup calls one of these and nothing else; each one only forwards
// to the object above. Keeps the handlers in the HTML independent of where a method
// lives inside OTDash.
function otPeriodChange()          { OTDash.actions.onPeriodChange(); }
function otToggleFreeze()          { OTDash.actions.toggleFreeze(); }
function otKpiColChange(slot, val) { OTDash.actions.onKpiColChange(slot, val); }
function otSwitchTab(tab)          { OTDash.actions.switchTab(tab); }
function otSwitchWeek(weekNo)      { OTDash.actions.switchWeek(weekNo); }
function otToggleGroup(key)        { OTDash.actions.toggleGroup(key); }
function otToggleAllGroups()       { OTDash.actions.toggleAllGroups(); }
function otOpenWeekConfig()        { OTDash.actions.openWeekConfig(); }
function otToggleEditPlan()        { OTDash.actions.toggleEditPlan(); }
function otSavePlan()              { OTDash.actions.saveOtPlan(); }
function otCancelEditPlan()        { OTDash.actions.cancelEditPlan(); }
function otToggleEditActual()      { OTDash.actions.toggleEditActual(); }
function otSaveActual()            { OTDash.actions.saveActual(); }
function otCancelEditActual()      { OTDash.actions.cancelEditActual(); }
function otImportPick()            { OTDash.import.openPicker(); }
function otImportFilePicked(input) { OTDash.import.onFilePicked(input); }

document.addEventListener('DOMContentLoaded', () => OTDash.init());
