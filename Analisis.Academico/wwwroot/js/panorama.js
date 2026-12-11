const root = document.documentElement;
const theme = document.querySelector("#tema");
function applyTheme(value) {
    root.dataset.theme = value;
    theme.setAttribute("aria-label", value === "dark" ? "Activar tema claro" : "Activar tema oscuro");
    theme.setAttribute("aria-pressed", String(value === "dark"));
}
let initial = matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
try { initial = localStorage.getItem("atlas-theme") || initial; } catch {}
applyTheme(initial);
theme.addEventListener("click", () => {
    const next = root.dataset.theme === "dark" ? "light" : "dark";
    applyTheme(next);
    try { localStorage.setItem("atlas-theme", next); } catch {}
});
function bindSelector(id, attribute) {
    const select = document.getElementById(id);
    if (!select) return;
    select.closest("label").hidden = false;
    const update = () => document.querySelectorAll("[data-" + attribute + "]").forEach(panel => {
        panel.hidden = panel.dataset[attribute] !== select.value;
    });
    select.addEventListener("change", update);
    update();
}
bindSelector("dimension", "dimension");
bindSelector("estado", "estado");
document.dispatchEvent(new CustomEvent("panorama:updated"));
const metrics = document.querySelector(".metrics");
document.querySelector("#filtros")?.addEventListener("submit", () => {
    document.querySelector("#estado-carga").textContent = "Cargando panorama";
    if (metrics) {
        metrics.setAttribute("aria-hidden", "true");
        metrics.classList.add("loading");
    }
});
window.addEventListener("pageshow", () => {
    metrics?.removeAttribute("aria-hidden");
    metrics?.classList.remove("loading");
    const status = document.querySelector("#estado-carga");
    if (status) status.textContent = "";
});
