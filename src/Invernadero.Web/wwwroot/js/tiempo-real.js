// Conexión de tiempo real compartida por todas las pantallas (RF-21, RF-42).
// La carga el layout cuando hay sesión. Crea UNA conexión SignalR y la deja en window.tiempoReal
// para que otros scripts (panel.js) registren sus propios eventos antes de que arranque.
// Aquí se maneja lo que es común a todas las pantallas:
// - el contador de alertas activas del encabezado (evento "alertasActivas");
// - el indicador "Reconectando…" (si la pantalla lo tiene).
"use strict";

(function () {
    if (typeof signalR === "undefined") return;

    function mostrarEstado(texto, esProblema) {
        const indicador = document.getElementById("estado-tiempo-real");
        if (!indicador) return;
        indicador.textContent = texto;
        indicador.classList.toggle("texto-critico", esProblema);
    }

    const conexion = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/invernadero")
        .withAutomaticReconnect()
        .build();

    // Contador del encabezado: rojo si hay alertas activas, gris si no hay (siempre con el número, RNF-05).
    conexion.on("alertasActivas", (datos) => {
        const contador = document.getElementById("contador-alertas");
        if (!contador) return;
        contador.textContent = datos.total;
        contador.className = "badge ms-1 " + (datos.total > 0 ? "text-bg-danger" : "text-bg-light");
    });

    conexion.onreconnecting(() => mostrarEstado("Reconectando…", true));
    conexion.onreconnected(() => mostrarEstado("Tiempo real activo", false));
    conexion.onclose(() => mostrarEstado("Sin conexión en tiempo real. Recargue la página.", true));

    window.tiempoReal = conexion;

    // Se inicia cuando ya cargaron todos los scripts de la página (así panel.js alcanza a registrar sus eventos).
    document.addEventListener("DOMContentLoaded", () => {
        conexion.start()
            .then(() => mostrarEstado("Tiempo real activo", false))
            .catch(() => mostrarEstado("No se pudo conectar en tiempo real. Recargue la página.", true));
    });
})();
