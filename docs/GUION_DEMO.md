# Guion de la demostración (5 minutos)

Recorre las funciones principales en el orden en que se explican mejor: ver, reaccionar, controlar, automatizar
y analizar. Cada paso indica **qué hacer**, **dónde** y **qué debe verse**.

## Preparación (antes de la exposición, unos 10 minutos)

1. **Base de datos limpia (recomendado).** Detenga la web y borre `src/Invernadero.Web/invernadero.db*`.
   Así no aparecen alertas ni eventos de pruebas anteriores.
2. **Terminal 1:** `dotnet run --project src/Invernadero.Web`. Espere el mensaje `Conectado al broker MQTT`.
3. **Terminal 2:** `dotnet run --project src/Invernadero.Simulador`. Deje la ventana visible: se usarán sus teclas.
4. **Wokwi:** abra el proyecto guardado de la Zona 1 y presione ▶. En el Serial Monitor debe aparecer
   `Lectura publicada`. Valores iniciales sugeridos:
   - DHT22: 25 °C;
   - potenciómetro a la mitad (≈ 50 % de suelo);
   - fotorresistencia en ≈ 1000 lx.
5. **Navegador (Chrome o Edge):**
   - pestaña A: http://localhost:5209 con el **Administrador** (`admin@invernadero.local` / `Admin123!`);
   - pestaña B: una **ventana de incógnito** con el **Operador** (`operador@invernadero.local` / `Operador123!`), para el último paso.
6. **Comprobación:** las 3 zonas deben estar **En línea** y en modo **Automático**, con 0 alertas activas.
   Si la Zona 1 genera una alerta de luz, ajuste la fotorresistencia dentro del rango y atienda la alerta.

## Guion

| Tiempo | Qué hacer | Dónde | Qué debe verse |
|---|---|---|---|
| **0:00 – 0:30** | Presentar el Panel: una tarjeta por zona con el perfil (Tomate, Lechuga, Fresa), las 4 variables con su rango ideal, conexión, modo y actuadores. Abajo, los últimos 10 eventos. | Navegador (Admin) | Los valores cambian cada 5 s **sin recargar** (RF-20, RF-21, HU-08). |
| **0:30 – 1:00** | Subir la temperatura del **DHT22 a 34 °C** (el máximo del Tomate es 30 °C). Cronometrar en voz alta. | Wokwi → clic en el DHT22 → deslizador | En ≤ 5 s la temperatura de la Zona 1 se resalta con ⚠ "Alto" (RF-22, RNF-06). Se enciende la **Ventilación** (LED verde en Wokwi) con el evento "Sistema ordenó encender VENTILACIÓN…: … (RN-08)" (HU-13). El contador de **Alertas** del encabezado sube a 1. |
| **1:00 – 1:40** | En el simulador, presionar **`2`** y luego **`C`** (calor extremo en la Zona 2). | Terminal del simulador | La temperatura de la Zona 2 sube unos 12 °C y aparece la alerta. Si se aleja más de 5 °C del máximo, pasa a **Crítica** (RN-16). |
| **1:40 – 2:10** | Abrir **Alertas**. Mostrar los filtros. En la alerta de la Zona 2, presionar **Atender** y escribir "Se abrió la ventana". | Menú → Alertas | La alerta muestra zona, variable, valor, umbral y severidad (HU-17). Al atenderla queda "Atendida por Administrador" con la fecha y el comentario (HU-18). Presionar **`N`** en el simulador para volver a normal. |
| **2:10 – 2:50** | En la tarjeta de la Zona 1, desactivar el interruptor **Modo** (pasa a Manual) y presionar **Encender** en **Riego**. | Panel, Zona 1 | El riego pasa a **Pendiente** y en 1–2 s a **Encendido** (HU-10.1). En Wokwi se enciende el **LED azul**. El evento dice "Administrador ordenó encender RIEGO en Zona 1". Presionar **Apagar**. |
| **2:50 – 3:20** | Volver a activar **Automático** en la Zona 1. Girar el **potenciómetro** hasta ≈ 20 % (el mínimo del Tomate es 35 %). | Panel + Wokwi | Con la siguiente lectura el sistema enciende el riego solo (evento "Sistema ordenó encender RIEGO…: Humedad del suelo … < mínimo 35 % (RN-07)"), lo mantiene 2 min y no lo repite antes de 15 min (HU-12). Volver el potenciómetro a la mitad. |
| **3:20 – 3:50** | En el simulador, presionar **`3`** y luego **`D`** (desconectar la Zona 3). Mientras tanto, abrir **Ver detalle** de la Zona 1. | Simulador + Detalle | El Detalle muestra las gráficas de 24 h con las líneas de mínimo y máximo (HU-09). A los 60 s la Zona 3 queda **Desconectada**, con sus botones deshabilitados y una alerta **Crítica** (HU-16). Presionar **`D`** otra vez: vuelve **En línea** y la alerta se cierra sola. |
| **3:50 – 4:30** | Abrir **Reportes**. En **Historial**, elegir la Zona 1, la temperatura y el día de hoy, y presionar **Consultar**. Pasar a **Resumen**. Presionar **Exportar CSV**. | Menú → Reportes | Gráfica del día con los límites del perfil (HU-19). El Resumen muestra el promedio, mínimo y máximo, los minutos de riego, las alertas y los **litros estimados** (HU-20, HU-23). El CSV se descarga (solo el Administrador). |
| **4:30 – 5:00** | Cambiar a la pestaña del **Operador** y abrir `http://localhost:5209/Admin/Usuarios` escribiendo la dirección. | Navegador (Operador) | El menú no muestra las opciones de administración. Al escribir la dirección aparece **"Acceso denegado"** (403): la seguridad se valida en el servidor (RNF-11). Cerrar sesión: vuelve al Login (HU-02). |

## Si algo falla durante la demo

| Situación | Qué hacer |
|---|---|
| Wokwi no conecta | Seguir con las Zonas 2 y 3. En el simulador: **`S`** (sequía) para el riego automático y **`F`** + Encender para mostrar el comando fallido. |
| El broker público está lento | Explicar la reconexión automática cada 5 s (RNF-14). Si no vuelve, cambiar `Mqtt:Host` a `test.mosquitto.org` en los tres lugares y reiniciar. |
| Hay alertas viejas en el contador | Atenderlas antes de empezar, o arrancar con una base de datos limpia (Preparación, paso 1). |

## Datos útiles para responder preguntas

- **Cantidad de datos:** 3 zonas × 1 lectura cada 5 s ≈ 52 000 lecturas por día.
  - Las gráficas agrupan las lecturas en promedios de 5 minutos (288 puntos en 24 h).
  - Las consultas de un día responden en menos de 1 s (`docs/TRAZABILIDAD.md`, RNF-08).
- **Arquitectura y seguridad:**
  - Las reglas y las alertas están en clases puras (`MotorReglas`, `EvaluadorAlertas`), probadas con xUnit sin base de datos ni MQTT.
  - Las contraseñas se guardan con hash (`PasswordHasher`).
  - Todos los formularios llevan antiforgery y todas las consultas usan EF Core / LINQ.
