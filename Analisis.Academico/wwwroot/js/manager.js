(() => {
    const manager = document.querySelector(".manager");
    /** Activa o retira los esqueletos de Manager y anuncia el destino al lector de pantalla. */
    function setLoading(loading, mensaje = "Cargando promedios") {
        if (!loading) {
            manager.querySelector("#espera-estudio").hidden = true;
            manager.querySelector("#espera-analitica").hidden = true;
            manager.querySelector("#contenido-manager").hidden = false;
        }
        manager.classList.toggle("loading", loading);
        manager.setAttribute("aria-busy", String(loading));
        const status = manager.querySelector("#manager-status");
        if (status) status.textContent = loading ? mensaje : "";
    }
    /** Anuncia el estudio únicamente al navegar en esta pestaña. */
    function abrirEstudio(evento) {
        if (!evento.ctrlKey && !evento.metaKey && !evento.shiftKey && !evento.altKey) {
            manager.querySelector("#espera-estudio").hidden = false;
            manager.querySelector("#contenido-manager").hidden = true;
            setLoading(true, "Cargando estudio académico y familiar");
        }
    }
    manager.querySelector("#enlace-estudio")?.addEventListener("click", abrirEstudio);
    /** Reserva los tres bloques al abrir CU-05 en la misma pestaña, incluso con Manager vacío. */
    function abrirAnalitica(evento) {
        if (evento.ctrlKey || evento.metaKey || evento.shiftKey || evento.altKey) return;
        manager.querySelector("#espera-analitica").hidden = false;
        manager.querySelector("#contenido-manager").hidden = true;
        setLoading(true, "Cargando analítica de bachilleratos");
    }
    manager.querySelector("#enlace-analitica")?.addEventListener("click", abrirAnalitica);
    manager.querySelector("form")?.addEventListener("submit", () => setLoading(true));
    manager.querySelector(".manager-pages")?.addEventListener("click", e => {
        if (e.target.closest("a") && !e.ctrlKey && !e.metaKey && !e.shiftKey) setLoading(true);
    });
    window.addEventListener("pageshow", () => setLoading(false));
    const canvas = document.querySelector("#manager-chart");
    if (!canvas) return;
    const filas = [...manager.querySelectorAll("tbody tr")];
    const etiquetas = filas.map(f => f.cells[0].textContent);
    canvas.parentElement.style.minWidth = Math.min(1500, filas.length * 74) + "px";
    const grafica = new Chart(canvas, {
        type: "bar",
        data: { labels: etiquetas, datasets: [{ label: "Promedio de egreso", data: filas.map(f => Number(f.dataset.media)), borderRadius: 4, maxBarThickness: 38 }] },
        options: {
            indexAxis: "x", responsive: true, maintainAspectRatio: false,
            animation: matchMedia("(prefers-reduced-motion: reduce)").matches ? false : { duration: 350 },
            scales: { y: { min: 0, max: 10 }, x: { ticks: { autoSkip: false, maxRotation: 35, callback: (_, i) => etiquetas[i].length > 16 ? etiquetas[i].slice(0, 15) + "…" : etiquetas[i] } } },
            plugins: { legend: { display: false }, tooltip: { callbacks: { label: ctx => {
                const c = filas[ctx.dataIndex].cells;
                return [c[1].textContent, c[2].textContent + " estudiantes", "Promedio: " + c[3].textContent];
            } } } }
        }
    });
    function actualizarTema() {
        const css = getComputedStyle(document.documentElement);
        grafica.data.datasets[0].backgroundColor = css.getPropertyValue("--chart-a").trim();
        for (const eje of ["x","y"]) {
            grafica.options.scales[eje].ticks.color = css.getPropertyValue("--muted").trim();
            grafica.options.scales[eje].grid.color = css.getPropertyValue("--line").trim();
        }
        grafica.update("none");
    }
    actualizarTema();
    new MutationObserver(actualizarTema).observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });
})();
