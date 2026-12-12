/** Mejora la consulta de CU-05 sin sustituir las tablas ni el filtrado GET del servidor. */
(function inicializarAnalitica() {
    const raiz = document.querySelector(".analitica");
    const estado = raiz.querySelector("#estado-analitica");
    const boton = raiz.querySelector("#abrir-analitica");
    const dialogo = raiz.querySelector("#ficha-analitica");
    const detalle = raiz.querySelector("#equivalencias");
    const revision = raiz.querySelector("#revisar-analitica");
    const ficha = document.createElement("div");
    ficha.className = "flotante";
    ficha.hidden = true;
    ficha.setAttribute("aria-hidden", "true");
    raiz.append(ficha);

    /** Oculta la ficha contextual cuando cambia el foco, se desplaza la página o se pulsa Escape. */
    function cerrarFicha() { ficha.hidden = true; }
    /** Muestra los mismos datos que lee el lector de pantalla y mantiene la ficha en la ventana. */
    function abrirFicha(evento) {
        const fila = evento.currentTarget;
        const contenido = fila.querySelector(".detalle-barra");
        ficha.replaceChildren(...Array.from(contenido.children, elemento => elemento.cloneNode(true)));
        ficha.hidden = false;
        const rect = fila.getBoundingClientRect();
        const centro = evento.clientX || rect.left + rect.width / 2;
        ficha.style.left = Math.max(8, Math.min(innerWidth - ficha.offsetWidth - 8, centro - ficha.offsetWidth / 2)) + "px";
        ficha.style.top = Math.max(8, rect.bottom + ficha.offsetHeight + 12 < innerHeight ?
            rect.bottom + 6 : rect.top - ficha.offsetHeight - 6) + "px";
    }
    for (const fila of raiz.querySelectorAll(".fila-barra")) {
        for (const tipo of ["focus","mouseenter","click"]) fila.addEventListener(tipo, abrirFicha);
        for (const tipo of ["blur","mouseleave"]) fila.addEventListener(tipo, cerrarFicha);
    }
    /** Cierra la información flotante sin interferir en el diálogo nativo. */
    function tecla(evento) { if (evento.key === "Escape") cerrarFicha(); }
    document.addEventListener("keydown", tecla);
    window.addEventListener("scroll", cerrarFicha, true);
    window.addEventListener("resize", cerrarFicha);

    /** @param {boolean} activa Indica una navegación real, nunca una descarga XLSX. */
    function actualizarCarga(activa) {
        cerrarFicha();
        raiz.classList.toggle("loading", activa);
        raiz.setAttribute("aria-busy", String(activa));
        estado.textContent = activa ? "Cargando analítica de bachilleratos" : "";
    }
    /** Inicia los esqueletos al filtrar o confirmar una decisión. */
    function enviar() { actualizarCarga(true); }
    /** Restablece la lectura al volver desde el historial del navegador. */
    function restaurar() { actualizarCarga(false); }
    /** Espera de paginación en la misma pestaña. */
    function paginar(evento) {
        if (evento.target.closest("a") && !evento.ctrlKey && !evento.metaKey && !evento.altKey && !evento.shiftKey)
            actualizarCarga(true);
    }
    raiz.addEventListener("submit", enviar);
    detalle?.querySelector("nav")?.addEventListener("click", paginar);
    window.addEventListener("pageshow", restaurar);

    /** Traslada el foco a la ficha de cálculo y permite cerrarla con Escape. */
    function abrirCalculo() { dialogo.showModal(); }
    /** Cierra el diálogo sin cambiar filtros. */
    function cerrarCalculo() { dialogo.close(); }
    /** Devuelve el foco al activador por cualquier vía de cierre. */
    function devolverFoco() { boton.focus(); }
    if (dialogo?.showModal) {
        dialogo.append(raiz.querySelector("#contenido-ficha"));
        raiz.querySelector("#detalle-analitica").hidden = true;
        boton.hidden = false;
        boton.addEventListener("click", abrirCalculo);
        dialogo.querySelector("button").addEventListener("click", cerrarCalculo);
        dialogo.addEventListener("close", devolverFoco);
    }
    /** Expande las variantes al seguir el enlace de pendientes. */
    function revisarPendientes() { detalle.open = true; }
    raiz.querySelector("#ver-pendientes")?.addEventListener("click", revisarPendientes);
    /** Precarga solo la variante seleccionada en la página servida. */
    function seleccionarVariante() {
        const opcion = revision.elements.origen.selectedOptions[0];
        revision.elements.nombre.value = opcion.dataset.nombre;
        revision.elements.alias.value = opcion.dataset.alias;
    }
    if (revision) {
        revision.elements.origen.addEventListener("change", seleccionarVariante);
        seleccionarVariante();
    }

    const panel = raiz.querySelector("#cuadrantes");
    const datos = raiz.querySelector("#puntos-analitica");
    if (!datos || !window.Chart) return;
    const { puntos, mediana, general } = JSON.parse(datos.textContent);
    let grafica;
    /** Recupera el color del tema de SAMMVS en cada redibujado. */
    function color(nombre) { return getComputedStyle(raiz).getPropertyValue("--" + nombre).trim(); }
    /** Dibuja ejes de referencia y los nombres de los cuatro cuadrantes en el área de trazado. */
    function referencias({ ctx, scales, chartArea: a }) {
        const x = scales.x.getPixelForValue(mediana);
        const y = scales.y.getPixelForValue(general);
        ctx.save();
        ctx.strokeStyle = color("muted");
        ctx.setLineDash([5,4]);
        ctx.beginPath();
        ctx.moveTo(x,a.top); ctx.lineTo(x,a.bottom); ctx.moveTo(a.left,y); ctx.lineTo(a.right,y); ctx.stroke();
        ctx.fillStyle = color("muted");
        ctx.font = "bold 12px Roboto, sans-serif";
        for (const arriba of [true,false]) {
            const texto = arriba ? "buen promedio" : "promedio bajo";
            const alto = arriba ? a.top + 15 : a.bottom - 9;
            ctx.textAlign = "left"; ctx.fillText("Poco volumen, " + texto,a.left+6,alto);
            ctx.textAlign = "right"; ctx.fillText("Mucho volumen, " + texto,a.right-6,alto);
        }
        ctx.restore();
    }
    /** Distribuye hasta ocho etiquetas sin superponerlas; el nombre completo se conserva en tabla y ficha. */
    function etiquetas(chart) {
        const {ctx,chartArea:a} = chart;
        const ocupados = [];
        ctx.save();
        ctx.font = "bold 11px Roboto, sans-serif";
        puntos.forEach((p,i) => {
            if (!p.etiqueta) return;
            const punto = chart.getDatasetMeta(0).data[i];
            const texto = p.corto.length > 29 ? p.corto.slice(0,27) + "…" : p.corto;
            const ancho = ctx.measureText(texto).width + 8;
            const x = punto.x + ancho + 10 > a.right ? punto.x - ancho - 8 : punto.x + 8;
            for (const salto of [0,-19,19,-38,38,-57,57,-76,76]) {
                const y = punto.y + salto;
                if (y < a.top+25 || y > a.bottom-24 || ocupados.some(o => Math.abs(o.y-y)<18 && x<o.fin && x+ancho>o.x)) continue;
                ocupados.push({x, y, fin:x+ancho});
                ctx.fillStyle = color("surface"); ctx.fillRect(x,y-8,ancho,16);
                ctx.fillStyle = color("ink"); ctx.fillText(texto,x+4,y+4);
                break;
            }
        });
        ctx.restore();
    }
    /** Describe los puntos coincidentes con la referencia, su volumen y los faltantes. */
    function describir({raw:p}) {
        const filas = [p.nombre, p.x + " alumnos · Promedio " + p.y.toFixed(1), p.faltantes + " sin promedio válido"];
        if (p.x === mediana || p.y === general) filas.push("En la referencia");
        return filas;
    }
    /** Crea la dispersión al abrir el panel y libera la instancia previa al cambiar de tema. */
    function dibujarCuadrantes() {
        if (!panel.open) return;
        const marco = panel.querySelector(".grafica-cuadrantes");
        marco.hidden = false;
        grafica?.destroy();
        const max = Math.max(...puntos.map(p => p.x));
        const notas = [general,...puntos.map(p => p.y)];
        const comun = { ticks:{color:color("muted")},grid:{color:color("line")} };
        grafica = new Chart(marco.querySelector("canvas"), {
            type:"scatter",data:{datasets:[{ data:puntos, pointRadius:puntos.map(p=>p.etiqueta?6:4),pointHitRadius:6,
                backgroundColor:puntos.map(p=>color(p.y>general?"alto":p.y<general?"bajo":"muted")) }]},
            options:{ animation:false, responsive:true, maintainAspectRatio:false,
                scales:{
                    x:{...comun,min:0,suggestedMax:max*1.12,title:{display:true,text:"Alumnos aportados",color:color("ink")}},
                    y:{...comun,suggestedMin:Math.min(...notas)-.25,suggestedMax:Math.max(...notas)+.25,
                        title:{display:true,text:"Promedio de ingreso",color:color("ink")}}
                },
                plugins:{legend:{display:false},tooltip:{callbacks:{label:describir}}}
            },
            plugins:[{id:"cuadrantes",beforeDatasetsDraw:referencias,afterDatasetsDraw:etiquetas}]
        });
    }
    panel.addEventListener("toggle",dibujarCuadrantes);
    new MutationObserver(dibujarCuadrantes).observe(document.documentElement,{attributes:true,attributeFilter:["data-theme"]});
    dibujarCuadrantes();
})();
