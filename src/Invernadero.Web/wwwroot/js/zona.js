// Gráficas del Detalle de zona (RF-23, RF-25, HU-09.1) con Chart.js.
// Una gráfica por variable con los promedios cada 5 min de las últimas 24 h y dos líneas
// punteadas con el mínimo y el máximo del perfil. Los datos se vuelven a pedir cada 5 minutos.
// (Los valores actuales de la tarjeta se actualizan al instante con panel.js.)
"use strict";

(function () {
    const contenedor = document.getElementById("graficas");
    if (!contenedor || typeof Chart === "undefined") return;

    const aviso = document.getElementById("aviso-graficas");
    const MINUTOS_ENTRE_RECARGAS = 5;
    const COLOR_SERIE = "#2e7d32";   // verde de la marca
    const COLOR_LIMITE = "#6c757d";  // gris

    const variables = ["temperatura", "humedadAire", "humedadSuelo", "luz"];
    const graficas = {};

    function mostrarAviso(texto) {
        aviso.textContent = texto;
        aviso.classList.toggle("d-none", !texto);
    }

    // Línea horizontal: el mismo valor en todos los puntos.
    function lineaConstante(valor, cantidad) {
        return new Array(cantidad).fill(valor);
    }

    function crearDatos(datos, variable) {
        const cantidad = datos.etiquetas.length;
        const limites = datos.perfil[variable];
        return {
            labels: datos.etiquetas,
            datasets: [
                {
                    label: "Promedio",
                    data: datos[variable],
                    borderColor: COLOR_SERIE,
                    backgroundColor: COLOR_SERIE,
                    borderWidth: 2,
                    pointRadius: 0,
                    spanGaps: false // sin datos = hueco (por ejemplo, zona desconectada)
                },
                {
                    label: "Mínimo",
                    data: lineaConstante(limites.min, cantidad),
                    borderColor: COLOR_LIMITE,
                    borderDash: [6, 4],
                    borderWidth: 1,
                    pointRadius: 0
                },
                {
                    label: "Máximo",
                    data: lineaConstante(limites.max, cantidad),
                    borderColor: COLOR_LIMITE,
                    borderDash: [2, 3],
                    borderWidth: 1,
                    pointRadius: 0
                }
            ]
        };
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
            const nuevosDatos = crearDatos(datos, variable);
            if (graficas[variable]) {
                graficas[variable].data = nuevosDatos;
                graficas[variable].update();
            } else {
                graficas[variable] = new Chart(document.getElementById("grafica-" + variable), {
                    type: "line",
                    data: nuevosDatos,
                    options: {
                        animation: false, // diseño minimalista: sin animaciones
                        responsive: true,
                        maintainAspectRatio: false,
                        interaction: { mode: "index", intersect: false },
                        scales: { x: { ticks: { maxTicksLimit: 8, autoSkip: true } } },
                        plugins: { legend: { labels: { boxWidth: 12 } } }
                    }
                });
            }
        }
    }

    cargar();
    setInterval(cargar, MINUTOS_ENTRE_RECARGAS * 60 * 1000);
})();
