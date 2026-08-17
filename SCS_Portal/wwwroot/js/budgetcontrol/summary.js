// Summary — page script (moved out of Views/BudgetControl/Summary.cshtml).
// Values Razor still has to render are read off window.BcPage, set inline by the view.

const AccountCode = {
    state: {
        rows: [], totals: null,
        year: BcPage.year, month: BcPage.month,
        kpiCols: ['budget', 'budgetRev', 'actual', 'bgtRevVsAct']
    },

    kpiStorageKey: 'SummaryKpiCols',
    kpiPositionDark: [false, true, true, true],

    kpiDefs: {
        budget: {
            label: 'Budget', totalLabel: 'Total Budget',
            value: t => t.totalBudget,
            sub: (t, period) => ({ text: period, cls: '' })
        },
        budgetRev: {
            label: 'Budget Rev.', totalLabel: 'Total Budget Rev.',
            value: t => t.totalBudgetRev,
            sub: (t, period) => {
                const diff = +t.totalBgtVsRev || 0;
                return { text: `Bgt vs Rev ${AccountCode.util.numRaw(diff)}`, cls: diff < 0 ? 'is-bad' : 'is-ok' };
            }
        },
        actual: {
            label: 'Actual', totalLabel: 'Total Actual',
            value: t => t.totalActual,
            sub: (t) => {
                const pct = +t.totalBgtRevVsActPct || 0;
                return { text: `${pct}% of Budget Rev.`, cls: AccountCode.util.pctClass(pct) };
            }
        },
        bgtVsRev: {
            label: 'Bgt vs Rev', totalLabel: 'Total Bgt vs Total Rev',
            value: t => t.totalBgtVsRev, isDiff: true,
            sub: (t, period) => ({ text: period, cls: '' })
        },
        bgtVsAct: {
            label: 'Bgt vs Act', totalLabel: 'Total Bgt vs Total Act',
            value: t => t.totalBgtVsAct, isDiff: true,
            sub: (t, period) => ({ text: period, cls: '' })
        },
        bgtRevVsAct: {
            label: 'Bgt rev. vs Act', totalLabel: 'Total Bgt rev. vs Total Act',
            value: t => t.totalBgtRevVsAct,
            sub: (t, period) => {
                const pct = +t.totalBgtRevVsActPct || 0;
                return { text: `Used ${pct}% of Budget Rev. · ${period}`, cls: '' };
            }
        }
    },

    util: {
        esc(s) {
            return (s ?? '').toString().replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
        },
        num(d) {
            const n = +d || 0;
            if (n === 0) return '<span class="val-zero">0.00</span>';
            return n.toLocaleString('en-US', {minimumFractionDigits:2, maximumFractionDigits:2});
        },
        numRaw(d) {
            return (+d || 0).toLocaleString('en-US', {minimumFractionDigits:2, maximumFractionDigits:2});
        },
        pct(pct) {
            const n = +pct || 0;
            const cls = n === 0 ? '' : (n > 100 ? 'pct-over' : 'pct-ok');
            return `<span class="pct-badge ${cls}">${n}%</span>`;
        },
        diffNum(val) {
            const n = +val || 0;
            if (n === 0) return '<span class="val-zero">0.00</span>';
            return `<span class="${n < 0 ? 'val-over' : 'val-ok'}">${n.toLocaleString('en-US',{minimumFractionDigits:2,maximumFractionDigits:2})}</span>`;
        },
        pctClass(p) {
            if (p >= 90 && p <= 110) return 'is-ok';
            if ((p >= 75 && p < 90) || (p > 110 && p <= 125)) return 'is-warn';
            return 'is-bad';
        },
        periodLabel() {
            const m = AccountCode.state.month, y = AccountCode.state.year;
            if (m === 0) return `FY ${y} · All months`;
            return `${new Date(y, m - 1, 1).toLocaleString('en-US', { month: 'short' })} ${y}`;
        }
    },

    render: {
        rowHtml(r) {
            const u = AccountCode.util;
            return `<tr data-code="${u.esc(r.accountCode)}">
                <td class="td-account text-center">${u.esc(r.accountCode)}</td>
                <td>
                    <div class="td-desc-en">${u.esc(r.accountDescription || r.accountCode)}</div>
                    <div class="td-desc-th">${u.esc(r.accountDescriptionTh)}</div>
                </td>
                <td class="text-end">${u.num(r.budget)}</td>
                <td class="text-end"><span class="val-budgetrev">${u.numRaw(r.budgetRev)}</span></td>
                <td class="text-end">${u.diffNum(r.bgtVsRev)}</td>
                <td class="text-center">${u.pct(r.bgtVsRevPct)}</td>
                <td class="text-end">${u.num(r.actual)}</td>
                <td class="text-end">${u.diffNum(r.bgtVsAct)}</td>
                <td class="text-center">${u.pct(r.bgtVsActPct)}</td>
                <td class="text-end">${u.diffNum(r.bgtRevVsAct)}</td>
                <td class="text-center">${u.pct(r.bgtRevVsActPct)}</td>
            </tr>`;
        },

        totalsHtml(t) {
            const u = AccountCode.util;
            return `<tr>
                <td></td>
                <td class="fw-bold">Total</td>
                <td class="text-end fw-bold">${u.numRaw(t.totalBudget)}</td>
                <td class="text-end fw-bold val-budgetrev">${u.numRaw(t.totalBudgetRev)}</td>
                <td class="text-end">${u.diffNum(t.totalBgtVsRev)}</td>
                <td class="text-center">${u.pct(t.totalBgtVsRevPct)}</td>
                <td class="text-end fw-bold">${u.numRaw(t.totalActual)}</td>
                <td class="text-end">${u.diffNum(t.totalBgtVsAct)}</td>
                <td class="text-center">${u.pct(t.totalBgtVsActPct)}</td>
                <td class="text-end">${u.diffNum(t.totalBgtRevVsAct)}</td>
                <td class="text-center">${u.pct(t.totalBgtRevVsActPct)}</td>
            </tr>`;
        },

        kpis(t) {
            const u = AccountCode.util;
            const period = u.periodLabel();
            const isTotal = AccountCode.state.month === 0;
            const cols = AccountCode.state.kpiCols;

            cols.forEach((key, i) => {
                const slot = i + 1;
                const def = AccountCode.kpiDefs[key];
                const card = document.getElementById(`kpiCard${slot}`);
                const labelEl = document.getElementById(`kpiLabel${slot}`);
                const mainEl = document.getElementById(`kpiMain${slot}`);
                const subEl = document.getElementById(`kpiSub${slot}`);

                labelEl.textContent = isTotal ? def.totalLabel : def.label;

                const val = def.value(t) || 0;
                mainEl.textContent = u.numRaw(val);
                mainEl.className = 'k-main';

                const sub = def.sub(t, period, isTotal);
                subEl.textContent = sub.text;
                subEl.className = `k-sub ${sub.cls}`;

                // สีการ์ดคงที่ตามตำแหน่ง (.k1-.k4) ไม่เปลี่ยนตามค่า/คอลัมน์ที่เลือก
                card.classList.toggle('is-dark', AccountCode.kpiPositionDark[i]);

                AccountCode.render.kpiSelectOptions(slot);
            });

            document.getElementById('sumKpis').style.display = '';
        },

        kpiSelectOptions(slot) {
            const cols = AccountCode.state.kpiCols;
            const current = cols[slot - 1];
            const usedElsewhere = new Set(cols.filter((_, idx) => idx !== slot - 1));
            const sel = document.getElementById(`kpiSelect${slot}`);
            sel.innerHTML = Object.keys(AccountCode.kpiDefs)
                .filter(k => k === current || !usedElsewhere.has(k))
                .map(k => `<option value="${k}"${k === current ? ' selected' : ''}>${AccountCode.kpiDefs[k].label}</option>`)
                .join('');
        },

        table(data) {
            if (!data || !data.rows || data.rows.length === 0) {
                document.getElementById('loadingState').style.display = 'none';
                document.getElementById('emptyState').style.display = '';
                return;
            }
            AccountCode.state.rows = data.rows;
            AccountCode.state.totals = data;
            AccountCode.render.kpis(data);

            // Dynamically update column headers based on selected month (Total/Month Mode)
            const month = AccountCode.state.month;
            const isTotal = month === 0;
            document.getElementById('thBudget').textContent = isTotal ? 'Total Budget' : 'Budget';
            document.getElementById('thBudgetRev').textContent = isTotal ? 'Total Budget Rev.' : 'Budget Rev.';
            document.getElementById('thBgtVsRev').textContent = isTotal ? 'Total Bgt vs Total Rev' : 'Bgt vs Rev';
            document.getElementById('thActual').textContent = isTotal ? 'Total Actual' : 'Actual';
            document.getElementById('thBgtVsAct').textContent = isTotal ? 'Total Bgt vs Total Act' : 'Bgt vs Act';
            document.getElementById('thBgtRevVsAct').textContent = isTotal ? 'Total Bgt rev. vs Total Act' : 'Bgt rev. vs Act';

            document.getElementById('hdrCount').textContent = data.rows.length;
            document.getElementById('accountCodeTbody').innerHTML = data.rows.map(r => AccountCode.render.rowHtml(r)).join('');
            document.getElementById('accountCodeTfoot').innerHTML = AccountCode.render.totalsHtml(data);
            document.getElementById('loadingState').style.display = 'none';
            document.getElementById('tableWrap').style.display = '';
            AccountCode.report.onSearchChange();
        }
    },

    report: {
        async load() {
            try {
                document.getElementById('loadingState').style.display = '';
                document.getElementById('tableWrap').style.display = 'none';
                document.getElementById('emptyState').style.display = 'none';
                document.getElementById('sumKpis').style.display = 'none';

                const year  = AccountCode.state.year;
                const month = AccountCode.state.month;

                const resp = await fetch(`/api/budget/account-codes?year=${year}&month=${month}`);
                const data = await resp.json();
                AccountCode.render.table(data);
                document.getElementById('tableActions').style.display = '';
            } catch (err) {
                document.getElementById('loadingState').style.display = 'none';
                document.getElementById('emptyState').style.display = '';
                console.error(err);
            }
        },

        onPeriodChange() {
            AccountCode.state.month = +document.getElementById('fMonth').value;
            AccountCode.state.year  = +document.getElementById('fYear').value;
            AccountCode.report.load();
        },

        loadKpiCols() {
            const DEFAULT = ['budget', 'budgetRev', 'actual', 'bgtRevVsAct'];
            try {
                const raw = localStorage.getItem(AccountCode.kpiStorageKey);
                if (raw) {
                    const arr = JSON.parse(raw);
                    if (Array.isArray(arr) && arr.length === 4 &&
                        arr.every(k => AccountCode.kpiDefs[k]) &&
                        new Set(arr).size === 4) {
                        return arr;
                    }
                }
            } catch (err) { /* ignore corrupt/blocked storage, fall back to default */ }
            return DEFAULT;
        },

        onKpiColChange(slot, newKey) {
            AccountCode.state.kpiCols[slot - 1] = newKey;
            try {
                localStorage.setItem(AccountCode.kpiStorageKey, JSON.stringify(AccountCode.state.kpiCols));
            } catch (err) { /* storage unavailable — selection just won't persist */ }
            if (AccountCode.state.totals) AccountCode.render.kpis(AccountCode.state.totals);
        },

        onSearchChange() {
            const query = (document.getElementById('txtSearchAccount')?.value || '').toLowerCase().trim();
            const tbody = document.getElementById('accountCodeTbody');
            if (!tbody) return;
            const rows = tbody.querySelectorAll('tr');
            let visibleCount = 0;
            rows.forEach(tr => {
                const code = tr.getAttribute('data-code') || '';
                const nameEnEl = tr.querySelector('.td-desc-en');
                const nameThEl = tr.querySelector('.td-desc-th');
                const nameEn = nameEnEl ? nameEnEl.textContent : '';
                const nameTh = nameThEl ? nameThEl.textContent : '';
                
                const match = code.toLowerCase().includes(query) ||
                              nameEn.toLowerCase().includes(query) ||
                              nameTh.toLowerCase().includes(query);
                              
                tr.style.display = match ? '' : 'none';
                if (match) visibleCount++;
            });
            
            const totalCount = AccountCode.state.rows.length;
            document.getElementById('hdrCount').textContent = query ? `${visibleCount} / ${totalCount}` : totalCount;
        },

        exportExcel() {
            const rows = AccountCode.state.rows;
            const t    = AccountCode.state.totals;
            if (!rows || rows.length === 0) return;
            const esc = v => `"${String(v??'').replace(/"/g,'""')}"`;
            const n   = v => (+v||0).toFixed(2);
            const hdrs = ['Account','Description','Budget','Budget Rev.','Bgt vs Rev','%','Actual','Bgt vs Act','%','Bgt rev. vs Act','%'];
            const lines = [hdrs.map(esc).join(',')];
            rows.forEach(r => {
                const nameEn = r.accountDescription || r.accountCode;
                lines.push([r.accountCode, nameEn, n(r.budget), n(r.budgetRev), n(r.bgtVsRev), r.bgtVsRevPct+'%', n(r.actual), n(r.bgtVsAct), r.bgtVsActPct+'%', n(r.bgtRevVsAct), r.bgtRevVsActPct+'%'].map(esc).join(','));
            });
            lines.push(['','Total', n(t.totalBudget), n(t.totalBudgetRev), n(t.totalBgtVsRev), t.totalBgtVsRevPct+'%', n(t.totalActual), n(t.totalBgtVsAct), t.totalBgtVsActPct+'%', n(t.totalBgtRevVsAct), t.totalBgtRevVsActPct+'%'].map(esc).join(','));
            const blob = new Blob(['\uFEFF'+lines.join('\r\n')], {type:'text/csv;charset=utf-8'});
            const a = Object.assign(document.createElement('a'), { href: URL.createObjectURL(blob), download: `Account_Codes_${AccountCode.state.year}_${String(AccountCode.state.month).padStart(2,'0')}.csv` });
            a.click(); URL.revokeObjectURL(a.href);
        }
    },

    init() {
        AccountCode.state.kpiCols = AccountCode.report.loadKpiCols();
        AccountCode.report.load();
    }
};

function onKpiColChange(slot, val) {
    AccountCode.report.onKpiColChange(slot, val);
}

document.addEventListener('DOMContentLoaded', () => AccountCode.init());
