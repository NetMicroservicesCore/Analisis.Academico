// Read the same aggregates displayed by Razor in cards and accessible tables.
const palette = () => {
    const css = getComputedStyle(document.documentElement);
    return Object.fromEntries(["chart-a", "chart-b", "line", "muted", "soft", "surface", "accent"].map(key => [key, css.getPropertyValue("--" + key).trim()]));
};

function plotScope(canvas) {
    return canvas.closest("[data-estado]")
        || canvas.closest("[data-dimension]")
        || canvas.closest("article")
        || canvas.closest(".panel")
        || document;
}

function cleanLabel(text) {
    return text
        .replace(/^[^\p{L}\p{N}]+/u, "")
        .replace(/\s+\d+%$/, "")
        .trim();
}

function rowsFor(canvas, scope) {
    let rows = [...scope.querySelectorAll("tbody tr")];
    if (scope && scope.matches && scope.matches("[data-dimension]")) {
        rows = rows.filter(row => !row.closest("[data-estado]"));
    }
    rows = rows.filter(row => row.cells.length >= 2);
    return rows.map(row => [...row.cells].map((cell, index) => {
        const value = cell.textContent.trim().replace(/\s+/g, " ");
        return index === 0 ? (cell.querySelector(".row-name")?.textContent.trim() ?? cleanLabel(value)) : value;
    }));
}

