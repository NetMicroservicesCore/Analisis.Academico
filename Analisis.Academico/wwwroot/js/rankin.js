(() => {
    const root = document.querySelector(".ranking");
    const ficha = root.querySelector("#ficha");
    if (ficha) {
        const abrir = root.querySelector("#abrir-ficha");
        abrir.addEventListener("click", () => ficha.showModal());
        root.querySelector("#cerrar-ficha").addEventListener("click", () => ficha.close());
        ficha.addEventListener("close", () => abrir.focus());
    }
    const form = root.querySelector("form[method=get]");
    if (form) {
        const { periodo, carrera, plantel } = form.elements;
        periodo.onchange = () => { carrera.value = ""; plantel.value = ""; };
        carrera.onchange = () => { plantel.value = ""; };
    }
    const origen = root.querySelector("select[name=origen]");
    if (origen) {
        const completar = () => origen.form.elements.nombre.value = origen.selectedOptions[0].dataset.nombre;
        origen.addEventListener("change", completar);
        completar();
    }
    function carga(activa) {
        root.classList.toggle("loading", activa);
        root.setAttribute("aria-busy", String(activa));
        root.querySelector("#manager-status").textContent = activa ? "Cargando ranking" : "";
    }
    root.addEventListener("submit", () => carga(true));
    root.addEventListener("click", e => {
        if (e.target.closest("a[href]:not([href^='#'])") && !e.ctrlKey && !e.metaKey && !e.shiftKey && !e.altKey)
            carga(true);
    });
    window.addEventListener("pageshow", () => carga(false));
    const data = document.getElementById("ranking-datos");
    if (!data || !window.Chart) return;
    const filas = JSON.parse(data.textContent);
    const elegibles = filas.filter(f => f.posicion != null);
    const mejores = elegibles.slice(0, 15);
    const graficas = [];
    const color = key => getComputedStyle(document.documentElement).getPropertyValue("--" + key).trim();
    const numero = x => x.toLocaleString("es-MX", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const nombre = f => f.escuela + " · " + f.ubicacion;
    function detalle(f) {
        const lineas = [nombre(f), f.n + " alumnos · Bruto " + numero(f.bruto)];
        if (f.posicion != null) lineas.push("Ajustado " + numero(f.ajustado) + " · " + f.intervalo,
            "Puesto " + f.posicionBruta + " → " + f.posicion + " · " + f.cambioTexto);
        else if (f.n < 10) lineas.push("Muestra insuficiente");
        return lineas;
    }
    function eje(text, limites = {}) {
        return { title: { display: true, text, color: color("muted") }, ticks: { color: color("muted") },
            grid: { color: color("line") }, ...limites };
    }
    function opciones(x, y, leyenda = true) {
        return {
            responsive: true, maintainAspectRatio: false, animation: false,
            scales: { x, y },
            plugins: {
                legend: { display: leyenda, labels: { color: color("ink"), usePointStyle: true } },
                tooltip: { callbacks: { title: () => "", label: ctx => detalle(ctx.raw.fila ?? mejores[ctx.dataIndex]) } }
            }
        };
    }
    function linea(ctx, x1, y1, x2, y2) {
        ctx.beginPath(); ctx.moveTo(x1, y1); ctx.lineTo(x2, y2); ctx.stroke();
    }
    function barras() {
        const canvas = document.getElementById("mejores");
        canvas.parentElement.style.height = (mejores.length * 40 + 65) + "px";
        const x = eje("Promedio ajustado", { min: Math.min(0, ...mejores.map(f => f.ajustado - f.margen)),
            suggestedMax: Math.max(10, ...mejores.map(f => f.ajustado + f.margen)) });
        const y = eje("");
        y.ticks.autoSkip = false;
        graficas.push(new Chart(canvas, {
            type: "bar",
            data: { labels: mejores.map(f => f.escuela.length > 33 ? f.escuela.slice(0, 31) + "…" : f.escuela),
                datasets: [{ data: mejores.map(f => f.ajustado), maxBarThickness: 24, borderRadius: 4,
                    backgroundColor: mejores.map(f => color(f.seleccionado ? "chart-b" : "chart-a")) }] },
            options: { ...opciones(x, y, false), indexAxis: "y" },
            plugins: [{ id: "intervalos", afterDatasetsDraw(chart) {
                const { ctx, scales } = chart;
                ctx.save(); ctx.strokeStyle = color("ink"); ctx.lineWidth = 2;
                mejores.forEach((f, i) => {
                    const izq = scales.x.getPixelForValue(f.ajustado - f.margen);
                    const der = scales.x.getPixelForValue(f.ajustado + f.margen);
                    const centro = scales.y.getPixelForValue(i);
                    linea(ctx, izq, centro, der, centro);
                    for (const x of [izq, der]) linea(ctx, x, centro - 5, x, centro + 5);
                });
                ctx.restore();
            } }]
        }));
    }
    function dispersion(embudo) {
        const grupos = embudo
            ? [["10 o más", "circle", "chart-a", f => f.n >= 10], ["Muestra insuficiente", "crossRot", "muted", f => f.n < 10]]
            : [["Sube", "triangle", "chart-b", f => f.cambio > 0], ["Baja", "rectRot", "chart-a", f => f.cambio < 0],
               ["Sin cambio", "circle", "muted", f => !f.cambio]];
        const puntos = embudo ? filas : elegibles;
        const datasets = grupos.map(([label, pointStyle, tono, filtrar]) => ({
            label, pointStyle, backgroundColor: color(tono), borderColor: color(tono), pointHitRadius: 5,
            data: puntos.filter(filtrar).map(f => ({ x: embudo ? f.n : f.bruto, y: embudo ? f.bruto : f.ajustado,
                fila: f, r: f.seleccionado ? 9 : 4 })),
            pointRadius: ctx => ctx.raw?.r ?? 4
        }));
        const valores = puntos.flatMap(f => embudo ? [f.bruto] : [f.bruto, f.ajustado]);
        const limites = { min: Math.floor(Math.min(...valores) - .1), max: Math.ceil(Math.max(...valores) + .1) };
        const x = embudo ? eje("Alumnos", { min: 0, suggestedMax: 12 }) : eje("Promedio bruto", limites);
        const y = eje(embudo ? "Promedio bruto" : "Promedio ajustado", limites);
        const media = filas.reduce((s, f) => s + f.n * f.bruto, 0) / filas.reduce((s, f) => s + f.n, 0);
        graficas.push(new Chart(document.getElementById(embudo ? "embudo" : "comparacion"), {
            type: "scatter", data: { datasets }, options: opciones(x, y),
            plugins: [{ id: "referencias", beforeDatasetsDraw({ ctx, scales, chartArea }) {
                const { left, top, right, bottom } = chartArea;
                ctx.save(); ctx.strokeStyle = color("muted"); ctx.setLineDash([5, 4]);
                if (embudo) {
                    const umbral = scales.x.getPixelForValue(10), centro = scales.y.getPixelForValue(media);
                    linea(ctx, umbral, top, umbral, bottom);
                    linea(ctx, left, centro, right, centro);
                } else linea(ctx, left, bottom, right, top);
                ctx.restore();
            } }]
        }));
    }
    function dibujar() {
        graficas.splice(0).forEach(g => g.destroy());
        if (mejores.length) { barras(); dispersion(false); }
        dispersion(true);
    }
    dibujar();
    new MutationObserver(dibujar).observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });
})();
