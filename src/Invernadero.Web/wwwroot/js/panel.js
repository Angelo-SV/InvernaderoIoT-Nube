// Panel en tiempo real (RF-21, HU-08) y controles de las zonas (RF-26, RF-27, HU-10, HU-11).
// Lo usan el Panel y el Detalle de zona.
// - Se conecta al hub de SignalR y actualiza las tarjetas (_TarjetaZona.cshtml) y "Últimos eventos".
// - Los botones Encender/Apagar y el interruptor de modo envían un POST con fetch y el token antiforgery.
"use strict";

(function () {
    const indicador = document.getElementById("estado-tiempo-real");

    // Íconos y textos de cada estado (siempre ícono + texto, RNF-05).
    const iconosConexion = { EnLinea: "bi-wifi", Desconectada: "bi-wifi-off", SinDatos: "bi-question-circle" };
    const textosRango = { bajo: "Bajo el mínimo", alto: "Sobre el máximo" };

    function mostrarEstado(texto, esProblema) {
        if (!indicador) return;
        indicador.textContent = texto;
        indicador.classList.toggle("texto-critico", esProblema);
    }

    // Crea "<i class='bi ...'></i> texto" sin usar innerHTML con datos del servidor.
    function iconoYTexto(elemento, claseIcono, texto) {
        elemento.replaceChildren();
        const icono = document.createElement("i");
        icono.className = "bi " + claseIcono;
        icono.setAttribute("aria-hidden", "true");
        elemento.append(icono, " " + texto);
    }

    function buscar(selector) {
        return document.querySelectorAll(selector);
    }

    // ---------- Mensajes de cada tarjeta (errores de comandos, confirmaciones) ----------
    function mostrarMensaje(zonaId, texto, esError) {
        for (const area of buscar(`[data-zona="${zonaId}"][data-campo="mensaje"]`)) {
            if (!texto) {
                area.replaceChildren();
                continue;
            }
            iconoYTexto(area, esError ? "bi-exclamation-triangle-fill" : "bi-info-circle", texto);
            area.className = "small mt-1 " + (esError ? "texto-critico" : "text-muted");
        }
    }

    // ---------- Botones de actuadores: texto y habilitado (HU-10.3) ----------
    function conexionDeZona(zonaId) {
        const tarjeta = document.querySelector(`[data-zona-tarjeta="${zonaId}"]`);
        return tarjeta ? tarjeta.dataset.conexion : "SinDatos";
    }

    function actualizarBoton(boton) {
        const encendido = boton.dataset.encendido === "true";
        const pendiente = boton.dataset.pendiente === "true";
        boton.textContent = encendido ? "Apagar" : "Encender";
        boton.disabled = pendiente || conexionDeZona(boton.dataset.zona) !== "EnLinea";
    }

    // ---------- lectura: valores, resaltado fuera de rango y hora ----------
    function alRecibirLectura(datos) {
        const formatos = { temperatura: 1, humedadAire: 1, humedadSuelo: 1, luz: 0 };
        for (const variable of Object.keys(formatos)) {
            for (const fila of buscar(`[data-zona="${datos.zonaId}"][data-variable="${variable}"]`)) {
                fila.querySelector("[data-valor]").textContent = datos[variable].toFixed(formatos[variable]);

                const rango = datos.fueraDeRango[variable]; // "normal", "bajo" o "alto"
                const fuera = rango !== "normal";
                fila.classList.toggle("fuera-de-rango", fuera);
                const estado = fila.querySelector("[data-estado-rango]");
                if (fuera) {
                    iconoYTexto(estado, "bi-exclamation-triangle-fill", textosRango[rango]);
                } else {
                    estado.replaceChildren();
                }
            }
        }
        for (const hora of buscar(`[data-zona="${datos.zonaId}"][data-campo="hora"]`)) {
            hora.textContent = datos.fechaLocal;
        }
    }

    // ---------- estadoZona: conexión y modo ----------
    function alRecibirEstadoZona(datos) {
        for (const insignia of buscar(`[data-zona="${datos.zonaId}"][data-campo="conexion"]`)) {
            insignia.className = "badge conexion conexion-" + datos.conexion;
            iconoYTexto(insignia, iconosConexion[datos.conexion] || "bi-question-circle", datos.conexionTexto);
        }
        for (const etiqueta of buscar(`[data-zona="${datos.zonaId}"][data-campo="modo"]`)) {
            iconoYTexto(etiqueta, "bi-gear", datos.modoTexto);
        }
        for (const interruptor of buscar(`[data-zona="${datos.zonaId}"][data-control="modo"]`)) {
            interruptor.checked = datos.modo === "Automatico";
        }
        for (const tarjeta of buscar(`[data-zona-tarjeta="${datos.zonaId}"]`)) {
            tarjeta.dataset.conexion = datos.conexion;
        }
        for (const boton of buscar(`[data-zona="${datos.zonaId}"][data-control="actuador"]`)) {
            actualizarBoton(boton);
        }
    }

    // ---------- actuador: Encendido / Apagado / Pendiente… ----------
    function alRecibirActuador(datos) {
        for (const insignia of buscar(`[data-zona="${datos.zonaId}"][data-actuador="${datos.tipo}"]`)) {
            insignia.className = "badge actuador " +
                (datos.pendiente ? "actuador-pendiente" : datos.encendido ? "actuador-encendido" : "actuador-apagado");
            const icono = datos.pendiente ? "bi-hourglass-split" : datos.encendido ? "bi-toggle-on" : "bi-toggle-off";
            iconoYTexto(insignia, icono, datos.texto);
        }
        for (const boton of buscar(`[data-zona="${datos.zonaId}"][data-control="actuador"][data-tipo="${datos.tipo}"]`)) {
            boton.dataset.encendido = String(datos.encendido);
            boton.dataset.pendiente = String(datos.pendiente);
            actualizarBoton(boton);
        }
        // Cuando el dispositivo confirma, se borra el mensaje "Esperando la confirmación…".
        if (!datos.pendiente) {
            for (const area of buscar(`[data-zona="${datos.zonaId}"][data-campo="mensaje"].text-muted`)) {
                area.replaceChildren();
            }
        }
    }

    // ---------- comandoFallido: el dispositivo no confirmó en 10 s (RF-30) ----------
    function alRecibirComandoFallido(datos) {
        mostrarMensaje(datos.zonaId, datos.mensaje, true);
    }

    // ---------- evento: se agrega arriba de "Últimos eventos" ----------
    function alRecibirEvento(datos) {
        const lista = document.getElementById("ultimos-eventos");
        if (!lista) return;

        // En el Detalle solo interesan los eventos de esa zona.
        const filtro = lista.dataset.zonaFiltro;
        if (filtro && String(datos.zonaId) !== filtro) return;

        lista.querySelector("[data-vacio]")?.remove();

        const item = document.createElement("li");
        item.className = "list-group-item small";
        const fecha = document.createElement("span");
        fecha.className = "text-muted";
        fecha.textContent = datos.fechaLocal;
        item.append(fecha);
        if (datos.zonaNombre) {
            const zona = document.createElement("span");
            zona.className = "fw-semibold";
            zona.textContent = " · " + datos.zonaNombre;
            item.append(zona);
        }
        item.append(" · " + datos.descripcion);
        lista.prepend(item);

        const maximo = parseInt(lista.dataset.maximo || "10", 10);
        while (lista.children.length > maximo) {
            lista.lastElementChild.remove();
        }
    }

    // ---------- Envío de acciones al servidor (POST con antiforgery, RNF-12) ----------
    async function enviar(handler, datos) {
        const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value || "";
        try {
            const respuesta = await fetch(location.pathname + "?handler=" + handler, {
                method: "POST",
                headers: { "RequestVerificationToken": token },
                body: new URLSearchParams(datos)
            });
            if (respuesta.redirected || !respuesta.headers.get("content-type")?.includes("application/json")) {
                return { ok: false, mensaje: "Su sesión expiró. Recargue la página e inicie sesión." };
            }
            return await respuesta.json();
        } catch {
            return { ok: false, mensaje: "No se pudo contactar al servidor." };
        }
    }

    document.addEventListener("click", async (evento) => {
        const boton = evento.target.closest('[data-control="actuador"]');
        if (!boton || boton.disabled) return;

        const zonaId = boton.dataset.zona;
        const accion = boton.dataset.encendido === "true" ? "apagar" : "encender";
        boton.disabled = true; // evita doble clic mientras responde el servidor

        const resultado = await enviar("Comando", { zonaId, actuador: boton.dataset.tipo, accion });
        mostrarMensaje(zonaId, resultado.mensaje, !resultado.ok);
        actualizarBoton(boton); // si quedó Pendiente, el evento "actuador" ya lo deshabilitó
    });

    document.addEventListener("change", async (evento) => {
        const interruptor = evento.target.closest('[data-control="modo"]');
        if (!interruptor) return;

        const zonaId = interruptor.dataset.zona;
        const modo = interruptor.checked ? "Automatico" : "Manual";
        interruptor.disabled = true;

        const resultado = await enviar("Modo", { zonaId, modo });
        interruptor.disabled = false;
        if (!resultado.ok) {
            interruptor.checked = !interruptor.checked; // se deja como estaba
        }
        mostrarMensaje(zonaId, resultado.ok ? "" : resultado.mensaje, true);
    });

    // ---------- Conexión con el hub ----------
    const conexion = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/invernadero")
        .withAutomaticReconnect()
        .build();

    conexion.on("lectura", alRecibirLectura);
    conexion.on("estadoZona", alRecibirEstadoZona);
    conexion.on("actuador", alRecibirActuador);
    conexion.on("evento", alRecibirEvento);
    conexion.on("comandoFallido", alRecibirComandoFallido);

    conexion.onreconnecting(() => mostrarEstado("Reconectando…", true));
    conexion.onreconnected(() => mostrarEstado("Tiempo real activo", false));
    conexion.onclose(() => mostrarEstado("Sin conexión en tiempo real. Recargue la página.", true));

    conexion.start()
        .then(() => mostrarEstado("Tiempo real activo", false))
        .catch(() => mostrarEstado("No se pudo conectar en tiempo real. Recargue la página.", true));
})();
