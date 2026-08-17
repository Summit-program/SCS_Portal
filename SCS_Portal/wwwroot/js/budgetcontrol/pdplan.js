// PDPlan — page script (moved out of Views/BudgetControl/PDPlan.cshtml).
// Values Razor still has to render are read off window.BcPage, set inline by the view.

// ── Sale & PD Plan — behaviour ported from reference_component_logic.js ──
// (React DCLogic prototype → vanilla JS, project Namespace-Object pattern)
const IS_ACCOUNTING = BcPage.isAccounting;
const MONTH_NAMES   = ['January','February','March','April','May','June','July','August','September','October','November','December'];
// Short forms for the Comment column captions, worded exactly as OT Dashboard words its
// two comment columns ("Comment Actual Aug", "Comment Aug vs Jul revised").
const MONTH_SHORT   = ['Jan','Feb','Mar','Apr','May','Jun','Jul','Aug','Sep','Oct','Nov','Dec'];
// Mirrors BudgetControlService.BudgetItemUnitOptions — the server re-validates regardless.
const PDP_UNIT_OPTIONS = ['Pcs','Baht','Kgs','Cost/Kgs','Cost/Pcs','Price/Pcs','%NG','% NG Rework','% NG per FM','% Cost per unit/Price (FM)','% Cost per unit/Price (TD)','% Pur TD/Sale TD','% Per cost mat /Selling price','% Ending Inv/Sale Plan(Qty)','% Per sale (Price/Unit)','% Stock Materials per sale'];
// Accounting can maintain only GL mappings. All other Odoo source types are configured
// by development and appear in the editor as the read-only "Odoo Sync" status.
const PDP_USER_MAPPING_OPTIONS = [
    { value: '', label: 'Manual' },
    { value: 'ExpenseGlAccountCode', label: 'GL Code' },
    { value: 'ExpenseGlGroup', label: 'GL Group' }
];

