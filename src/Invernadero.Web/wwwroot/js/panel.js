// Panel en tiempo real (RF-21, HU-08). Lo usan el Panel y el Detalle de zona.
// Se conecta al hub de SignalR y actualiza las tarjetas (_TarjetaZona.cshtml) y la lista
// "Últimos eventos" cuando el servidor envía cambios. No recarga la página.
"use strict";

(function () {
    const indicador = document.getElementById("estado-tiempo-real");

    // Íconos y clases de cada estado (siempre acompañados de texto, RNF-05).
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
        for (const insignia of buscar(`[data-zona="${datos.zonaId}"][data-campo="modo"]`)) {
            iconoYTexto(insignia, "bi-gear", datos.modoTexto);
        }
    }

    // ---------- actuador: Encendido / Apagado / Pendiente ----------
    function alRecibirActuador(datos) {
        for (const insignia of buscar(`[data-zona="${datos.zonaId}"][data-actuador="${datos.tipo}"]`)) {
            insignia.className = "badge actuador " +
                (datos.pendiente ? "actuador-pendiente" : datos.encendido ? "actuador-encendido" : "actuador-apagado");
            const icono = datos.pendiente ? "bi-hourglass-split" : datos.encendido ? "bi-toggle-on" : "bi-toggle-off";
            iconoYTexto(insignia, icono, datos.texto);
        }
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

    // ---------- Conexión con el hub ----------
    const conexion = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/invernadero")
        .withAutomaticReconnect()
        .build();

    conexion.on("lectura", alRecibirLectura);
    conexion.on("estadoZona", alRecibirEstadoZona);
    conexion.on("actuador", alRecibirActuador);
    conexion.on("evento", alRecibirEvento);

    conexion.onreconnecting(() => mostrarEstado("Reconectando…", true));
    conexion.onreconnected(() => mostrarEstado("Tiempo real activo", false));
    conexion.onclose(() => mostrarEstado("Sin conexión en tiempo real. Recargue la página.", true));

    conexion.start()
        .then(() => mostrarEstado("Tiempo real activo", false))
        .catch(() => mostrarEstado("No se pudo conectar en tiempo real. Recargue la página.", true));
})();
