// ExecutiveSummary — page script (moved out of Views/BudgetControl/ExecutiveSummary.cshtml).
// Values Razor still has to render are read off window.BcPage, set inline by the view.

const ExecSummary = {
    state: {
        year: BcPage.year,
        month: BcPage.month,
        prevYear: BcPage.prevYear,
        prevMonth: BcPage.prevMonth,
        // Until the user picks a comparison period, it trails the current one.
        prevTouched: false,
        data: null,
        // Monotonic request stamp — see load(); guards against out-of-order responses.
        reqSeq: 0,
    },

    util: {
        esc(s) { return String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c])); },
        isNull(v) { return v === null || v === undefined; },

        // Full-precision figure for table cells — the mockup shows raw grouped digits.
        num(v) {
            if (ExecSummary.util.isNull(v)) return '—';
            return Number(v).toLocaleString('en-US', { maximumFractionDigits: 0 });
        },
        // Abbreviated figure for bar/KPI captions (฿61.54M, 2.15M, 504.9K). Two decimals
        // on every scale, so the caption no longer rounds a figure up past what the data
        // says. Trailing zeros are trimmed — a genuinely round figure still reads ฿61.5M
        // rather than ฿61.50M.
        compact(v, unit) {
            if (ExecSummary.util.isNull(v)) return '—';
            const trim = s => s.includes('.') ? s.replace(/0+$/, '').replace(/\.$/, '') : s;
            const abs = Math.abs(v);
            let out;
            if (abs >= 1_000_000) out = trim((v / 1_000_000).toFixed(2)) + 'M';
            else if (abs >= 1_000) out = trim((v / 1_000).toFixed(2)) + 'K';
            else out = Number(v).toLocaleString('en-US', { maximumFractionDigits: 1 });
            return unit === 'Baht' ? '฿' + out : out;
        },
        pct(v, digits) {
            return ExecSummary.util.isNull(v) ? '—' : Number(v).toFixed(digits ?? 1) + '%';
        },
        signedPct(v) {
            if (ExecSummary.util.isNull(v)) return '—';
            const s = v > 0 ? '+' : (v < 0 ? '−' : '');
            return s + Math.abs(v).toFixed(1) + '%';
        },
        // Auto-generated hover note for a single bar — built purely from the bar's own
        // figures (no stored comment field exists). First line names the metric + bar,
        // second gives the compact and full value.
        barNote(groupLabel, col, unit) {
            const u = ExecSummary.util;
            const head = [groupLabel, col.label].filter(Boolean).join(' · ');
            return u.isNull(col.value)
                ? `${head}\nNo data`
                : `${head}\n${u.compact(col.value, unit)} (${u.num(col.value)})`;
        },
        statusColor(status) {
            switch (status) {
                case 'Good':  return '#16a34a';
                case 'Watch': return '#e0900f';
                case 'Alert': return '#dc2626';
                default:      return '#2563eb';
            }
        },
        statusCellClass(status) {
            switch (status) {
                case 'Good':  return 'pos';
                case 'Watch': return 'warn';
                case 'Alert': return 'neg';
                case 'Flat':  return 'neutral';
                default:      return 'neutral';
            }
        },
        pill(status) {
            const s = String(status || 'Data');
            return `<span class="es-pill ${s.toLowerCase()}">${ExecSummary.util.esc(s)}</span>`;
        },
        // Ring geometry: a conic-gradient sweep clamped to 0–100% of the circle.
        donut(pct, color, text) {
            const u = ExecSummary.util;
            const swept = u.isNull(pct) ? 0 : Math.max(0, Math.min(100, pct));
            const bg = u.isNull(pct)
                ? '#e9edf3'
                : `conic-gradient(${color} 0% ${swept}%, #e9edf3 ${swept}% 100%)`;
            return `<div class="es-donut" style="background:${bg}"><span style="color:${color}">${u.esc(text)}</span></div>`;
        },
    },

    // ── Rendering ─────────────────────────────────────────────────────────
    render: {
        all(data) {
            document.getElementById('esKpis').innerHTML = (data.kpis || []).map(ExecSummary.render.kpi).join('');
            document.getElementById('esSections').innerHTML =
                [data.section1, data.section2, data.section3, data.section4, data.section5]
                    .map((s, i) => ExecSummary.render.section(s, i + 1))
                    .join('');
        },

        kpi(k) {
            const u = ExecSummary.util;
            const color = u.statusColor(k.status);
            const isRatio = k.unit === '%';

            // The defect-ratio card swaps the ring for an alert chip and reads its
            // headline against a target rather than a plan.
            const ring = isRatio
                ? (k.status === 'Alert'
                    ? `<div class="es-alert-badge">!</div>`
                    : u.donut(k.achievementPct, color, u.pct(k.value, 2)))
                : u.donut(k.achievementPct, color,
                    u.isNull(k.achievementPct) ? '—' : Math.round(k.achievementPct) + '%');

            const value = isRatio ? u.pct(k.value, 2) : u.compact(k.value, k.unit);

            const planLine = isRatio
                ? `Target ≤ ${u.pct(k.planValue, 2)}`
                : `Plan ${u.compact(k.planValue, k.unit)} · Actual ${u.compact(k.value, k.unit)}${k.unit && k.unit !== 'Baht' ? ' ' + u.esc(k.unit) : ''}`;

            let momLine;
            if (isRatio) {
                const over = u.isNull(k.achievementPct) ? null : k.achievementPct - 100;
                momLine = u.isNull(over)
                    ? `<span class="muted">No target comparison</span>`
                    : (over > 0
                        ? `<span style="color:#dc2626">▲ Over target +${Math.round(over)}%</span>`
                        : `<span style="color:#16a34a">▼ Under target ${Math.round(over)}%</span>`);
            } else if (u.isNull(k.momPct)) {
                momLine = `<span class="muted">No prior-month actual</span>`;
            } else {
                const up = k.momPct > 0;
                // A metric with no better/worse direction (Ending Inventory) reports its
                // move in grey — colouring it would imply a judgement the data can't make.
                const trend = k.status === 'Data' || k.momPct === 0 ? '#64748b' : (up ? '#16a34a' : '#dc2626');
                momLine = `<span style="color:${trend}">${up ? '▲' : '▼'} ${u.signedPct(k.momPct)}</span>`
                    + ` <span class="muted">vs ${u.esc(ExecSummary.state.data.prevPeriodShort)} ${u.compact(k.prevValue, k.unit)}</span>`;
            }

            return `
                <div class="es-card es-kpi-card">
                    <div class="es-kpi-head">
                        <div>
                            <div class="es-kpi-title">${u.esc(k.title)}</div>
                            <div class="es-kpi-sub">${u.esc(k.subtitle)}</div>
                        </div>
                        ${ring}
                    </div>
                    <div class="es-kpi-value${isRatio && k.status === 'Alert' ? ' danger' : ''}">${value}</div>
                    <div class="es-kpi-plan">${planLine}</div>
                    <div class="es-kpi-mom">${momLine}</div>
                </div>`;
        },

        // A bar's height is its share of the tallest bar on the same scale, so an
        // all-null group collapses to stubs rather than dividing by zero.
        bars(columns, unit, isNg, scaleMax, density, groupLabel) {
            const u = ExecSummary.util;
            const max = scaleMax || Math.max(1, ...columns.map(c => c.value || 0));
            // Per-bar achievement %: a Plan bar reads 100% (its own baseline), an Actual
            // bar reads Actual÷Plan of the same month. Groups without the matching Plan
            // bar (§4 tooling / §5 pairs) leave their Actual bars blank rather than guess.
            const planPrev = (columns.find(c => c.tone === 'plan-prev') || {}).value;
            const planCur  = (columns.find(c => c.tone === 'plan-cur')  || {}).value;
            const barPct = c => {
                if (u.isNull(c.value)) return null;
                if (c.tone === 'plan-prev' || c.tone === 'plan-cur') return 100;
                if (c.tone === 'actual-prev') return (u.isNull(planPrev) || planPrev === 0) ? null : (c.value / planPrev) * 100;
                if (c.tone === 'actual-cur')  return (u.isNull(planCur)  || planCur  === 0) ? null : (c.value / planCur)  * 100;
                return null;
            };
            const cols = columns.map(c => {
                const h = c.value ? Math.max(3, (c.value / max) * 100) : 2;
                const p = barPct(c);
                return `
                    <div class="es-bar-col">
                        <div class="es-bar-val">${u.compact(c.value, unit)}</div>
                        <div class="es-bar-track">
                            <div class="es-bar ${u.esc(c.tone)}${isNg ? ' ng' : ''}" style="height:${h}%" data-note="${u.esc(u.barNote(groupLabel, c, unit))}"></div>
                        </div>
                        <div class="es-bar-label">${u.esc(c.label)}</div>
                        <div class="es-bar-pct">${p === null ? '' : u.pct(p)}</div>
                    </div>`;
            }).join('');
            return `<div class="es-bars${density ? ' ' + density : ''}">${cols}</div>`;
        },

        // §1/§2 — one titled bar group per metric, side by side. "panels" draws each
        // group inside its own bordered card so the metrics don't read as one chart.
        barColumns(section, boxed) {
            const u = ExecSummary.util;
            // Three groups on one row (§2) get the compact bar scale; two groups keep
            // the full-size one so §1 stays the page's most legible chart.
            const density = section.barGroups.length > 2 ? 'compact' : '';
            // Per-bar Achievement % now renders under each bar (see render.bars), so the
            // group no longer carries a single combined Ach. readout.
            return `<div class="es-bargroups">` + section.barGroups.map(g => `
                <div class="es-bargroup${boxed ? ' boxed' : ''}">
                    <div class="es-bargroup-title">${u.esc(g.label)}</div>
                    ${ExecSummary.render.bars(g.columns, g.unit, g.isNg, null, density, g.label)}
                </div>`).join('') + `</div>`;
        },

        // §4 — each group gets its own panel with a delta caption underneath.
        barBoxes(section) {
            const u = ExecSummary.util;
            return `<div class="es-bargroups boxes">` + section.barGroups.map(g => {
                const color = u.statusColor(g.deltaStatus);
                let caption = '';
                if (!u.isNull(g.deltaPct)) {
                    caption = g.deltaKind === 'mom'
                        ? `${g.deltaPct > 0 ? '▲' : '▼'} ${u.signedPct(g.deltaPct)} ${g.deltaPct > 0 ? 'higher' : 'lower'}`
                        : `${u.pct(g.deltaPct)} ${g.deltaPct > 100 ? 'over plan' : 'under plan'}`;
                }
                return `
                    <div class="es-bargroup es-panel">
                        <div class="es-bargroup-title">${u.esc(g.label)}</div>
                        ${ExecSummary.render.bars(g.columns, g.unit, g.isNg, null, 'center', g.label)}
                        <div class="es-delta" style="color:${color}">${caption}</div>
                    </div>`;
            }).join('') + `</div>`;
        },

        // §5 — every category's prev/cur pair inside one panel, on a shared scale so
        // the categories stay visually comparable against each other.
        barGrouped(section) {
            const u = ExecSummary.util;
            const data = ExecSummary.state.data;
            const all = section.barGroups.flatMap(g => g.columns.map(c => c.value || 0));
            const max = Math.max(1, ...all);

            const cols = section.barGroups.map(g => {
                const pair = g.columns.map(c => {
                    const h = c.value ? Math.max(3, (c.value / max) * 100) : 2;
                    return `
                        <div class="es-bar-col">
                            <div class="es-bar-val">${u.compact(c.value, g.unit)}</div>
                            <div class="es-bar ${u.esc(c.tone)}" style="height:${h}%" data-note="${u.esc(u.barNote(g.label, c, g.unit))}"></div>
                        </div>`;
                }).join('');
                // Cost categories: only a fall is an improvement worth colouring —
                // a rise stays grey and lets the Status pill carry the verdict.
                const color = g.deltaPct < 0 ? '#16a34a' : '#64748b';
                return `
                    <div class="es-gcol">
                        <div class="es-gpair">${pair}</div>
                        <div class="es-gcat">${u.esc(g.label)}</div>
                        <div class="es-gdelta" style="color:${color}">${u.signedPct(g.deltaPct)}</div>
                    </div>`;
            }).join('');

            return `
                <div class="es-panel" style="margin-bottom:22px;padding:18px 20px">
                    <div class="es-panel-head">
                        <div class="es-panel-title">${u.esc(section.barPanelTitle)}</div>
                        <div class="es-legend">
                            <span class="sw"><span class="sw-box" style="background:#bfdbfe"></span>${u.esc(data.prevPeriodShort)}</span>
                            <span class="sw"><span class="sw-box" style="background:#2563eb"></span>${u.esc(data.periodShort)}</span>
                        </div>
                    </div>
                    <div class="es-grouped">${cols}</div>
                </div>`;
        },

        statCards(section) {
            const u = ExecSummary.util;
            const plain = section.statCards.filter(c => !c.highlight && c.subKind !== 'mom');
            const hl = section.statCards.filter(c => c.highlight);
            const mom = section.statCards.filter(c => c.subKind === 'mom');

            const card = k => {
                const hasAch = !u.isNull(k.achievementPct);
                const achTail = hasAch
                    ? ` · <span style="color:${u.statusColor(k.status)};font-weight:700">${u.pct(k.achievementPct)}</span>`
                    : '';
                const unitSuffix = k.highlight && k.unit && k.unit !== 'Baht' ? ` <span style="font-size:1.10rem;color:#64748b;font-weight:600">${u.esc(k.unit)}</span>` : '';

                // Stock detail reads against the comparison month; everything else reads
                // against Plan — and without an achievement figure the card names the
                // period instead, so the sub-line never implies a comparison it can't make.
                const momTail = u.isNull(k.momPct)
                    ? ` · <span class="dash">—</span>`
                    : ` · <span style="color:${k.momPct < 0 ? '#16a34a' : '#64748b'};font-weight:700">${u.signedPct(k.momPct)}</span>`;

                const sub = k.subKind === 'mom'
                    ? `${u.esc(ExecSummary.state.data.prevPeriodShort)} ${u.compact(k.prevValue, k.unit)}${momTail}`
                    : (k.highlight
                        ? `Plan ${u.compact(k.planValue, k.unit)} · Actual ${u.compact(k.value, k.unit)}${achTail}`
                        : (hasAch
                            ? `Plan ${u.compact(k.planValue, k.unit)}${achTail}`
                            : `Actual ${u.esc(ExecSummary.state.data.periodShort)} · Plan ${u.compact(k.planValue, k.unit)}`));

                const body = `
                    <div>
                        <div class="es-stat-label">${u.esc(k.title)}</div>
                        <div class="es-stat-value">${u.compact(k.value, k.unit)}${unitSuffix}</div>
                        <div class="es-stat-sub">${sub}</div>
                    </div>`;

                return k.highlight
                    ? `<div class="es-stat-card hl">${body}${u.donut(k.achievementPct, '#2563eb', u.isNull(k.achievementPct) ? '—' : Math.round(k.achievementPct) + '%')}</div>`
                    : `<div class="es-stat-card">${body}</div>`;
            };

            let html = '';
            if (plain.length) html += `<div class="es-stat-row">${plain.map(card).join('')}</div>`;
            // The total-stock card shares its row with the stock detail, keeping the
            // widest figure on the left and its breakdown beside it.
            if (hl.length || mom.length) {
                const rowClass = mom.length ? 'es-stat-row detail' : 'es-stat-row wide';
                html += `<div class="${rowClass}">${hl.concat(mom).map(card).join('')}</div>`;
            }
            return html;
        },

        ngTarget(w) {
            const u = ExecSummary.util;
            const data = ExecSummary.state.data;
            const scale = w.scaleMax || 5;
            const tick = u.isNull(w.targetPct) ? null : Math.min(100, (w.targetPct / scale) * 100);

            const row = (name, val, isCur) => {
                const fill = u.isNull(val) ? 0 : Math.min(100, (val / scale) * 100);
                // The bar itself is always light red; only the segment past the black target
                // line is overlaid dark. A missing value or unset target has no verdict to draw.
                const state = u.isNull(val) || u.isNull(w.targetPct)
                    ? ''
                    : (val > w.targetPct ? ' over' : ' under');
                const overlay = state === ' over'
                    ? `<div class="es-target-over" style="left:${tick}%;width:${fill - tick}%"></div>`
                    : '';
                return `
                    <div class="es-target-row">
                        <div class="es-target-name">${u.esc(name)}</div>
                        <div class="es-target-track">
                            <div class="es-target-fill" style="width:${fill}%"></div>
                            ${overlay}
                            ${tick === null ? '' : `<div class="es-target-tick" style="left:${tick}%"></div>`}
                        </div>
                        <div class="es-target-val${state}">${u.pct(val, 2)}</div>
                    </div>`;
            };

            return `
                <div class="es-panel" style="margin-bottom:22px">
                    <div class="es-panel-title" style="margin-bottom:12px">%NG per FM vs Target (≤ ${u.pct(w.targetPct, 2)})</div>
                    ${row(data.prevPeriodShort, w.prevPct, false)}
                    ${row(data.periodShort, w.curPct, true)}
                    <div class="es-target-hint">Black line = target ${u.pct(w.targetPct, 2)} · Bar = actual %NG (full scale ${scale}%)</div>
                </div>`;
        },

        // Column set differs per section: §1–§4 carry a per-month achievement readout
        // right after each month's Actual, §5 instead carries a single MoM move.
        table(section) {
            const u = ExecSummary.util;
            const data = ExecSummary.state.data;
            const prev = u.esc(data.prevPeriodShort);
            const cur = u.esc(data.periodShort);
            const isPctRow = r => r.item.includes('%');
            const dash = `<span class="dash">—</span>`;
            const fmt = (r, v) => u.isNull(v) ? dash : (isPctRow(r) ? u.pct(v, 2) : u.num(v));

            // The Ach. columns carry the percentage and nothing else — an Alert used to spell
            // its verdict out here ("Over target", "…% over plan"), which the Status pill and
            // the cell's own colour already say, at the cost of a column that no longer lined
            // up figure under figure.
            const ach = (pct) => u.isNull(pct) ? dash : u.pct(pct);
            const achText = r => ach(r.achPct);
            const prevAchText = r => ach(r.prevAchPct);
            const momText = r => u.isNull(r.momPct) ? dash : u.signedPct(r.momPct);

            let heads, cells;
            if (section.tableVariant === 'mom') {
                heads = [`Item`, `${prev} Plan`, `${prev} Actual`, `${cur} Plan`, `<span class="strong">${cur} Actual</span>`, `<span class="label">MoM</span>`, `Status`];
                cells = r => `
                    <td>${u.esc(r.item)}</td>
                    <td>${fmt(r, r.prevPlan)}</td>
                    <td>${fmt(r, r.prevActual)}</td>
                    <td>${fmt(r, r.curPlan)}</td>
                    <td class="strong">${fmt(r, r.curActual)}</td>
                    <td class="${u.statusCellClass(r.status)}">${momText(r)}</td>
                    <td>${u.pill(r.status)}</td>`;
            } else {
                heads = [`Item`, `${prev} Plan`, `${prev} Actual`, `<span class="label">Ach. (${prev})</span>`, `${cur} Plan`, `<span class="strong">${cur} Actual</span>`, `<span class="label">Ach. (${cur})</span>`, `Status`];
                cells = r => `
                    <td>${u.esc(r.item)}</td>
                    <td>${fmt(r, r.prevPlan)}</td>
                    <td>${fmt(r, r.prevActual)}</td>
                    <td class="${u.statusCellClass(r.prevStatus)}">${prevAchText(r)}</td>
                    <td>${fmt(r, r.curPlan)}</td>
                    <td class="strong${isPctRow(r) && r.status === 'Alert' ? ' neg' : ''}">${fmt(r, r.curActual)}</td>
                    <td class="${u.statusCellClass(r.status)}">${achText(r)}</td>
                    <td>${u.pill(r.status)}</td>`;
            }

            return `
                <div class="es-table-wrap">
                    <table class="es-table">
                        <thead><tr>${heads.map(h => `<th>${h}</th>`).join('')}</tr></thead>
                        <tbody>${section.rows.map(r => `<tr>${cells(r)}</tr>`).join('')}</tbody>
                    </table>
                </div>`;
        },

        section(section, index) {
            const u = ExecSummary.util;
            let charts = '';
            if (section.barLayout === 'columns') charts = ExecSummary.render.barColumns(section, false);
            else if (section.barLayout === 'panels') charts = ExecSummary.render.barColumns(section, true);
            else if (section.barLayout === 'boxes') charts = ExecSummary.render.barBoxes(section);
            else if (section.barLayout === 'grouped') charts = ExecSummary.render.barGrouped(section);
            // §3 has stat cards, no bar chart — surface the highlighted metric's achievement
            // as an under-section % so every section carries a % readout.
            else if (section.statCards && section.statCards.length) {
                const hero = section.statCards.find(c => c.highlight)
                    || section.statCards.find(c => !u.isNull(c.achievementPct));
                if (hero) charts = `<div class="es-chart-pct" style="text-align:left;margin:0 0 20px">${u.esc(hero.title)} — Ach. ${u.pct(hero.achievementPct)}</div>`;
            }

            const stats = (section.statCards && section.statCards.length) ? ExecSummary.render.statCards(section) : '';
            const target = section.ngTarget ? ExecSummary.render.ngTarget(section.ngTarget) : '';

            return `
                <div class="es-card es-section">
                    <div class="es-section-head">
                        <span class="es-badge">${index}</span>
                        <div>
                            <div class="es-section-title">${u.esc(section.title)}</div>
                            <div class="es-section-sub">${u.esc(section.subtitle)}</div>
                        </div>
                    </div>
                    ${stats}
                    ${charts}
                    ${target}
                    ${ExecSummary.render.table(section)}
                </div>`;
        },
    },

    // ── Data ──────────────────────────────────────────────────────────────
    onPeriodChange() {
        const s = ExecSummary.state;
        const newMonth = +document.getElementById('esMonth').value;
        const newYear = +document.getElementById('esYear').value;
        // A user-set comparison period must stay distinct from the current one — comparing a
        // month against itself is meaningless. Block the change and keep the last valid pick.
        if (s.prevTouched && newYear === s.prevYear && newMonth === s.prevMonth) {
            document.getElementById('esMonth').value = s.month;
            document.getElementById('esYear').value = s.year;
            Swal.fire({ icon: 'warning', title: 'เดือนซ้ำกัน', text: 'เดือนปัจจุบันต้องต่างจากเดือนเปรียบเทียบ' });
            return;
        }
        s.month = newMonth;
        s.year = newYear;
        if (!s.prevTouched) ExecSummary.syncPrevToPreviousMonth();
        ExecSummary.load();
    },

    onComparePeriodChange() {
        const s = ExecSummary.state;
        const newPrevMonth = +document.getElementById('esPrevMonth').value;
        const newPrevYear = +document.getElementById('esPrevYear').value;
        // Same rule from the comparison side: reject a pick equal to the current period and
        // restore the previous valid comparison month/year.
        if (newPrevYear === s.year && newPrevMonth === s.month) {
            document.getElementById('esPrevMonth').value = s.prevMonth;
            ExecSummary.ensureYearOption(document.getElementById('esPrevYear'), s.prevYear);
            document.getElementById('esPrevYear').value = s.prevYear;
            Swal.fire({ icon: 'warning', title: 'เดือนซ้ำกัน', text: 'เดือนเปรียบเทียบต้องต่างจากเดือนปัจจุบัน' });
            return;
        }
        s.prevMonth = newPrevMonth;
        s.prevYear = newPrevYear;
        s.prevTouched = true;
        ExecSummary.load();
    },

    // Add `year` to a year <select> if it isn't already an option, keeping the list in
    // descending order. The comparison list is wider than the current one but is still a
    // fixed window, and assigning a value outside it silently blanks the select — the
    // control would then disagree with the state it is supposed to display.
    ensureYearOption(sel, year) {
        if ([...sel.options].some(o => +o.value === year)) return;
        const opt = new Option(year, year);
        const after = [...sel.options].find(o => +o.value < year);
        sel.add(opt, after || null);
    },

    // Drag the comparison selects to the month before the current period.
    syncPrevToPreviousMonth() {
        const s = ExecSummary.state;
        const d = new Date(s.year, s.month - 1, 1);
        d.setMonth(d.getMonth() - 1);
        s.prevYear = d.getFullYear();
        s.prevMonth = d.getMonth() + 1;

        const mSel = document.getElementById('esPrevMonth');
        const ySel = document.getElementById('esPrevYear');
        mSel.value = s.prevMonth;
        ExecSummary.ensureYearOption(ySel, s.prevYear);
        ySel.value = s.prevYear;
    },

    uiShow(mode, message) {
        document.getElementById('esLoading').style.display = mode === 'loading' ? 'block' : 'none';
        document.getElementById('esBody').style.display = mode === 'body' ? 'block' : 'none';

        // "empty" and "error" share one placeholder but must not read the same: a failed
        // request is not a period without data, and telling the user "no data" for a
        // dropped connection sends them looking in the wrong place.
        const empty = document.getElementById('esEmpty');
        const isEmpty = mode === 'empty', isError = mode === 'error';
        empty.style.display = (isEmpty || isError) ? 'block' : 'none';
        if (isEmpty || isError) {
            empty.querySelector('i').className = isError
                ? 'bi bi-exclamation-triangle fs-1 mb-3 d-block opacity-50'
                : 'bi bi-inbox fs-1 mb-3 d-block opacity-25';
            empty.querySelector('p').textContent =
                message || (isError ? 'Could not load this report' : 'No data for this period');
        }
    },

    async load() {
        // Period selects can be changed faster than the API answers. Stamp each request
        // and drop any response that is not the newest one, so a slow earlier reply can
        // never paint over the period the user is actually looking at.
        const reqId = ++ExecSummary.state.reqSeq;
        const isStale = () => reqId !== ExecSummary.state.reqSeq;

        ExecSummary.uiShow('loading');
        try {
            const s = ExecSummary.state;
            const resp = await fetch(`/api/budget/executive-summary?year=${s.year}&month=${s.month}&compareYear=${s.prevYear}&compareMonth=${s.prevMonth}`);
            if (isStale()) return;

            // The API answers 401 once the session lapses. Landing the user back on the
            // login page beats leaving them staring at an "empty" report they have no
            // way to tell apart from a genuinely unplanned month.
            if (resp.status === 401) {
                window.location.href = '/Home/Login';
                return;
            }
            if (!resp.ok) throw new Error(`API request failed (${resp.status})`);

            const data = await resp.json();
            if (isStale()) return;

            ExecSummary.state.data = data;
            ExecSummary.render.all(data);
            ExecSummary.uiShow('body');
        } catch (err) {
            if (isStale()) return;
            console.error('Error loading executive summary:', err);
            ExecSummary.uiShow('error', 'Could not load this report. Please try again.');
        }
    },

    // One shared floating tooltip, driven by delegation so it survives every re-render.
    // Any `.es-bar[data-note]` (all bar charts) shows its auto-generated note on hover.
    initTooltip() {
        const tip = document.createElement('div');
        tip.className = 'es-tooltip';
        tip.style.display = 'none';
        document.body.appendChild(tip);

        const move = e => {
            const pad = 14;
            let x = e.clientX + pad, y = e.clientY + pad;
            const r = tip.getBoundingClientRect();
            if (x + r.width > window.innerWidth) x = e.clientX - pad - r.width;
            if (y + r.height > window.innerHeight) y = e.clientY - pad - r.height;
            tip.style.left = x + 'px';
            tip.style.top = y + 'px';
        };

        document.addEventListener('mouseover', e => {
            const bar = e.target.closest('.es-bar[data-note]');
            if (!bar) return;
            tip.textContent = bar.getAttribute('data-note');
            tip.style.display = 'block';
            move(e);
        });
        document.addEventListener('mousemove', e => {
            if (tip.style.display === 'block' && e.target.closest('.es-bar[data-note]')) move(e);
        });
        document.addEventListener('mouseout', e => {
            if (e.target.closest('.es-bar[data-note]')) tip.style.display = 'none';
        });
    },

    init() {
        ExecSummary.initTooltip();
        ExecSummary.load();
    },
};

// Thin global wrappers for the inline onchange handlers in the markup.
function esPeriodChanged() { ExecSummary.onPeriodChange(); }
function esComparePeriodChanged() { ExecSummary.onComparePeriodChange(); }

document.addEventListener('DOMContentLoaded', () => ExecSummary.init());
