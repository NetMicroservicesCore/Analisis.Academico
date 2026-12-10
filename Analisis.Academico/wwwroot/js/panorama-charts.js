// Read the same aggregates displayed by Razor in cards and accessible tables.
const palette = () => {
    const css = getComputedStyle(document.documentElement);
    return Object.fromEntries(["chart-a", "chart-b", "line", "muted"].map(key => [key, css.getPropertyValue("--" + key).trim()]));
};
function createPlot(canvas, animate = true) {
    const kind = canvas.dataset.chart;
    const rows = [...canvas.closest("article").querySelectorAll("tbody tr")].map(row =>
        [...row.cells].map(cell => cell.textContent.trim()));
    const colors = palette();
    const ring = kind === "ingreso";
    const series = (label, data, color) => ({label, data, backgroundColor: color, borderRadius: 5, maxBarThickness: 24});
    let labels = rows.map(row => row[0]);
    let datasets;
    if (ring) {
        labels = ["Mujeres", "Hombres"];
        const values = [...canvas.closest("article").querySelectorAll(".keys b")].map(el => Number(el.textContent));
        datasets = [{data: values, backgroundColor: [colors["chart-a"], colors["chart-b"]], borderWidth: 0, spacing: 3}];
    } else if (kind === "media") {
        datasets = [series("Media / 10", rows.map(row => Number(row[2])), colors["chart-a"])];
    } else {
        datasets = [series("Mujeres", rows.map(row => Number(row[1])), colors["chart-a"]),
            series("Hombres", rows.map(row => Number(row[2])), colors["chart-b"])];
    }
    const horizontal = kind !== "trayectoria";
    const valueAxis = {beginAtZero:true, ticks:{precision:kind === "media" ? 1 : 0}};
    if (kind === "media") valueAxis.max = 10;
    canvas.parentElement.hidden = false;
    return new Chart(canvas, {
        type: ring ? "doughnut" : "bar", data:{labels, datasets},
        options:{
            responsive:true, maintainAspectRatio:false, cutout:ring ? "77%" : undefined,
            indexAxis:horizontal && !ring ? "y" : "x",
            animation:!animate || matchMedia("(prefers-reduced-motion: reduce)").matches ? false : {duration:ring ? 1100 : 550, easing:"easeOutQuart", animateRotate:true},
            plugins:{legend:{display:!ring && kind !== "media", position:"bottom", labels:{usePointStyle:true, boxHeight:7, boxWidth:7}}},
            scales:ring ? {} : (horizontal ? {x:valueAxis} : {y:valueAxis})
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
function paintCharts() {
    if (!window.Chart) return;
    const colors = palette();
    Chart.defaults.color = colors.muted;
    Chart.defaults.borderColor = colors.line;
    Chart.defaults.font.family = "Roboto, Arial, sans-serif";
    document.querySelectorAll("[data-chart]").forEach(canvas => {
        Chart.getChart(canvas)?.destroy();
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
new MutationObserver(paintCharts).observe(document.documentElement, {attributes:true, attributeFilter:["data-theme"]});
paintCharts();
const navLinks = [...document.querySelectorAll(".rail nav a")];
function markSection() {
    const active = [...navLinks].reverse().find(a => document.querySelector(a.hash)?.getBoundingClientRect().top <= 90) || navLinks[0];
    navLinks.forEach(a => a === active ? a.setAttribute("aria-current","location") : a.removeAttribute("aria-current"));
}
window.addEventListener("scroll",markSection,{passive:true});
markSection();
