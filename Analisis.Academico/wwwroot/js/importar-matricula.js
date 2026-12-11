const avance = document.querySelector("#avance");
const mensaje = document.querySelector("#mensaje");
const barra = avance.querySelector("progress");
const cancelar = document.querySelector("#abortar");
for (const form of document.querySelectorAll("form[data-etapa]")) {
    form.addEventListener("submit", event => {
        avance.hidden = false;
        mensaje.textContent = form.dataset.etapa + " en curso…";
        const button = form.querySelector("button");
        button.disabled = true;
        if (form.dataset.etapa !== "Recepción") return;
        event.preventDefault();
        const request = new XMLHttpRequest();
        request.open("POST", form.action);
        cancelar.hidden = false;
        cancelar.onclick = () => request.abort();
        request.upload.onprogress = e => {
            if (!e.lengthComputable) return;
            barra.max = e.total;
            barra.value = e.loaded;
            mensaje.textContent = e.loaded === e.total ? "Esperando confirmación del servidor…" :
                "Recibiendo " + Math.ceil(e.loaded / 1024) + " de " + Math.ceil(e.total / 1024) + " KiB";
        };
        request.onload = () => {
            if (request.status === 200) {
                const page = new DOMParser().parseFromString(request.responseText, "text/html");
                const lote = page.querySelector('form[data-etapa="Validación"] input[name=id]');
                if (lote) {
                    const siguiente = new URL(request.responseURL);
                    siguiente.searchParams.set("recibido", lote.value);
                    location.replace(siguiente);
                } else location.reload();
            }
            else mensaje.textContent = "Recepción rechazada. Revise el archivo, el tamaño y el periodo.";
        };
        request.onerror = () => mensaje.textContent = "Transferencia interrumpida. Consulte el lote antes de reintentar.";
        request.onabort = () => mensaje.textContent = "Transferencia cancelada. Actualice para consultar el estado.";
        request.onloadend = () => { button.disabled = false; cancelar.hidden = true; };
        request.send(new FormData(form));
    });
}

const urlActual = new URL(location.href);
const validar = document.querySelector('form[data-etapa="Validación"]');
if (validar && urlActual.searchParams.get("recibido") === validar.elements.id.value) {
    urlActual.searchParams.delete("recibido");
    history.replaceState(null, "", urlActual);
    validar.requestSubmit();
}