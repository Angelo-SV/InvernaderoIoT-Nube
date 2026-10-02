// Gráficas del Detalle de zona (RF-23, RF-25, HU-09.1).
// Una gráfica por variable con los promedios cada 5 min de las últimas 24 h y las líneas de mínimo y
// máximo del perfil (dibujadas con graficas.js). Los datos se vuelven a pedir cada 5 minutos.
// (Los valores actuales de la tarjeta se actualizan al instante con panel.js.)
"use strict";

(function () {
    const contenedor = document.getElementById("graficas");
    if (!contenedor || typeof Chart === "undefined" || !window.graficas) return;

    const aviso = document.getElementById("aviso-graficas");
    const MINUTOS_ENTRE_RECARGAS = 5;
    const variables = ["temperatura", "humedadAire", "humedadSuelo", "luz"];
    const graficas = {};

    function mostrarAviso(texto) {
        aviso.textContent = texto;
        aviso.classList.toggle("d-none", !texto);
    }

    async function cargar() {
        let datos;
        try {
            const respuesta = await fetch(contenedor.dataset.url, { headers: { "Accept": "application/json" } });
            if (!respuesta.ok) throw new Error(respuesta.status);
            datos = await respuesta.json();
        } catch {
            mostrarAviso("No se pudieron cargar las gráficas. Se reintentará en unos minutos.");
            return;
        }

        const hayDatos = datos.temperatura.some(v => v !== null);
        mostrarAviso(hayDatos ? "" : "Todavía no hay lecturas de esta zona en las últimas 24 horas.");

        for (const variable of variables) {
            const limites = datos.perfil[variable];
            graficas[variable] = window.graficas.dibujar(
                document.getElementById("grafica-" + variable),
                datos.etiquetas, datos[variable], limites.min, limites.max, graficas[variable]);
        }
    }

    cargar();
    setInterval(cargar, MINUTOS_ENTRE_RECARGAS * 60 * 1000);
})();
