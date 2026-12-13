/** Activa la mejora progresiva del acceso y de la identificación en la cabecera. */
(function prepararCuenta() {
    const perfil = document.querySelector(".cabecera-cuenta .avatar img");
    /** Conserva las iniciales cuando la cuenta carece de fotografía. */
    function mostrarPerfil() { perfil.hidden = !perfil.naturalWidth; }
    if (perfil) {
        perfil.addEventListener("load", mostrarPerfil);
        mostrarPerfil();
    }
    const tarjeta = document.querySelector(".tarjeta-cuenta");
    if (!tarjeta) return;
    const formulario = tarjeta.querySelector("form");
    const estado = document.querySelector(".estado-cuenta");
    /** Marca solo las esperas reales del envío y restaura la página al navegar hacia atrás. */
    function carga(activa) {
        document.body.classList.toggle("enviando", activa);
        tarjeta.setAttribute("aria-busy", String(activa));
        estado.textContent = activa ? "Procesando solicitud" : "";
    }
    /** Restablece el formulario tras la navegación y enfoca el primer campo inválido. */
    function restaurar() {
        carga(false);
        tarjeta.querySelector(".input-validation-error, .campo [aria-invalid=true]")?.focus();
        if (!tarjeta.querySelector(".input-validation-error")) tarjeta.querySelector(".validation-summary-errors")?.focus();
    }
    window.addEventListener("pageshow", restaurar);
    for (const boton of tarjeta.querySelectorAll("[data-mostrar]")) {
        boton.hidden = false;
        /** Alterna únicamente el campo asociado al control accesible. */
        boton.addEventListener("click", function alternar() {
            const entrada = document.getElementById(boton.dataset.mostrar);
            const visible = entrada.type === "password";
            entrada.type = visible ? "text" : "password";
            boton.textContent = visible ? "Ocultar" : "Mostrar";
            boton.setAttribute("aria-pressed", String(visible));
        });
    }
    const foto = document.querySelector("#Foto");
    const imagen = document.querySelector("#preview");
    const quitar = document.querySelector("#quitar");
    let url;
    /** Libera la URL binaria al cambiar la selección y anticipa errores de formato y tamaño. */
    function previsualizar() {
        if (url) URL.revokeObjectURL(url);
        const archivo = foto.files[0];
        const error = archivo && (!["image/png","image/jpeg"].includes(archivo.type) || !archivo.size || archivo.size > 2097152);
        foto.setCustomValidity(error ? "Selecciona una imagen JPEG o PNG de hasta 2 MiB." : "");
        imagen.hidden = !archivo || !!error;
        quitar.hidden = !archivo;
        if (!imagen.hidden) {
            url = URL.createObjectURL(archivo);
            imagen.src = url;
        }
        if (error) foto.reportValidity();
    }
    if (foto) {
        foto.addEventListener("change", previsualizar);
        /** Descarta la imagen sin enviar datos al servidor. */
        quitar.addEventListener("click", function borrarFoto() { foto.value = ""; previsualizar(); foto.focus(); });
    }
    /** Actualiza las iniciales y los límites sin transformar el secreto. */
    function validar() {
        const e = formulario.elements;
        if (e.Nombres) {
            document.querySelector("#iniciales").textContent =
                (e.Nombres.value.trim().slice(0,1) + e.PrimerApellido.value.trim().slice(0,1)).toUpperCase() || "+";
            e.Confirmacion.setCustomValidity(e.Confirmacion.value !== e.Clave.value ? "Las contraseñas no coinciden." : "");
        }
        if (e.Usuario) e.Usuario.setCustomValidity(e.Usuario.value && !/^[A-Za-z0-9][A-Za-z0-9._-]{3,31}$/.test(e.Usuario.value.trim()) ? "Revisa el formato del usuario." : "");
        if (e.Clave) {
            const n = Array.from(e.Clave.value).length;
            e.Clave.setCustomValidity(n > 128 || (e.Nombres && n > 0 && n < 15) ? "Revisa la longitud de la contraseña." : "");
        }
    }
    if (!formulario) return;
    for (const campo of formulario.querySelectorAll("input")) {
        if (campo.classList.contains("input-validation-error")) campo.setAttribute("aria-invalid","true");
        /** Señala el control que requiere atención usando la validación nativa. */
        campo.addEventListener("invalid", function indicar() { campo.setAttribute("aria-invalid","true"); });
        /** Retira el aviso al corregir el campo. */
        campo.addEventListener("input", function corregir() { campo.removeAttribute("aria-invalid"); validar(); });
    }
    validar();
    /** Evita solicitudes duplicadas sin deshabilitar los valores del formulario. */
    formulario.addEventListener("submit", function enviar(evento) {
        validar();
        if (document.body.classList.contains("enviando") || !formulario.reportValidity()) evento.preventDefault();
        else carga(true);
    });
})();