function withAlpha(color, alpha) {
    if (!color) return `rgba(98,116,223,${alpha})`;
    if (color.startsWith("#")) {
        const hex = color.length === 4
            ? `#${color[1]}${color[1]}${color[2]}${color[2]}${color[3]}${color[3]}`
            : color;
        const r = parseInt(hex.slice(1, 3), 16);
        const g = parseInt(hex.slice(3, 5), 16);
        const b = parseInt(hex.slice(5, 7), 16);
        return `rgba(${r}, ${g}, ${b}, ${alpha})`;
    }
    const m = color.match(/rgba?\((\d+),\s*(\d+),\s*(\d+)/i);
    if (m) return `rgba(${m[1]}, ${m[2]}, ${m[3]}, ${alpha})`;
    return color;
}

function createPlot(canvas, animate = true) {
    const kind = canvas.dataset.chart;
    const scope = plotScope(canvas);
    const rows = rowsFor(canvas, scope);
    if (kind !== "ingreso" && rows.length === 0) {
        canvas.parentElement.hidden = true;
        return null;
    }
    const colors = palette();
    const ring = kind === "ingreso";
    const age = kind === "edad";
    const line = ["media", "motivos"].includes(kind);
    const reduced = !animate || matchMedia("(prefers-reduced-motion: reduce)").matches;
    const barSeries = (label, data, color) => ({ label, data, backgroundColor: color, borderRadius: 5, maxBarThickness: 24 });
    const lineSeries = (label, data, color, fillColor) => ({
        label,
        data,
        borderColor: color,
        backgroundColor: fillColor,
        pointBackgroundColor: colors.surface || "#fff",
        pointBorderColor: color,
        pointBorderWidth: 2,
        pointRadius: 3.5,
        pointHoverRadius: 5,
        pointHitRadius: 10,
        borderWidth: 2.8,
        tension: 0.38,
        cubicInterpolationMode: "monotone",
        fill: true,
        spanGaps: true,
    });

    const withdrawals = kind === "bajas";
    if (withdrawals) rows.sort((a, b) => Number(b[3]) - Number(a[3]));
    let labels = rows.map(row => row[0]);
    let datasets;
    if (ring) {
        labels = ["Mujeres", "Hombres"];
        const values = [...scope.querySelectorAll(".keys b")].map(el => Number(el.textContent.trim()));
        datasets = [{ data: values, backgroundColor: [colors["chart-a"], colors["chart-b"]], borderWidth: 0, spacing: 3, hoverOffset: 4 }];
    } else if (kind === "media") {
        datasets = [lineSeries("Media / 10", rows.map(row => Number(row[2].replace(",", "."))), colors["chart-a"] || colors.accent, withAlpha(colors["chart-a"] || colors.accent, 0.14))];
    } else if (withdrawals) {
        datasets = [barSeries("Bajas", rows.map(row => Number(row[3])), colors["chart-a"])];
        canvas.parentElement.style.height = Math.max(115, 42 * rows.length + 20) + "px";
    } else if (kind === "motivos") {
        const mujeres = rows.map(row => Number(row[1] || 0));
        const hombres = rows.map(row => Number(row[2] || 0));
        const total = rows.map(row => Number(row[3] || 0));
        datasets = [
            lineSeries("Mujeres", mujeres, colors["chart-a"], withAlpha(colors["chart-a"], 0.10)),
            lineSeries("Hombres", hombres, colors["chart-b"], withAlpha(colors["chart-b"], 0.08)),
            lineSeries("Total", total, colors.accent || colors["chart-a"], withAlpha(colors.accent || colors["chart-a"], 0.05)),
        ];
    } else {
        datasets = [barSeries("Mujeres", rows.map(row => Number(row[1])), colors["chart-a"]),
            barSeries("Hombres", rows.map(row => Number(row[2])), colors["chart-b"])];
    }

    const horizontal = withdrawals;
    const valueAxis = {
        beginAtZero: true,
        border: { display: false },
        grid: { color: colors.line, drawBorder: false },
        ticks: { precision: kind === "media" ? 1 : 0, color: colors.muted }
    };
    const categoryAxis = {
        border: { display: false },
        grid: { display: !horizontal, color: colors.line, drawBorder: false },
        ticks: { color: colors.muted, maxRotation: 0, autoSkip: true }
    };
    if (kind === "media") {
        valueAxis.max = 10;
        valueAxis.suggestedMin = 0;
    }

    if (withdrawals) {
        valueAxis.display = false;
        categoryAxis.ticks.autoSkip = false;
    }

    if (age) {
        categoryAxis.stacked = true;
        valueAxis.stacked = true;
        categoryAxis.title = { display: true, text: "Edad (años)" };
        valueAxis.title = { display: true, text: "Estudiantes" };
        canvas.parentElement.style.height = "240px";
    }

    const animation = reduced ? false : ring
        ? { duration: 1100, easing: "easeOutQuart", animateRotate: true }
        : { duration: 550, easing: "easeOutQuart" };

    canvas.parentElement.hidden = false;
    return new Chart(canvas, {
        type: ring ? "doughnut" : (line ? "line" : "bar"),
        data: { labels, datasets },
        plugins: withdrawals ? [{
            id: "withdrawalCounts",
            afterDatasetsDraw(chart) {
                const ctx = chart.ctx;
                ctx.save();
                ctx.font = "600 13px Roboto, sans-serif";
                ctx.fillStyle = colors.muted;
                ctx.textBaseline = "middle";
                chart.getDatasetMeta(0).data.forEach((bar, i) => {
                    ctx.fillText(String(datasets[0].data[i]), bar.x + 6, bar.y);
                });
                ctx.restore();
            }
        }] : age ? [{
            id: "ageTotals",
            afterDatasetsDraw(chart) {
                const ctx = chart.ctx;
                ctx.save();
                ctx.font = "600 12px Roboto, sans-serif";
                ctx.textAlign = "center";
                ctx.fillStyle = colors.muted;
                chart.getDatasetMeta(1).data.forEach((bar, i) => {
                    ctx.fillText(rows[i][3], bar.x, bar.y - 5);
                });
                ctx.restore();
            }
        }] : [],
        options: {
            layout: withdrawals ? { padding: { right: 34 } } : age ? { padding: { top: 18 } } : {},
            responsive: true,
            maintainAspectRatio: false,
            cutout: ring ? "77%" : undefined,
            indexAxis: horizontal && !ring ? "y" : "x",
            interaction: { mode: line || age ? "index" : "nearest", intersect: false },
            animation,
            plugins: {
                legend: {
                    display: !ring && kind !== "media" && !withdrawals,
                    ...(age ? { onClick: () => {} } : {}),
                    position: "bottom",
                    labels: { usePointStyle: true, boxHeight: 7, boxWidth: 7, color: colors.muted, padding: 14 }
                },
                tooltip: {
                    backgroundColor: colors.surface || "#1b2438",
                    titleColor: colors.ink || colors.muted,
                    bodyColor: colors.ink || colors.muted,
                    borderColor: colors.line,
                    borderWidth: 1,
                    padding: 10,
                    callbacks: withdrawals ? { afterLabel: item => "Mujeres: " + rows[item.dataIndex][1] + " · Hombres: " + rows[item.dataIndex][2] } : {},
                    displayColors: !ring && !withdrawals
                }
            },
            scales: ring ? {} : (horizontal ? { x: valueAxis, y: categoryAxis } : { y: valueAxis, x: categoryAxis })
        }
    });
}
const revealed = new WeakSet();
const ringObserver = "IntersectionObserver" in window ? new IntersectionObserver(entries => {
    for (const entry of entries) {
        if (!entry.isIntersecting) continue;
        ringObserver.unobserve(entry.target);
        revealed.add(entry.target);
        createPlot(entry.target);
    }
}, {threshold:0.25}) : null;
function paintCharts(refreshTheme = false) {
    if (!window.Chart) return;
    const colors = palette();
    Chart.defaults.color = colors.muted;
    Chart.defaults.borderColor = colors.line;
    Chart.defaults.font.family = "Roboto, Arial, sans-serif";
    document.querySelectorAll("[data-chart]").forEach(canvas => {
        const existing = Chart.getChart(canvas);
        const hiddenByFilter = canvas.closest("[data-dimension][hidden], [data-estado][hidden]");
        if (hiddenByFilter) {
            existing?.destroy();
            canvas.parentElement.hidden = true;
            return;
        }
        if (existing && !refreshTheme) return;
        existing?.destroy();
        if (canvas.dataset.chart === "ingreso") {
            canvas.parentElement.hidden = false;
            if (ringObserver && !revealed.has(canvas) && !matchMedia("(prefers-reduced-motion: reduce)").matches) {
                ringObserver.observe(canvas);
                return;
            }
            ringObserver?.unobserve(canvas);
            revealed.add(canvas);
            createPlot(canvas, false);
        } else {
            createPlot(canvas);
        }
    });
}
document.addEventListener("DOMContentLoaded", () => {
    paintCharts();
    new MutationObserver(() => paintCharts(true)).observe(document.documentElement, {
        attributes: true, attributeFilter: ["data-theme"]
    });
});
document.addEventListener("change", event => {
    if (event.target.matches("#dimension, #estado")) paintCharts();
});
const navLinks = [...document.querySelectorAll(".rail nav a[href^='#']")];
function markSection() {
    const active = [...navLinks].reverse().find(a => document.querySelector(a.hash)?.getBoundingClientRect().top <= 90) || navLinks[0];
    navLinks.forEach(a => a === active ? a.setAttribute("aria-current","location") : a.removeAttribute("aria-current"));
}
window.addEventListener("scroll",markSection,{passive:true});
markSection();
