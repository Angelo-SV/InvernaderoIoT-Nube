// Gráfica de una variable con Chart.js (RF-23, RF-25, RF-43; nota N8: el mismo componente para el
// Detalle de zona y para Reportes). Dibuja la serie de promedios y dos líneas punteadas con el
// mínimo y el máximo del perfil. Los valores null se muestran como huecos (sin datos).
"use strict";

window.graficas = (function () {
    const COLOR_SERIE = "#2e7d32";   // verde de la marca
    const COLOR_LIMITE = "#6c757d";  // gris

    // Línea horizontal: el mismo valor en todos los puntos.
    function lineaConstante(valor, cantidad) {
        return new Array(cantidad).fill(valor);
    }

    function crearDatos(etiquetas, serie, minimo, maximo) {
        return {
            labels: etiquetas,
            datasets: [
                {
                    label: "Promedio",
                    data: serie,
                    borderColor: COLOR_SERIE,
                    backgroundColor: COLOR_SERIE,
                    borderWidth: 2,
                    pointRadius: 0,
                    spanGaps: false // sin datos = hueco (por ejemplo, zona desconectada)
                },
                {
                    label: "Mínimo",
                    data: lineaConstante(minimo, etiquetas.length),
                    borderColor: COLOR_LIMITE,
                    borderDash: [6, 4],
                    borderWidth: 1,
                    pointRadius: 0
                },
                {
                    label: "Máximo",
                    data: lineaConstante(maximo, etiquetas.length),
                    borderColor: COLOR_LIMITE,
                    borderDash: [2, 3],
                    borderWidth: 1,
                    pointRadius: 0
                }
            ]
        };
    }

    /**
     * Crea la gráfica en el canvas o, si ya existe, solo actualiza sus datos.
     * Devuelve la gráfica para poder actualizarla después.
     */
    function dibujar(canvas, etiquetas, serie, minimo, maximo, existente) {
        const datos = crearDatos(etiquetas, serie, minimo, maximo);
        if (existente) {
            existente.data = datos;
            existente.update();
            return existente;
        }
        return new Chart(canvas, {
            type: "line",
            data: datos,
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

    return { dibujar };
})();
