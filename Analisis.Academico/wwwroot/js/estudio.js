/** Inicializa CU-04 sobre las tablas ya calculadas. Mantiene el informe legible sin Chart.js. */
(function inicializarEstudio() {
    const raiz = document.querySelector(".estudio");
    const graficas = [];
    const ficha = raiz.querySelector("#ficha-estudio");
    const boton = raiz.querySelector(".accion-ficha");
    const evento = raiz.querySelector("#evento-estudio");

    /** @param {boolean} activa Indica espera de una nueva respuesta GET. */
    function actualizarCarga(activa) {
        raiz.classList.toggle("loading", activa);
        raiz.setAttribute("aria-busy", String(activa));
        raiz.querySelector("#estado-estudio").textContent = activa ? "Cargando estudio académico y familiar" : "";
    }
    /** Muestra los esqueletos al enviar el formulario de periodo. */
    function enviarPeriodo() { actualizarCarga(true); }
    /** Limpia la espera incluso al volver desde la caché del navegador. */
    function restaurar() { actualizarCarga(false); }
    raiz.querySelector("#periodo-estudio")?.addEventListener("submit", enviarPeriodo);
    window.addEventListener("pageshow", restaurar);

    /** Abre el diálogo nativo con navegación de teclado contenida. */
    function abrirFicha() { ficha.showModal(); }
    /** Cierra el detalle sin recargar el informe. */
    function cerrarFicha() { ficha.close(); }
    /** Restaura el foco tanto al cerrar con Escape como mediante el botón. */
    function devolverFoco() { boton.focus(); }
    if (ficha && ficha.showModal) {
        ficha.append(raiz.querySelector("#detalle-estudio"));
        boton.hidden = false;
        boton.addEventListener("click", abrirFicha);
        ficha.querySelector(".cerrar-ficha").addEventListener("click", cerrarFicha);
        ficha.addEventListener("close", devolverFoco);
    }
    if (!evento) return;

    /** Lee un color del tema activo por nombre de variable CSS. */
    function color(nombre) { return getComputedStyle(document.documentElement).getPropertyValue("--" + nombre).trim(); }
    /** Recupera los agregados serializados por Razor en la misma región de la tabla. */
    function datos(marco) { return JSON.parse(marco.nextElementSibling.textContent); }
    /** Abrevia el eje sin recortar la etiqueta disponible en tabla y tooltip. */
    function etiqueta(texto) { return texto.length > 32 ? texto.slice(0, 30) + "…" : texto; }
    /** Dibuja una línea del intervalo en píxeles de canvas. */
    function linea(ctx, x, y, finX, finY) {
        ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(finX, finY); ctx.stroke();
    }
    /** Dibuja los límites del IC95 en el eje horizontal. Los nulos representan grupos sin datos. */
    function dibujarIntervalos(chart) {
        const { ctx, scales } = chart;
        ctx.save();
        ctx.strokeStyle = color("ink");
        ctx.lineWidth = 1.6;
        chart.data.datasets.forEach((serie, j) => {
            if (!chart.isDatasetVisible(j)) return;
            chart.getDatasetMeta(j).data.forEach((punto, i) => {
                const par = serie.intervalos[i];
                if (!par) return;
                const [a,b] = par.map(x => scales.x.getPixelForValue(x));
                linea(ctx,a,punto.y,b,punto.y);
                for (const x of [a,b]) linea(ctx,x,punto.y-4,x,punto.y+4);
            });
        });
        ctx.restore();
    }
    /** Crea una gráfica horizontal con eje común para tasas o logarítmico para razones de momios. */
    function representar(marco, etiquetas, series, bosque) {
        marco.hidden = false;
        const limites = bosque ? series[0].intervalos.flat() : [];
        const eje = bosque
            ? { type:"logarithmic", min:Math.min(1,...limites)*.85, max:Math.max(1,...limites)*1.15 }
            : { min:0, max:100 };
        graficas.push(new Chart(marco.querySelector("canvas"), {
            type:bosque ? "scatter" : "bar",
            data:{ labels:etiquetas.map(etiqueta), datasets:series },
            options:{
                indexAxis:bosque ? "x" : "y", responsive:true, maintainAspectRatio:false, animation:false,
                scales:{
                    x:{ ...eje, grid:{color:color("line")}, ticks:{color:color("muted")},
                        title:{display:true, text:bosque ? "OR · Escala logarítmica · Referencia en 1" : "Promedios bajos (%)",color:color("ink")} },
                    y:{ type:"category", offset:true, reverse:bosque, ticks:{autoSkip:false,color:color("ink")},grid:{display:false} }
                },
                plugins:{
                    legend:{display:!bosque,labels:{color:color("ink"),usePointStyle:true}},
                    tooltip:{callbacks:{
                        /** Devuelve la etiqueta completa de la fila señalada. */
                        title(items) { return etiquetas[items[0].dataIndex]; },
                        /** Presenta conteos o estimaciones sin recalcular inferencia en cliente. */
                        label(item) { return item.dataset.detalle[item.dataIndex]; }
                    }}
                }
            },
            plugins:[{id:"incertidumbre", afterDatasetsDraw:dibujarIntervalos,
                /** Marca la referencia de ausencia de asociación antes de dibujar el bosque. */
                beforeDatasetsDraw(chart) {
                    if (!bosque) return;
                    const x = chart.scales.x.getPixelForValue(1);
                    chart.ctx.save(); chart.ctx.setLineDash([5,4]); chart.ctx.strokeStyle=color("muted");
                    linea(chart.ctx,x,chart.chartArea.top,x,chart.chartArea.bottom);
                    chart.ctx.restore();
                }
            }]
        }));
    }

    /** Traza las dos estructuras sobre la misma escala 0–100 con sus intervalos de Wilson. */
    function dibujarBarras(marco) {
        const filas = datos(marco);
        const series = ["ambos","uno"].map((clave, j) => {
            const grupo = filas.map(f => f[clave]);
            const label = j ? "Un solo progenitor" : "Ambos";
            return { label, pointStyle:j ? "rect" : "circle", borderRadius:j ? 0 : 8, maxBarThickness:24,
                backgroundColor:color(j ? "chart-b" : "chart-a"),
                data:grupo.map(t => t.n ? 100*t.valor : null),
                intervalos:grupo.map(t => t.n ? [100*t.inferior,100*t.superior] : null),
                detalle:grupo.map(t => label + " · " + t.k + "/" + t.n + " · " + (100*t.valor).toFixed(1) + " %") };
        });
        representar(marco,filas.map(f => f.grupo),series,false);
    }
    /** Dibuja solo contrastes estimables del evento seleccionado y conserva su tabla accesible. */
    function dibujarBosque(marco) {
        const filas = datos(marco);
        representar(marco,filas.map(f => f.nombre),[{
            data:filas.map((f,i) => ({x:f.or,y:i})), pointRadius:6, backgroundColor:color("chart-a"),
            intervalos:filas.map(f => [f.inferior,f.superior]),
            detalle:filas.map(f => "OR " + f.or.toFixed(2) + " [" + f.inferior.toFixed(2) + "–" + f.superior.toFixed(2) + "]")
        }],true);
    }
    /** Libera las instancias previas para evitar duplicar listeners o reutilizar un canvas ocupado. */
    function destruirGraficas() { graficas.splice(0).forEach(g => g.destroy()); }
    /** Sincroniza los colores de ejes, series e intervalos con el tema de SAMMVS. */
    function actualizarTema() {
        if (!window.Chart) return;
        destruirGraficas();
        raiz.querySelectorAll(".barras").forEach(dibujarBarras);
        const bosque = raiz.querySelector("[data-evento]:not([hidden]) .bosque");
        if (bosque) dibujarBosque(bosque);
    }
    /** Cambia simultáneamente el bosque, su tabla y el diagnóstico de interacción. */
    function cambiarEvento() {
        raiz.querySelectorAll("[data-evento]").forEach(panel => panel.hidden = panel.dataset.evento !== evento.value);
        actualizarTema();
    }
    raiz.querySelector("#selector-evento").hidden = false;
    evento.addEventListener("change", cambiarEvento);
    cambiarEvento();
    new MutationObserver(actualizarTema).observe(document.documentElement,{attributes:true,attributeFilter:["data-theme"]});
})();