const SalePdPlan = {
    accent: '#2563eb',
    state: {
        data: null, tab: 'm', open: {}, edits: {}, isEditPlan: false, isEditRevise: false, editReviseSectionId: null, categoryEditMode: false, categoryManagement: [], deptOptions: [], categorySettingsDirty: false,
        // Comments autosave on blur (actions.saveComment) — no staging map needed.
        // Existing comments are supplied by the API through row.values.remarks.
        // Hand-keyed Actuals for the rows Odoo can't supply, keyed "<r>:a:<tab>". These
        // are UI-only for now — PD Plan has no Actual persistence yet — so they reset on
        // reload / period change.
        isEditActual: false, actuals: {},
        // Debounce handle for the window-resize re-measure of the comment boxes.
        cmtResizeTimer: null,
        // Which worksheet row each KPI card shows, by row r — user-picked through the
        // per-card <select> and remembered in localStorage (same control as the Summary
        // and OT Dashboard KPI strips).
        kpiRows: [],
        token: document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? ''
    },

    kpiStorageKey: 'PDPlanKpiRows',
    // Defaults, in card order — the strip the page shipped with.
    kpiDefaultRows: [13, 12, 57, 54, 102, 64],
    // Rows where a lower number is the good news; everything else reads higher = better.
    // Row colour 'ng' (scrap/reject rows) counts as inverse too — see util.kpiMeta.
    kpiInverseRows: [54, 64],

    // ── pure helpers ────────────────────────────────────────────────
    util: {
        esc(v) {
            return String(v ?? '')
                .replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;')
                .replaceAll('"', '&quot;').replaceAll("'", '&#039;');
        },
        // Escapes first, then turns the lightweight **bold** / !!red!! markers an item's
        // name may carry (set via the Edit-Categories name editor) into real markup —
        // safe against injection since the marker chars survive esc() untouched, so
        // anything a user typed as literal < > & " ' is already neutralized beforehand.
        richText(v) {
            return SalePdPlan.util.esc(v)
                .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
                .replace(/!!(.+?)!!/g, '<span style="color:#c0392b">$1</span>');
        },
        isPct(u)   { return u === '%NG' || /%/.test(u || ''); },
        isPrice(u) { return /^(Price|Cost)/.test(u || ''); },
        parseNum(s) { const n = parseFloat(String(s).replace(/[^0-9.\-]/g, '')); return isNaN(n) ? null : n; },
        // Keystroke/paste filter for Plan <input>s — digits, a single leading '-', and a
        // single '.' only, so garbage characters never make it into state.edits at all.
        sanitizeNumInput(s) {
            let v = String(s).replace(/[^0-9.\-]/g, '');
            v = v[0] === '-' ? '-' + v.slice(1).replace(/-/g, '') : v.replace(/-/g, '');
            const dot = v.indexOf('.');
            if (dot !== -1) v = v.slice(0, dot + 1) + v.slice(dot + 1).replace(/\./g, '');
            return v;
        },
        fmt(v, u) {
            if (v == null || v === '') return '–';
            if (SalePdPlan.util.isPct(u))   return (v * 100).toFixed(1) + '%';
            if (SalePdPlan.util.isPrice(u)) { const per = (u.split('/')[1] || ''); return v.toFixed(2) + ' ฿/' + per; }
            return Math.round(v).toLocaleString('en-US');
        },
        fmtInt(v) { if (v == null) return ''; const r = Math.round(v); return (r === 0 ? 0 : r).toLocaleString('en-US'); },
        fmtPct(v) { return (v == null) ? '–' : Math.round(v * 100) + '%'; },
        pctPerPlanColor(row, pct, plan) {
            const U = SalePdPlan.util;
            if (pct == null || plan == null || row.pctOfSale || U.isPct(row.unit) || U.isPrice(row.unit)) return '#8593a3';
            return pct <= 1 ? '#0f9d76' : '#c0392b';
        },
        // cell = [plan, actual, pct] for the active tab. The comparison tab ('cmp') has no
        // column of its own — its "This Month" side is Month Total, so it resolves to V.m
        // (without this, 'w' + Number('cmp') would look up a non-existent "wNaN" key).
        period(row) {
            const V = row.values || {};
            const t = SalePdPlan.state.tab;
            return (t === 'm' || t === 'cmp') ? (V.m || [null, null, null]) : (V['w' + (Number(t) + 1)] || [null, null, null]);
        },
        rowTint(row) {
            if (row.color === 'ng')   return '#c0392b';
            if (row.color === 'baht') return SalePdPlan.accent;
            return '#334155';
        },
        // row.derived (set by deriveSection1) marks a cell as computed, not entered —
        // e.g. Section 1's "Total" Pcs/Baht and every triplet's Price/Pcs.
        editable(row) { return row.kind !== 'spacer' && row.kind !== 'sub' && !row.derived && !SalePdPlan.util.isPct(row.unit) && !SalePdPlan.util.isPrice(row.unit); },
        // Same gate as editable(), except a derived row may still own its Actual when the
        // derive pass says so (actualDespiteDerived). NG Rework is the case: its Plan is a
        // formula off the Pcs row above it, but the pieces actually reworked are counted by
        // hand — no source can derive that number.
        editableActual(row) {
            if (row.derived && row.actualDespiteDerived !== true) return false;
            return row.kind !== 'spacer' && row.kind !== 'sub'
                && !SalePdPlan.util.isPct(row.unit) && !SalePdPlan.util.isPrice(row.unit);
        },
        // resolved plan value (respecting an in-progress edit) for row/field/tab
        planVal(row, field) {
            const base = field === 'o' ? row.values.planOrg : SalePdPlan.util.period(row)[0];
            const key  = row.parentItemId + ':' + row.r + ':' + field + ':' + SalePdPlan.state.tab;
            const e    = SalePdPlan.state.edits[key];
            return { key, display: (e != null ? e : SalePdPlan.util.fmtInt(base)), num: (e != null ? SalePdPlan.util.parseNum(e) : base) };
        },
        byR() {
            const m = {};
            (SalePdPlan.state.data?.sections || []).forEach(s => s.rows.forEach(r => { m[r.r] = r; }));
            return m;
        },
        toast(icon, title) {
            Swal.fire({ toast: true, position: 'top-end', icon, title, timer: 1500, showConfirmButton: false, timerProgressBar: true });
        },
        // **bold** / !!red!! are display markers for the worksheet label — strip them for
        // the KPI picker, where the text goes inside an <option>.
        plainLabel(v) { return String(v ?? '').replace(/\*\*/g, '').replace(/!!/g, '').trim(); },
        // Everything a KPI card can be pointed at, in one walk: `groups` feeds the
        // per-card <select> (one <optgroup> per section), `byR` resolves a picked row to
        // its display name/unit. Built from the loaded worksheet, not a fixed list, so a
        // row added through Budget Item management appears in the picker with no code
        // change. An item's blank-label siblings (its Baht/Price rows) inherit the label
        // above them — that's how the worksheet itself reads.
        kpiIndex() {
            const U = SalePdPlan.util;
            const groups = [], byR = {};
            (SalePdPlan.state.data?.sections || []).forEach(sec => {
                let owner = '';
                const items = [];
                (sec.rows || []).forEach(row => {
                    if (row.kind === 'spacer' || row.kind === 'sub') return;
                    if (row.label) owner = U.plainLabel(row.label);
                    if (!owner) return;
                    const unit = row.unit || '';
                    const entry = { r: row.r, name: owner, unit, option: unit ? `${owner} · ${unit}` : owner };
                    items.push(entry);
                    byR[row.r] = entry;
                });
                if (items.length) groups.push({ title: sec.title, items });
            });
            return { groups, byR };
        },
        periodLabel() {
            const w = (SalePdPlan.state.data?.weeks || []).find(x => x.key === SalePdPlan.state.tab);
            if (!w) return 'Period';
            // A week whose dates Accounting hasn't set yet has no range — show the bare label.
            return (SalePdPlan.state.tab === 'm' || !w.range) ? w.label : (w.label + ' · ' + w.range);
        },

        year()  { return +document.getElementById('pdpYear').value; },
        month() { return +document.getElementById('pdpMonth').value; },

        // Frozen-correction mode: once the month is closed, Accounting alone may still
        // correct Actual — the same escape hatch Expenses gives its frozen months. Every
        // other edit stays locked (SavePdPlanAsync rejects them), and corrections go to
        // /BudgetControl/SaveFrozenPdPlanActual instead of /BudgetControl/SavePdPlan.
        frozenAdjust() {
            return IS_ACCOUNTING && SalePdPlan.state.data?.isFrozen === true;
        },

        // Caption for the Comment column, named after whichever tab is showing — the same
        // phrasing OT Dashboard uses, so the two pages (and the workbook they come from)
        // read alike. Each tab keeps its own comment, so the caption has to say which one.
        commentLabel() {
            const mon = MONTH_SHORT[SalePdPlan.util.month() - 1] ?? '';
            const tab = SalePdPlan.state.tab;
            if (tab === 'm') return `Comment Actual ${mon}`;
            if (tab === 'cmp') {
                const prev = MONTH_SHORT[(SalePdPlan.util.month() + 10) % 12] ?? '';
                return `Comment ${mon} vs ${prev} revised`;
            }
            return `Comment Actual W${Number(tab) + 1} (${mon})`;
        },

        // Last calendar day of the currently-selected month (day 0 of the next month).
        monthLastDay() { return new Date(SalePdPlan.util.year(), SalePdPlan.util.month(), 0).getDate(); },

        // "2026-07-01T00:00:00" → "2026-07-01" (what <input type="date"> expects)
        dateInputValue(iso) { return iso ? String(iso).slice(0, 10) : ''; },

        // Inclusive day count; 0 when either date is missing or the range is inverted.
        dayCount(startStr, endStr) {
            if (!startStr || !endStr) return 0;
            const start = new Date(startStr), end = new Date(endStr);
            if (isNaN(start) || isNaN(end) || end < start) return 0;
            return Math.round((end - start) / 86400000) + 1;
        },

        // Section 1 ("Sale Forecast") structural convention: every sub-group is a
        // [Pcs, Baht, Price/Pcs] row triplet, and the final triplet (Pcs row with
        // kind:"total") rolls up every group before it. Detected purely by row shape
        // (unit sequence), not by category title, so it keeps working if Section 1
        // gets renamed/reordered — only ever invoked for the first rendered section
        // (see render.table), since this shape is specific to Sale Forecast.
        section1Triplets(rows) {
            const list = rows.filter(r => r.kind !== 'spacer' && r.kind !== 'sub');
            const triplets = [];
            for (let i = 0; i + 2 < list.length; i++) {
                if (list[i].unit === 'Pcs' && list[i + 1].unit === 'Baht' && list[i + 2].unit === 'Price/Pcs') {
                    triplets.push([list[i], list[i + 1], list[i + 2]]);
                }
            }
            return triplets;
        },

        // Overwrites the trailing "Total" triplet's Pcs/Baht (sum of every group before
        // it) and every triplet's Price/Pcs (Baht ÷ Pcs) in place, across every period
        // column that exists — so Section 1 never needs those numbers entered
        // independently. Marks the derived rows `.derived` so util.editable() renders
        // them read-only instead of as inputs. No-op if the section doesn't match the
        // expected triplet shape.
        deriveSection1(sec) {
            const U = SalePdPlan.util;
            const triplets = U.section1Triplets(sec.rows);
            if (triplets.length < 2) return;
            const totalTriplet = triplets[triplets.length - 1];
            if (totalTriplet[0].kind !== 'total') return;
            const components = triplets.slice(0, -1);

            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const [totalPcs, totalBaht] = totalTriplet;

            // planOrg (Before Revised) is a bare number, not a [plan, actual, pct] triple.
            totalPcs.values.planOrg  = components.reduce((acc, [p]) => add(acc, p.values.planOrg), null);
            totalBaht.values.planOrg = components.reduce((acc, [, b]) => add(acc, b.values.planOrg), null);

            ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'].forEach(col => {
                const pcsArr  = components.map(([p]) => p.values[col] || [null, null, null]);
                const bahtArr = components.map(([, b]) => b.values[col] || [null, null, null]);
                totalPcs.values[col]  = [pcsArr.reduce((a, v) => add(a, v[0]), null), pcsArr.reduce((a, v) => add(a, v[1]), null), null];
                totalBaht.values[col] = [bahtArr.reduce((a, v) => add(a, v[0]), null), bahtArr.reduce((a, v) => add(a, v[1]), null), null];
            });

            // Diff/DiffPct mirror the server's own definition (Month current Plan − Before Revised).
            const diffFor = row => {
                const plan = row.values.planOrg, cur = row.values.m?.[0];
                if (plan == null || cur == null) return { diff: null, diffPct: null };
                const diff = cur - plan;
                return { diff, diffPct: plan !== 0 ? diff / plan : null };
            };
            Object.assign(totalPcs.values,  diffFor(totalPcs));
            Object.assign(totalBaht.values, diffFor(totalBaht));
            totalPcs.derived = true;
            totalBaht.derived = true;

            // Price/Pcs = Baht ÷ Pcs, for every triplet (components too — never
            // independently stored). Diff/DiffPct don't apply to a per-unit price.
            const div = (b, p) => (p ? b / p : null);
            triplets.forEach(([pcsRow, bahtRow, priceRow]) => {
                priceRow.values.planOrg = div(bahtRow.values.planOrg, pcsRow.values.planOrg);
                priceRow.values.diff = null;
                priceRow.values.diffPct = null;
                ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'].forEach(col => {
                    const p = pcsRow.values[col] || [null, null, null];
                    const b = bahtRow.values[col] || [null, null, null];
                    priceRow.values[col] = [div(b[0], p[0]), div(b[1], p[1]), null];
                });
                priceRow.derived = true;
            });
        },

        // Section 2 ("Purchase FG") — Cost/Pcs = Baht ÷ Pcs using this section's own base
        // rows (any interstitial charge row between them, e.g. "Import expenses", is
        // skipped by requiring a blank label); both %-rows are ratios against Section 1's
        // "-Trading part" group (its first triplet): % Cost per unit/Price (TD) =
        // Cost/Pcs ÷ Trading part's Price/Pcs, % Pur TD/Sale TD = this section's Pcs ÷
        // Trading part's Pcs. Detected via the two %-row units, which are unique to this
        // block workbook-wide — not by section index/title. Depends on Section 1 already
        // having been derived (see util.deriveAll).
        deriveSection2(secs) {
            const U = SalePdPlan.util;
            const allRows = secs.flatMap(s => s.rows.filter(r => r.kind !== 'spacer' && r.kind !== 'sub'));

            const pctPurIdx = allRows.findIndex(r => r.unit === '% Pur TD/Sale TD');
            if (pctPurIdx < 2) return;
            const pctPurRow  = allRows[pctPurIdx];
            const pctCostRow = allRows[pctPurIdx - 1];
            const costRow    = allRows[pctPurIdx - 2];
            if (pctCostRow.unit !== '% Cost per unit/Price (TD)' || costRow.unit !== 'Cost/Pcs') return;

            // Walk back from Cost/Pcs to its own section's Baht row (blank label — skips
            // interstitial charge rows), then the Pcs row immediately before that.
            const costIdx = pctPurIdx - 2;
            let bahtRow = null;
            for (let i = costIdx - 1; i >= 0 && !bahtRow; i--) {
                if (allRows[i].unit === 'Baht' && !allRows[i].label) bahtRow = allRows[i];
            }
            const bahtIdx = bahtRow ? allRows.indexOf(bahtRow) : -1;
            const pcsRow = bahtIdx > 0 && allRows[bahtIdx - 1].unit === 'Pcs' ? allRows[bahtIdx - 1] : null;
            if (!bahtRow || !pcsRow) return;

            const trading = U.section1Triplets(secs[0]?.rows || [])[0]; // "-Trading part"
            if (!trading) return;
            const [tradingPcs, , tradingPrice] = trading;

            const div = (a, b) => (b ? a / b : null);
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];

            costRow.values.planOrg = div(bahtRow.values.planOrg, pcsRow.values.planOrg);
            cols.forEach(col => {
                const b = bahtRow.values[col] || [null, null, null];
                const p = pcsRow.values[col]  || [null, null, null];
                costRow.values[col] = [div(b[0], p[0]), div(b[1], p[1]), null];
            });

            pctCostRow.values.planOrg = div(costRow.values.planOrg, tradingPrice.values.planOrg);
            pctPurRow.values.planOrg  = div(pcsRow.values.planOrg, tradingPcs.values.planOrg);
            cols.forEach(col => {
                const c    = costRow.values[col]      || [null, null, null];
                const pr   = tradingPrice.values[col] || [null, null, null];
                const pcs  = pcsRow.values[col]       || [null, null, null];
                const tPcs = tradingPcs.values[col]   || [null, null, null];
                pctCostRow.values[col] = [div(c[0], pr[0]), div(c[1], pr[1]), null];
                pctPurRow.values[col]  = [div(pcs[0], tPcs[0]), div(pcs[1], tPcs[1]), null];
            });

            [costRow, pctCostRow, pctPurRow].forEach(r => { r.values.diff = null; r.values.diffPct = null; r.derived = true; });
        },

        // Runs every cross-row/cross-section derived-cell pass, in dependency order,
        // once per render — Section 2 reads Section 1's already-derived Price/Pcs, so
        // Section 1 must go first.
        // Shared by every "3.x PD-Plan" NG-rate sub-block: NG [Pcs] = baseRow (Plan) ×
        // rate, %NG (the blank-label row right after ngLabel) = NG ÷ baseRow.
        //
        // The NG row itself is Plan-only (index 0) — the rate is a planning assumption,
        // so its real Actual (index 1, the Odoo defect count) is left untouched in place.
        // The %NG row below it IS derived on both sides: Excel computes it as a plain
        // ratio per column (BI31 = BI30/BI29, BJ31 = BJ30/BJ29), so Actual %NG divides
        // the real NG count by the real base count and never involves the rate.
        applyNgRate(allRows, baseRow, ngLabel, rate) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const ngLabels = Array.isArray(ngLabel) ? ngLabel : [ngLabel];
            const wantedLabels = ngLabels.map(normalizeLabel);
            // Callers with an unambiguous worksheet relationship can pass the NG row
            // itself. This prevents a generic label such as "NG" from binding to a
            // similarly named row in another item group.
            const ngRow = ngLabel && typeof ngLabel === 'object' && !Array.isArray(ngLabel)
                ? ngLabel
                : allRows.find(r => wantedLabels.includes(normalizeLabel(r.label)));
            if (!ngRow) return;
            // An NG row is always calculated, never entered. Mark it as derived before
            // resolving its dependencies so a malformed/missing companion %NG row can
            // never turn it into an editable field.
            ngRow.derived = true;
            if (!baseRow || baseRow.unit !== 'Pcs') return;
            const pctRow = allRows[allRows.indexOf(ngRow) + 1];

            const mulPlan = base => base != null ? base * rate : null;
            const divPlan = (a, b) => (b ? a / b : null);
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];

            ngRow.values.planOrg  = mulPlan(baseRow.values.planOrg);
            cols.forEach(col => {
                const basePcs = baseRow.values[col]?.[0] ?? null;
                const ngPlan  = mulPlan(basePcs);
                if (!ngRow.values[col])  ngRow.values[col]  = [null, null, null];
                ngRow.values[col][0]  = ngPlan;
            });

            const pctUnit = normalizeLabel(pctRow?.unit).replace(/\s/g, '');
            if (!pctRow || !pctUnit.startsWith('%ng')) return;
            pctRow.values.planOrg = divPlan(ngRow.values.planOrg, baseRow.values.planOrg);
            cols.forEach(col => {
                const basePcs = baseRow.values[col]?.[0] ?? null;
                const ngPlan  = ngRow.values[col]?.[0] ?? null;
                if (!pctRow.values[col]) pctRow.values[col] = [null, null, null];
                pctRow.values[col][0] = divPlan(ngPlan, basePcs);
                pctRow.values[col][1] = divPlan(ngRow.values[col]?.[1] ?? null, baseRow.values[col]?.[1] ?? null);
            });
            pctRow.derived = true; // already read-only via isPct(), marked for consistency
        },

        // Each database item owns one or more worksheet rows.  Its name appears only on
        // the first row, so a named header with Unit blank/Kgs can have its actual Pcs
        // value on the next blank-label row.  Resolve the Pcs row structurally rather
        // than assuming the named row itself carries the numeric value.
        pcsRowForItem(allRows, itemRow) {
            if (!itemRow) return null;
            if (itemRow.unit === 'Pcs') return itemRow;
            for (let i = allRows.indexOf(itemRow) + 1; i < allRows.length; i++) {
                if (allRows[i].unit === 'Pcs') return allRows[i];
                if (allRows[i].label) return null;
            }
            return null;
        },

        // Same structural walk as pcsRowForItem, but resolves an item's Baht row —
        // used for items where Baht is entered alongside Kgs/Pcs (e.g. Total used
        // (Good+Setup), PD-Plan (EN)) rather than always being the second row.
        bahtRowForItem(allRows, itemRow) {
            if (!itemRow) return null;
            if (itemRow.unit === 'Baht') return itemRow;
            for (let i = allRows.indexOf(itemRow) + 1; i < allRows.length; i++) {
                if (allRows[i].unit === 'Baht') return allRows[i];
                if (allRows[i].label) return null;
            }
            return null;
        },

        // General form of pcsRowForItem/bahtRowForItem — walks forward from any row
        // (not just an item's first row) to the next row carrying the given unit,
        // stopping at the next labeled row. Used for a unit that only ever trails
        // another derived row (e.g. Cost/Pcs right after a Baht row).
        rowAfterByUnit(allRows, anchor, unit) {
            if (!anchor) return null;
            for (let i = allRows.indexOf(anchor) + 1; i < allRows.length; i++) {
                if (allRows[i].unit === unit) return allRows[i];
                if (allRows[i].label) return null;
            }
            return null;
        },

        // Total NG is the plan/actual sum of every Pcs row whose label starts with NG.
        // It intentionally discovers the component rows from the sheet, so adding a new
        // NG line later cannot silently exclude it from the total.
        applyNgTotal(allRows) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const compactLabel = value => normalizeLabel(value).replace(/\s/g, '');
            const totalItemRow = allRows.find(r => compactLabel(r.label) === 'totalng(fm&tp&fi&other)');
            const totalRow = SalePdPlan.util.pcsRowForItem(allRows, totalItemRow);
            if (!totalRow) return;

            totalRow.derived = true;
            const ngRows = allRows.filter(r => {
                const label = normalizeLabel(r.label);
                return r !== totalRow && r.unit === 'Pcs' && (label === 'ng' || label.startsWith('ng '));
            });
            if (!ngRows.length) return;

            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];
            totalRow.values.planOrg = ngRows.reduce((sum, row) => add(sum, row.values.planOrg), null);
            cols.forEach(col => {
                if (!totalRow.values[col]) totalRow.values[col] = [null, null, null];
                totalRow.values[col][0] = ngRows.reduce((sum, row) => add(sum, row.values[col]?.[0] ?? null), null);
                totalRow.values[col][1] = ngRows.reduce((sum, row) => add(sum, row.values[col]?.[1] ?? null), null);
            });
            totalRow.values.diff = null;
            totalRow.values.diffPct = null;
        },

        // % NG per FM = Total NG ÷ (Total used (Good+Setup) [Pcs] +
        // PD-Plan (EN) [Pcs]). The denominator rows are supplied structurally by
        // deriveSection3, while this method discovers its output row by Unit so its
        // display label may remain blank, like the source worksheet.
        applyNgPerFm(allRows, totalUsedPcsRow, enPcsRow) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const compact = value => normalizeLabel(value).replace(/\s/g, '');
            const pctRow = allRows.find(r => compact(r.unit) === '%ngperfm');
            if (!pctRow) return;

            pctRow.derived = true;
            const totalNgRow = SalePdPlan.util.pcsRowForItem(
                allRows,
                allRows.find(r => compact(r.label) === 'totalng(fm&tp&fi&other)'));
            if (!totalNgRow || !totalUsedPcsRow || !enPcsRow) return;

            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const div = (a, b) => a != null && b ? a / b : null;
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];
            pctRow.values.planOrg = div(
                totalNgRow.values.planOrg,
                add(totalUsedPcsRow.values.planOrg, enPcsRow.values.planOrg));
            cols.forEach(col => {
                if (!pctRow.values[col]) pctRow.values[col] = [null, null, null];
                const denominator = add(totalUsedPcsRow.values[col]?.[0] ?? null, enPcsRow.values[col]?.[0] ?? null);
                pctRow.values[col][0] = div(totalNgRow.values[col]?.[0] ?? null, denominator);
                const actualDenominator = add(totalUsedPcsRow.values[col]?.[1] ?? null, enPcsRow.values[col]?.[1] ?? null);
                pctRow.values[col][1] = div(totalNgRow.values[col]?.[1] ?? null, actualDenominator);
            });
            pctRow.values.diff = null;
            pctRow.values.diffPct = null;
        },

        // Net Output = Total used (Good+Setup) [Pcs] + PD-Plan (EN) [Pcs] +
        // Less: Stock variance (By PD STD) + Less: Stock out other - Total NG.
        // Every input is optional and defaults to 0 when blank — Net Output only stays
        // blank ("–") when all five are unfilled, mirroring the null-safe add() pattern
        // used elsewhere in this file (e.g. applyNgTotal).
        netOutputValue(totalUsedPcs, enPcs, stockVariance, stockOutOther, totalNg) {
            if ([totalUsedPcs, enPcs, stockVariance, stockOutOther, totalNg].every(v => v == null)) return null;
            return (totalUsedPcs ?? 0) + (enPcs ?? 0) + (stockVariance ?? 0) + (stockOutOther ?? 0) - (totalNg ?? 0);
        },

        // Net Output [Baht] = "NG FM" Baht + "NG EN" Baht — both entered directly
        // (unlike the Pcs side, no further deduction here). Blank only when both
        // inputs are unfilled, same null-safe shape as netOutputValue.
        netOutputBahtValue(ngFmBaht, ngEnBaht) {
            if (ngFmBaht == null && ngEnBaht == null) return null;
            return (ngFmBaht ?? 0) + (ngEnBaht ?? 0);
        },

        applyNetOutput(allRows, totalUsedPcsRow, enPcsRow) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const byLabel = label => allRows.find(r => normalizeLabel(r.label) === normalizeLabel(label));
            const netOutputRow = SalePdPlan.util.pcsRowForItem(allRows, byLabel('Net Output'));
            if (!netOutputRow) return;

            netOutputRow.derived = true;
            const totalNgRow = SalePdPlan.util.pcsRowForItem(allRows, byLabel('Total NG (FM &TP&FI &Other)'));
            const stockVarianceRow = SalePdPlan.util.pcsRowForItem(allRows, byLabel('Less: Stock variance (By PD STD)'));
            const stockOutOtherRow = SalePdPlan.util.pcsRowForItem(allRows, byLabel('Less: Stock out other'));
            // Both come off PD's own stock reconciliation / scrap memos, not the ledger.
            SalePdPlan.util.markManualActual([stockVarianceRow, stockOutOtherRow]);
            if (!totalNgRow || !totalUsedPcsRow || !enPcsRow) return;

            const value = (totalUsed, en, variance, stockOut, totalNg) =>
                SalePdPlan.util.netOutputValue(totalUsed, en, variance, stockOut, totalNg);
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];
            netOutputRow.values.planOrg = value(
                totalUsedPcsRow.values.planOrg,
                enPcsRow.values.planOrg,
                stockVarianceRow?.values.planOrg ?? null,
                stockOutOtherRow?.values.planOrg ?? null,
                totalNgRow.values.planOrg);
            cols.forEach(col => {
                if (!netOutputRow.values[col]) netOutputRow.values[col] = [null, null, null];
                netOutputRow.values[col][0] = value(
                    totalUsedPcsRow.values[col]?.[0] ?? null,
                    enPcsRow.values[col]?.[0] ?? null,
                    stockVarianceRow?.values[col]?.[0] ?? null,
                    stockOutOtherRow?.values[col]?.[0] ?? null,
                    totalNgRow.values[col]?.[0] ?? null);
                netOutputRow.values[col][1] = value(
                    totalUsedPcsRow.values[col]?.[1] ?? null,
                    enPcsRow.values[col]?.[1] ?? null,
                    stockVarianceRow?.values[col]?.[1] ?? null,
                    stockOutOtherRow?.values[col]?.[1] ?? null,
                    totalNgRow.values[col]?.[1] ?? null);
            });
            netOutputRow.values.diff = null;
            netOutputRow.values.diffPct = null;
        },

        // Net Output [Baht] = "NG FM" Baht + "NG EN" Baht — both already-existing entered
        // fields (the monetary NG figures Accounting fills in directly), not the Pcs-side
        // Total used/PD-Plan (EN) rows. No new rows/units needed for this one.
        applyNetOutputBaht(allRows) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const byLabel = label => allRows.find(r => normalizeLabel(r.label) === normalizeLabel(label));
            const U = SalePdPlan.util;
            const netOutputBahtRow = U.bahtRowForItem(allRows, byLabel('Net Output'));
            if (!netOutputBahtRow) return;

            netOutputBahtRow.derived = true;
            const ngFmBahtRow = U.bahtRowForItem(allRows, byLabel('NG FM'));
            const ngEnBahtRow = U.bahtRowForItem(allRows, byLabel('NG EN'));

            const value = (fm, en) => U.netOutputBahtValue(fm, en);
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];
            netOutputBahtRow.values.planOrg = value(ngFmBahtRow?.values.planOrg ?? null, ngEnBahtRow?.values.planOrg ?? null);
            cols.forEach(col => {
                if (!netOutputBahtRow.values[col]) netOutputBahtRow.values[col] = [null, null, null];
                netOutputBahtRow.values[col][0] = value(
                    ngFmBahtRow?.values[col]?.[0] ?? null,
                    ngEnBahtRow?.values[col]?.[0] ?? null);
                netOutputBahtRow.values[col][1] = value(
                    ngFmBahtRow?.values[col]?.[1] ?? null,
                    ngEnBahtRow?.values[col]?.[1] ?? null);
            });
            netOutputBahtRow.values.diff = null;
            netOutputBahtRow.values.diffPct = null;
        },

        // Net Output [Cost/Pcs] = Net Output [Baht] ÷ Net Output [Pcs]. Net Output
        // [% Cost per unit/Price (FM)] = that Cost/Pcs ÷ Section 1's "SCS Part" Price/Pcs
        // (Sale Forecast's second triplet) — same shape as deriveSection2's own
        // %-ratio-against-Section-1 rows. Both resolved by walking forward from Net
        // Output's own rows (Cost/Pcs and %Cost trail Baht with no label of their own).
        applyNetOutputCost(allRows, netOutputRow, netOutputBahtRow, secs) {
            if (!netOutputRow || !netOutputBahtRow) return;
            const U = SalePdPlan.util;
            const costRow = U.rowAfterByUnit(allRows, netOutputBahtRow, 'Cost/Pcs');
            if (!costRow) return;

            const div = (a, b) => (b ? a / b : null);
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];
            costRow.derived = true;
            costRow.values.planOrg = div(netOutputBahtRow.values.planOrg, netOutputRow.values.planOrg);
            cols.forEach(col => {
                const b = netOutputBahtRow.values[col] || [null, null, null];
                const p = netOutputRow.values[col] || [null, null, null];
                costRow.values[col] = [div(b[0], p[0]), div(b[1], p[1]), null];
            });

            const pctRow = U.rowAfterByUnit(allRows, costRow, '% Cost per unit/Price (FM)');
            const scsPart = U.section1Triplets(secs[0]?.rows || [])[1]; // "SCS Part"
            if (!pctRow || !scsPart) return;
            const [, , scsPrice] = scsPart;
            pctRow.derived = true;
            pctRow.values.planOrg = div(costRow.values.planOrg, scsPrice.values.planOrg);
            cols.forEach(col => {
                const c = costRow.values[col] || [null, null, null];
                const pr = scsPrice.values[col] || [null, null, null];
                pctRow.values[col] = [div(c[0], pr[0]), div(c[1], pr[1]), null];
            });
        },

        // Section 3's own "Total" row group — Total [Pcs] = Purchase FG [Pcs] + Net
        // Output [Pcs], Total [Baht] = Purchase FG [Baht] + Net Output [Baht], Total
        // [Cost/Pcs] = Total [Baht] ÷ Total [Pcs]. Resolved by walking forward from Net
        // Output's own group to the next labeled row, not by label text — "Total" is
        // reused verbatim by several other categories in this workbook.
        // Returns the resolved Cost/Pcs row so applySection3CostRatio can chain off it.
        applySection3Total(allRows, netOutputRow, netOutputBahtRow) {
            if (!netOutputRow || !netOutputBahtRow) return null;
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const byLabel = label => allRows.find(r => normalizeLabel(r.label) === normalizeLabel(label));
            const U = SalePdPlan.util;

            let totalPcsRow = null;
            for (let i = allRows.indexOf(netOutputRow) + 1; i < allRows.length; i++) {
                if (allRows[i].label) { totalPcsRow = allRows[i]; break; }
            }
            if (!totalPcsRow || totalPcsRow.kind !== 'total') return null;
            const totalBahtRow = U.bahtRowForItem(allRows, totalPcsRow);
            if (!totalBahtRow) return null;
            const totalCostRow = U.rowAfterByUnit(allRows, totalBahtRow, 'Cost/Pcs');

            const purchaseFgItemRow = byLabel('Purchase FG');
            const purchaseFgPcsRow = U.pcsRowForItem(allRows, purchaseFgItemRow);
            const purchaseFgBahtRow = U.bahtRowForItem(allRows, purchaseFgItemRow);

            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const div = (a, b) => (b ? a / b : null);
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];

            totalPcsRow.derived = true;
            totalBahtRow.derived = true;
            totalPcsRow.values.planOrg = add(purchaseFgPcsRow?.values.planOrg ?? null, netOutputRow.values.planOrg);
            totalBahtRow.values.planOrg = add(purchaseFgBahtRow?.values.planOrg ?? null, netOutputBahtRow.values.planOrg);
            cols.forEach(col => {
                if (!totalPcsRow.values[col]) totalPcsRow.values[col] = [null, null, null];
                if (!totalBahtRow.values[col]) totalBahtRow.values[col] = [null, null, null];
                totalPcsRow.values[col][0] = add(purchaseFgPcsRow?.values[col]?.[0] ?? null, netOutputRow.values[col]?.[0] ?? null);
                totalBahtRow.values[col][0] = add(purchaseFgBahtRow?.values[col]?.[0] ?? null, netOutputBahtRow.values[col]?.[0] ?? null);
                totalPcsRow.values[col][1] = add(purchaseFgPcsRow?.values[col]?.[1] ?? null, netOutputRow.values[col]?.[1] ?? null);
                totalBahtRow.values[col][1] = add(purchaseFgBahtRow?.values[col]?.[1] ?? null, netOutputBahtRow.values[col]?.[1] ?? null);
            });
            totalPcsRow.values.diff = null;
            totalPcsRow.values.diffPct = null;
            totalBahtRow.values.diff = null;
            totalBahtRow.values.diffPct = null;

            if (totalCostRow) {
                totalCostRow.derived = true;
                totalCostRow.values.planOrg = div(totalBahtRow.values.planOrg, totalPcsRow.values.planOrg);
                cols.forEach(col => {
                    const b = totalBahtRow.values[col] || [null, null, null];
                    const p = totalPcsRow.values[col] || [null, null, null];
                    totalCostRow.values[col] = [div(b[0], p[0]), div(b[1], p[1]), null];
                });
            }
            return totalCostRow;
        },

        // Section 3's trailing "% Per cost mat /Selling price" = Total [Cost/Pcs] ÷ Sale
        // Forecast's own Total [Price/Pcs] (Section 1's last triplet). Resolved as the row
        // immediately after Total's Cost/Pcs (kind:"metric", blank label/unit — the only
        // row left in the group, so no unit/label match is needed to find it).
        applySection3CostRatio(allRows, totalCostRow, secs) {
            if (!totalCostRow) return;
            const metricRow = allRows[allRows.indexOf(totalCostRow) + 1];
            if (!metricRow || metricRow.kind !== 'metric') return;

            const U = SalePdPlan.util;
            const triplets = U.section1Triplets(secs[0]?.rows || []);
            const saleTotal = triplets[triplets.length - 1]; // Sale Forecast's own "Total"
            if (!saleTotal || saleTotal[0].kind !== 'total') return;
            const [, , saleTotalPrice] = saleTotal;

            const div = (a, b) => (b ? a / b : null);
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];
            metricRow.derived = true;
            metricRow.values.planOrg = div(totalCostRow.values.planOrg, saleTotalPrice.values.planOrg);
            cols.forEach(col => {
                const c = totalCostRow.values[col] || [null, null, null];
                const pr = saleTotalPrice.values[col] || [null, null, null];
                metricRow.values[col] = [div(c[0], pr[0]), div(c[1], pr[1]), null];
            });
        },

        // Section 3, "3.1 PD-Plan (FM)" — Total used (Good+Setup) [Kgs] = PD output
        // (Good+NG) + Setup (both Plan and Actual — a genuine additive total); NG FM =
        // Total used (Good+Setup) Pcs (the blank-label Pcs row right after it) × 0.7% via
        // util.applyNgRate. Matched by exact label text (each unique workbook-wide), not
        // structural position.
        //
        // "3.2 PD-Plan (EN)" — same NG-rate shape: NG EN = PD-Plan (EN) Pcs (the
        // blank-label Pcs row right after that sub-header) × 0.56%.
        deriveSection3(secs) {
            const U = SalePdPlan.util;
            // Keeps kind:"sub" rows (e.g. the "3.2 PD-Plan (EN)" header) — several NG-rate
            // anchors are sub-headers, only true spacer rows are dead weight here.
            const allRows = secs.flatMap(s => s.rows.filter(r => r.kind !== 'spacer'));
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const byLabel = (...labels) => {
                const wanted = labels.map(normalizeLabel);
                return allRows.find(r => wanted.includes(normalizeLabel(r.label)));
            };
            const byLabelContaining = label => {
                const wanted = normalizeLabel(label);
                return allRows.find(r => normalizeLabel(r.label).includes(wanted));
            };
            // Walks forward from an anchor row to the nearest Pcs row within the same
            // item group — some anchors (e.g. "3.2 PD-Plan (EN)") carry an extra
            // blank-label Kgs row between the header and its Pcs row, so a flat +1 isn't
            // reliable. Stops (returns null) if it hits another labeled row first.
            const pcsAfter = anchor => {
                if (!anchor) return null;
                for (let i = allRows.indexOf(anchor) + 1; i < allRows.length; i++) {
                    if (allRows[i].unit === 'Pcs') return allRows[i];
                    if (allRows[i].label) return null;
                }
                return null;
            };
            const pcsAtOrAfter = anchor => anchor?.unit === 'Pcs' ? anchor : pcsAfter(anchor);
            // Rework/Hold blocks have a stable worksheet shape: blank-label Pcs directly
            // before their NG row. Resolving from the NG row avoids coupling the formula
            // to a long category title that Accounting can rename independently.
            const pcsBefore = anchor => {
                if (!anchor) return null;
                for (let i = allRows.indexOf(anchor) - 1; i >= 0; i--) {
                    if (allRows[i].unit === 'Pcs') return allRows[i];
                    if (allRows[i].label) return null;
                }
                return null;
            };
            const rowBefore = (anchor, predicate) => {
                if (!anchor) return null;
                for (let i = allRows.indexOf(anchor) - 1; i >= 0; i--) {
                    if (predicate(allRows[i])) return allRows[i];
                }
                return null;
            };

            const pdOutputRow  = byLabel('PD output (Good+NG)');
            const setupRow     = byLabel('Setup');
            const totalUsedRow = byLabel('Total used (Good+Setup)');
            const totalUsedPcsRow = pcsAtOrAfter(totalUsedRow);
            const enPcsRow = pcsAtOrAfter(byLabel('3.2 PD-Plan (EN)'));
            if (pdOutputRow && setupRow && totalUsedRow) {
                const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
                const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];

                // Total used — a genuine additive bookkeeping total, so both Plan and
                // Actual are summed (in place, so any stored %-Per-Plan fallback survives).
                totalUsedRow.values.planOrg = add(pdOutputRow.values.planOrg, setupRow.values.planOrg);
                cols.forEach(col => {
                    const a = pdOutputRow.values[col] || [null, null, null];
                    const b = setupRow.values[col]    || [null, null, null];
                    if (!totalUsedRow.values[col]) totalUsedRow.values[col] = [null, null, null];
                    totalUsedRow.values[col][0] = add(a[0], b[0]);
                    totalUsedRow.values[col][1] = add(a[1], b[1]);
                });
                totalUsedRow.values.diff = null;
                totalUsedRow.values.diffPct = null;
                totalUsedRow.derived = true;

                U.applyNgRate(allRows, totalUsedPcsRow, 'NG FM', 0.007);
            }

            U.applyNgRate(allRows, enPcsRow, 'NG EN', 0.0056);
            U.applyNgRate(allRows, pcsAtOrAfter(byLabel('PD-Plan (TP)', '3.3 PD-Plan (TP)')), 'NG TP', 0.0003);
            U.applyNgRate(allRows, pcsAtOrAfter(byLabelContaining('PD-Plan (CT)')), 'NG CT', 0.0121);
            const fiPcsRow = pcsAtOrAfter(byLabelContaining('PD-Plan (FI)'));
            const ngFiRow = byLabel('NG FI');
            const ngReworkRow = byLabel('NG Rework');
            U.applyNgRate(allRows, fiPcsRow, ngFiRow, 0.0062);
            U.applyNgRate(allRows, pcsBefore(ngReworkRow), ngReworkRow, 0.5);
            // The Hold NG line is the final generic "NG" Pcs row before Total NG.
            // Resolve it structurally so it stays tied to its own blank-label Pcs base
            // even if a user renames the Hold header or adds another NG row elsewhere.
            const holdNgRow = rowBefore(
                byLabel('Total NG (FM &TP&FI &Other)'),
                row => row.unit === 'Pcs' && normalizeLabel(row.label) === 'ng');
            const reworkPcsRow = pcsBefore(ngReworkRow);
            const holdPcsRow = pcsBefore(holdNgRow);
            U.applyNgRate(allRows, holdPcsRow, holdNgRow, 0.1);

            // FI Actuals arrive as source figures. Rework/Hold are deductions, so keep
            // each source value separately and calculate the displayed FI balances from
            // it on every render: FI Pcs = FI Pcs - Rework Pcs - Hold Pcs; NG FI follows
            // the same rule with the three NG rows. The three NG source figures are
            // manually editable in Edit Actual; the adjusted FI NG stays calculated.
            const fiActualRows = [fiPcsRow, ngFiRow, ngReworkRow, holdNgRow].filter(Boolean);
            const actualCols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];
            const captureActualSource = row => {
                row.actualSource ??= {};
                actualCols.forEach(col => {
                    if (!Object.prototype.hasOwnProperty.call(row.actualSource, col)) {
                        row.actualSource[col] = row.values[col]?.[1] ?? null;
                    }
                });
            };
            fiActualRows.forEach(captureActualSource);
            [ngFiRow, ngReworkRow, holdNgRow].filter(Boolean)
                .forEach(row => { row.actualEntryUsesSource = true; });

            const sourceActual = (row, col) => {
                if (!row) return null;
                return Object.prototype.hasOwnProperty.call(row.actualSource || {}, col)
                    ? row.actualSource[col]
                    : (row.values[col]?.[1] ?? null);
            };
            const deduct = (source, rework, hold) =>
                (source == null && rework == null && hold == null)
                    ? null
                    : (source ?? 0) - (rework ?? 0) - (hold ?? 0);
            actualCols.forEach(col => {
                if (fiPcsRow) {
                    if (!fiPcsRow.values[col]) fiPcsRow.values[col] = [null, null, null];
                    fiPcsRow.values[col][1] = deduct(
                        sourceActual(fiPcsRow, col),
                        reworkPcsRow?.values[col]?.[1] ?? null,
                        holdPcsRow?.values[col]?.[1] ?? null);
                }
                if (ngFiRow) {
                    if (!ngFiRow.values[col]) ngFiRow.values[col] = [null, null, null];
                    ngFiRow.values[col][1] = deduct(
                        sourceActual(ngFiRow, col),
                        sourceActual(ngReworkRow, col),
                        sourceActual(holdNgRow, col));
                }
            });
            // Re-run the three rate helpers so their Actual %NG rows reflect the adjusted
            // NG FI while preserving the raw Actual source entries above.
            U.applyNgRate(allRows, fiPcsRow, ngFiRow, 0.0062);
            U.applyNgRate(allRows, reworkPcsRow, ngReworkRow, 0.5);
            U.applyNgRate(allRows, holdPcsRow, holdNgRow, 0.1);
            U.applyNgTotal(allRows);
            U.applyNgPerFm(allRows, totalUsedPcsRow, enPcsRow);
            U.applyNetOutput(allRows, totalUsedPcsRow, enPcsRow);
            U.applyNetOutputBaht(allRows);

            // No Odoo/system feed can supply PD output quantities for these three items —
            // Accounting keys them in by hand every month. Mark the whole item group (not
            // just the Pcs row) editable, same pattern as the Materials rows in
            // deriveSection4.
            U.markManualActual(U.itemRowGroup(allRows, byLabel('3.2 PD-Plan (EN)')));
            U.markManualActual(U.itemRowGroup(allRows, byLabelContaining('Hold')));
            // "3.6 Plan Rework" and its NG Rework row are NOT marked manual: both Actuals
            // come from Odoo via the OdooMrpProductionLogNote source (the FI MOs whose
            // log_note says งานล้าง — see SyncPdPlanActual.cs). Their Plan sides stay as
            // they were: Plan Rework Pcs is keyed in, NG Rework Plan is applyNgRate's ×50%,
            // and %NG Rework Actual now divides the synced NG by the synced Pcs base.

            const netOutputItemRow = byLabel('Net Output');
            const netOutputRow = U.pcsRowForItem(allRows, netOutputItemRow);
            const netOutputBahtRow = U.bahtRowForItem(allRows, netOutputItemRow);
            U.applyNetOutputCost(allRows, netOutputRow, netOutputBahtRow, secs);
            const totalCostRow = U.applySection3Total(allRows, netOutputRow, netOutputBahtRow);
            U.applySection3CostRatio(allRows, totalCostRow, secs);
        },

        // ── shared roll-forward/derived-cell helpers (Sections 4-6) ──────
        // Every Section 4-6 derived cell is computed twice per render — once for Plan
        // (index 0) and once for Actual (index 1) — from the same expression, because the
        // source workbook derives its Actual column by copying the Plan formula and only
        // shifting the column reference (BI→BJ). See setDerived. Matching is structural
        // (label/unit), never by R — mirroring deriveSection1-3.

        // Label key: collapses whitespace, strips a leading "-"/"–" bullet, lowercases —
        // so "-Ending materials" and "Ending materials" resolve to the same anchor.
        rowKey(value) { return String(value || '').replace(/\s+/g, ' ').trim().replace(/^[-–\s]+/, '').toLowerCase(); },

        // First row in `rows` whose key matches any of `labels` (dash/space/case-tolerant).
        byKeyIn(rows, labels) {
            const wanted = labels.map(SalePdPlan.util.rowKey);
            return rows.find(r => wanted.includes(SalePdPlan.util.rowKey(r.label))) || null;
        },

        // itemRow → its row carrying `unit` (itemRow itself, else the nearest blank-label
        // row after it, stopping at the next labeled row). Generalises pcsRowForItem/
        // bahtRowForItem to any unit (Kgs, Cost/Kgs, …).
        unitRowForItem(rows, itemRow, unit) {
            if (!itemRow) return null;
            if (itemRow.unit === unit) return itemRow;
            for (let i = rows.indexOf(itemRow) + 1; i < rows.length; i++) {
                if (rows[i].unit === unit) return rows[i];
                if (rows[i].label) return null;
            }
            return null;
        },

        // Plan value of a source row for a period key ('planOrg' or 'w1'..'lastM').
        planOf(row, key) {
            if (!row) return null;
            return key === 'planOrg' ? (row.values.planOrg ?? null) : (row.values[key]?.[0] ?? null);
        },

        // Actual counterpart of planOf — slot [1] of the period triple. "Before Revised"
        // (planOrg) is a Plan-only baseline with no Actual column in the source workbook,
        // so it resolves to null and an Actual pass over it yields null throughout.
        actualOf(row, key) {
            if (!row) return null;
            return key === 'planOrg' ? null : (row.values[key]?.[1] ?? null);
        },

        // Writes a computed cell across planOrg + every period column, for BOTH the Plan
        // (index 0) and Actual (index 1) slots, then marks the row derived (read-only) and
        // clears Diff/DiffPct. No-op if row missing.
        //
        // `fn(key, get)` must read every source row through the `get` it is handed rather
        // than closing over planOf directly — that is what lets one expression compute
        // Plan on the first pass and Actual on the second, which is precisely how the
        // source workbook derives its Actual column (same formula, BI→BJ).
        setDerived(row, fn) {
            if (!row) return;
            const U = SalePdPlan.util;
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];
            row.derived = true;
            row.values.planOrg = fn('planOrg', U.planOf);
            cols.forEach(col => {
                if (!row.values[col]) row.values[col] = [null, null, null];
                row.values[col][0] = fn(col, U.planOf);
                row.values[col][1] = fn(col, U.actualOf);
            });
            row.values.diff = null;
            row.values.diffPct = null;
        },

        // Rows whose Actual no Odoo query can supply — physical stock counts, memo-driven
        // adjustments, and OT (which comes off the OT sheet, not the ledger). They get an
        // input in the Actual column instead of a read-only cell. Tagged by whichever
        // derive pass already resolves the row structurally (see the markManualActual
        // calls in deriveSection3/4/5) so no hardcoded R or label list is needed here.
        markManualActual(rows) {
            rows.filter(Boolean).forEach(r => { r.manualActual = true; });
        },

        // markManualActual for a row whose Plan is a formula: the Actual input is gated on
        // the row not being derived as well, so both flags have to be set (see
        // util.editableActual). Only the Actual opens up — the Plan cell stays computed.
        markManualActualOnDerived(rows) {
            rows.filter(Boolean).forEach(r => {
                r.manualActual = true;
                r.actualDespiteDerived = true;
            });
        },

        // An item row plus its blank-label detail rows (e.g. "Add/Less: Stock adj" and the
        // Baht row under it), stopping at the next labeled row.
        itemRowGroup(rows, itemRow) {
            if (!itemRow) return [];
            const out = [itemRow];
            for (let i = rows.indexOf(itemRow) + 1; i < rows.length; i++) {
                if (rows[i].label) break;
                out.push(rows[i]);
            }
            return out;
        },

        // Hand-keyed Actuals live in state.actuals (keyed "<r>:a:<tab>") rather than in
        // row.values, so a full re-render can rebuild them. Push them into the period
        // triple before deriveAll runs, so every derived Actual downstream sees them.
        applyManualActuals(secs) {
            const S = SalePdPlan.state;
            const tabForCol = { w1: '0', w2: '1', w3: '2', w4: '3', m: 'm' };
            secs.forEach(sec => sec.rows.forEach(row => {
                Object.entries(tabForCol).forEach(([col, tab]) => {
                    const raw = S.actuals[row.r + ':a:' + tab];
                    if (raw == null) return;
                    if (!row.values[col]) row.values[col] = [null, null, null];
                    const value = raw === '' ? null : SalePdPlan.util.parseNum(raw);
                    if (row.actualEntryUsesSource) {
                        row.actualSource ??= {};
                        row.actualSource[col] = value;
                    }
                    row.values[col][1] = value;
                });
            }));
        },

        // Actual counterpart of planVal — resolved display/number for the active tab.
        actualVal(row) {
            const key = row.r + ':a:' + SalePdPlan.state.tab;
            const hasEdit = Object.prototype.hasOwnProperty.call(SalePdPlan.state.actuals, key);
            const e = SalePdPlan.state.actuals[key];
            const tab = SalePdPlan.state.tab;
            const col = (tab === 'm' || tab === 'cmp') ? 'm' : 'w' + (Number(tab) + 1);
            const base = row.actualEntryUsesSource
                ? (row.actualSource?.[col] ?? null)
                : SalePdPlan.util.period(row)[1];
            return {
                key,
                display: hasEdit ? e : SalePdPlan.util.fmtInt(base),
                num: hasEdit ? (e === '' ? null : SalePdPlan.util.parseNum(e)) : base
            };
        },

        // An opening-balance row has no Actual of its own: the period starts wherever the
        // plan says it starts, so the workbook just mirrors Plan into Actual (BJ67=BI67,
        // BJ95=BI95, BJ105=BI105, BJ169=BI169, …). Deliberately does NOT mark the row
        // derived — these stay editable inputs. Call it before anything that consumes
        // their Actual, or the dependants compute against a null.
        mirrorPlanToActual(rows) {
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];
            rows.filter(Boolean).forEach(row => cols.forEach(col => {
                if (!row.values[col]) row.values[col] = [null, null, null];
                row.values[col][1] = row.values[col][0];
            }));
        },

        // Weekly stock roll-forward: only Week 1's Beginning is entered by hand — each
        // later week carries in the prior week's Ending, so Beginning[wN] = Ending[wN-1]
        // and Ending[wN] = Beginning[wN] + incFn(wN). Runs the Plan (slot 0) and Actual
        // (slot 1) passes independently, each sequential w1→w4, and OVERWRITES only the
        // week columns — planOrg / Month Total / lastM keep the standalone Ending formula
        // setDerived already wrote. Tags Week 2-4 Beginning `autoCols` so the renderer
        // shows them read-only instead of as inputs. Call after setDerived(endRow, …).
        rollForwardWeeks(beginRow, endRow, incFn) {
            if (!beginRow || !endRow) return;
            const U = SalePdPlan.util;
            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const weeks = ['w1', 'w2', 'w3', 'w4'];
            [[0, U.planOf], [1, U.actualOf]].forEach(([slot, P]) => {
                weeks.forEach((col, i) => {
                    if (!beginRow.values[col]) beginRow.values[col] = [null, null, null];
                    if (!endRow.values[col])   endRow.values[col]   = [null, null, null];
                    if (i > 0) beginRow.values[col][slot] = endRow.values[weeks[i - 1]][slot];
                    endRow.values[col][slot] = add(beginRow.values[col][slot], incFn(col, P));
                });
            });
            beginRow.autoCols = ['w2', 'w3', 'w4'];
        },

        // Section 4 · Materials (Excel rows 66-91) + Inventory WIP/FG (93-123). Depends on
        // Sections 1-3 (reads Sale totals, Purchase FG, Net Output). Resolves everything
        // inside the Materials category by label/unit, reaching cross-section only for the
        // few explicit references (all unique workbook-wide).
        deriveSection4(secs) {
            const U = SalePdPlan.util;
            const allRows = secs.flatMap(s => s.rows.filter(r => r.kind !== 'spacer'));
            // The Materials category owns both the raw-material roll-forward and the
            // Inventory WIP/FG block; scope intra-section lookups to it so labels that
            // repeat elsewhere (e.g. "-Less: Used in Month" also in Stock Tool) can't bind
            // across categories.
            const matSec = secs.find(s => s.rows.some(r => ['ending materials', 'stock beginning (erp)'].includes(U.rowKey(r.label))));
            if (!matSec) return;
            const mat = matSec.rows.filter(r => r.kind !== 'spacer');
            // Every setDerived callback below takes its own `P` getter (Plan on one pass,
            // Actual on the next). PLAN is only for the handful of reads outside a
            // callback, where the Plan side is meant explicitly.
            const PLAN = U.planOf;
            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const div = (a, b) => (b ? a / b : null);
            const neg = v => v == null ? null : -v;

            // Cross-section anchors (unique labels → search the full flattened list).
            const s1 = U.section1Triplets(secs[0]?.rows || []);
            const saleTotal = s1.length ? s1[s1.length - 1] : null;
            const saleTotalPcs = saleTotal ? saleTotal[0] : null;
            const saleTotalBaht = saleTotal ? saleTotal[1] : null;
            const purchaseItem = U.byKeyIn(allRows, ['purchase fg']);
            const purchaseFgPcs = U.pcsRowForItem(allRows, purchaseItem);
            const netOutputItem = U.byKeyIn(allRows, ['net output']);
            const netOutputPcs = U.pcsRowForItem(allRows, netOutputItem);
            const netOutputBaht = U.bahtRowForItem(allRows, netOutputItem);
            const totalUsedKgs = U.unitRowForItem(allRows, U.byKeyIn(allRows, ['total used (good+setup)']), 'Kgs');
            const enKgs = U.unitRowForItem(allRows, U.byKeyIn(allRows, ['3.2 pd-plan (en)']), 'Kgs');

            // ── Raw-material roll-forward (Kgs & Baht) ──────────────────────
            const beginItem = U.byKeyIn(mat, ['beginning raw material']);
            const addPdItem = U.byKeyIn(mat, ['add: purchase in month pd']);
            const addEngItem = U.byKeyIn(mat, ['add: purchase in month engineer']);
            const usedItem = U.byKeyIn(mat, ['less: used in month']);
            const endItem = U.byKeyIn(mat, ['ending materials']);
            const kgs = it => U.unitRowForItem(mat, it, 'Kgs');
            const baht = it => U.unitRowForItem(mat, it, 'Baht');

            // Beginning's Actual now comes from a real Odoo sync
            // (OdooStockValuationBeginningBalance) — no longer mirrored from Plan here.
            // Ending (below) reads Beginning's Actual as synced.

            // Week 1 begins from the prior month's ending balance (the equivalent of
            // its Week 4). When no prior period exists, retain the entered opening value
            // so the first period can still be initialized.
            const carryPriorMonthEnding = (beginRow, endRow) => {
                if (!beginRow || !endRow) return;
                if (!beginRow.values.w1) beginRow.values.w1 = [null, null, null];
                const previousEnd = endRow.values.lastM || [null, null, null];
                [0, 1].forEach(slot => {
                    if (previousEnd[slot] != null) beginRow.values.w1[slot] = previousEnd[slot];
                });
            };

            // Month Total is a reporting view: Beginning is Week 1, Ending is Week 4,
            // and every movement is the sum of Weeks 1-4.
            const setMonthFromWeeks = (row, valueForSlot) => {
                if (!row) return;
                if (!row.values.m) row.values.m = [null, null, null];
                [0, 1].forEach(slot => { row.values.m[slot] = valueForSlot(slot); });
            };
            const weekSum = (row, slot) => ['w1', 'w2', 'w3', 'w4']
                .reduce((sum, col) => add(sum, row?.values[col]?.[slot] ?? null), null);

            const usedKgs = kgs(usedItem), usedBaht = baht(usedItem);
            // Less: Used = −(Total used (Good+Setup) Kgs + PD-Plan (EN) Kgs) ; Baht = −Net Output Baht.
            U.setDerived(usedKgs, (k, P) => neg(add(P(totalUsedKgs, k), P(enKgs, k))));
            U.setDerived(usedBaht, (k, P) => neg(P(netOutputBaht, k)));

            const endKgs = kgs(endItem), endBaht = baht(endItem);
            // Ending = Beginning + Add(PD) + Add(Engineer) + Used  (Used already negative).
            U.setDerived(endKgs, (k, P) => add(add(P(kgs(beginItem), k), P(kgs(addPdItem), k)), add(P(usedKgs, k), P(kgs(addEngItem), k))));
            U.setDerived(endBaht, (k, P) => add(add(P(baht(beginItem), k), P(baht(addPdItem), k)), add(P(usedBaht, k), P(baht(addEngItem), k))));
            // Weekly carry-in: Week 1 is seeded from the prior month's Ending, then
            // Beginning[w2..w4] = prior week's Ending. The increment is Add(PD)+Add(Engineer)+Used
            // (Used already negative) — the same terms the Ending formula above sums onto
            // Beginning. Overwrites the week columns setDerived just wrote with the chained
            // sequence; the Month Total is then replaced with its reporting formula below.
            const incKgs  = (k, P) => add(add(P(kgs(addPdItem), k), P(kgs(addEngItem), k)), P(usedKgs, k));
            const incBaht = (k, P) => add(add(P(baht(addPdItem), k), P(baht(addEngItem), k)), P(usedBaht, k));
            carryPriorMonthEnding(kgs(beginItem), endKgs);
            carryPriorMonthEnding(baht(beginItem), endBaht);
            U.rollForwardWeeks(kgs(beginItem), endKgs, incKgs);
            U.rollForwardWeeks(baht(beginItem), endBaht, incBaht);
            [kgs(beginItem), baht(beginItem)].forEach(row =>
                setMonthFromWeeks(row, slot => row.values.w1?.[slot] ?? null));
            [kgs(addPdItem), baht(addPdItem), kgs(addEngItem), baht(addEngItem), usedKgs, usedBaht].forEach(row =>
                setMonthFromWeeks(row, slot => weekSum(row, slot)));
            [endKgs, endBaht].forEach(row =>
                setMonthFromWeeks(row, slot => row.values.w4?.[slot] ?? null));
            // Cost/Kgs = Ending Baht ÷ Ending Kgs.
            U.setDerived(U.unitRowForItem(mat, endItem, 'Cost/Kgs'), (k, P) => div(P(endBaht, k), P(endKgs, k)));
            // % Stock Materials per sale = Ending Baht ÷ Sale total Baht — the denominator
            // is the *Plan* Baht on both passes, matching Excel's BJ80 = BJ78/BI13 (the
            // Actual stock is measured against the sale plan, as the row label implies).
            U.setDerived(U.byKeyIn(mat, ['% stock materials per sale']), (k, P) => div(P(endBaht, k), PLAN(saleTotalBaht, k)));

            // ── Detail Stock RM: Total Kgs/Baht = Location Store + Location FM/TP + VAVE/Dead stock ──
            const rmTotalItem = U.byKeyIn(mat, ['total']); // the only bare "Total" inside Materials
            const rmParts = ['location store', 'location fm/tp', 'vave/dead stock'];
            const rmSum = unit => (k, P) => rmParts.reduce((acc, lbl) => add(acc, P(U.unitRowForItem(mat, U.byKeyIn(mat, [lbl]), unit), k)), null);
            U.setDerived(U.unitRowForItem(mat, rmTotalItem, 'Kgs'), rmSum('Kgs'));
            U.setDerived(U.unitRowForItem(mat, rmTotalItem, 'Baht'), rmSum('Baht'));

            // Stock adj comes from approval memos, and the RM location split is a physical
            // count — neither is derivable from the ledger.
            U.markManualActual(U.itemRowGroup(mat, U.byKeyIn(mat, ['add/less: stock adj'])));
            rmParts.forEach(lbl => U.markManualActual(U.itemRowGroup(mat, U.byKeyIn(mat, [lbl]))));

            // ── Inventory WIP/FG (all Pcs) ─────────────────────────────────
            const invRow = lbl => U.unitRowForItem(mat, U.byKeyIn(mat, [lbl]), 'Pcs');
            const stockBeginRow = invRow('stock beginning (erp)');   // input (kept editable)
            const addPurchaseFgRow = invRow('add : purchase fg');
            const addPdOutputRow = invRow('add : pd output');
            const totalInvRow = invRow('total inventory for sale');
            const lessSaleRow = invRow('less : sale in month');
            // "Less : Adj.Stock" carries no unit in the sheet (unit ""), so invRow's Pcs
            // lookup can't reach it — grab the item row itself. Excel's Ending Inventory =
            // SUM(Total Inv .. Adj.Stock), so omitting it inflates Ending and the % below.
            const adjStockRow = U.byKeyIn(mat, ['less : adj.stock']);
            const endingInvRow = invRow('ending inventory (erp)');
            // Its own item, not a Pcs-unit sibling of another item — this is a % row, so
            // invRow's hardcoded Pcs lookup would only work by coincidence (and breaks the
            // moment its Unit is corrected away from "Pcs" to an actual percent unit).
            const pctEndingRow = U.byKeyIn(mat, ['% ending inventory /sale plan (qty)']);
            const stockCountRow = invRow('stock count');
            const stockDiffRow = invRow('stock diff');               // input (kept editable)
            const totalWipRow = invRow('total wip');
            const totalFgRow = invRow('total fg');
            const totalWipFgRow = invRow('total wip & fg');
            const detailHeader = U.byKeyIn(mat, ['detail stock ending (stock count)']);

            // Sum every Pcs row strictly between two anchors — discovers WIP/FG component
            // lines from the sheet so a newly added line is included automatically.
            const pcsRowsBetween = (startRow, endRow) => {
                if (!startRow || !endRow) return [];
                const lo = mat.indexOf(startRow), hi = mat.indexOf(endRow);
                if (lo < 0 || hi < 0) return [];
                return mat.slice(lo + 1, hi).filter(r => r.unit === 'Pcs');
            };
            const sumPcsBetween = (startRow, endRow) => (k, P) =>
                pcsRowsBetween(startRow, endRow).reduce((s, r) => add(s, P(r, k)), null);

            // Opening balances first — Total Inventory and Stock Count read their Actual.
            U.mirrorPlanToActual([stockBeginRow, stockDiffRow]);

            // Week 1 Stock Beginning (ERP) opens on last month's Ending Inventory (ERP)
            // Actual — the stock carried into the new month. That last-month actual isn't
            // on file yet (PD Plan has no Actual persistence; endingInvRow.lastM[1] is
            // null), so today the cell just stays an editable blank input; it pre-fills
            // automatically once that value exists. Weeks 2-4 carry Week 1 forward
            // unchanged — one opening stock for the whole month — rendered read-only via
            // autoCols. Runs before the Inventory chain so Total Inventory / Ending
            // Inventory below compute off the carried-forward Beginning.
            if (stockBeginRow) {
                const lastEndingInvActual = endingInvRow?.values?.lastM?.[1] ?? null;
                if (!stockBeginRow.values.w1) stockBeginRow.values.w1 = [null, null, null];
                if (stockBeginRow.values.w1[0] == null && lastEndingInvActual != null) {
                    stockBeginRow.values.w1[0] = lastEndingInvActual;
                    stockBeginRow.values.w1[1] = lastEndingInvActual;
                }
                ['w2', 'w3', 'w4'].forEach(col => {
                    if (!stockBeginRow.values[col]) stockBeginRow.values[col] = [null, null, null];
                    stockBeginRow.values[col][0] = stockBeginRow.values.w1[0];
                    stockBeginRow.values[col][1] = stockBeginRow.values.w1[1];
                });
                stockBeginRow.autoCols = ['w2', 'w3', 'w4'];
            }

            U.setDerived(addPurchaseFgRow, (k, P) => P(purchaseFgPcs, k));
            U.setDerived(addPdOutputRow, (k, P) => P(netOutputPcs, k));
            U.setDerived(totalInvRow, (k, P) => add(add(P(stockBeginRow, k), P(addPurchaseFgRow, k)), P(addPdOutputRow, k)));
            U.setDerived(lessSaleRow, (k, P) => neg(P(saleTotalPcs, k)));
            // Ending Inventory rounds both sides (Excel ROUND); leaves the value null-safe.
            U.setDerived(endingInvRow, (k, P) => { const t = add(add(P(totalInvRow, k), P(lessSaleRow, k)), P(adjStockRow, k)); return t == null ? null : Math.round(t); });
            // Denominator stays the *Plan* Pcs on both passes — Excel's BJ102 = BJ101/BI12,
            // and the row is literally titled "/Sale Plan (Qty)".
            U.setDerived(pctEndingRow, (k, P) => div(P(endingInvRow, k), PLAN(saleTotalPcs, k)));
            U.setDerived(totalWipRow, sumPcsBetween(detailHeader, totalWipRow));
            U.setDerived(totalFgRow, sumPcsBetween(totalWipRow, totalFgRow));
            U.setDerived(totalWipFgRow, (k, P) => add(P(totalWipRow, k), P(totalFgRow, k)));
            U.setDerived(stockCountRow, (k, P) => add(P(endingInvRow, k), P(stockDiffRow, k)));

            // The WIP/FG breakdown is a physical stock count (its Excel cells carry the
            // counters' own TP/WH/FI notes), and Adj.Stock comes from scrap/adjust memos.
            U.markManualActual([
                ...pcsRowsBetween(detailHeader, totalWipRow),
                ...pcsRowsBetween(totalWipRow, totalFgRow),
                adjStockRow
            ]);
            // The three WIP/FG sub-totals get the same blue emphasis as a section Total row
            // (rendered via the k-bluetotal class) so they stand out from their inputs.
            [totalWipRow, totalFgRow, totalWipFgRow].forEach(r => { if (r) r.blueTotal = true; });

            // Excel's % column for the Inventory/Stock rows is Actual ÷ month Sale-plan Pcs
            // (BI$12), not Actual ÷ this row's own Plan — flag them so the renderer skips
            // its usual actual/plan override and uses this ratio instead. Value is filled
            // per column here; it stays "–" until Actuals arrive (all Actuals null today).
            const pctOfSaleRows = [stockBeginRow, addPurchaseFgRow, addPdOutputRow, totalInvRow, lessSaleRow,
                endingInvRow, stockCountRow, stockDiffRow, totalWipRow, totalFgRow, totalWipFgRow];
            const invBlockStart = mat.indexOf(U.byKeyIn(mat, ['inventory wip/fg']));
            // Also cover the individual WIP/FG detail lines (blank-label Pcs rows in the block).
            if (invBlockStart >= 0) mat.slice(invBlockStart).forEach(r => { if (r.unit === 'Pcs') pctOfSaleRows.push(r); });
            const cols = ['w1', 'w2', 'w3', 'w4', 'm', 'lastM'];
            [...new Set(pctOfSaleRows.filter(Boolean))].forEach(row => {
                row.pctOfSale = true;
                cols.forEach(col => {
                    if (!row.values[col]) row.values[col] = [null, null, null];
                    row.values[col][2] = div(row.values[col][1], PLAN(saleTotalPcs, col));
                });
            });

            // Stock Diff is a reconciliation line: it is zero unless a physical count
            // disagrees with the ledger, so Plan / Actual / % Per Plan — and the
            // Before-Revised trio beside them — all open at 0 rather than "–" and only
            // change when someone keys a difference. Runs after the %-of-sale pass above
            // so its % column is zeroed too, not recomputed.
            if (stockDiffRow) {
                const V = stockDiffRow.values;
                cols.forEach(col => {
                    if (!V[col]) V[col] = [null, null, null];
                    const t = V[col];
                    t[0] ??= 0;
                    t[1] ??= 0;
                    t[2] ??= 0;
                });
                V.planOrg ??= 0;
                V.diff ??= 0;
                V.diffPct ??= 0;
            }
        },

        // Section 5 · Factory expenses (Excel rows 124-154). The three "Total" groups
        // (5.1 Tool, 5.2 Labor, grand COGS) and their Cost/Output + %-Per-sale metric rows
        // repeat the same label, so they are resolved by kind ("total"/"metric") order
        // within the category, not by text. A fourth Total (5.3 Sale & Admin expenses)
        // follows with just its own %-Per-sale (no Cost/Output — that block isn't tied to
        // output Pcs). Depends on Sections 1 & 3.
        deriveSection5(secs) {
            const U = SalePdPlan.util;
            const allRows = secs.flatMap(s => s.rows.filter(r => r.kind !== 'spacer'));
            const facSec = secs.find(s => s.rows.some(r => U.rowKey(r.label).startsWith('5.1 tool')));
            if (!facSec) return;
            const fac = facSec.rows.filter(r => r.kind !== 'spacer');
            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const div = (a, b) => (b ? a / b : null);

            // Cross-section: Sale total Price/Pcs & Baht (S1) and PD-Plan grand Total Pcs/Baht (S3).
            const s1 = U.section1Triplets(secs[0]?.rows || []);
            const saleTotalPrice = s1.length ? s1[s1.length - 1][2] : null;
            const saleTotalBaht = s1.length ? s1[s1.length - 1][1] : null;
            const netOutput = U.pcsRowForItem(allRows, U.byKeyIn(allRows, ['net output']));
            let s3TotalPcs = null;
            if (netOutput) {
                for (let i = allRows.indexOf(netOutput) + 1; i < allRows.length; i++) {
                    if (allRows[i].label) { if (allRows[i].kind === 'total') s3TotalPcs = allRows[i]; break; }
                }
            }
            const s3TotalBaht = U.bahtRowForItem(allRows, s3TotalPcs);

            // Direct/Indirect labor-OT still need a GL-group mapping (not built yet) to
            // split by labor type, so they stay manually keyed from the OT sheet. The bare
            // "OT" row's Actual comes from its own ExpenseGlAccountCode mapping (same
            // mechanism as Salary & Welfare/Bonus/Transportation goods below) — no flag
            // needed here, since Actual already renders read-only by default without
            // manualActual/actualCanEdit set, and Plan stays normally editable like its
            // siblings.
            ['direct labor-ot', 'indirect labor-ot']
                .forEach(lbl => U.markManualActual(U.itemRowGroup(fac, U.byKeyIn(fac, [lbl]))));

            // The three total rows in worksheet order: [5.1 Tool, 5.2 Labor, grand COGS].
            const totals = fac.filter(r => r.kind === 'total');
            if (totals.length < 3) return;
            const [tool, labor, cogs] = totals;

            // Baht components of a total = the Baht rows strictly above it, down to the
            // previous total (or the category start for the first one).
            const sumBahtAbove = (totalRow, prevTotal) => (k, P) => {
                const hi = fac.indexOf(totalRow);
                const lo = prevTotal ? fac.indexOf(prevTotal) : -1;
                let s = null;
                for (let i = lo + 1; i < hi; i++) if (fac[i].unit === 'Baht') s = add(s, P(fac[i], k));
                return s;
            };
            U.setDerived(tool, sumBahtAbove(tool, null));
            U.setDerived(labor, sumBahtAbove(labor, tool));
            // Grand COGS = S3 Total cost Baht + Tool total + Labor total.
            U.setDerived(cogs, (k, P) => add(add(P(s3TotalBaht, k), P(tool, k)), P(labor, k)));

            // Cost/Output = total ÷ S3 Total Pcs, % Per sale = Cost/Output ÷ Sale total
            // Price/Pcs. Resolved by label in the rows following each total (stopping at
            // the next total) — kind-tolerant, since the metric rows repeat verbatim per
            // block and may be configured as "metric" or plain data.
            const rowsAfterTotal = totalRow => {
                const out = [];
                for (let i = fac.indexOf(totalRow) + 1; i < fac.length; i++) {
                    if (fac[i].kind === 'total') break;
                    out.push(fac[i]);
                }
                return out;
            };
            [tool, labor, cogs].forEach(totalRow => {
                const after = rowsAfterTotal(totalRow);
                const costOut = after.find(r => U.rowKey(r.label) === 'cost/output');
                const pctSale = after.find(r => U.rowKey(r.label).startsWith('% per sale'));
                U.setDerived(costOut, (k, P) => div(P(totalRow, k), P(s3TotalPcs, k)));
                // Excel's Actual here (BJ136 = BJ134/BJ13) departs from its own Plan formula
                // (BI135/BI14) — and from the identically-shaped block below it (BJ150 =
                // BJ149/BJ14). Treated as a stray edit: both passes use the Plan formula.
                U.setDerived(pctSale, (k, P) => div(P(costOut, k), P(saleTotalPrice, k)));
            });

            // Fourth Total (5.3 Sale & Admin expenses): same "sum of Baht rows since the
            // previous Total" rule, but its %-Per-sale compares straight against Sale
            // Forecast Total Baht since there's no Cost/Output row for this block.
            const saleAdmin = totals[3];
            if (saleAdmin) {
                U.setDerived(saleAdmin, sumBahtAbove(saleAdmin, cogs));
                const pctSale = rowsAfterTotal(saleAdmin).find(r => U.rowKey(r.label).startsWith('% per sale'));
                U.setDerived(pctSale, (k, P) => div(P(saleAdmin, k), P(saleTotalBaht, k)));
            }
        },

        // Section 6 · Stock Tool (Excel rows 167-216) — four identical Beginning→Ending
        // tool roll-forward blocks. Each block: Ending[unit] = Σ of that unit's rows in the
        // block (Beginning + Adds + Less, Less already negative); Beginning's Actual mirrors
        // its Plan (Excel BJ=BI) but stays editable. Purely structural — leans on the
        // Beginning/Ending naming convention IsStockRollforwardLine already enforces.
        deriveSection6(secs) {
            const U = SalePdPlan.util;
            const toolSec = secs.find(s => s.rows.some(r => U.rowKey(r.label).startsWith('ending tool')));
            if (!toolSec) return;
            const rows = toolSec.rows.filter(r => r.kind !== 'spacer');
            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);

            const isBeg = r => U.rowKey(r.label).startsWith('beginning');
            const isEnd = r => U.rowKey(r.label).startsWith('ending tool');
            const firstToolBeginningIndex = rows.findIndex(isBeg);
            const firstToolEndingIndex = firstToolBeginningIndex < 0
                ? -1
                : rows.findIndex((row, index) => index > firstToolBeginningIndex && isEnd(row));

            // Ending[unit] = Σ of that unit's rows from its block's nearest preceding
            // Beginning down to just above the Ending. Wrapped so it can run twice — once
            // to establish each block's Ending(Week 1), then again after the weekly
            // carry-forward below rewrites the later weeks' Beginning.
            const computeEndings = () => {
                for (let e = 0; e < rows.length; e++) {
                    if (!isEnd(rows[e])) continue;
                    let b = e - 1;
                    while (b >= 0 && !isBeg(rows[b])) b--;
                    if (b < 0) continue;
                    ['Pcs', 'Baht'].forEach(unit => {
                        const endRow = U.unitRowForItem(rows, rows[e], unit);
                        if (!endRow) return;
                        const endIdx = rows.indexOf(endRow);
                        U.setDerived(endRow, (k, P) => {
                            let s = null;
                            for (let i = b; i < endIdx; i++) if (rows[i].unit === unit) s = add(s, P(rows[i], k));
                            return s;
                        });
                    });
                }
            };

            // Beginning Actual = Plan (BJ=BI), Plan itself stays user-entered on Week 1.
            // Must come before the Ending sum, which counts Beginning among its terms.
            rows.forEach(r => { if (isBeg(r)) U.mirrorPlanToActual(['Pcs', 'Baht'].map(unit => U.unitRowForItem(rows, r, unit))); });

            computeEndings(); // pass 1 — each block's Ending(Week 1)

            // Weekly carry-forward for blocks 6.2-6.4: Week 1 Beginning stays keyed by hand;
            // Weeks 2-4 all show this block's Ending Tool Before dead stock — its FIRST
            // Ending row — at Week 1, i.e. one opening stock repeated across the rest of the
            // month (Pcs & Baht, Plan & Actual). Rendered read-only via autoCols.
            for (let bi = 0; bi < rows.length; bi++) {
                if (!isBeg(rows[bi]) || bi === firstToolBeginningIndex) continue;
                let ei = -1;
                for (let i = bi + 1; i < rows.length && !isBeg(rows[i]); i++) {
                    if (isEnd(rows[i])) { ei = i; break; }
                }
                if (ei < 0) continue;
                ['Pcs', 'Baht'].forEach(unit => {
                    const begRow = U.unitRowForItem(rows, rows[bi], unit);
                    const endRow = U.unitRowForItem(rows, rows[ei], unit);
                    if (!begRow || !endRow) return;
                    const endW1 = endRow.values.w1 || [null, null, null];
                    ['w2', 'w3', 'w4'].forEach(col => {
                        if (!begRow.values[col]) begRow.values[col] = [null, null, null];
                        begRow.values[col][0] = endW1[0];
                        begRow.values[col][1] = endW1[1];
                    });
                    begRow.autoCols = ['w2', 'w3', 'w4'];
                });
            }

            computeEndings(); // pass 2 — Weeks 2-4 Ending now reflect the carried-forward Beginning
            // 6.1 Tooling follows the Materials roll-forward: Week 1 opens on the
            // prior month's Ending Tool, later weeks open on the prior week's ending,
            // and Month Total reports the opening, summed movements, and closing balance.
            if (firstToolBeginningIndex >= 0 && firstToolEndingIndex >= 0) {
                ['Pcs', 'Baht'].forEach(unit => {
                    const beginRow = U.unitRowForItem(rows, rows[firstToolBeginningIndex], unit);
                    const endRow = U.unitRowForItem(rows, rows[firstToolEndingIndex], unit);
                    if (!beginRow || !endRow) return;

                    const beginIndex = rows.indexOf(beginRow);
                    const endIndex = rows.indexOf(endRow);
                    if (beginIndex < 0 || endIndex < 0) return;

                    if (!beginRow.values.w1) beginRow.values.w1 = [null, null, null];
                    const priorMonthEnd = endRow.values.lastM || [null, null, null];
                    [0, 1].forEach(slot => {
                        if (priorMonthEnd[slot] != null) beginRow.values.w1[slot] = priorMonthEnd[slot];
                    });

                    const movementSum = (col, P) => {
                        let total = null;
                        for (let i = beginIndex + 1; i < endIndex; i++) {
                            if (rows[i].unit === unit) total = add(total, P(rows[i], col));
                        }
                        return total;
                    };
                    U.rollForwardWeeks(beginRow, endRow, movementSum);

                    const setMonth = (row, valueForSlot) => {
                        if (!row.values.m) row.values.m = [null, null, null];
                        [0, 1].forEach(slot => { row.values.m[slot] = valueForSlot(slot); });
                    };
                    const sumWeeks = (row, slot) => ['w1', 'w2', 'w3', 'w4']
                        .reduce((total, col) => add(total, row.values[col]?.[slot] ?? null), null);

                    setMonth(beginRow, slot => beginRow.values.w1?.[slot] ?? null);
                    for (let i = beginIndex + 1; i < endIndex; i++) {
                        if (rows[i].unit === unit) setMonth(rows[i], slot => sumWeeks(rows[i], slot));
                    }
                    setMonth(endRow, slot => endRow.values.w4?.[slot] ?? null);
                });
            }
        },

        deriveAll(secs) {
            if (!secs.length) return;
            // Hand-keyed Actuals are inputs like any other — seed them first so the
            // derived Actuals below compute against them.
            SalePdPlan.util.applyManualActuals(secs);
            SalePdPlan.util.deriveSection1(secs[0]);
            SalePdPlan.util.deriveSection2(secs);
            SalePdPlan.util.deriveSection3(secs);
            // Sections 4-6 read Sections 1-3's derived totals, so they must run after them.
            SalePdPlan.util.deriveSection4(secs);
            SalePdPlan.util.deriveSection5(secs);
            SalePdPlan.util.deriveSection6(secs);
        }
    },

    // ── rendering ───────────────────────────────────────────────────
    history: {
        modal: null,

        button(row) {
            if (row.parentItemId == null || SalePdPlan.state.tab === 'cmp') return '';
            return `<button type="button" class="btn btn-sm btn-link p-0 pdp-history-btn"
                            title="View Plan history" aria-label="View Plan history"
                            onclick="SalePdPlan.history.open(${Number(row.parentItemId)}, ${Number(row.r)}); return false;">
                        <i class="bi bi-clock-history"></i>
                    </button>`;
        },

        async open(itemId, rowR) {
            const tab = SalePdPlan.state.tab;
            if (tab === 'cmp') return;

            const data = SalePdPlan.state.data;
            if (!data) return;

            const modalElement = document.getElementById('pdpHistoryModal');
            const body = document.getElementById('pdpHistoryBody');
            const target = document.getElementById('pdpHistoryTarget');
            target.textContent = '';
            body.innerHTML = `<div class="text-center text-muted py-4"><span class="spinner-border spinner-border-sm me-2"></span>Loading history...</div>`;
            this.modal ??= bootstrap.Modal.getOrCreateInstance(modalElement);
            this.modal.show();

            const query = new URLSearchParams({
                targetType: tab === 'm' ? 'pd-month' : 'pd-week',
                year: data.year,
                month: data.month,
                budgetItemId: itemId,
                budgetItemRowR: rowR
            });
            if (tab !== 'm') query.set('weekNo', Number(tab) + 1);

            try {
                const response = await fetch(`/api/budget/history?${query}`);
                if (!response.ok) throw new Error('History request failed.');
                const result = await response.json();
                if (!result.success) throw new Error(result.message || 'History is unavailable.');
                target.textContent = result.targetLabel || '';
                body.innerHTML = this.table(result.entries || []);
            } catch (error) {
                body.innerHTML = `<div class="alert alert-danger mb-0">${SalePdPlan.util.esc(error.message || 'Unable to load history.')}</div>`;
            }
        },

        table(entries) {
            if (!entries.length) {
                return '<div class="text-center text-muted py-4">No saved versions yet.</div>';
            }

            const rows = entries.map(entry => {
                const amount = entry.planAmount == null
                    ? '–'
                    : Number(entry.planAmount).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 4 });
                const changedDate = entry.changedDate
                    ? new Date(entry.changedDate).toLocaleString('en-GB')
                    : '–';
                return `<tr>
                    <td class="text-center">${Number(entry.versionNo) || 0}</td>
                    <td>${SalePdPlan.util.esc(entry.versionType || '–')}</td>
                    <td class="text-end">${amount}</td>
                    <td style="white-space:pre-wrap">${SalePdPlan.util.esc(entry.remark || '–')}</td>
                    <td>${SalePdPlan.util.esc(entry.changedBy || '–')}</td>
                    <td>${SalePdPlan.util.esc(changedDate)}</td>
                    <td class="text-center">${entry.isCurrent ? '<span class="badge bg-success">Current</span>' : '<span class="text-muted">Previous</span>'}</td>
                </tr>`;
            }).join('');

            return `<div class="table-responsive">
                <table class="table table-sm table-hover align-middle mb-0">
                    <thead><tr><th>Version</th><th>Type</th><th class="text-end">Plan</th><th>Comment</th><th>Changed by</th><th>Changed date</th><th>Status</th></tr></thead>
                    <tbody>${rows}</tbody>
                </table>
            </div>`;
        }
    },

    render: {
        // One <select> + remove-button pair for the item-name editor's unit picker.
        // Only Unit is user-editable — Kind/Color/Indent/R ride along unchanged in
        // hidden data-attributes so saving never downgrades a migrated row's worksheet
        // role (e.g. a "total"/"metric" kind or a pinned R) back to plain-data defaults.
        // A freshly added row (rowConfig == null) carries no data-* overrides, so the
        // server falls back to BudgetItemRowConfig's own defaults for it.
        itemUnitRow(rowConfig) {
            const U = SalePdPlan.util;
            const selectedUnit = rowConfig?.unit || '';
            const options = PDP_UNIT_OPTIONS.map(u =>
                `<option value="${U.esc(u)}" ${u === selectedUnit ? 'selected' : ''}>${U.esc(u)}</option>`
            ).join('');
            const kindAttr = rowConfig?.kind != null ? ` data-kind="${U.esc(rowConfig.kind)}"` : '';
            const colorAttr = rowConfig?.color != null ? ` data-color="${U.esc(rowConfig.color)}"` : '';
            const indentAttr = rowConfig?.indent != null ? ` data-indent="${U.esc(rowConfig.indent)}"` : '';
            const rAttr = rowConfig?.r != null ? ` data-r="${U.esc(rowConfig.r)}"` : '';
            const rowIdAttr = rowConfig?.rowId != null ? ` data-row-id="${U.esc(rowConfig.rowId)}"` : '';

            // Mapping controls only apply to a row already in the DB. New rows begin as
            // Manual; after saving, Accounting may map them by GL Code or GL Group.
            // Non-GL Odoo sources remain developer-controlled and are intentionally
            // shown only as a read-only status.
            let mappingHtml = '';
            if (rowConfig?.rowId != null) {
                const origType = rowConfig?.actualSourceType || '';
                const origCodes = (rowConfig?.mappingCodes || []).join(', ');
                const isGlMapping = !origType || PDP_USER_MAPPING_OPTIONS.some(o => o.value === origType && o.value);
                if (!isGlMapping) {
                    mappingHtml = `<span class="pdp-item-mapping-status" title="This Odoo source is configured by development">Odoo Sync</span>`;
                } else {
                    const sourceOptions = PDP_USER_MAPPING_OPTIONS.map(o =>
                        `<option value="${U.esc(o.value)}" ${o.value === origType ? 'selected' : ''}>${U.esc(o.label)}</option>`
                    ).join('');
                    const codePlaceholder = origType === 'ExpenseGlGroup' ? 'GL Group, comma separated' : 'GL Code, comma separated';
                    const codesHidden = origType ? '' : ' style="display:none"';
                    mappingHtml = `
                        <select class="pdp-item-unit-select pdp-item-mapping-type-select" title="Actual data source" data-orig-mapping-type="${U.esc(origType)}">
                            ${sourceOptions}
                        </select>
                        <input type="text" class="pdp-item-mapping-codes-input" placeholder="${codePlaceholder}"
                            value="${U.esc(origCodes)}" data-orig-mapping-codes="${U.esc(origCodes)}"${codesHidden}>`;
                }
            }

            return `
                <span class="pdp-item-unit-row"${kindAttr}${colorAttr}${indentAttr}${rAttr}${rowIdAttr}>
                    <select class="pdp-item-unit-select">
                        <option value=""${selectedUnit ? '' : ' selected'}>–</option>
                        ${options}
                    </select>${mappingHtml}
                    <button type="button" class="pdp-item-unit-remove" title="Remove"><i class="bi bi-x"></i></button>
                </span>`;
        },

        // Accounting-only — a mapping row that didn't resolve against Odoo/Expense Summary
        // this load (a typo, or an Odoo-side rename) instead of the silent-zero it used to
        // be. The element only exists in the DOM for Accounting (see @if (ViewBag.AFAuth == true)),
        // so this is a no-op for anyone else.
        mappingWarnings() {
            const el = document.getElementById('pdpMappingWarnings');
            if (!el) return;
            const warnings = SalePdPlan.state.data?.unresolvedMappingWarnings || [];
            if (warnings.length === 0) {
                el.style.display = 'none';
                el.innerHTML = '';
                return;
            }
            const U = SalePdPlan.util;
            el.innerHTML = `<strong><i class="bi bi-exclamation-triangle me-1"></i>` +
                `${warnings.length} mapping${warnings.length > 1 ? 's' : ''} did not resolve this load:</strong>` +
                `<ul class="mb-0">${warnings.map(w => `<li>${U.esc(w)}</li>`).join('')}</ul>`;
            el.style.display = '';
        },

        tabs() {
            const el = document.getElementById('pdpTabs');
            const weeks = SalePdPlan.state.data?.weeks || [];
            el.innerHTML = weeks.map(w => `
                <button type="button" class="pdp-tab ${w.key === SalePdPlan.state.tab ? 'is-active' : ''}"
                        onclick="pdpSetTab('${w.key}')">
                    <span class="t-label">${SalePdPlan.util.esc(w.label)}</span>
                    <span class="t-range">${SalePdPlan.util.esc(w.range)}</span>
                </button>`).join('');
        },

        kpis() {
            const el = document.getElementById('pdpKpis');
            // Every KPI row (Section 1's Totals, PD Net Output, the three %-rows) is a
            // derived cell the server never sends — derive here rather than relying on a
            // prior render.sections() call, so a freshly loaded period (page load, or the
            // reload right after a Save) shows values instead of "–".
            SalePdPlan.util.deriveAll(SalePdPlan.state.data?.sections || []);
            const byR = SalePdPlan.util.byR();
            const U = SalePdPlan.util;
            // Which row sits in which card is the user's choice (per-card <select>,
            // remembered in localStorage) — resolved against this period's rows here so a
            // stale saved pick can never blank a card.
            const index = U.kpiIndex();
            const picked = SalePdPlan.actions.resolveKpiRows(index);
            SalePdPlan.state.kpiRows = picked;
            const tone = good => good ? 'is-ok' : 'is-warn';
            const pf   = x => x == null ? '–' : (x * 100).toFixed(1) + '%';
            // On the comparison tab the baseline is last month instead of this period's
            // Plan (see the isCmp branch below).
            const isCmp = SalePdPlan.state.tab === 'cmp';

            el.innerHTML = picked.map((pickedR, i) => {
                const row  = byR[pickedR];
                const meta = index.byR[pickedR] || { name: '—', unit: '' };
                const unit = row ? row.unit : meta.unit;
                // A % or ฿/unit row is a ratio, not a quantity: it's compared against its
                // target rather than as an attainment percentage, and "lower is better" on
                // scrap/cost rows flips which direction reads green.
                const d = {
                    r: pickedR,
                    label: meta.name,
                    sub: meta.unit,
                    kind: U.isPct(unit) ? 'pct' : 'val',
                    inverse: SalePdPlan.kpiInverseRows.includes(pickedR) || row?.color === 'ng'
                };
                const p    = row ? U.period(row) : [null, null, null];
                const show = v => d.kind === 'pct' ? pf(v) : U.fmt(v, unit);
                let badge = '', bt = '', planTxt = '';

                // "This Month vs Last Month" compares like for like: Actual vs Actual when
                // both months have one, otherwise Plan vs Plan (not every row gets an
                // Actual). The footer says which basis the card is on, so a mixed strip
                // stays readable. Falls back to showing whichever figure exists when the
                // two months can't be paired at all.
                if (isCmp) {
                    const lm = row?.values?.lastM || [null, null, null];
                    const onActual = p[1] != null && lm[1] != null;
                    const paired   = onActual || (p[0] != null && lm[0] != null);
                    const cur  = paired ? (onActual ? p[1] : p[0]) : (p[1] ?? p[0]);
                    const last = paired ? (onActual ? lm[1] : lm[0]) : null;
                    if (last != null) planTxt = 'Last Month ' + (onActual ? 'Actual ' : 'Plan ') + show(last);
                    if (last != null && cur != null) {
                        const up   = cur >= last;
                        const good = d.inverse ? !up : up;
                        bt = tone(good);
                        badge = d.kind === 'pct'
                            ? (up ? '▲' : '▼') + ' vs ' + pf(last)
                            : (last !== 0 ? (up ? '▲ ' : '▼ ') + Math.round((cur / last) * 100) + '%' : (up ? '▲' : '▼'));
                    }
                    return SalePdPlan.render.kpiCard(i, d, index, show(cur), badge, bt, planTxt);
                }

                const main = show(p[1]);
                if (d.kind === 'val') {
                    if (p[0] != null) planTxt = 'Plan ' + U.fmt(p[0], unit);
                    if (p[0] != null && p[1] != null && p[0] !== 0) {
                        const a = p[1] / p[0]; const good = a >= 0.98;
                        bt = tone(good); badge = (good ? '▲ ' : '▼ ') + Math.round(a * 100) + '%';
                    }
                } else {
                    if (p[0] != null) planTxt = 'Target ' + pf(p[0]);
                    if (p[0] != null && p[1] != null) {
                        const good = d.inverse ? (p[1] <= p[0]) : (p[1] >= p[0]);
                        bt = tone(good); badge = (p[1] >= p[0] ? '▲' : '▼') + ' vs ' + pf(p[0]);
                    }
                }
                return SalePdPlan.render.kpiCard(i, d, index, main, badge, bt, planTxt);
            }).join('');
        },

        // One KPI card. `slot` drives the colour ramp: card 1 is the pale tint, 2–6 sit
        // on solid blue and need light type — the shade belongs to the position, never to
        // whichever row the user dropped into it.
        kpiCard(slot, def, index, main, badge, badgeTone, footText) {
            const U = SalePdPlan.util;
            const shade = `k${slot + 1}${slot > 0 ? ' is-dark' : ''}`;
            return `
                <div class="pdp-kpi ${shade}">
                    <div class="k-head">
                        <div>
                            <div class="k-label" title="${U.esc(def.label)}">${U.esc(def.label)}</div>
                            <div class="k-sub">${U.esc(def.sub)}</div>
                        </div>
                        ${SalePdPlan.render.kpiSelect(slot, def.r, index)}
                    </div>
                    <div class="k-main">${main}</div>
                    <div class="k-foot">
                        ${badge ? `<span class="k-badge ${badgeTone}">${badge}</span>` : ''}
                        ${footText ? `<span class="k-plan">${footText}</span>` : ''}
                    </div>
                </div>`;
        },

        // Row picker for one card — every worksheet row, grouped by section. Unlike the OT
        // Dashboard's strip the rows already taken by other cards stay listed: picking one
        // swaps the two cards (see actions.onKpiColChange), which beats hiding entries from
        // a list this long.
        kpiSelect(slot, currentR, index) {
            const U = SalePdPlan.util;
            const groups = index.groups.map(g => `
                <optgroup label="${U.esc(g.title)}">
                    ${g.items.map(it => `<option value="${it.r}"${it.r === currentR ? ' selected' : ''}>${U.esc(it.option)}</option>`).join('')}
                </optgroup>`).join('');
            const title = index.byR[currentR]?.option || '';
            return `
                <span class="pdp-k-pick" title="${U.esc(title)}">
                    <span aria-hidden="true">▾</span>
                    <select class="pdp-k-col-select" aria-label="Choose the figure this card shows" onchange="pdpKpiColChange(${slot}, this.value)">${groups}</select>
                </span>`;
        },

        sections() {
            const el = document.getElementById('pdpSections');
            const secs = SalePdPlan.state.data?.sections || [];
            if (!secs.length) { el.innerHTML = '<div class="pdp-msg">ไม่พบข้อมูล</div>'; return; }
            // Cross-row/cross-section derived cells (Section 1's Total/Price-Pcs,
            // Section 2's Cost/Pcs and its two %-rows) — recomputed once, up front, so
            // every section's table below reads already-derived values.
            SalePdPlan.util.deriveAll(secs);
            el.innerHTML = secs.map((sec, index) => {
                const isOpen = SalePdPlan.state.open[sec.id];
                const num = index + 1;
                const canEditRevise = sec.canEdit !== false && !SalePdPlan.state.isEditPlan && !SalePdPlan.state.isEditRevise && !SalePdPlan.state.isEditActual && SalePdPlan.state.tab !== 'm' && SalePdPlan.state.tab !== 'cmp';
                // The scoped per-section Edit Revise (this button) swaps for its own
                // Save/Cancel pair right here, instead of relying on the shared toolbar
                // pair at the top of the page — only for the one section being edited.
                const isEditingThisSection = SalePdPlan.state.isEditRevise && SalePdPlan.state.editReviseSectionId === sec.id;
                return `
                    <div class="pdp-sec ${isOpen ? 'is-open' : ''}" data-sec="${SalePdPlan.util.esc(sec.id)}">
                        <div class="pdp-sec-head">
                            <button type="button" class="pdp-sec-toggle" onclick="pdpToggle('${SalePdPlan.util.esc(sec.id)}')">
                                <span class="pdp-sec-num">${SalePdPlan.util.esc(num)}</span>
                                <span class="pdp-sec-title">${SalePdPlan.util.esc(sec.title)}</span>
                            </button>
                            <button type="button" class="btn-set-weeks pdp-sec-edit-revise" ${canEditRevise ? '' : 'style="display:none"'} onclick="SalePdPlan.actions.toggleEditRevise('${SalePdPlan.util.esc(sec.id)}')">
                                <i class="bi bi-arrow-repeat me-1"></i>Edit Revise
                            </button>
                            <button type="button" class="btn-set-weeks btn-category-save pdp-sec-edit-revise pdp-sec-save-revise" ${isEditingThisSection ? '' : 'style="display:none"'} onclick="SalePdPlan.actions.saveEditRevise()">
                                <i class="bi bi-check-lg me-1"></i>Save Revise
                            </button>
                            <button type="button" class="btn-set-weeks btn-category-cancel pdp-sec-edit-revise" ${isEditingThisSection ? '' : 'style="display:none"'} onclick="SalePdPlan.actions.cancelEditRevise()">
                                Cancel
                            </button>
                            <button type="button" class="pdp-sec-chevron-toggle" onclick="pdpToggle('${SalePdPlan.util.esc(sec.id)}')" aria-label="Toggle ${SalePdPlan.util.esc(sec.title)}">
                                <span class="pdp-sec-chev">▼</span>
                            </button>
                        </div>
                        <div class="pdp-sec-body">${SalePdPlan.render.table(sec)}</div>
                    </div>`;
            }).join('');
            SalePdPlan.render.bindInputs();
            SalePdPlan.render.autoSizeAllComments();
        },

    categoryEditor() {
        const host = document.getElementById('pdpSections');
        const categories = SalePdPlan.state.categoryManagement || [];
        const deptOptions = SalePdPlan.state.deptOptions || [];
        const deptOptionHtml = (selectedCodes, includeBlank) => {
            const selected = new Set((Array.isArray(selectedCodes) ? selectedCodes : [selectedCodes])
                .filter(Boolean).map(code => String(code).toUpperCase()));
            const blank = includeBlank ? '<option value="">No default department</option>' : '';
            return blank + deptOptions.map(option => {
                const code = String(option.deptCode || '').toUpperCase();
                const label = code;
                return `<option value="${SalePdPlan.util.esc(code)}" ${selected.has(code) ? 'selected' : ''}>${SalePdPlan.util.esc(label)}</option>`;
            }).join('');
        };
        const deptDropdownHtml = selectedCodes => {
            const selected = new Set((selectedCodes || [])
                .filter(Boolean).map(code => String(code).toUpperCase()));
            const selectedLabel = selected.size > 0 ? [...selected].join(', ') : 'Use category default';
            const checkboxes = deptOptions.map(option => {
                const code = String(option.deptCode || '').toUpperCase();
                const label = code;
                return `<label><input type="checkbox" class="pdp-dept-checkbox" value="${SalePdPlan.util.esc(code)}" ${selected.has(code) ? 'checked' : ''}>${SalePdPlan.util.esc(label)}</label>`;
            }).join('');
            return `<div class="pdp-dept-dropdown">
                <button type="button" class="pdp-dept-dropdown-button" aria-expanded="false">
                    <span data-pdp-dept-label>${SalePdPlan.util.esc(selectedLabel)}</span> ▼
                </button>
                <div class="pdp-dept-dropdown-menu">${checkboxes}</div>
            </div>`;
        };

            if (!categories.length) {
                host.innerHTML =
                    '<div class="pdp-msg">No categories found.</div>';
                return;
            }

            host.innerHTML = `
                <div class="pdp-category-editor">
                    <div class="pdp-category-editor-head">
                        <div class="pdp-category-editor-title">
                            Category Display Settings
                        </div>
                        <div class="pdp-category-editor-hint">
                            Drag categories to reorder them
                        </div>
                    </div>

                    <div class="pdp-category-list" id="pdpCategoryList">
                        ${categories.map((category, index) => `
                            <div class="pdp-category-row ${category.isActive ? '' : 'is-inactive'}"
                                 data-category-id="${Number(category.categoryId)}">
                                <span class="pdp-category-drag"
                                      title="Drag to reorder">
                                    <i class="bi bi-grip-vertical"></i>
                                </span>

                                <span class="pdp-category-order">
                                    ${index + 1}
                                </span>

                                <div class="pdp-category-name">
                                    ${SalePdPlan.util.esc(category.categoryName)}
                                </div>

                                <label class="pdp-category-edit-dept-label">
                                    Default editor
                                    <select class="pdp-category-edit-dept">
                                        ${deptOptionHtml(category.editDeptCode, true)}
                                    </select>
                                </label>

                                ${category.isActive ? `<button type="button" class="pdp-category-add-item" data-category-id="${Number(category.categoryId)}"> <i class="bi bi-plus-circle me-1"></i>Add Item</button>` : ''}

                                <label class="pdp-category-status">
                                    <input type="checkbox"
                                        class="pdp-category-active"
                                        ${category.isActive ? 'checked' : ''}>
                                    <span class="pdp-category-status-text">
                                        ${category.isActive ? 'Active' : 'Inactive'}
                                    </span>
                                </label>

                                <div class="pdp-item-list"  data-category-id="${Number(category.categoryId)}">
                                    ${(category.items || []).length ? (() => {
                                        const catItems = category.items || [];
                                        // Items can legitimately share a display name (e.g. several
                                        // "Total" rows on the sheet) — tag duplicates with the sheet
                                        // row they anchor so Active/Inactive toggles are unambiguous.
                                        const nameCounts = {};
                                        catItems.forEach(it => { nameCounts[it.itemName] = (nameCounts[it.itemName] || 0) + 1; });
                                        return catItems.map((item, itemIndex) => {
                                            const displayName = (nameCounts[item.itemName] > 1 && item.anchorR != null)
                                                ? `${item.itemName} — R${item.anchorR}`
                                                : item.itemName;
                                            // Mirrors the worksheet's own NG-row treatment (rowTint/labelColor: color === 'ng'
                                            // → red) — any item carrying that flag on one of its rows stands out here too,
                                            // automatically, so nobody has to hand-format a name to get the same signal.
                                            const isNg = (item.rows || []).some(r => r.color === 'ng');
                                            return `
                                        <div class="pdp-item-row ${item.isActive ? '' : 'is-inactive'}" data-item-id="${Number(item.itemId)}">
                                            <span class="pdp-item-drag" title="Drag to reorder item"> <i class="bi bi-grip-vertical"></i></span>
                                            <span class="pdp-item-order">${itemIndex + 1}</span>
                                            <div class="pdp-item-name-wrap" data-item-id="${Number(item.itemId)}" data-item-name="${SalePdPlan.util.esc(item.itemName)}" data-rows="${SalePdPlan.util.esc(JSON.stringify(item.rows || []))}">
                                                <div class="pdp-item-name${isNg ? ' pdp-item-name-ng' : ''}">${SalePdPlan.util.richText(displayName)}</div>
                                                <button type="button" class="pdp-item-name-delete" title="Delete item"><i class="bi bi-trash"></i></button>
                                                <button type="button" class="pdp-item-name-edit" title="Edit name"><i class="bi bi-pencil"></i></button>
                                            </div>

                                            <label class="pdp-item-status">
                                                <input type="checkbox" class="pdp-item-active" ${item.isActive ? 'checked' : ''}>
                                                <span class="pdp-item-status-text"> ${item.isActive ? 'Active' : 'Inactive'} </span>
                                            </label>

                                            <label class="pdp-item-edit-dept-label">
                                                Editors
                                                ${deptDropdownHtml(item.editDeptCodes)}
                                            </label>
                                        </div>`;
                                        }).join('');
                                    })()
                                    : '<div class="pdp-item-empty">No items in this category.</div>'}
                                </div>
                            </div>
                        `).join('')}
                    </div>
                    <div class="pdp-category-editor-actions">
                        <button type="button" class="pdp-category-add" id="pdpAddCategory"> <i class="bi bi-plus-circle me-1"></i>Add Category </button>
                    </div>
                </div>`;

            host.querySelectorAll('.pdp-category-active')
                .forEach(input => {
                    input.addEventListener('change', () => {
                        const row = input.closest('.pdp-category-row');
                        const text = row.querySelector('.pdp-category-status-text');
                        row.classList.toggle('is-inactive',!input.checked);
                        text.textContent =input.checked ? 'Active' : 'Inactive';
                        SalePdPlan.state.categorySettingsDirty = true;
                    });
                });

            host.querySelectorAll('.pdp-item-active')
                .forEach(input => {
                    input.addEventListener('change', () => {
                        const row = input.closest('.pdp-item-row');
                        const text = row.querySelector('.pdp-item-status-text');

                        row.classList.toggle('is-inactive', !input.checked
                        );

                        text.textContent = input.checked ? 'Active' : 'Inactive';
                        SalePdPlan.state.categorySettingsDirty = true;
                    });
                });

            host.querySelectorAll('.pdp-category-edit-dept')
                .forEach(input => input.addEventListener('change', () => {
                    SalePdPlan.state.categorySettingsDirty = true;
                }));

            if (host.dataset.pdpDeptDropdownBound !== 'true') {
                host.addEventListener('click', event => {
                    const button = event.target.closest('.pdp-dept-dropdown-button');
                    if (button) {
                        event.preventDefault();
                        const dropdown = button.closest('.pdp-dept-dropdown');
                        host.querySelectorAll('.pdp-dept-dropdown.is-open').forEach(open => {
                            if (open !== dropdown) open.classList.remove('is-open');
                        });
                        const isOpen = dropdown.classList.toggle('is-open');
                        button.setAttribute('aria-expanded', isOpen ? 'true' : 'false');
                        return;
                    }

                    if (!event.target.closest('.pdp-dept-dropdown')) {
                        host.querySelectorAll('.pdp-dept-dropdown.is-open').forEach(open => open.classList.remove('is-open'));
                    }
                });

                host.addEventListener('change', event => {
                    if (!event.target.matches('.pdp-dept-checkbox')) return;
                    const dropdown = event.target.closest('.pdp-dept-dropdown');
                    const selected = [...dropdown.querySelectorAll('.pdp-dept-checkbox:checked')].map(input => input.value);
                    dropdown.querySelector('[data-pdp-dept-label]').textContent = selected.length > 0
                        ? selected.join(', ')
                        : 'Use category default';
                    SalePdPlan.state.categorySettingsDirty = true;
                });

                host.dataset.pdpDeptDropdownBound = 'true';
            }

            host.querySelectorAll('.pdp-item-name-edit')
                .forEach(button => {
                    button.addEventListener('click', () => {
                        const wrap = button.closest('.pdp-item-name-wrap');
                        if (wrap) SalePdPlan.actions.enterItemNameEditMode(wrap);
                    });
                });

            host.querySelectorAll('.pdp-item-name-delete')
                .forEach(button => {
                    button.addEventListener('click', () => {
                        const wrap = button.closest('.pdp-item-name-wrap');
                        if (wrap) SalePdPlan.actions.deleteItem(Number(wrap.dataset.itemId), wrap.dataset.itemName || '');
                    });
                });

            host.querySelectorAll('.pdp-category-add-item')
                .forEach(button => {button.addEventListener('click', () => {const categoryId = 
                    Number(button.dataset.categoryId); 
                    SalePdPlan.actions.createItem(categoryId);});
                });
            host.querySelector('#pdpAddCategory')
                ?.addEventListener('click', () => {SalePdPlan.actions.createCategory();});
        },

        // shared column widths — every section's table uses this same colgroup
        // so widths stay pixel-identical regardless of that section's content
        // includeBeforeRevised=false drops the 3 "Before Revised" <col>s — used on
        // Week 1-4, where that group isn't rendered at all (see render.table).
        colgroup(includeBeforeRevised = true) {
            return `
                <colgroup>
                    <col style="width:260px">
                    <col style="width:150px">
                    ${includeBeforeRevised ? '<col style="width:100px"><col style="width:100px"><col style="width:100px">' : ''}
                    <col style="width:100px"><col style="width:100px"><col style="width:100px">
                    <col style="width:230px">
                </colgroup>`;
        },

        thead() {
            return `
                <thead>
                    <tr>
                        <th rowspan="2" class="pdp-desc">Description</th>
                        <th rowspan="2" class="pdp-unit">Unit</th>
                        <th colspan="3" class="grp grp-before">Before Revised</th>
                        <th colspan="3" class="grp grp-period">${SalePdPlan.util.esc(SalePdPlan.util.periodLabel())}</th>
                        <th class="grp grp-comment">${SalePdPlan.util.esc(SalePdPlan.util.commentLabel())}</th>
                    </tr>
                    <tr>
                        <th class="num brd">Plan</th>
                        <th class="num">Diff</th>
                        <th class="num">%</th>
                        <th class="num brd">Plan</th>
                        <th class="num th-actual">Actual</th>
                        <th class="num">% Per Plan</th>
                        <th class="pdp-table" aria-hidden="true"></th>
                    </tr>
                </thead>`;
        },

        // Week 1-4 header — "Before Revised" (PlanOrg/Diff/DiffPct) is a month-level
        // baseline that doesn't vary by week, so it's only shown once, on Month Total.
        theadWeek() {
            return `
                <thead>
                    <tr>
                        <th rowspan="2" class="pdp-desc">Description</th>
                        <th rowspan="2" class="pdp-unit">Unit</th>
                        <th colspan="3" class="grp grp-period">${SalePdPlan.util.esc(SalePdPlan.util.periodLabel())}</th>
                        <th class="grp grp-comment">${SalePdPlan.util.esc(SalePdPlan.util.commentLabel())}</th>
                    </tr>
                    <tr>
                        <th class="num brd">Plan</th>
                        <th class="num th-actual">Actual</th>
                        <th class="num">% Per Plan</th>
                        <th class="pdp-table" aria-hidden="true"></th>
                    </tr>
                </thead>`;
        },

        table(sec) {
            const tab = SalePdPlan.state.tab;
            const isCompare = tab === 'cmp';
            const showBeforeRevised = !isCompare && tab === 'm';
            const colCount = (isCompare || showBeforeRevised) ? 9 : 6;
            const rows = sec.rows.map(r => {
                if (r.kind === 'sub') return SalePdPlan.render.subRow(r, colCount);
                if (r.kind === 'spacer') return SalePdPlan.render.spacerRow(r, colCount);
                return isCompare
                    ? SalePdPlan.render.compareRow(r)
                    : SalePdPlan.render.dataRow(r, showBeforeRevised, sec.id, sec.canEdit !== false);
            }).join('');
            const head = isCompare ? SalePdPlan.render.theadCompare() : (showBeforeRevised ? SalePdPlan.render.thead() : SalePdPlan.render.theadWeek());
            return `<table class="pdp-table">${SalePdPlan.render.colgroup(isCompare || showBeforeRevised)}${head}<tbody>${rows}</tbody></table>`;
        },

        // "This Month vs Last Month" (tab 'cmp') — a read-only report, not an editing
        // surface, so both column groups share the same Plan/Actual/%PerPlan shape
        // (unlike the normal Before-Revised/period layout's Plan/Diff/% + Plan/Actual/%).
        theadCompare() {
            const U = SalePdPlan.util;
            const thisLabel = (SalePdPlan.state.data?.weeks || []).find(w => w.key === 'm')?.range || 'This Month';
            const lastLabel = SalePdPlan.state.data?.lastMonthLabel || 'Last Month';
            return `
                <thead>
                    <tr>
                        <th rowspan="2" class="pdp-desc">Description</th>
                        <th rowspan="2" class="pdp-unit">Unit</th>
                        <th colspan="3" class="grp grp-before">Last Month · ${U.esc(lastLabel)}</th>
                        <th colspan="3" class="grp grp-period">This Month · ${U.esc(thisLabel)}</th>
                        <th class="grp grp-comment">${SalePdPlan.util.esc(SalePdPlan.util.commentLabel())}</th>
                    </tr>
                    <tr>
                        <th class="num brd">Plan</th>
                        <th class="num th-actual">Actual</th>
                        <th class="num">% Per Plan</th>
                        <th class="num brd">Plan</th>
                        <th class="num th-actual">Actual</th>
                        <th class="num">% Per Plan</th>
                        <th class="pdp-table" aria-hidden="true"></th>
                    </tr>
                </thead>`;
        },

        compareRow(row) {
            const U = SalePdPlan.util;
            // Figures are read-only on this tab for everyone; the Comment box is the same
            // one Month Total renders, open to every department.
            const muted = !row.label;
            const labelTxt = row.label;
            const pad = 10 + (row.indent + (muted ? 1 : 0)) * 24;
            const labelColor = muted ? '#93a1b0' : (row.color === 'ng' ? '#c0392b' : '#1f2d3d');
            let cls = row.kind === 'total' ? 'k-total' : (row.kind === 'metric' ? 'k-metric' : '');
            if (row.blueTotal) cls += ' k-bluetotal';
            // Tint the row cream when it carries a comment for the active tab (OT's .has-cmt).
            const rowRemark = row.parentItemId != null
                ? (row.values.remarks?.[SalePdPlan.state.tab] ?? '')
                : '';
            if (rowRemark.trim() !== '') cls += ' has-cmt';

            const triad = (per) => {
                const plan = per[0], actual = per[1];
                let pct = per[2];
                if (!row.pctOfSale && plan && actual != null) pct = actual / plan;
                const actualCls = actual != null
                    ? `pdp-actual${actual < 0 ? ' negative' : ''}`
                    : 'pdp-actual empty';
                const pctColor = U.pctPerPlanColor(row, pct, plan);
                return `
                    <td class="num brd">${plan != null ? U.fmt(plan, row.unit) : '–'}</td>
                    <td class="num"><span class="${actualCls}">${actual != null ? U.fmt(actual, row.unit) : '–'}</span></td>
                    <td class="num pdp-pct" style="color:${pctColor}; font-weight:700">${(plan != null || actual != null) ? U.fmtPct(pct) : '–'}</td>`;
            };

            return `
                <tr class="${cls}" data-r="${row.r}">
                    <td class="pdp-desc" style="padding-left:${pad}px; color:${labelColor};" title="${U.esc(labelTxt)}"><span class="pdp-desc-clamp">${U.richText(labelTxt)}</span></td>
                    <td class="pdp-unit" title="${U.esc(row.unit)}">${U.esc(row.unit)}</td>
                    ${triad(row.values.lastM || [null, null, null])}
                    ${triad(row.values.m || [null, null, null])}
                    <td class="pdp-cmt">${SalePdPlan.render.comment(row)}</td>
                </tr>`;
        },

        subRow(row, colCount = 9) {
            return `<tr class="k-sub"><td colspan="${colCount}">${SalePdPlan.util.esc(row.label)}</td></tr>`;
        },

        spacerRow(row, colCount = 9) {
            return `<tr class="k-spacer"><td colspan="${colCount}"></td></tr>`;
        },

        // showBeforeRevised is false on Week 1-4 — that group's baseline (PlanOrg/Diff/
        // DiffPct) is month-level and identical across weeks, so it's only rendered once,
        // on Month Total (see render.table).
        dataRow(row, showBeforeRevised, sectionId, canEditSection = true) {
            const U = SalePdPlan.util;
            const tint = U.rowTint(row);
            const editable = U.editable(row);
            const canEditRow = canEditSection && row.canEdit !== false;
            const per = U.period(row);
            // Month Total's Plan is always computed (SUM of the four weeks), never
            // entered directly — so it renders read-only regardless of row.kind/unit.
            // A row.autoCols column is carried in from another cell (Beginning raw material
            // Week 2-4 = prior week's Ending), so it stays read-only too.
            const planEditable = editable && SalePdPlan.state.tab !== 'm'
                && !(row.autoCols && row.autoCols.includes(SalePdPlan.state.tab));
            // Cells only turn into inputs while their matching edit mode is active
            // ("Edit Plan" → Before Revised, "Edit Revise" → current-period Plan) —
            // otherwise every row (including ones with no plan saved yet) stays read-only.
            const orgEditing  = canEditRow && showBeforeRevised && SalePdPlan.state.isEditPlan && editable;
            const reviseScopeMatches = SalePdPlan.state.editReviseSectionId == null || SalePdPlan.state.editReviseSectionId === sectionId;
            const planEditing = canEditRow && SalePdPlan.state.isEditRevise && reviseScopeMatches && planEditable;
            const muted = !row.label;
            const labelTxt = row.label; // muted sub-rows (Baht, Price/Pcs) show blank Description; unit stays in Unit column
            const pad = 10 + (row.indent + (muted ? 1 : 0)) * 24;
            const labelColor = muted ? '#93a1b0' : (row.color === 'ng' ? '#c0392b' : '#1f2d3d');
            let cls = row.kind === 'total' ? 'k-total' : (row.kind === 'metric' ? 'k-metric' : '');
            if (row.blueTotal) cls += ' k-bluetotal';
            // Tint the row cream when it carries a comment for the active tab (OT's .has-cmt).
            const rowRemark = row.parentItemId != null
                ? (row.values.remarks?.[SalePdPlan.state.tab] ?? '')
                : '';
            if (rowRemark.trim() !== '') cls += ' has-cmt';

            // Before-Revised group
            let beforeRevisedCells = '';
            if (showBeforeRevised) {
                const orgCell = orgEditing
                    ? SalePdPlan.render.input(row, 'o', tint)
                    : U.fmt(row.values.planOrg, row.unit);
                const diff    = row.values.diff;
                const diffPct = row.values.diffPct;
                beforeRevisedCells = `
                    <td class="num brd" data-field="o" style="color:${tint}">${orgCell}</td>
                    <td class="num" style="color:${(diff != null && diff < 0) ? '#c0392b' : '#5f7183'}">${diff != null ? U.fmtInt(diff) : '–'}</td>
                    <td class="num" style="color:${(diffPct != null && diffPct < 0) ? '#c0392b' : '#5f7183'}">${U.fmtPct(diffPct)}</td>`;
            }

            // Active period
            const planNum = planEditing ? U.planVal(row, 'p').num : per[0];
            const actual  = per[1];
            let pct = per[2];
            if (!row.pctOfSale && planNum && actual != null) pct = actual / planNum;
            const planCell = planEditing
                ? SalePdPlan.render.input(row, 'p', tint)
                : (per[0] != null ? U.fmt(per[0], row.unit) : '–');

            const pctColor = U.pctPerPlanColor(row, pct, per[0]);
            const actualCls = actual != null
                ? `pdp-actual${actual < 0 ? ' negative' : ''}`
                : 'pdp-actual empty';
            // Item owners may correct Actual values while Edit Actual is on, even before
            // an Odoo source is mapped. Calculated, percentage, and price rows remain read-only.
            // actualCanEdit is what makes "item owners" real — without it this branch let
            // any department type into NG FI / NG Rework / NG Hold, since it is OR'd ahead
            // of the ownership gate below. Accounting still reaches every row: dept AF
            // resolves to actualCanEdit on everything.
            const sourceActualEditing = SalePdPlan.state.isEditActual &&
                SalePdPlan.state.tab !== 'm' &&
                row.actualCanEdit &&
                row.actualEntryUsesSource === true;
            // Correcting a frozen month opens every row that structurally owns an Actual,
            // Month Total included, and ignores item ownership — Accounting is the only
            // role that gets here at all, and it corrects on every department's behalf
            // (Expenses drops the same ownership gate once a month is frozen).
            // manualActual is structural — "this row's Actual is typed, not synced" — and
            // says nothing about who owns the row, so it has to be ANDed with
            // actualCanEdit rather than offered as an alternative to it. Left as an OR it
            // handed every department an input on every manual row (MK could edit Actual
            // outside its own categories while Edit Revise, gated on sec.canEdit, stayed
            // correct). The server rejected those saves, so the leak was in the UI only.
            // Manual rows keep their Month Total input; synced rows stay week-tabs-only.
            const actualEditing = sourceActualEditing ||
                (SalePdPlan.state.isEditActual &&
                    (SalePdPlan.util.frozenAdjust() ||
                        (row.actualCanEdit &&
                            (row.manualActual || SalePdPlan.state.tab !== 'm'))) &&
                    U.editableActual(row));
            const actualCell = actualEditing
                ? SalePdPlan.render.actualInput(row, tint)
                : `<span class="${actualCls}">${actual != null ? U.fmt(actual, row.unit) : '–'}</span>`;

            return `
                <tr class="${cls}" data-r="${row.r}">
                    <td class="pdp-desc" style="padding-left:${pad}px; color:${labelColor};" title="${U.esc(labelTxt)}"><div class="pdp-desc-line"><span class="pdp-desc-clamp">${U.richText(labelTxt)}</span>${SalePdPlan.history.button(row)}</div></td>
                    <td class="pdp-unit" title="${U.esc(row.unit)}">${U.esc(row.unit)}</td>
                    ${beforeRevisedCells}
                    <td class="num brd" data-field="p" style="color:${tint}">${planCell}</td>
                    <td class="num">${actualCell}</td>
                    <td class="num pdp-pct" style="color:${pctColor}; font-weight:700">${(per[0] != null || per[1] != null) ? U.fmtPct(pct) : '–'}</td>
                    <td class="pdp-cmt">${SalePdPlan.render.comment(row)}</td>
                </tr>`;
        },

        // Open to every viewer and scoped to the active tab, so a note left on Week 1
        // doesn't bleed into Week 2 or the Month Total.
        //
        // No department gate on purpose: SavePdPlanAsync accepts a comment on any
        // category from any department (the dept gate owns the *figures*), so the box
        // has to be offered to everyone or the server rule is unreachable from the UI.
        // Structural rows — spacer/sub, which carry no budget_month row to attach a
        // remark to — still render as read-only text.
        comment(row) {
            // Every tab owns its comment, the comparison tab included — 'cmp' is stored on
            // its own column (TrnBudgetMonth.budget_month_remark_compare), not shared with
            // Month Total's.
            const tab = SalePdPlan.state.tab;
            const val = row.values.remarks?.[tab] ?? '';
            if (row.parentItemId == null) {
                return `<span class="pdp-cmt-text">${SalePdPlan.util.esc(val)}</span>`;
            }
            // Autosave-on-blur textarea, mirroring OTDashboard. data-orig holds the persisted
            // value for change-detection (no more commentEdits staging); it auto-grows to fit.
            const key = row.parentItemId + ':' + row.r + ':' + tab;
            return `<textarea class="cmt-in" rows="1" data-key="${SalePdPlan.util.esc(key)}"
                           data-orig="${SalePdPlan.util.esc(val)}" placeholder="Add comment…" maxlength="255">${SalePdPlan.util.esc(val)}</textarea>`;
        },

        input(row, field, tint) {
            const pv = SalePdPlan.util.planVal(row, field);
            return `<input class="pdp-in" type="text" inputmode="decimal" autocomplete="off" value="${SalePdPlan.util.esc(pv.display)}"
                           style="color:${tint}" data-item-id="${row.parentItemId}" data-r="${row.r}" data-field="${field}" data-key="${SalePdPlan.util.esc(pv.key)}">`;
        },

        // Same control as input() but bound to state.actuals (field "a"). Kept separate so
        // an Actual edit can never be mistaken for a Plan edit in the save payload.
        actualInput(row, tint) {
            const av = SalePdPlan.util.actualVal(row);
            return `<input class="pdp-in" type="text" inputmode="decimal" autocomplete="off" value="${SalePdPlan.util.esc(av.display)}"
                           style="color:${tint}" data-r="${row.r}" data-field="a" data-key="${SalePdPlan.util.esc(av.key)}">`;
        },

        bindInputs() {
            document.querySelectorAll('#pdpSections .pdp-in').forEach(inp => {
                inp.addEventListener('input', () => SalePdPlan.actions.onEdit(inp));
            });
            // An Actual entry feeds derived cells across every section, so rather than
            // patching each one live (as the Plan side does) the whole worksheet is
            // re-derived once the field is committed — on blur/Enter, never mid-typing.
            document.querySelectorAll('#pdpSections .pdp-in[data-field="a"]').forEach(inp => {
                inp.addEventListener('change', () => SalePdPlan.actions.onActualCommitted());
                inp.addEventListener('keydown', e => { if (e.key === 'Enter') inp.blur(); });
            });
            // Comment: autosave on blur, grow while typing — mirrors OTDashboard's box.
            // Ctrl/Cmd+Enter saves (blurs); plain Enter keeps a newline in the textarea.
            document.querySelectorAll('#pdpSections .cmt-in').forEach(inp => {
                inp.addEventListener('focusin', () => SalePdPlan.render.showCommentCount(inp));
                inp.addEventListener('focusout', () => {
                    // Chip goes first: saveComment can re-measure the box, and it has to
                    // measure it without the focus padding the chip sits in.
                    SalePdPlan.render.hideCommentCount(inp);
                    SalePdPlan.actions.saveComment(inp);
                });
                inp.addEventListener('input', () => {
                    SalePdPlan.render.autoSizeComment(inp);
                    SalePdPlan.render.updateCommentCount(inp);
                });
                inp.addEventListener('keydown', e => {
                    if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) inp.blur();
                });
            });
        },

        // Grows (or shrinks) one comment box to its own text. Height is cleared first
        // because scrollHeight only reports the full content height while the element
        // isn't already stretched to it. The +2 covers the 1px top/bottom border, which
        // box-sizing counts in height but scrollHeight leaves out.
        //
        // A box inside a collapsed section measures as zero — writing that back would
        // flatten it, so it is left at the height rows="1" gives it and re-measured by
        // whoever reveals it (actions.toggle / toggleAll).
        autoSizeComment(el) {
            el.style.height = 'auto';
            const h = el.scrollHeight;
            if (h === 0) return;
            el.style.height = (h + 2) + 'px';
        },
        // root defaults to the whole worksheet; pass one .pdp-sec to size just that
        // section's boxes (the selector still resolves against the document tree).
        autoSizeAllComments(root) {
            (root || document).querySelectorAll('#pdpSections .cmt-in')
                .forEach(SalePdPlan.render.autoSizeComment);
        },
        // "123 / 255" for the box being typed into. The chip is built on focus and
        // dropped on blur — one node at a time, so a re-rendered worksheet can't leave
        // stale chips behind and hundreds of idle boxes cost nothing.
        showCommentCount(el) {
            const td = el.closest('td');
            if (!td || td.querySelector('.cmt-count')) return;
            const chip = document.createElement('span');
            chip.className = 'cmt-count';
            td.appendChild(chip);
            SalePdPlan.render.updateCommentCount(el);
            SalePdPlan.render.autoSizeComment(el);
        },
        // Reads the limit off the element so the box stays the single source of truth for
        // it (maxlength="255" mirrors TrnBudgetMonth.budget_month_remark's nvarchar(255)).
        updateCommentCount(el) {
            const chip = el.closest('td')?.querySelector('.cmt-count');
            if (!chip) return;
            const max = Number(el.getAttribute('maxlength')) || 255;
            const n = el.value.length;
            chip.textContent = `${n} / ${max}`;
            chip.classList.toggle('warn', n >= max - 25 && n < max);
            chip.classList.toggle('full', n >= max);
        },
        hideCommentCount(el) {
            el.closest('td')?.querySelector('.cmt-count')?.remove();
            SalePdPlan.render.autoSizeComment(el);
        },

        syncCommentHighlight(el) {
            const tr = el.closest('tr');
            if (!tr) return;
            tr.classList.toggle('has-cmt', el.value.trim() !== '');
        },

        toggleAllButton(isOpen) {
            const icon = document.getElementById('pdpToggleAllIcon');
            const text = document.getElementById('pdpToggleAllText');
            if (!icon || !text) return;
            icon.className = isOpen ? 'bi bi-arrows-collapse' : 'bi bi-arrows-expand';
            text.textContent = isOpen ? 'Collapse All' : 'Expand All';
        },

        // Edit Plan / Edit Revise / Edit Actual triggers are mutually exclusive — entering
        // one hides the others and shows only that mode's Save/Cancel pair.
        // Header lock badge + the single Freeze/Unfreeze toggle. A frozen period is
        // closed: the server rejects Sync and Save regardless, this just stops the user
        // getting that far. The button's label and handler are rewritten here on every
        // load rather than living in the markup, so the two directions can never both be
        // live at once (Expenses does the same with #btnFreeze).
        frozenState() {
            const frozen = SalePdPlan.state.data?.isFrozen === true;
            const set = (id, show) => { const el = document.getElementById(id); if (el) el.style.display = show ? '' : 'none'; };
            set('pdpFrozenBadge', frozen);
            set('pdpFreeze',      IS_ACCOUNTING);
            const freezeButton = document.getElementById('pdpFreeze');
            if (freezeButton) {
                freezeButton.innerHTML = frozen
                    ? '<i class="bi bi-unlock me-1"></i>Unfreeze'
                    : '<i class="bi bi-lock me-1"></i>Freeze';
                freezeButton.onclick = () => SalePdPlan.actions.setFrozen(!frozen);
            }
            const sync = document.getElementById('pdpSyncActual');
            if (sync) sync.disabled = frozen;
        },

        editButtons() {
            const s = SalePdPlan.state;
            // "vs Last Month" is a read-only comparison report — nothing on it is
            // editable, so the Edit Plan/Revise/Actual triggers hide entirely on that tab.
            // A frozen period hides them for the same reason: the save would be rejected.
            const showTriggers = !s.isEditPlan && !s.isEditRevise && !s.isEditActual
                && s.tab !== 'cmp' && s.data?.isFrozen !== true;
            // …with one exception: Accounting keeps correcting Actual after the close,
            // on Month Total as well as Week 1-4 (the frozen endpoint accepts both).
            const frozenAdjust = SalePdPlan.util.frozenAdjust();
            const showActualTrigger = !s.isEditPlan && !s.isEditRevise && !s.isEditActual
                && s.tab !== 'cmp' && frozenAdjust;
            const canEditAnySection = (s.data?.sections || []).some(sec => sec.canEdit !== false);
            const set = (id, show) => { const el = document.getElementById(id); if (el) el.style.display = show ? '' : 'none'; };
            // "Before Revised" only renders on Month Total, so its Edit Plan trigger is
            // scoped to that tab too — Week 1-4 has no such column to edit.
            set('pdpEditPlan',      showTriggers && canEditAnySection && s.tab === 'm');
            set('pdpEditRevise',    showTriggers && canEditAnySection && s.tab !== 'm');
            set('pdpEditActual',    (showTriggers && canEditAnySection && s.tab !== 'm') || showActualTrigger);
            const editActual = document.getElementById('pdpEditActual');
            if (editActual) {
                // Frozen corrections are a different act from routine Actual entry and
                // land on a different endpoint — the label has to say so.
                editActual.innerHTML = frozenAdjust
                    ? '<i class="bi bi-pencil-square me-1"></i>Adjust Frozen Actual'
                    : '<i class="bi bi-pencil-square me-1"></i>Edit Actual';
            }
            set('pdpSaveActualBtn', s.isEditActual);
            set('pdpCancelActual',  s.isEditActual);
            set('pdpSavePlanBtn',   s.isEditPlan);
            set('pdpCancelPlan',    s.isEditPlan);
            // Only the top-bar Save/Cancel Revise pair for the *global* "Edit Revise"
            // trigger (editReviseSectionId == null, editing every section at once) —
            // a scoped per-section edit shows its own pair inline instead (render.sections).
            const isGlobalRevise = s.isEditRevise && s.editReviseSectionId == null;
            set('pdpSaveReviseBtn', isGlobalRevise);
            set('pdpCancelRevise',  isGlobalRevise);
        }
    },

    // ── actions ─────────────────────────────────────────────────────
    actions: {
        // ── KPI card row picker ───────────────────────────────────────────
        loadKpiRows() {
            try {
                const raw = localStorage.getItem(SalePdPlan.kpiStorageKey);
                if (raw) {
                    const arr = JSON.parse(raw);
                    if (Array.isArray(arr)) return arr.map(Number).filter(Number.isFinite);
                }
            } catch (err) { /* corrupt or blocked storage — fall back to the defaults */ }
            return SalePdPlan.kpiDefaultRows.slice();
        },

        // Reconciles the saved picks against the rows this period actually has: keeps the
        // valid ones in order, drops duplicates and rows that no longer exist, then pads
        // from the defaults and finally from anything left in the catalog, so the strip
        // always fills its six cards.
        resolveKpiRows(index = SalePdPlan.util.kpiIndex()) {
            const all = index.groups.flatMap(g => g.items.map(it => it.r));
            const picked = [];
            const take = r => {
                if (picked.length < 6 && all.includes(r) && !picked.includes(r)) picked.push(r);
            };
            SalePdPlan.state.kpiRows.forEach(take);
            SalePdPlan.kpiDefaultRows.forEach(take);
            all.forEach(take);
            return picked;
        },

        onKpiColChange(slot, value) {
            const r = Number(value);
            if (!Number.isFinite(r)) return;
            const rows = SalePdPlan.actions.resolveKpiRows();
            if (slot < 0 || slot >= rows.length) return;
            // Picking a row another card already shows swaps the two — no card ends up
            // duplicated, and none is left empty.
            const taken = rows.indexOf(r);
            if (taken !== -1) rows[taken] = rows[slot];
            rows[slot] = r;
            SalePdPlan.state.kpiRows = rows;
            try {
                localStorage.setItem(SalePdPlan.kpiStorageKey, JSON.stringify(rows));
            } catch (err) { /* storage unavailable — the pick just won't persist */ }
            SalePdPlan.render.kpis();
        },

        async load() {
            const year  = document.getElementById('pdpYear').value;
            const month = document.getElementById('pdpMonth').value;
            const host  = document.getElementById('pdpSections');
            host.innerHTML = '<div class="pdp-msg">กำลังโหลดข้อมูล...</div>';
            try {
                const res = await fetch(`/api/budget/pd-plan?year=${encodeURIComponent(year)}&month=${encodeURIComponent(month)}`);
                if (!res.ok) { host.innerHTML = '<div class="pdp-msg text-danger">โหลดข้อมูลไม่สำเร็จ</div>'; return; }
                const data = await res.json();
                SalePdPlan.state.data  = data;
                SalePdPlan.state.edits = {};
                SalePdPlan.state.isEditPlan   = false;
                SalePdPlan.state.isEditRevise = false;
                SalePdPlan.state.isEditActual = false;
                SalePdPlan.state.editReviseSectionId = null;
                // Hand-keyed Actuals are UI-only, so a fresh period starts with a clean slate.
                SalePdPlan.state.actuals = {};
                // default: all sections expanded (matches prototype)
                SalePdPlan.state.open = {};
                (data.sections || []).forEach(s => { SalePdPlan.state.open[s.id] = true; });
                SalePdPlan.render.toggleAllButton(true);
                SalePdPlan.render.editButtons();
                // Empty stamp means this period has never been synced — say so instead of
                // leaving the markup's default text, which reads as "already synced".
                document.getElementById('pdpSyncText').textContent = data.actualsSyncedAt
                    ? `Actuals synced from Odoo · ${data.actualsSyncedAt}`
                    : 'Actuals not synced from Odoo yet';
                SalePdPlan.render.frozenState();
                SalePdPlan.render.tabs();
                SalePdPlan.render.kpis();
                SalePdPlan.render.mappingWarnings();
                SalePdPlan.render.sections();
            } catch {
                host.innerHTML = '<div class="pdp-msg text-danger">Connection error</div>';
            }
        },

        setTab(key) {
            if (SalePdPlan.state.tab === key) return;
            SalePdPlan.state.tab = key;
            if (key === 'cmp') {
                // Nothing renders as an <input> on the comparison tab — drop any
                // in-progress edit mode so its Save/Cancel pair doesn't linger.
                SalePdPlan.state.isEditPlan   = false;
                SalePdPlan.state.isEditRevise = false;
                SalePdPlan.state.isEditActual = false;
                SalePdPlan.state.editReviseSectionId = null;
                SalePdPlan.state.edits = {};
            } else if (key !== 'm' && SalePdPlan.state.isEditPlan) {
                // "Before Revised" only exists on Month Total — leaving it while editing
                // that column drops plan-edit mode so its Save/Cancel pair doesn't linger.
                SalePdPlan.state.isEditPlan = false;
                SalePdPlan.state.edits = {};
            }
            // rebuild period-dependent UI; edits are keyed by tab so they persist
            SalePdPlan.render.tabs();
            SalePdPlan.render.kpis();
            SalePdPlan.render.editButtons();
            SalePdPlan.render.sections();
        },

        // A comment box inside a collapsed section measures as zero, so it was skipped
        // when the worksheet rendered — this is the first moment it can be sized for real.
        toggle(secId) {
            SalePdPlan.state.open[secId] = !SalePdPlan.state.open[secId];
            const el = document.querySelector(`.pdp-sec[data-sec="${CSS.escape(secId)}"]`);
            if (!el) return;
            el.classList.toggle('is-open', SalePdPlan.state.open[secId]);
            if (SalePdPlan.state.open[secId]) SalePdPlan.render.autoSizeAllComments(el);
        },

        toggleAll() {
            const ids = (SalePdPlan.state.data?.sections || []).map(s => s.id);
            const anyOpen = ids.some(id => SalePdPlan.state.open[id]);
            ids.forEach(id => { SalePdPlan.state.open[id] = !anyOpen; });
            document.querySelectorAll('.pdp-sec').forEach(el => el.classList.toggle('is-open', !anyOpen));
            SalePdPlan.render.toggleAllButton(!anyOpen);
            if (!anyOpen) SalePdPlan.render.autoSizeAllComments();
        },

        onEdit(inp) {
            // Strip anything that isn't part of a number before it ever reaches
            // state.edits — covers typing, IME composition, and paste alike, since all
            // of them fire the same 'input' event.
            const cleaned = SalePdPlan.util.sanitizeNumInput(inp.value);
            if (cleaned !== inp.value) {
                const tail = inp.value.length - (inp.selectionStart ?? inp.value.length);
                inp.value = cleaned;
                const pos = Math.max(0, cleaned.length - tail);
                if (document.activeElement === inp) inp.setSelectionRange(pos, pos);
            }

            const byR = SalePdPlan.util.byR();
            const row = byR[Number(inp.dataset.r)];

            // Actual entry writes to its own store and has no Plan baseline to diff
            // against — a blank clears it. Everything downstream refreshes on 'change'
            // (see bindInputs) rather than per keystroke, so typing keeps focus.
            if (inp.dataset.field === 'a') {
                SalePdPlan.state.actuals[inp.dataset.key] = inp.value;
                return;
            }

            // Skip cells the user touched but left at their original value (e.g. typed
            // then backspaced back to the same number) — keeps state.edits, and so the
            // save payload, limited to cells that actually changed, avoiding a no-op
            // DB write/row for them.
            const base = row ? (inp.dataset.field === 'o' ? (row.values.planOrg ?? null) : SalePdPlan.util.period(row)[0]) : null;
            if (SalePdPlan.util.parseNum(inp.value) === base) {
                delete SalePdPlan.state.edits[inp.dataset.key];
            } else {
                SalePdPlan.state.edits[inp.dataset.key] = inp.value;
            }
            // live-recompute the row's % Plan cell (plan-field edits only)
            if (inp.dataset.field === 'p') {
                const tr  = inp.closest('tr');
                if (row && tr) {
                    const per = SalePdPlan.util.period(row);
                    const planNum = SalePdPlan.util.planVal(row, 'p').num;
                    const actual = per[1];
                    const pctCell = tr.querySelector('.pdp-pct');
                    if (pctCell) {
                        let pct = per[2];
                        if (!row.pctOfSale && planNum && actual != null) pct = actual / planNum;
                        pctCell.textContent = (per[0] != null || per[1] != null) ? SalePdPlan.util.fmtPct(pct) : '–';
                        pctCell.style.color = SalePdPlan.util.pctPerPlanColor(row, pct, per[0]);
                    }
                }
            }
            // Section 1's Total/Price-Pcs, Section 2's Cost/Pcs + %-rows, and Section 3's
            // Total used/NG FM/%NG are derived from the component rows' Plan — preview
            // them live while typing too, not just after the next full render (tab
            // switch/Save/Cancel already re-derive via util.deriveAll).
            SalePdPlan.actions.refreshSection1Live();
            SalePdPlan.actions.refreshSection2Live();
            SalePdPlan.actions.refreshSection3Live();
            SalePdPlan.actions.refreshSection4Live();
            // plan edits shift KPI attainment badges
            SalePdPlan.render.kpis();
        },

        // See onEdit() above — patches displayed text only, never row.values, so it can
        // never drift from the next full re-render's real (util.deriveSection1) numbers.
        refreshSection1Live() {
            const field = SalePdPlan.state.isEditPlan ? 'o' : (SalePdPlan.state.isEditRevise ? 'p' : null);
            if (!field) return;
            const sec = (SalePdPlan.state.data?.sections || [])[0];
            if (!sec) return;

            const U = SalePdPlan.util;
            const triplets = U.section1Triplets(sec.rows);
            if (triplets.length < 2 || triplets[triplets.length - 1][0].kind !== 'total') return;

            const liveVal = row => U.planVal(row, field).num;
            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const setCell = (row, val) => {
                const cell = document.querySelector(`tr[data-r="${row.r}"] td[data-field="${field}"]`);
                if (cell) cell.textContent = U.fmt(val, row.unit);
            };

            const components = triplets.slice(0, -1);
            const [totalPcs, totalBaht, totalPrice] = triplets[triplets.length - 1];
            const pcsSum  = components.reduce((acc, [p]) => add(acc, liveVal(p)), null);
            const bahtSum = components.reduce((acc, [, b]) => add(acc, liveVal(b)), null);

            setCell(totalPcs, pcsSum);
            setCell(totalBaht, bahtSum);
            setCell(totalPrice, pcsSum ? bahtSum / pcsSum : null);

            components.forEach(([pcsRow, bahtRow, priceRow]) => {
                const p = liveVal(pcsRow), b = liveVal(bahtRow);
                setCell(priceRow, p ? b / p : null);
            });
        },

        // Section 2's Cost/Pcs (÷ its own Pcs/Baht) and both %-rows (÷ Section 1's
        // "-Trading part") — same live-preview approach as refreshSection1Live above,
        // and depends on it for Trading part's own live Pcs/Baht.
        refreshSection2Live() {
            const field = SalePdPlan.state.isEditPlan ? 'o' : (SalePdPlan.state.isEditRevise ? 'p' : null);
            if (!field) return;
            const secs = SalePdPlan.state.data?.sections || [];
            if (secs.length < 2) return;

            const U = SalePdPlan.util;
            const allRows = secs.flatMap(s => s.rows.filter(r => r.kind !== 'spacer' && r.kind !== 'sub'));
            const pctPurIdx = allRows.findIndex(r => r.unit === '% Pur TD/Sale TD');
            if (pctPurIdx < 2) return;
            const pctPurRow  = allRows[pctPurIdx];
            const pctCostRow = allRows[pctPurIdx - 1];
            const costRow    = allRows[pctPurIdx - 2];
            if (pctCostRow.unit !== '% Cost per unit/Price (TD)' || costRow.unit !== 'Cost/Pcs') return;

            const costIdx = pctPurIdx - 2;
            let bahtRow = null;
            for (let i = costIdx - 1; i >= 0 && !bahtRow; i--) {
                if (allRows[i].unit === 'Baht' && !allRows[i].label) bahtRow = allRows[i];
            }
            const bahtIdx = bahtRow ? allRows.indexOf(bahtRow) : -1;
            const pcsRow = bahtIdx > 0 && allRows[bahtIdx - 1].unit === 'Pcs' ? allRows[bahtIdx - 1] : null;
            if (!bahtRow || !pcsRow) return;

            const trading = U.section1Triplets(secs[0].rows)[0];
            if (!trading) return;
            const [tradingPcs, tradingBaht] = trading;

            const liveVal = row => U.planVal(row, field).num;
            const div = (a, b) => (b ? a / b : null);
            const setCell = (row, val) => {
                const cell = document.querySelector(`tr[data-r="${row.r}"] td[data-field="${field}"]`);
                if (cell) cell.textContent = U.fmt(val, row.unit);
            };

            const pcs = liveVal(pcsRow), baht = liveVal(bahtRow);
            const cost = div(baht, pcs);
            setCell(costRow, cost);

            const tPcs = liveVal(tradingPcs), tBaht = liveVal(tradingBaht);
            const tPrice = div(tBaht, tPcs);
            setCell(pctCostRow, div(cost, tPrice));
            setCell(pctPurRow, div(pcs, tPcs));
        },

        // Section 4's Inventory WIP/FG block: Total Inventory, Ending Inventory, its %,
        // Stock Count and the three WIP/FG sub-totals are all computed from the editable
        // inputs above them (Stock Beginning / Adj.Stock / Stock Diff / the WIP & FG detail
        // lines). Mirrors util.deriveSection4's Inventory chain but reads live edit values
        // and only patches on-screen text — matching refreshSection1-3Live. Rows resolved
        // exactly like deriveSection4 so a null lookup there stays a no-op here too.
        refreshSection4Live() {
            const field = SalePdPlan.state.isEditPlan ? 'o' : (SalePdPlan.state.isEditRevise ? 'p' : null);
            if (!field) return;
            const secs = SalePdPlan.state.data?.sections || [];
            if (!secs.length) return;

            const U = SalePdPlan.util;
            const matSec = secs.find(s => s.rows.some(r => ['ending materials', 'stock beginning (erp)'].includes(U.rowKey(r.label))));
            if (!matSec) return;
            const mat = matSec.rows.filter(r => r.kind !== 'spacer');

            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const div = (a, b) => (b ? a / b : null);
            const liveVal = row => row ? U.planVal(row, field).num : null;
            const setCell = (row, val) => {
                if (!row) return;
                const cell = document.querySelector(`tr[data-r="${row.r}"] td[data-field="${field}"]`);
                if (cell) cell.textContent = (val != null ? U.fmt(val, row.unit) : '–');
            };

            const invRow = lbl => U.unitRowForItem(mat, U.byKeyIn(mat, [lbl]), 'Pcs');
            const stockBeginRow = invRow('stock beginning (erp)');
            const addPurchaseFgRow = invRow('add : purchase fg');
            const addPdOutputRow = invRow('add : pd output');
            const totalInvRow = invRow('total inventory for sale');
            const lessSaleRow = invRow('less : sale in month');
            const adjStockRow = U.byKeyIn(mat, ['less : adj.stock']);
            const endingInvRow = invRow('ending inventory (erp)');
            const pctEndingRow = U.byKeyIn(mat, ['% ending inventory /sale plan (qty)']);
            const stockCountRow = invRow('stock count');
            const stockDiffRow = invRow('stock diff');
            const totalWipRow = invRow('total wip');
            const totalFgRow = invRow('total fg');
            const totalWipFgRow = invRow('total wip & fg');
            const detailHeader = U.byKeyIn(mat, ['detail stock ending (stock count)']);

            // Sale total Pcs for the % row — from Section 1's grand total (read live too, in
            // case Section 1 is being edited in the same pass).
            const s1 = U.section1Triplets(secs[0]?.rows || []);
            const saleTotalPcsRow = s1.length ? s1[s1.length - 1][0] : null;
            const saleTotalPcs = liveVal(saleTotalPcsRow);

            const totalInv = add(add(liveVal(stockBeginRow), liveVal(addPurchaseFgRow)), liveVal(addPdOutputRow));
            setCell(totalInvRow, totalInv);
            const endingRaw = add(add(totalInv, liveVal(lessSaleRow)), liveVal(adjStockRow));
            const endingInv = endingRaw == null ? null : Math.round(endingRaw);
            setCell(endingInvRow, endingInv);
            setCell(pctEndingRow, div(endingInv, saleTotalPcs));
            setCell(stockCountRow, add(endingInv, liveVal(stockDiffRow)));

            const sumPcsBetween = (startRow, endRow) => {
                if (!startRow || !endRow) return null;
                const lo = mat.indexOf(startRow), hi = mat.indexOf(endRow);
                if (lo < 0 || hi < 0) return null;
                let s = null;
                for (let i = lo + 1; i < hi; i++) if (mat[i].unit === 'Pcs') s = add(s, liveVal(mat[i]));
                return s;
            };
            const totalWip = sumPcsBetween(detailHeader, totalWipRow);
            const totalFg = sumPcsBetween(totalWipRow, totalFgRow);
            setCell(totalWipRow, totalWip);
            setCell(totalFgRow, totalFg);
            setCell(totalWipFgRow, add(totalWip, totalFg));
        },

        // Shared by every "3.x PD-Plan" NG-rate sub-block — see util.applyNgRate for the
        // formula; this only patches the on-screen text, matching refreshSection1Live.
        liveApplyNgRate(allRows, field, baseRow, ngLabel, rate) {
            if (!baseRow || baseRow.unit !== 'Pcs') return null;
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const ngLabels = Array.isArray(ngLabel) ? ngLabel : [ngLabel];
            const wantedLabels = ngLabels.map(normalizeLabel);
            const ngRow = ngLabel && typeof ngLabel === 'object' && !Array.isArray(ngLabel)
                ? ngLabel
                : allRows.find(r => wantedLabels.includes(normalizeLabel(r.label)));
            if (!ngRow) return null;
            const pctRow = allRows[allRows.indexOf(ngRow) + 1];

            const U = SalePdPlan.util;
            const setCell = (row, val) => {
                const cell = document.querySelector(`tr[data-r="${row.r}"] td[data-field="${field}"]`);
                if (cell) cell.textContent = U.fmt(val, row.unit);
            };
            const div = (a, b) => (b ? a / b : null);

            const basePcs = U.planVal(baseRow, field).num;
            const ngPlan = basePcs != null ? basePcs * rate : null;
            setCell(ngRow, ngPlan);
            const pctUnit = normalizeLabel(pctRow?.unit).replace(/\s/g, '');
            if (pctRow && pctUnit.startsWith('%ng')) setCell(pctRow, div(ngPlan, basePcs));
            return { row: ngRow, value: ngPlan };
        },

        liveApplyNgTotal(allRows, field, liveNgValues) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const compactLabel = value => normalizeLabel(value).replace(/\s/g, '');
            const totalItemRow = allRows.find(r => compactLabel(r.label) === 'totalng(fm&tp&fi&other)');
            const totalRow = SalePdPlan.util.pcsRowForItem(allRows, totalItemRow);
            if (!totalRow) return null;

            const overrides = new Map((liveNgValues || []).filter(Boolean).map(x => [x.row.r, x.value]));
            const ngRows = allRows.filter(r => {
                const label = normalizeLabel(r.label);
                return r !== totalRow && r.unit === 'Pcs' && (label === 'ng' || label.startsWith('ng '));
            });
            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const total = ngRows.reduce((sum, row) => add(sum, overrides.has(row.r) ? overrides.get(row.r) : SalePdPlan.util.planVal(row, field).num), null);
            const cell = document.querySelector(`tr[data-r="${totalRow.r}"] td[data-field="${field}"]`);
            if (cell) cell.textContent = SalePdPlan.util.fmt(total, totalRow.unit);
            return total;
        },

        liveApplyNgPerFm(allRows, field, totalNg, totalUsedPcsRow, enPcsRow) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const compact = value => normalizeLabel(value).replace(/\s/g, '');
            const pctRow = allRows.find(r => compact(r.unit) === '%ngperfm');
            if (!pctRow) return;

            const U = SalePdPlan.util;
            const totalUsedPcs = totalUsedPcsRow ? U.planVal(totalUsedPcsRow, field).num : null;
            const enPcs = enPcsRow ? U.planVal(enPcsRow, field).num : null;
            const denominator = (totalUsedPcs == null && enPcs == null) ? null : (totalUsedPcs ?? 0) + (enPcs ?? 0);
            const pct = totalNg != null && denominator ? totalNg / denominator : null;
            const cell = document.querySelector(`tr[data-r="${pctRow.r}"] td[data-field="${field}"]`);
            if (cell) cell.textContent = U.fmt(pct, pctRow.unit);
        },

        // Returns the computed value (not just DOM-patches it) so callers further down
        // the live chain (Total Pcs, Cost/Pcs, …) can reuse it without re-deriving.
        liveApplyNetOutput(allRows, field, totalNg, totalUsedPcsRow, enPcsRow) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const byLabel = label => allRows.find(r => normalizeLabel(r.label) === normalizeLabel(label));
            const netOutputRow = SalePdPlan.util.pcsRowForItem(allRows, byLabel('Net Output'));
            if (!netOutputRow) return null;

            const U = SalePdPlan.util;
            const stockVarianceRow = U.pcsRowForItem(allRows, byLabel('Less: Stock variance (By PD STD)'));
            const stockOutOtherRow = U.pcsRowForItem(allRows, byLabel('Less: Stock out other'));
            const value = U.netOutputValue(
                totalUsedPcsRow ? U.planVal(totalUsedPcsRow, field).num : null,
                enPcsRow ? U.planVal(enPcsRow, field).num : null,
                stockVarianceRow ? U.planVal(stockVarianceRow, field).num : null,
                stockOutOtherRow ? U.planVal(stockOutOtherRow, field).num : null,
                totalNg);
            const cell = document.querySelector(`tr[data-r="${netOutputRow.r}"] td[data-field="${field}"]`);
            if (cell) cell.textContent = U.fmt(value, netOutputRow.unit);
            return value;
        },

        // Same "returns what it patched" shape as liveApplyNetOutput above.
        liveApplyNetOutputBaht(allRows, field) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const byLabel = label => allRows.find(r => normalizeLabel(r.label) === normalizeLabel(label));
            const U = SalePdPlan.util;
            const netOutputBahtRow = U.bahtRowForItem(allRows, byLabel('Net Output'));
            if (!netOutputBahtRow) return null;

            const ngFmBahtRow = U.bahtRowForItem(allRows, byLabel('NG FM'));
            const ngEnBahtRow = U.bahtRowForItem(allRows, byLabel('NG EN'));
            const value = U.netOutputBahtValue(
                ngFmBahtRow ? U.planVal(ngFmBahtRow, field).num : null,
                ngEnBahtRow ? U.planVal(ngEnBahtRow, field).num : null);
            const cell = document.querySelector(`tr[data-r="${netOutputBahtRow.r}"] td[data-field="${field}"]`);
            if (cell) cell.textContent = U.fmt(value, netOutputBahtRow.unit);
            return value;
        },

        // Net Output [Cost/Pcs] + [% Cost per unit/Price (FM)] live preview — same shape
        // as applyNetOutputCost, but reuses the just-computed live Net Output Pcs/Baht
        // (passed in) instead of re-deriving them, and only patches the active field cell.
        liveApplyNetOutputCost(allRows, field, netOutputPcs, netOutputBaht, secs) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const byLabel = label => allRows.find(r => normalizeLabel(r.label) === normalizeLabel(label));
            const U = SalePdPlan.util;
            const netOutputBahtRow = U.bahtRowForItem(allRows, byLabel('Net Output'));
            const costRow = U.rowAfterByUnit(allRows, netOutputBahtRow, 'Cost/Pcs');
            if (!costRow) return;

            const div = (a, b) => (b ? a / b : null);
            const setCell = (row, val) => {
                const cell = document.querySelector(`tr[data-r="${row.r}"] td[data-field="${field}"]`);
                if (cell) cell.textContent = U.fmt(val, row.unit);
            };
            const cost = div(netOutputBaht, netOutputPcs);
            setCell(costRow, cost);

            const pctRow = U.rowAfterByUnit(allRows, costRow, '% Cost per unit/Price (FM)');
            const scsPart = U.section1Triplets(secs[0]?.rows || [])[1]; // "SCS Part"
            if (!pctRow || !scsPart) return;
            const [scsPcs, scsBaht] = scsPart;
            const liveVal = row => U.planVal(row, field).num;
            const scsPrice = div(liveVal(scsBaht), liveVal(scsPcs));
            setCell(pctRow, div(cost, scsPrice));
        },

        // Total [Pcs]/[Baht]/[Cost/Pcs] live preview — same "Purchase FG + Net Output"
        // shape as applySection3Total. Returns the live Total Cost/Pcs so
        // liveApplySection3CostRatio can chain off it without re-deriving.
        liveApplySection3Total(allRows, field, netOutputPcs, netOutputBaht) {
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const byLabel = label => allRows.find(r => normalizeLabel(r.label) === normalizeLabel(label));
            const U = SalePdPlan.util;
            const netOutputRow = U.pcsRowForItem(allRows, byLabel('Net Output'));
            if (!netOutputRow) return null;

            let totalPcsRow = null;
            for (let i = allRows.indexOf(netOutputRow) + 1; i < allRows.length; i++) {
                if (allRows[i].label) { totalPcsRow = allRows[i]; break; }
            }
            if (!totalPcsRow || totalPcsRow.kind !== 'total') return null;
            const totalBahtRow = U.bahtRowForItem(allRows, totalPcsRow);
            if (!totalBahtRow) return null;
            const totalCostRow = U.rowAfterByUnit(allRows, totalBahtRow, 'Cost/Pcs');

            const purchaseFgItemRow = byLabel('Purchase FG');
            const purchaseFgPcsRow = U.pcsRowForItem(allRows, purchaseFgItemRow);
            const purchaseFgBahtRow = U.bahtRowForItem(allRows, purchaseFgItemRow);

            const liveVal = row => U.planVal(row, field).num;
            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const div = (a, b) => (b ? a / b : null);
            const setCell = (row, val) => {
                const cell = document.querySelector(`tr[data-r="${row.r}"] td[data-field="${field}"]`);
                if (cell) cell.textContent = U.fmt(val, row.unit);
            };

            const totalPcs = add(purchaseFgPcsRow ? liveVal(purchaseFgPcsRow) : null, netOutputPcs);
            const totalBaht = add(purchaseFgBahtRow ? liveVal(purchaseFgBahtRow) : null, netOutputBaht);
            setCell(totalPcsRow, totalPcs);
            setCell(totalBahtRow, totalBaht);

            const totalCost = div(totalBaht, totalPcs);
            if (totalCostRow) setCell(totalCostRow, totalCost);
            return totalCost;
        },

        // Section 3's trailing "% Per cost mat /Selling price" live preview — mirrors
        // applySection3CostRatio, recomputing Sale Forecast's Total Price/Pcs live from
        // its components (that ratio is always derived, never entered — see
        // refreshSection1Live's identical Total-triplet recompute).
        liveApplySection3CostRatio(allRows, field, totalCost, secs) {
            if (totalCost == null) return;
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const byLabel = label => allRows.find(r => normalizeLabel(r.label) === normalizeLabel(label));
            const U = SalePdPlan.util;
            const netOutputRow = U.pcsRowForItem(allRows, byLabel('Net Output'));
            if (!netOutputRow) return;

            let totalPcsRow = null;
            for (let i = allRows.indexOf(netOutputRow) + 1; i < allRows.length; i++) {
                if (allRows[i].label) { totalPcsRow = allRows[i]; break; }
            }
            const totalBahtRow = totalPcsRow ? U.bahtRowForItem(allRows, totalPcsRow) : null;
            const totalCostRow = totalBahtRow ? U.rowAfterByUnit(allRows, totalBahtRow, 'Cost/Pcs') : null;
            const metricRow = totalCostRow ? allRows[allRows.indexOf(totalCostRow) + 1] : null;
            if (!metricRow || metricRow.kind !== 'metric') return;

            const triplets = U.section1Triplets(secs[0]?.rows || []);
            const saleTotal = triplets[triplets.length - 1];
            if (!saleTotal || saleTotal[0].kind !== 'total') return;
            const components = triplets.slice(0, -1);

            const liveVal = row => U.planVal(row, field).num;
            const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
            const pcsSum = components.reduce((acc, [p]) => add(acc, liveVal(p)), null);
            const bahtSum = components.reduce((acc, [, b]) => add(acc, liveVal(b)), null);
            const saleTotalPrice = pcsSum ? bahtSum / pcsSum : null;

            const div = (a, b) => (b ? a / b : null);
            const cell = document.querySelector(`tr[data-r="${metricRow.r}"] td[data-field="${field}"]`);
            if (cell) cell.textContent = U.fmt(div(totalCost, saleTotalPrice), metricRow.unit);
        },

        // Section 3, "3.1 PD-Plan (FM)" — Total used [Kgs] = PD output + Setup (both
        // fields, since it's a real total); NG FM/%NG via liveApplyNgRate (Plan only —
        // 0.7% is a planning assumption, never applied to Actual).
        //
        // "3.2 PD-Plan (EN)" — NG EN/%NG via liveApplyNgRate too (0.56%).
        refreshSection3Live() {
            const field = SalePdPlan.state.isEditPlan ? 'o' : (SalePdPlan.state.isEditRevise ? 'p' : null);
            if (!field) return;
            const secs = SalePdPlan.state.data?.sections || [];
            if (!secs.length) return;

            const U = SalePdPlan.util;
            // Keeps kind:"sub" rows — see deriveSection3's identical comment.
            const allRows = secs.flatMap(s => s.rows.filter(r => r.kind !== 'spacer'));
            const normalizeLabel = value => String(value || '').replace(/\s+/g, ' ').trim().toLowerCase();
            const byLabel = (...labels) => {
                const wanted = labels.map(normalizeLabel);
                return allRows.find(r => wanted.includes(normalizeLabel(r.label)));
            };
            const byLabelContaining = label => {
                const wanted = normalizeLabel(label);
                return allRows.find(r => normalizeLabel(r.label).includes(wanted));
            };
            // See deriveSection3's identical helper for why a flat +1 isn't reliable.
            const pcsAfter = anchor => {
                if (!anchor) return null;
                for (let i = allRows.indexOf(anchor) + 1; i < allRows.length; i++) {
                    if (allRows[i].unit === 'Pcs') return allRows[i];
                    if (allRows[i].label) return null;
                }
                return null;
            };
            const pcsAtOrAfter = anchor => anchor?.unit === 'Pcs' ? anchor : pcsAfter(anchor);
            const pcsBefore = anchor => {
                if (!anchor) return null;
                for (let i = allRows.indexOf(anchor) - 1; i >= 0; i--) {
                    if (allRows[i].unit === 'Pcs') return allRows[i];
                    if (allRows[i].label) return null;
                }
                return null;
            };
            const rowBefore = (anchor, predicate) => {
                if (!anchor) return null;
                for (let i = allRows.indexOf(anchor) - 1; i >= 0; i--) {
                    if (predicate(allRows[i])) return allRows[i];
                }
                return null;
            };

            const pdOutputRow  = byLabel('PD output (Good+NG)');
            const setupRow     = byLabel('Setup');
            const totalUsedRow = byLabel('Total used (Good+Setup)');
            const totalUsedPcsRow = pcsAtOrAfter(totalUsedRow);
            const enPcsRow = pcsAtOrAfter(byLabel('3.2 PD-Plan (EN)'));
            const liveNgValues = [];
            if (pdOutputRow && setupRow && totalUsedRow) {
                const liveVal = row => U.planVal(row, field).num;
                const add = (a, b) => (a == null && b == null) ? null : (a ?? 0) + (b ?? 0);
                const cell = document.querySelector(`tr[data-r="${totalUsedRow.r}"] td[data-field="${field}"]`);
                if (cell) cell.textContent = U.fmt(add(liveVal(pdOutputRow), liveVal(setupRow)), totalUsedRow.unit);

                liveNgValues.push(SalePdPlan.actions.liveApplyNgRate(allRows, field, totalUsedPcsRow, 'NG FM', 0.007));
            }

            liveNgValues.push(SalePdPlan.actions.liveApplyNgRate(allRows, field, enPcsRow, 'NG EN', 0.0056));
            liveNgValues.push(SalePdPlan.actions.liveApplyNgRate(allRows, field, pcsAtOrAfter(byLabel('PD-Plan (TP)', '3.3 PD-Plan (TP)')), 'NG TP', 0.0003));
            liveNgValues.push(SalePdPlan.actions.liveApplyNgRate(allRows, field, pcsAtOrAfter(byLabelContaining('PD-Plan (CT)')), 'NG CT', 0.0121));
            liveNgValues.push(SalePdPlan.actions.liveApplyNgRate(allRows, field, pcsAtOrAfter(byLabelContaining('PD-Plan (FI)')), 'NG FI', 0.0062));
            liveNgValues.push(SalePdPlan.actions.liveApplyNgRate(allRows, field, pcsBefore(byLabel('NG Rework')), 'NG Rework', 0.5));
            const holdNgRow = rowBefore(
                byLabel('Total NG (FM &TP&FI &Other)'),
                row => row.unit === 'Pcs' && normalizeLabel(row.label) === 'ng');
            liveNgValues.push(SalePdPlan.actions.liveApplyNgRate(allRows, field, pcsBefore(holdNgRow), holdNgRow, 0.1));
            const liveTotalNg = SalePdPlan.actions.liveApplyNgTotal(allRows, field, liveNgValues);
            SalePdPlan.actions.liveApplyNgPerFm(allRows, field, liveTotalNg, totalUsedPcsRow, enPcsRow);
            const liveNetOutputPcs = SalePdPlan.actions.liveApplyNetOutput(allRows, field, liveTotalNg, totalUsedPcsRow, enPcsRow);
            const liveNetOutputBaht = SalePdPlan.actions.liveApplyNetOutputBaht(allRows, field);
            SalePdPlan.actions.liveApplyNetOutputCost(allRows, field, liveNetOutputPcs, liveNetOutputBaht, secs);
            const liveTotalCost = SalePdPlan.actions.liveApplySection3Total(allRows, field, liveNetOutputPcs, liveNetOutputBaht);
            SalePdPlan.actions.liveApplySection3CostRatio(allRows, field, liveTotalCost, secs);
        },

        // Autosave one comment the instant its box loses focus, mirroring OTDashboard's
        // saveComment. Reuses the existing /BudgetControl/SavePdPlan endpoint with an empty
        // Items list and a single Comments entry — no dedicated endpoint needed.
        async saveComment(el) {
            const orig = el.dataset.orig ?? '';
            const val  = el.value.trim();
            if (val === orig) return;                 // no change → skip

            const [itemId, r, tab] = el.dataset.key.split(':');
            el.disabled = true;
            try {
                const resp = await fetch('/BudgetControl/SavePdPlan', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': SalePdPlan.state.token
                    },
                    body: JSON.stringify({
                        Year: SalePdPlan.util.year(),
                        Month: SalePdPlan.util.month(),
                        Items: [],
                        // Empty value stays an explicit edit so an existing comment clears to NULL.
                        Comments: [{ BudgetItemId: Number(itemId), R: Number(r), Tab: tab, Remark: val || null }]
                    })
                });
                const res = await resp.json();
                if (res.success) {
                    el.dataset.orig = val;
                    const row = SalePdPlan.util.byR()[r];
                    if (row) {
                        row.values.remarks = row.values.remarks || {};
                        row.values.remarks[tab] = val || null;
                    }
                    SalePdPlan.render.syncCommentHighlight(el);
                    SalePdPlan.util.toast('success', 'Comment saved');
                } else {
                    el.value = orig;
                    SalePdPlan.render.autoSizeComment(el);
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message });
                }
            } catch (err) {
                console.error(err);
                el.value = orig;
                SalePdPlan.render.autoSizeComment(el);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to save the comment' });
            } finally {
                el.disabled = false;
            }
        },

        // ── Week Date Config (Accounting-owned, month-level) ─────────────
        async openWeekConfig() {
            if (!IS_ACCOUNTING) return;

            const U     = SalePdPlan.util;
            const cfgs  = SalePdPlan.state.data?.weekConfigs || [];
            const year  = U.year();
            const month = U.month();
            const pad   = n => String(n).padStart(2, '0');
            const min   = `${year}-${pad(month)}-01`;
            const max   = `${year}-${pad(month)}-${pad(U.monthLastDay())}`;

            const rowsHtml = [1, 2, 3, 4].map(no => {
                const c = cfgs.find(x => x.weekNo === no);
                return `
                    <label>Wk${no}</label>
                    <input type="date" id="wkcStart${no}" min="${min}" max="${max}" value="${U.dateInputValue(c?.startDate)}">
                    <span class="wkc-arrow">→</span>
                    <input type="date" id="wkcEnd${no}" min="${min}" max="${max}" value="${U.dateInputValue(c?.endDate)}">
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
                    const refresh = () => SalePdPlan.actions.refreshWeekConfigDays();
                    [1, 2, 3, 4].forEach(no => {
                        document.getElementById(`wkcStart${no}`).addEventListener('change', refresh);
                        document.getElementById(`wkcEnd${no}`).addEventListener('change', refresh);
                    });
                    refresh();
                },
                preConfirm: () => {
                    const rows = [1, 2, 3, 4].map(no => ({
                        WeekNo: no,
                        StartDate: document.getElementById(`wkcStart${no}`).value || null,
                        EndDate: document.getElementById(`wkcEnd${no}`).value || null
                    }));

                    // Mirror the server-side rules so the user is corrected before the round-trip.
                    const err = SalePdPlan.actions.validateWeekConfig(rows);
                    if (err) { Swal.showValidationMessage(err); return false; }
                    return rows;
                }
            });

            if (!result.isConfirmed) return;
            await SalePdPlan.actions.saveWeekConfig(result.value);
        },

        refreshWeekConfigDays() {
            const U = SalePdPlan.util;
            let total = 0;
            [1, 2, 3, 4].forEach(no => {
                const s = document.getElementById(`wkcStart${no}`).value;
                const e = document.getElementById(`wkcEnd${no}`).value;
                const cell = document.getElementById(`wkcDays${no}`);
                const days = U.dayCount(s, e);

                cell.classList.toggle('wkc-days-bad', !!(s && e && days === 0));
                cell.textContent = (s && e) ? (days > 0 ? `${days} d` : 'invalid') : '—';
                total += days;
            });

            document.getElementById('wkcTotal').innerHTML =
                `Covered: <b>${total}</b> of ${U.monthLastDay()} days in ${MONTH_NAMES[U.month() - 1]}`;
        },

        validateWeekConfig(rows) {
            for (const r of rows) {
                if (!r.StartDate && !r.EndDate) continue;
                if (!r.StartDate || !r.EndDate) return `Wk${r.WeekNo}: both a start and an end date are required`;
                if (SalePdPlan.util.dayCount(r.StartDate, r.EndDate) === 0) return `Wk${r.WeekNo}: the end date must not be before the start date`;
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

        async syncActual() {
            if (!IS_ACCOUNTING) return;

            const confirm = await Swal.fire({
                icon: 'question',
                title: 'Sync Odoo Actual?',
                text: 'This pulls Sale Forecast Actual by the four configured week ranges and saves it to PDPlan.',
                showCancelButton: true,
                confirmButtonText: 'Sync',
                confirmButtonColor: '#1A3FA0'
            });
            if (!confirm.isConfirmed) return;

            const button = document.getElementById('pdpSyncActual');
            if (button) button.disabled = true;
            try {
                const resp = await fetch('/BudgetControl/ImportPdPlanActual', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': SalePdPlan.state.token
                    },
                    body: JSON.stringify({
                        Year: SalePdPlan.util.year(),
                        Month: SalePdPlan.util.month()
                    })
                });
                const result = await resp.json();
                const message = result.result?.message || result.message || 'Unable to sync Actual.';
                if (!resp.ok || !result.success) {
                    Swal.fire({ icon: 'error', title: 'Sync failed', text: message });
                    return;
                }

                Swal.fire({ icon: 'success', title: 'Actual synced', text: message, timer: 1800, showConfirmButton: false });
                await SalePdPlan.actions.load();
            } catch (error) {
                console.error(error);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to sync Odoo Actual.' });
            } finally {
                if (button) button.disabled = false;
            }
        },

        // Freeze and Unfreeze differ only in endpoint and wording, so they share one
        // implementation rather than two near-identical copies.
        async setFrozen(freeze) {
            if (!IS_ACCOUNTING) return;

            const confirm = await Swal.fire({
                icon: 'warning',
                title: freeze ? 'Freeze this month?' : 'Unfreeze this month?',
                text: freeze
                    ? 'Actual figures are snapshotted and the period is closed — Sync Odoo Actual and all edits are blocked until it is unfrozen.'
                    : 'The period reopens. The next Odoo sync will overwrite the Actual figures with current Odoo data.',
                showCancelButton: true,
                confirmButtonText: freeze ? 'Freeze' : 'Unfreeze',
                confirmButtonColor: '#1A3FA0'
            });
            if (!confirm.isConfirmed) return;

            const button = document.getElementById('pdpFreeze');
            const originalLabel = button ? button.innerHTML : '';
            let success = false;
            if (button) {
                button.innerHTML = `<span class="spinner-border spinner-border-sm me-1"></span>${freeze ? 'Freezing...' : 'Unfreezing...'}`;
                button.disabled = true;
            }
            try {
                const resp = await fetch(freeze ? '/BudgetControl/FreezePdPlan' : '/BudgetControl/UnfreezePdPlan', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': SalePdPlan.state.token
                    },
                    body: JSON.stringify({
                        Year: SalePdPlan.util.year(),
                        Month: SalePdPlan.util.month()
                    })
                });
                const result = await resp.json();
                if (!resp.ok || !result.success) {
                    Swal.fire({ icon: 'error', title: freeze ? 'Freeze failed' : 'Unfreeze failed', text: result.message || 'Unable to change the freeze state.' });
                    return;
                }

                success = true;
                Swal.fire({ icon: 'success', title: freeze ? 'Month frozen' : 'Month unfrozen', text: result.message, timer: 1800, showConfirmButton: false });
                await SalePdPlan.actions.load();
            } catch (error) {
                console.error(error);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to change the freeze state.' });
            } finally {
                if (button) {
                    // On success load() has already rewritten the label through
                    // frozenState() — restoring it here would flip it back to the stale
                    // direction, so only a failed call puts the original back.
                    if (!success) button.innerHTML = originalLabel;
                    button.disabled = false;
                }
            }
        },

        async saveWeekConfig(rows) {
            try {
                const resp = await fetch('/BudgetControl/SaveBudgetWeekConfig', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': SalePdPlan.state.token
                    },
                    // Week dates live on TrnBudgetWeek, so the server auto-creates placeholder
                    // month/week rows for every active budget item to hold them.
                    body: JSON.stringify({
                        Year: SalePdPlan.util.year(),
                        Month: SalePdPlan.util.month(),
                        Weeks: rows
                    })
                });
                const res = await resp.json();
                if (res.success) {
                    Swal.fire({ icon: 'success', title: 'Saved!', text: 'Week dates updated', timer: 1500, showConfirmButton: false });
                    await SalePdPlan.actions.load();
                } else {
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message });
                }
            } catch (err) {
                console.error(err);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to save the week dates' });
            }
        },

        // ── Edit Actual (field 'a' — only the rows Odoo can't supply) ─────
        toggleEditActual() {
            const s = SalePdPlan.state;
            s.isEditActual = true;
            s.isEditPlan = false;
            s.isEditRevise = false;
            s.editReviseSectionId = null;
            // The manual rows are spread across Materials, Inventory, and Factory
            // expenses, so open everything rather than making the user hunt for them.
            (s.data?.sections || []).forEach(sec => { s.open[sec.id] = true; });
            SalePdPlan.render.toggleAllButton(true);
            SalePdPlan.render.editButtons();
            SalePdPlan.render.sections();
        },

        cancelEditActual() {
            SalePdPlan.state.isEditActual = false;
            SalePdPlan.state.actuals = {};
            SalePdPlan.render.editButtons();
            SalePdPlan.render.kpis();
            SalePdPlan.render.sections();
        },

        // "Done" posts whatever sits in state.actuals. A frozen month goes to its own
        // endpoint with its own payload shape — SavePdPlan rejects both a frozen row and
        // a Month Total ("m") Actual, which is exactly what the frozen endpoint accepts.
        async doneEditActual() {
            const actuals = SalePdPlan.state.actuals;
            const byR = SalePdPlan.util.byR();
            const frozenAdjust = SalePdPlan.util.frozenAdjust();
            const items = Object.entries(actuals).map(([key, raw]) => {
                const [rText, , tab] = key.split(':');
                const row = byR[Number(rText)];
                if (row?.parentItemId == null) return null;
                const base = {
                    BudgetItemId: row.parentItemId,
                    R: row.r,
                    Tab: tab,
                    Value: raw === '' ? null : SalePdPlan.util.parseNum(raw)
                };
                return frozenAdjust ? base : { ...base, Field: 'a' };
            }).filter(Boolean);

            if (!items.length) {
                SalePdPlan.state.isEditActual = false;
                SalePdPlan.render.editButtons();
                SalePdPlan.render.sections();
                return;
            }

            const button = document.getElementById('pdpSaveActualBtn');
            if (button) button.disabled = true;
            try {
                const resp = await fetch(
                    frozenAdjust ? '/BudgetControl/SaveFrozenPdPlanActual' : '/BudgetControl/SavePdPlan', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': SalePdPlan.state.token
                    },
                    body: frozenAdjust
                        ? JSON.stringify({
                            Year: SalePdPlan.util.year(),
                            Month: SalePdPlan.util.month(),
                            Items: items
                        })
                        : JSON.stringify({
                            Year: SalePdPlan.util.year(),
                            Month: SalePdPlan.util.month(),
                            Items: items,
                            Comments: []
                        })
                });
                const res = await resp.json();
                if (!res.success) {
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message });
                    return;
                }

                Swal.fire({ icon: 'success', title: 'Saved!', text: 'Actual corrected', timer: 1500, showConfirmButton: false });
                await SalePdPlan.actions.load();
            } catch (err) {
                console.error(err);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to save Actual correction' });
            } finally {
                if (button) button.disabled = false;
            }
        },

        // A committed Actual can move any derived cell in any section, so re-render the
        // whole worksheet (render.sections re-runs deriveAll) plus the KPI strip.
        onActualCommitted() {
            SalePdPlan.render.kpis();
            SalePdPlan.render.sections();
        },

        // ── Edit Plan (Before Revised — field 'o') ────────────────────────
        toggleEditPlan() {
            SalePdPlan.state.isEditPlan   = true;
            SalePdPlan.state.isEditRevise = false;
            SalePdPlan.state.isEditActual = false;
            SalePdPlan.state.editReviseSectionId = null;
            SalePdPlan.render.editButtons();
            SalePdPlan.render.sections();
        },

        cancelEditPlan() {
            SalePdPlan.state.isEditPlan = false;
            SalePdPlan.state.edits = {};
            SalePdPlan.render.editButtons();
            SalePdPlan.render.sections();
        },

        async saveEditPlan() {
            await SalePdPlan.actions.commitEdits('#pdpSavePlanBtn', 'Before Revised plan saved', SalePdPlan.actions.cancelEditPlan);
        },

        // ── Edit Revise (current-period Plan — field 'p', Week 1-4 only) ──
        toggleEditRevise(sectionId = null) {
            if (SalePdPlan.state.tab === 'm' || SalePdPlan.state.tab === 'cmp') return;
            const sections = SalePdPlan.state.data?.sections || [];
            const ids = sections.map(section => section.id);
            if (sectionId != null && !ids.includes(sectionId)) return;

            SalePdPlan.state.isEditRevise = true;
            SalePdPlan.state.isEditPlan   = false;
            SalePdPlan.state.isEditActual = false;
            SalePdPlan.state.editReviseSectionId = sectionId;

            if (sectionId == null) {
                ids.forEach(id => { SalePdPlan.state.open[id] = true; });
                SalePdPlan.render.toggleAllButton(true);
            } else {
                SalePdPlan.state.open[sectionId] = true;
                SalePdPlan.render.toggleAllButton(ids.length > 0 && ids.every(id => SalePdPlan.state.open[id]));
            }

            SalePdPlan.render.editButtons();
            SalePdPlan.render.sections();
        },

        cancelEditRevise() {
            SalePdPlan.state.isEditRevise = false;
            SalePdPlan.state.editReviseSectionId = null;
            SalePdPlan.state.edits = {};
            SalePdPlan.render.editButtons();
            SalePdPlan.render.sections();
        },

        async saveEditRevise() {
            // Both the top-bar button and every per-section "Save Revise" button share
            // this one action — disable them all in-flight, not just whichever was clicked.
            await SalePdPlan.actions.commitEdits('#pdpSaveReviseBtn, .pdp-sec-save-revise', 'Plan saved', SalePdPlan.actions.cancelEditRevise);
        },

        // Shared POST for both Edit Plan and Edit Revise — state.edits only ever holds
        // keys for whichever field the active mode rendered as an <input>, so no extra
        // filtering by mode is needed here. `selector` may match several buttons (e.g.
        // the top-bar Save Revise plus every section's own Save Revise button).
        async commitEdits(selector, successText, onDone) {
            const edits = SalePdPlan.state.edits;
            const keys = Object.keys(edits);
            if (!keys.length) { Swal.fire({ icon: 'info', title: 'No changes', text: 'ยังไม่มีการแก้ไข' }); return; }
            // Collect edits into a save payload (item / row r / field / tab / value).
            const items = keys.map(k => {
                const [itemId, r, field, tab] = k.split(':');
                return { BudgetItemId: Number(itemId), R: Number(r), Field: field, Tab: tab, Value: SalePdPlan.util.parseNum(edits[k]) };
            });
            // Comments autosave separately, so the batch Save only carries figure edits.
            const comments = [];

            const btns = document.querySelectorAll(selector);
            btns.forEach(btn => { btn.disabled = true; });
            try {
                const resp = await fetch('/BudgetControl/SavePdPlan', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': SalePdPlan.state.token
                    },
                    body: JSON.stringify({
                        Year: SalePdPlan.util.year(),
                        Month: SalePdPlan.util.month(),
                        Items: items,
                        Comments: comments
                    })
                });
                const res = await resp.json();
                if (res.success) {
                    Swal.fire({ icon: 'success', title: 'Saved!', text: successText, timer: 1500, showConfirmButton: false });
                    await SalePdPlan.actions.load();
                    onDone();
                } else {
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message });
                }
            } catch (err) {
                console.error(err);
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to save the PD Plan' });
            } finally {
                btns.forEach(btn => { btn.disabled = false; });
            }
        },

        setCategoryEditUi(editing) {const hideWhileEditing = ['pdpTabs','pdpSetWeeks','pdpSyncActual','pdpToggleAll','pdpKpis',
                'pdpEditPlan','pdpEditRevise','pdpEditActual','pdpFreeze'];
            hideWhileEditing.forEach(id => {const element = document.getElementById(id); if (element) {element.style.display = editing ? 'none' : '';}});
            // Save/Cancel pairs must stay driven by isEditPlan/isEditRevise/isEditActual,
            // not force-shown here — editButtons() is the single source of truth for them
            // (leaving category-edit mode must never resurrect an unrelated edit mode's
            // Save/Cancel pair).
            if (editing) {
                ['pdpSavePlanBtn','pdpCancelPlan','pdpSaveReviseBtn','pdpCancelRevise','pdpSaveActualBtn','pdpCancelActual'].forEach(id => {
                    const el = document.getElementById(id); if (el) el.style.display = 'none';
                });
            } else {
                SalePdPlan.render.editButtons();
                // The blanket display='' above would show the toggle to a non-accounting
                // user — frozenState() is the single source of truth for its visibility,
                // its label and its handler.
                SalePdPlan.render.frozenState();
            }
            const editButton = document.getElementById('pdpEditCategories');
            const saveButton = document.getElementById('pdpSaveCategories');
            const cancelButton = document.getElementById('pdpCancelCategories');
            if (editButton) {editButton.style.display = editing ? 'none' : '';}

            if (saveButton) {saveButton.style.display = editing ? '' : 'none';}

            if (cancelButton) {cancelButton.style.display = editing ? '' : 'none';}

            document.getElementById('pdpYear').disabled = editing;
            document.getElementById('pdpMonth').disabled = editing;
       },

       updateCategoryOrderNumbers() { 
            document
                .querySelectorAll('#pdpCategoryList .pdp-category-row')
                .forEach((row, index) => {const order = row.querySelector('.pdp-category-order');
                    if (order) {
                        order.textContent = index + 1;
                    }
                });
       },

    updateItemOrderNumbers(list) {
        list.querySelectorAll('.pdp-item-row')
            .forEach((row, index) => {const order = row.querySelector('.pdp-item-order');
                if (order) {order.textContent = index + 1;}
            });
    },

    initializeItemSorting() {
        if (typeof $.fn.sortable !== 'function') { return; }
        $('.pdp-item-list').each(function () {
             const list = $(this);

             if (list.children('.pdp-item-row').length < 2) {
                 return;
             }

             list.sortable({axis: 'y', items: '> .pdp-item-row', handle: '.pdp-item-drag', placeholder: 'pdp-item-placeholder', forcePlaceholderSize: true,
                update: () => {
                    SalePdPlan.actions.updateItemOrderNumbers(list[0]);
                    SalePdPlan.actions.syncItemOrderToState(list[0]);
                    SalePdPlan.state.categorySettingsDirty = true;
                }
             });
        });
    },

    // Dragging only ever moved DOM nodes — state.categoryManagement kept its original
    // order, so any later re-render (e.g. rerenderCategoryEditor() after saving a
    // different item's name/formatting) rebuilt the list from that stale order and
    // silently undid the drag. Writing the new order back here is what makes it stick.
    syncItemOrderToState(listEl) {
        const categoryId = Number(listEl.dataset.categoryId);
        const category = (SalePdPlan.state.categoryManagement || []).find(c => Number(c.categoryId) === categoryId);
        if (!category) return;

        const orderedIds = [...listEl.querySelectorAll('.pdp-item-row')].map(row => Number(row.dataset.itemId));
        const byId = new Map((category.items || []).map(item => [Number(item.itemId), item]));
        category.items = orderedIds.map(id => byId.get(id)).filter(Boolean);
    },

    initializeCategorySorting() {
        const list = $('#pdpCategoryList');
        if (!list.length) {return;}
        if (typeof $.fn.sortable !== 'function') {Swal.fire({
            icon: 'error',
            title: 'Drag unavailable',
            text: 'The sorting library could not be loaded.'});
        return;
        }
        list.sortable({axis: 'y', handle: '.pdp-category-drag', placeholder: 'pdp-category-placeholder', forcePlaceholderSize: true, update: () => {
            SalePdPlan.actions.updateCategoryOrderNumbers();
            SalePdPlan.actions.syncCategoryOrderToState();
            SalePdPlan.state.categorySettingsDirty = true;
        }});
    },

    // Same fix as syncItemOrderToState, one level up — category drag-reorder must also
    // land in state.categoryManagement itself, not just the on-screen order numbers.
    syncCategoryOrderToState() {
        const orderedIds = [...document.querySelectorAll('#pdpCategoryList .pdp-category-row')].map(row => Number(row.dataset.categoryId));
        const byId = new Map((SalePdPlan.state.categoryManagement || []).map(c => [Number(c.categoryId), c]));
        SalePdPlan.state.categoryManagement = orderedIds.map(id => byId.get(id)).filter(Boolean);
    },

    async enterCategoryEditMode() {
        if (!IS_ACCOUNTING) {return;}
        const button = document.getElementById('pdpEditCategories');
        if (button) {button.disabled = true;}
        try {const response = await fetch('/BudgetControl/GetBudgetCategoriesForManage');
        const result = await response.json();

        if (!response.ok || !result.success) {Swal.fire({icon: 'error',title: 'Unable to load categories',text: result.message || 'Please try again.'  });
            return;}

        SalePdPlan.state.categoryManagement = result.categories || [];
        SalePdPlan.state.deptOptions = result.deptOptions || [];
        SalePdPlan.state.categorySettingsDirty = false;
        SalePdPlan.state.categoryEditMode = true;
        SalePdPlan.actions.setCategoryEditUi(true);
        SalePdPlan.render.categoryEditor();
        SalePdPlan.actions.initializeCategorySorting();
        SalePdPlan.actions.initializeItemSorting();
        }

        catch (error) {console.error(error);
            Swal.fire({icon: 'error',title: 'Connection Error',text: 'Unable to load category settings.'});
        }

        finally {if (button) {button.disabled = false;}}
    },

    // Re-renders the editor from the in-memory state (no server round-trip), so it can be
    // used as a "soft refresh" after a name edit/cancel without disturbing any other
    // pending drag-order or Active/Inactive changes the user hasn't saved yet.
    rerenderCategoryEditor() {
        SalePdPlan.render.categoryEditor();
        SalePdPlan.actions.initializeCategorySorting();
        SalePdPlan.actions.initializeItemSorting();
    },

    enterItemNameEditMode(wrap) {
        if (!IS_ACCOUNTING) return;
        const U = SalePdPlan.util;
        const itemId = Number(wrap.dataset.itemId);
        const rawName = wrap.dataset.itemName || '';

        let rows = [];
        try { rows = JSON.parse(wrap.dataset.rows || '[]'); } catch (e) { rows = []; }
        if (rows.length === 0) rows = [null];

        wrap.classList.add('has-units-editor');

        wrap.innerHTML = `
            <input type="text" class="pdp-item-name-input" value="${U.esc(rawName)}">
            <button type="button" class="pdp-item-name-fmt" data-fmt="b" title="Bold"><b>B</b></button>
            <button type="button" class="pdp-item-name-fmt pdp-item-name-fmt-red" data-fmt="red" title="Red text">A</button>
            <button type="button" class="pdp-item-name-restore" title="Restore default formatting"><i class="bi bi-arrow-counterclockwise"></i></button>
            <button type="button" class="pdp-item-name-save" title="Save"><i class="bi bi-check-lg"></i></button>
            <button type="button" class="pdp-item-name-cancel" title="Cancel"><i class="bi bi-x-lg"></i></button>
            <div class="pdp-item-units-editor">
                <span class="pdp-item-units-label">Units:</span>
                ${rows.map(r => SalePdPlan.render.itemUnitRow(r)).join('')}
                <button type="button" class="pdp-item-unit-add" title="Add sub-row"><i class="bi bi-plus-lg"></i></button>
            </div>
        `;

        const input = wrap.querySelector('.pdp-item-name-input');
        const boldButton = wrap.querySelector('[data-fmt="b"]');
        const redButton = wrap.querySelector('[data-fmt="red"]');
        input.focus();
        input.setSelectionRange(0, input.value.length);
        SalePdPlan.actions.refreshItemNameFmtState(input, boldButton, redButton);

        boldButton.addEventListener('click', () => SalePdPlan.actions.toggleItemNameMarker(input, '**', '**', boldButton, redButton));
        redButton.addEventListener('click', () => SalePdPlan.actions.toggleItemNameMarker(input, '!!', '!!', boldButton, redButton));
        wrap.querySelector('.pdp-item-name-restore').addEventListener('click', () => SalePdPlan.actions.restoreItemNameFormatting(input, boldButton, redButton));
        wrap.querySelector('.pdp-item-name-save').addEventListener('click', () => SalePdPlan.actions.saveItemName(itemId, wrap, input.value));
        wrap.querySelector('.pdp-item-name-cancel').addEventListener('click', () => SalePdPlan.actions.rerenderCategoryEditor());
        input.addEventListener('keydown', e => {
            if (e.key === 'Enter') { e.preventDefault(); SalePdPlan.actions.saveItemName(itemId, wrap, input.value); }
            else if (e.key === 'Escape') { SalePdPlan.actions.rerenderCategoryEditor(); }
        });
        input.addEventListener('input', () => SalePdPlan.actions.refreshItemNameFmtState(input, boldButton, redButton));

        SalePdPlan.actions.bindItemUnitsEditor(wrap);
    },

    // Adds a "+ Add sub-row" unit picker and wires its remove button — used both for
    // the editor's initial rows and for rows appended later by the add button.
    bindItemUnitsEditor(wrap) {
        const editor = wrap.querySelector('.pdp-item-units-editor');
        if (!editor) return;

        editor.querySelectorAll('.pdp-item-unit-row').forEach(row => {
            SalePdPlan.actions.wireItemUnitRemove(editor, row);
            SalePdPlan.actions.wireItemMappingTypeToggle(row);
        });

        editor.querySelector('.pdp-item-unit-add').addEventListener('click', () => {
            const template = document.createElement('template');
            template.innerHTML = SalePdPlan.render.itemUnitRow(null).trim();
            const row = template.content.firstChild;
            editor.insertBefore(row, editor.querySelector('.pdp-item-unit-add'));
            SalePdPlan.actions.wireItemUnitRemove(editor, row);
            SalePdPlan.actions.wireItemMappingTypeToggle(row);
        });
    },

    // No-op for a new row or a developer-managed Odoo row. Accounting can only switch
    // an editable row between Manual, GL Code, and GL Group.
    wireItemMappingTypeToggle(row) {
        const typeSelect = row.querySelector('.pdp-item-mapping-type-select');
        const codesInput = row.querySelector('.pdp-item-mapping-codes-input');
        if (!typeSelect || !codesInput) return;

        typeSelect.addEventListener('change', () => {
            const isManual = !typeSelect.value;
            codesInput.style.display = isManual ? 'none' : '';
            codesInput.placeholder = typeSelect.value === 'ExpenseGlGroup'
                ? 'GL Group, comma separated'
                : 'GL Code, comma separated';
            if (isManual) codesInput.value = '';
        });
    },

    // Removing the last remaining row just clears its selection instead of deleting it
    // — saveItemName requires at least one unit row to exist.
    wireItemUnitRemove(editor, row) {
        row.querySelector('.pdp-item-unit-remove').addEventListener('click', () => {
            if (editor.querySelectorAll('.pdp-item-unit-row').length > 1) {
                row.remove();
            } else {
                // Last remaining row can't be removed from the DOM (saveItemName requires
                // at least one), so it is kept but blanked — including any editable GL
                // mapping, so that code/group is released for another row.
                row.querySelector('.pdp-item-unit-select').value = '';
                const typeSelect = row.querySelector('.pdp-item-mapping-type-select');
                const codesInput = row.querySelector('.pdp-item-mapping-codes-input');
                if (typeSelect) typeSelect.value = '';
                if (codesInput) {
                    codesInput.value = '';
                    codesInput.style.display = 'none';
                }
            }
        });
    },

    // Reads the current row list back as full BudgetItemRowConfig-shaped objects —
    // Unit comes from the select, everything else (Kind/Color/Indent/R) comes from the
    // row's data-attributes untouched, so a migrated row's worksheet role survives a
    // rename/unit-only edit. A freshly added row has no data-* set, so those fields
    // come back undefined and the server applies its own defaults for them.
    collectItemRows(wrap) {
        const editor = wrap.querySelector('.pdp-item-units-editor');
        if (!editor) return [];
        return [...editor.querySelectorAll('.pdp-item-unit-row')].map(row => {
            const config = { Unit: row.querySelector('.pdp-item-unit-select').value };
            if (row.dataset.kind != null) config.Kind = row.dataset.kind;
            if (row.dataset.color != null) config.Color = row.dataset.color;
            if (row.dataset.indent != null) config.Indent = Number(row.dataset.indent);
            if (row.dataset.r != null) config.R = Number(row.dataset.r);
            if (row.dataset.rowId != null) config.RowId = Number(row.dataset.rowId);
            return config;
        });
    },

    // Only editable GL mappings can produce changes. Developer-managed Odoo mapping rows
    // do not render a select/input and therefore remain untouched on every item save.
    collectItemMappingChanges(wrap) {
        const editor = wrap.querySelector('.pdp-item-units-editor');
        if (!editor) return [];
        const changes = [];
        editor.querySelectorAll('.pdp-item-unit-row').forEach(row => {
            const rowId = row.dataset.rowId;
            const typeSelect = row.querySelector('.pdp-item-mapping-type-select');
            const codesInput = row.querySelector('.pdp-item-mapping-codes-input');
            if (rowId == null || !typeSelect || !codesInput) return;

            const origType = typeSelect.dataset.origMappingType || '';
            const origCodes = codesInput.dataset.origMappingCodes || '';
            const newType = typeSelect.value;
            const newCodesArr = codesInput.value.split(',').map(s => s.trim()).filter(Boolean);
            const newCodes = newCodesArr.join(', ');

            if (newType === origType && newCodes === origCodes) return;

            const effectiveType = newCodesArr.length > 0 ? newType : origType;
            if (!effectiveType) return;

            changes.push({ RowId: Number(rowId), MappingType: effectiveType, MappingCodes: newCodesArr });
        });
        return changes;
    },

    // Peels a marker's outer wrap off `str` if present — used so bold/red detection
    // and toggling both work regardless of which marker was applied first (e.g.
    // "**!!X!!**" and "!!**X**!!" must both be recognized as bold AND red).
    peelOuterMarker(str, marker) {
        if (str.startsWith(marker) && str.endsWith(marker) && str.length >= marker.length * 2) {
            return { peeled: true, inner: str.slice(marker.length, str.length - marker.length) };
        }
        return { peeled: false, inner: str };
    },

    // Toggles the given marker pair on the input's current text selection (or the whole
    // value if nothing is selected): first click wraps it, a second click on the same
    // range unwraps it again — one press each, press again to revert. The *other*
    // marker's outer wrap (if any) is peeled off first so toggling one format never
    // disturbs the other, no matter which was applied first.
    toggleItemNameMarker(input, prefix, suffix, boldButton, redButton) {
        const start = input.selectionStart ?? input.value.length;
        const end = input.selectionEnd ?? input.value.length;
        const val = input.value;
        const range = start === end ? val : val.slice(start, end);
        const rangeStart = start === end ? 0 : start;
        const rangeEnd = start === end ? val.length : end;

        const other = prefix === '**' ? '!!' : '**';
        const peeledOther = SalePdPlan.actions.peelOuterMarker(range, other);
        const core = peeledOther.inner;
        const isWrapped = core.startsWith(prefix) && core.endsWith(suffix) && core.length >= prefix.length + suffix.length;

        let newRange;
        if (isWrapped) {
            const inner = core.slice(prefix.length, core.length - suffix.length);
            newRange = peeledOther.peeled ? other + inner + other : inner;
        } else {
            newRange = prefix + range + suffix;
        }
        input.value = val.slice(0, rangeStart) + newRange + val.slice(rangeEnd);
        input.focus();
        input.setSelectionRange(rangeStart, rangeStart + newRange.length);
        SalePdPlan.actions.refreshItemNameFmtState(input, boldButton, redButton);
    },

    // Strips all bold/red markers from the current input value, back to plain text —
    // does not touch the typed content itself, only the formatting.
    restoreItemNameFormatting(input, boldButton, redButton) {
        input.value = input.value.replaceAll('**', '').replaceAll('!!', '');
        input.focus();
        SalePdPlan.actions.refreshItemNameFmtState(input, boldButton, redButton);
    },

    // Reflects whether the current value carries each marker as an "is-active" state on
    // the corresponding toolbar button — peels the *other* marker's outer wrap first so
    // both buttons light up correctly when a name is both bold AND red, regardless of
    // which marker was applied first (nesting order).
    refreshItemNameFmtState(input, boldButton, redButton) {
        const val = input.value;
        const isWrapped = (s, m) => s.startsWith(m) && s.endsWith(m) && s.length >= m.length * 2;
        const coreForBold = SalePdPlan.actions.peelOuterMarker(val, '!!').inner;
        const coreForRed  = SalePdPlan.actions.peelOuterMarker(val, '**').inner;
        boldButton.classList.toggle('is-active', isWrapped(coreForBold, '**'));
        redButton.classList.toggle('is-active', isWrapped(coreForRed, '!!'));
    },

    async saveItemName(itemId, wrap, rawValue) {
        if (!IS_ACCOUNTING) return;
        const name = (rawValue || '').trim();
        if (!name) { Swal.fire({ icon: 'warning', title: 'Name required', text: 'Item name cannot be empty.' }); return; }

        const rows = SalePdPlan.actions.collectItemRows(wrap);
        const mappingChanges = SalePdPlan.actions.collectItemMappingChanges(wrap);

        const saveButton = wrap.querySelector('.pdp-item-name-save');
        if (saveButton) { saveButton.disabled = true; }

        try {
            const response = await fetch('/BudgetControl/RenameBudgetItem', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': SalePdPlan.state.token },
                body: JSON.stringify({ ItemId: itemId, Name: name })
            });
            const result = await response.json();
            if (!response.ok || !result.success) {
                Swal.fire({ icon: 'error', title: 'Unable to rename', text: result.message || 'Please try again.' });
                return;
            }

            // The response carries the freshly-saved rows (with real RowIds for any row
            // that was just created), so the local state can be patched in place instead
            // of re-fetching the whole PDPlan dataset just to learn those IDs.
            let savedRows = null;
            const rowsResponse = await fetch('/BudgetControl/UpdateBudgetItemUnits', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': SalePdPlan.state.token },
                body: JSON.stringify({ ItemId: itemId, Rows: rows })
            });
            const rowsResult = await rowsResponse.json();
            if (!rowsResponse.ok || !rowsResult.success) {
                Swal.fire({ icon: 'error', title: 'Name saved, units not saved', text: rowsResult.message || 'Please try again.' });
            } else {
                savedRows = rowsResult.rows || [];
            }

            // Mapping changes only ever target rows with an existing RowId (see
            // collectItemMappingChanges), so these are safe to fire regardless of whether
            // UpdateBudgetItemUnits created any *new* rows in the call above — no
            // RowId-reassignment/reload dependency between the two saves.
            if (savedRows && mappingChanges.length > 0) {
                const mappingErrors = [];
                for (const change of mappingChanges) {
                    const mapResponse = await fetch('/BudgetControl/UpdateBudgetItemRowMapping', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': SalePdPlan.state.token },
                        body: JSON.stringify(change)
                    });
                    const mapResult = await mapResponse.json();
                    if (!mapResponse.ok || !mapResult.success) {
                        mappingErrors.push(mapResult.message || `Row ${change.RowId}`);
                    } else {
                        // savedRows was fetched before this mapping loop ran, so it still
                        // carries the pre-change mapping — patch it here from what we know
                        // we just successfully sent, instead of a second server round-trip.
                        const target = savedRows.find(r => Number(r.rowId) === change.RowId);
                        if (target) {
                            target.actualSourceType = change.MappingCodes.length > 0 ? change.MappingType : null;
                            target.mappingCodes = change.MappingCodes.length > 0 ? change.MappingCodes : [];
                        }
                    }
                }
                if (mappingErrors.length > 0) {
                    Swal.fire({ icon: 'error', title: 'Some mappings not saved', text: mappingErrors.join('; ') });
                }
            }

            // Soft re-render from patched in-memory state only — no full PDPlan reload.
            // That used to be required so a freshly-created row would get a real RowId
            // before a second save could target it (see log.md Step 3), but the row list
            // above already carries that from the server, so it's no longer needed here —
            // and skipping it means editing a second item doesn't lose whatever else was
            // mid-edit on the page.
            (SalePdPlan.state.categoryManagement || []).forEach(category => {
                (category.items || []).forEach(item => {
                    if (Number(item.itemId) === itemId) {
                        item.itemName = name;
                        if (savedRows) item.rows = savedRows;
                    }
                });
            });
            SalePdPlan.actions.rerenderCategoryEditor();
        } catch (error) {
            console.error(error);
            Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to rename the item.' });
        } finally {
            if (saveButton) { saveButton.disabled = false; }
        }
    },

    cancelCategoryEditMode() {
        if (!SalePdPlan.state.categoryEditMode) {return;}
        const list = $('#pdpCategoryList');
        if (list.hasClass('ui-sortable')) {list.sortable('destroy');}

        SalePdPlan.state.categoryEditMode = false;
        SalePdPlan.state.categoryManagement = [];
        SalePdPlan.state.categorySettingsDirty = false;
        SalePdPlan.actions.setCategoryEditUi(false);
        SalePdPlan.render.sections();
    },

    categorySettingsCanRefresh() {
        if (!SalePdPlan.state.categorySettingsDirty) {return true;}
        Swal.fire({icon: 'warning', title: 'Unsaved category changes', text: 'Save or cancel your category order/status changes before adding new data.'});
        return false;
    },

    async refreshCategoryEditor() {
        await SalePdPlan.actions.load();
        await SalePdPlan.actions.enterCategoryEditMode();
    },

    async createCategory() {
        if (!IS_ACCOUNTING) {return;}
        if (!SalePdPlan.actions.categorySettingsCanRefresh()) {return;}
        const deptOptions = SalePdPlan.state.deptOptions || [];
        const deptHtml = ['<option value="">No default department</option>']
            .concat(deptOptions.map(option => `<option value="${SalePdPlan.util.esc(option.deptCode)}">${SalePdPlan.util.esc(option.deptCode)}</option>`))
            .join('');
        const prompt = await Swal.fire({
            title: 'Add Category',
            html: `<input id="pdp-new-category-name" class="swal2-input" placeholder="Category name"><select id="pdp-new-category-dept" class="swal2-select">${deptHtml}</select>`,
            focusConfirm: false,
            showCancelButton: true,
            confirmButtonText: 'Create',
            confirmButtonColor: '#1A3FA0',
            preConfirm: () => {
                const name = document.getElementById('pdp-new-category-name')?.value?.trim() || '';
                if (!name) { Swal.showValidationMessage('Category name is required.'); return; }
                return { name, editDeptCode: document.getElementById('pdp-new-category-dept')?.value || null };
            }
        });
        if (!prompt.isConfirmed) {return;}
        const button = document.getElementById('pdpAddCategory');
        if (button) {button.disabled = true;}
        try {const response = await fetch('/BudgetControl/CreateBudgetCategory', {method: 'POST', headers: {'Content-Type': 'application/json', 'RequestVerificationToken':SalePdPlan.state.token}, body: JSON.stringify({Name: prompt.value.name, EditDeptCode: prompt.value.editDeptCode})});
        const result = await response.json();
        if (!response.ok || !result.success) {Swal.fire({icon: 'error',title: 'Unable to create category',text: result.message || 'Please try again.'});return;}
        await SalePdPlan.actions.refreshCategoryEditor();
        Swal.fire({icon: 'success',title: 'Category created', text: result.message, timer: 1500, showConfirmButton: false});}
        catch (error) {console.error(error); Swal.fire({icon: 'error', title: 'Connection Error', text: 'Unable to create the category.'});}

        finally {if (button) {button.disabled = false;}}
    },

    async createItem(categoryId) {
        if (!IS_ACCOUNTING) {return;}
        if (!Number.isInteger(categoryId)|| categoryId <= 0){return;}
        if (!SalePdPlan.actions.categorySettingsCanRefresh()) {return;}
        const deptOptions = SalePdPlan.state.deptOptions || [];
        const deptHtml = deptOptions.map(option => `<option value="${SalePdPlan.util.esc(option.deptCode)}">${SalePdPlan.util.esc(option.deptCode)}</option>`).join('');
        const prompt = await Swal.fire({
            title: 'Add Item',
            html: `<input id="pdp-new-item-name" class="swal2-input" placeholder="Item name"><label class="d-block text-start mx-4 mt-2">Editors (leave empty to use category default)</label><select id="pdp-new-item-depts" class="swal2-select" multiple size="5">${deptHtml}</select>`,
            focusConfirm: false,
            showCancelButton: true,
            confirmButtonText: 'Create',
            confirmButtonColor: '#1A3FA0',
            preConfirm: () => {
                const name = document.getElementById('pdp-new-item-name')?.value?.trim() || '';
                if (!name) { Swal.showValidationMessage('Item name is required.'); return; }
                const select = document.getElementById('pdp-new-item-depts');
                return { name, editDeptCodes: [...(select?.selectedOptions || [])].map(option => option.value) };
            }
        });
        if (!prompt.isConfirmed) {return;}
        const button = document.querySelector(`.pdp-category-add-item[data-category-id="${categoryId}"]`);
        if (button) {button.disabled = true;}
        try {const response = await fetch('/BudgetControl/CreateBudgetItem', {method: 'POST', headers: {'Content-Type': 'application/json', 'RequestVerificationToken':SalePdPlan.state.token}, body: JSON.stringify({CategoryId: categoryId, Name: prompt.value.name, EditDeptCodes: prompt.value.editDeptCodes})});
        const result = await response.json();
        if (!response.ok || !result.success) {Swal.fire({icon: 'error',title: 'Unable to create Item',text: result.message || 'Please try again.'});return;}
        await SalePdPlan.actions.refreshCategoryEditor();
        Swal.fire({icon: 'success',title: 'Item created', text: result.message, timer: 1500, showConfirmButton: false});}
        catch (error) {console.error(error); Swal.fire({icon: 'error', title: 'Connection Error', text: 'Unable to create the Item.'});}
        finally {if (button) {button.disabled = false;}}
    },

    // Hard delete, permanent — sub-rows (budget_item_rows) and spacer config go with
    // the item since they live in the same DB row, not a separate table.
    async deleteItem(itemId, itemName) {
        if (!IS_ACCOUNTING) {return;}
        if (!Number.isInteger(itemId) || itemId <= 0) {return;}
        if (!SalePdPlan.actions.categorySettingsCanRefresh()) {return;}

        const confirm = await Swal.fire({
            icon: 'warning',
            title: 'Delete item?',
            text: `Delete "${itemName}" permanently? This cannot be undone.`,
            showCancelButton: true,
            confirmButtonText: 'Delete',
            confirmButtonColor: '#c0392b'
        });
        if (!confirm.isConfirmed) {return;}

        try {
            const response = await fetch('/BudgetControl/DeleteBudgetItem', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': SalePdPlan.state.token },
                body: JSON.stringify({ ItemId: itemId })
            });
            const result = await response.json();
            if (!response.ok || !result.success) {
                Swal.fire({ icon: 'error', title: 'Unable to delete', text: result.message || 'Please try again.' });
                return;
            }
            await SalePdPlan.actions.refreshCategoryEditor();
            Swal.fire({ icon: 'success', title: 'Item deleted', timer: 1500, showConfirmButton: false });
        } catch (error) {
            console.error(error);
            Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to delete the item.' });
        }
    },


    async saveCategorySettings() {
        if (!SalePdPlan.state.categoryEditMode) {return;}
        const categoryRows = [...document.querySelectorAll('#pdpCategoryList .pdp-category-row')];

        if (!categoryRows.length) {Swal.fire({icon: 'warning', title: 'No categories', text: 'There are no category settings to save.'});
            return;
        }

        const categories = categoryRows.map(row => {
            const itemRows = [...row.querySelectorAll('.pdp-item-list > .pdp-item-row')];
            return {
                CategoryId: Number(row.dataset.categoryId),
                IsActive: row.querySelector('.pdp-category-active').checked,
                EditDeptCode: row.querySelector('.pdp-category-edit-dept')?.value || null,
                Items: itemRows.map(itemRow => ({
                    ItemId: Number(itemRow.dataset.itemId),
                    IsActive: itemRow.querySelector('.pdp-item-active').checked,
                    EditDeptCodes: [...itemRow.querySelectorAll('.pdp-dept-checkbox:checked')].map(input => input.value)
                }))
            };
        });

        if (categories.some(category => !Number.isInteger(category.CategoryId) ||category.CategoryId <= 0)) {Swal.fire({icon: 'error', title: 'Invalid category', text: 'Reload the page and try again.'});
            return;
        }

        const items = categories.flatMap(category => category.Items);
        if (items.some(item =>
            !Number.isInteger(item.ItemId) || item.ItemId <= 0
        )) {
            Swal.fire({icon: 'error', title: 'Invalid item', text: 'Reload the page and try again.'
            });
            return;
        }


        const button = document.getElementById('pdpSaveCategories');
        if (button) {button.disabled = true;}

        try {
            const response = await fetch('/BudgetControl/SaveBudgetCategorySettings',{
                method: 'POST',headers: {'Content-Type': 'application/json','RequestVerificationToken':SalePdPlan.state.token}, body: JSON.stringify({Categories: categories})});
            const result = await response.json();
            if (!response.ok || !result.success) {Swal.fire({icon: 'error',title: 'Unable to save',text: result.message ||'Please try again.'});
                return;
            }

            SalePdPlan.state.categoryEditMode = false;
            SalePdPlan.state.categoryManagement = [];
            SalePdPlan.state.categorySettingsDirty = false;
            SalePdPlan.actions.setCategoryEditUi(false);
            await SalePdPlan.actions.load();
            Swal.fire({icon: 'success',title: 'Saved',text: result.message,timer: 1500,showConfirmButton: false});
        }

        catch (error) {console.error(error);
            Swal.fire({icon: 'error',title: 'Connection Error',text: 'Unable to save category settings.'});}

        finally {if (button) {button.disabled = false;}
        }
    }
    },

    init() {
        SalePdPlan.state.kpiRows = SalePdPlan.actions.loadKpiRows();
        document.getElementById('pdpYear').addEventListener('change', () => SalePdPlan.actions.load());
        document.getElementById('pdpMonth').addEventListener('change', () => SalePdPlan.actions.load());
        document.getElementById('pdpEditPlan').addEventListener('click', () => SalePdPlan.actions.toggleEditPlan());
        document.getElementById('pdpSavePlanBtn').addEventListener('click', () => SalePdPlan.actions.saveEditPlan());
        document.getElementById('pdpCancelPlan').addEventListener('click', () => SalePdPlan.actions.cancelEditPlan());
        document.getElementById('pdpEditRevise').addEventListener('click', () => SalePdPlan.actions.toggleEditRevise());
        document.getElementById('pdpEditActual').addEventListener('click', () => SalePdPlan.actions.toggleEditActual());
        document.getElementById('pdpSaveActualBtn').addEventListener('click', () => SalePdPlan.actions.doneEditActual());
        document.getElementById('pdpCancelActual').addEventListener('click', () => SalePdPlan.actions.cancelEditActual());
        document.getElementById('pdpSaveReviseBtn').addEventListener('click', () => SalePdPlan.actions.saveEditRevise());
        document.getElementById('pdpCancelRevise').addEventListener('click', () => SalePdPlan.actions.cancelEditRevise());
        document.getElementById('pdpSyncActual')?.addEventListener('click', () => SalePdPlan.actions.syncActual());
        // No listener for #pdpFreeze here — render.frozenState() assigns its onclick per
        // load so the direction always matches the label; a listener added here would
        // fire on top of it and fight it.
        document.getElementById('pdpSaveCategories')?.addEventListener('click',() => SalePdPlan.actions.saveCategorySettings());
        document.getElementById('pdpCancelCategories')?.addEventListener('click',() => SalePdPlan.actions.cancelCategoryEditMode());
        document.getElementById('pdpEditCategories')?.addEventListener('click',() => SalePdPlan.actions.enterCategoryEditMode());

        // A comment box is sized from the text's footprint at render time, and two things
        // move that footprint afterwards — leaving every box at a height its text no
        // longer fills (blank space below) or no longer fits (clipped, overflow is hidden):
        //   · Kanit arrives late (template.css pulls it in through a CSS import, with
        //     display=swap), so the first layout wraps Thai in a wider fallback face
        //     than the one finally shown.
        //   · The Comment column's width follows the container: the table is
        //     table-layout:fixed over a px colgroup, so the browser spreads whatever
        //     space is left over the columns.
        // Re-measure at both moments. 'load' is the backstop for that chained import,
        // whose font request can still be pending when fonts.ready resolves.
        document.fonts?.ready.then(() => SalePdPlan.render.autoSizeAllComments());
        window.addEventListener('load', () => SalePdPlan.render.autoSizeAllComments());
        window.addEventListener('resize', () => {
            clearTimeout(SalePdPlan.state.cmtResizeTimer);
            SalePdPlan.state.cmtResizeTimer = setTimeout(() => SalePdPlan.render.autoSizeAllComments(), 150);
        });

        SalePdPlan.actions.load();
    }
};

// thin global wrappers for inline handlers
function pdpSetTab(key)     { SalePdPlan.actions.setTab(key); }
function pdpToggle(id)      { SalePdPlan.actions.toggle(id); }
function pdpToggleAll()     { SalePdPlan.actions.toggleAll(); }
function pdpOpenWeekConfig(){ SalePdPlan.actions.openWeekConfig(); }
function pdpKpiColChange(slot, val) { SalePdPlan.actions.onKpiColChange(slot, val); }

document.addEventListener('DOMContentLoaded', () => SalePdPlan.init());
