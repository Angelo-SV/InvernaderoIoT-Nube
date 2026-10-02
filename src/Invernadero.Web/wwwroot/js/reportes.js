// Gráfica del Historial en Reportes (RF-43, HU-19). Los datos vienen dentro de la misma página
// (<script type="application/json" id="datos-historial">) y se dibujan con graficas.js.
"use strict";

(function () {
    const fuente = document.getElementById("datos-historial");
    const canvas = document.getElementById("grafica-historial");
    if (!fuente || !canvas || typeof Chart === "undefined" || !window.graficas) return;

    const datos = JSON.parse(fuente.textContent);
    window.graficas.dibujar(canvas, datos.etiquetas, datos.serie, datos.minimo, datos.maximo);
})();
