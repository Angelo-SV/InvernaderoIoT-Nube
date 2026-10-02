# Invernadero Inteligente con IoT

Proyecto final del curso SC-935 Ingeniería del Software (Universidad Fidélitas).
Sistema web que monitorea y controla un invernadero de 3 zonas mediante MQTT, con dispositivos simulados
(ESP32 en Wokwi para la Zona 1 y un simulador de consola para las zonas 2 y 3).

> Estado: **Fase 6 — reportes, CSV, consumo de agua y riego programado**. Ver `docs/PLAN_DE_FASES.md` y la sección "Estado" de `CLAUDE.md`.

## Requisitos

- Windows 10/11
- [.NET SDK 10](https://dotnet.microsoft.com/download) (el archivo `global.json` fija la versión 10.0.x)
- Herramienta de migraciones de EF Core:
  ```bash
  dotnet tool install --global dotnet-ef     # si no la tiene
  dotnet tool update --global dotnet-ef      # si tiene una versión anterior a la 10
  ```
- Conexión a internet (para el broker MQTT público `broker.hivemq.com`)

## Cómo ejecutar

```bash
dotnet build                                      # compilar toda la solución
dotnet test                                       # ejecutar las pruebas
dotnet run --project src/Invernadero.Web          # levantar la app web → http://localhost:5209
dotnet run --project src/Invernadero.Simulador    # levantar el simulador (zonas 2 y 3)
```

Para usar HTTPS (`--launch-profile https`), confíe primero en el certificado de desarrollo:
`dotnet dev-certs https --trust`.

**Base de datos:** al arrancar, la web crea o actualiza sola el archivo `src/Invernadero.Web/invernadero.db`
(SQLite) y carga los datos iniciales (3 zonas, 3 perfiles, 2 usuarios). Para empezar desde cero, detenga la web
y borre `invernadero.db`, `invernadero.db-shm` e `invernadero.db-wal`.

**Inicio de sesión:** todas las páginas piden iniciar sesión (ver "Usuarios de desarrollo"). La sesión expira
tras 30 minutos sin uso (`Invernadero:MinutosSesion` en `appsettings.json`).

**Pantallas disponibles:**

| Ruta | Quién | Para qué |
|---|---|---|
| `/Login` | Todos | Iniciar sesión |
| `/` (Panel) | Todos | Una tarjeta por zona en tiempo real (valores, rango ideal, conexión, modo, actuadores) con botones Encender/Apagar e interruptor Automático/Manual, y los últimos 10 eventos |
| `/Zonas/Detalle/{id}` | Todos | Gráficas de las últimas 24 h, datos del perfil, los mismos controles y los eventos de la zona |
| `/Alertas` | Todos | Alertas activas e históricas con filtros (zona, estado, fechas) y botón "Atender" con comentario. El encabezado muestra cuántas hay activas |
| `/Reportes` | Todos (CSV solo Administrador) | **Historial**: gráfica de una variable por rango de fechas (máx. 31 días) y "Exportar CSV". **Resumen**: por zona, promedio / mínimo / máximo, minutos de riego, alertas y agua estimada (L) |

**Riegos programados:** en el Detalle de cada zona se pueden programar riegos diarios (hora de Costa Rica y
duración de 1 a 60 min). Solo se ejecutan con la zona en Automático y en línea, dentro de los 5 minutos siguientes a
su hora (`Reglas:MinutosVentanaRiegoProgramado`); si no, quedan como "omitidos" en la bitácora.

**Alertas:** se generan por valores fuera del rango del perfil (Advertencia; Crítica si se aleja más de 5 °C o
15 puntos de humedad; la luz solo de 06:00 a 18:00), por zona desconectada (Crítica, se cierra sola al volver) y por
comando no confirmado (Advertencia). Hay una sola alerta activa por zona y variable.

**Reglas automáticas (zonas en modo Automático):** riego si el suelo está bajo el mínimo (dura lo que diga el perfil y
espera antes de repetir), ventilación sobre el máximo de temperatura (se apaga 2 °C por debajo) e iluminación de
06:00 a 18:00 si falta luz. Un riego manual se apaga solo a los 10 minutos (`Reglas:DuracionMaximaRiegoManualMin`).
Un comando que el dispositivo no confirma en 10 s se muestra como fallido.
| `/Admin/Usuarios` | Administrador | Crear, editar, activar/desactivar usuarios y restablecer contraseñas |
| `/Admin/ZonasPerfiles` | Administrador | Zonas (dispositivo, perfil, caudal, activar/desactivar) y perfiles de cultivo |
| `/Cuenta/CambiarContrasena` | Todos | Cambiar la propia contraseña (menú del usuario) |
### Simulador (zonas 2 y 3)

Publica una lectura por dispositivo cada 5 s y responde a los comandos. Teclas:

| Tecla | Acción |
|---|---|
| `2` / `3` | Seleccionar sim-zona2 / sim-zona3 |
| `C` | Calor extremo: +12 °C durante 2 minutos |
| `S` | Sequía: el suelo baja 3 puntos por tick hasta 15 % |
| `D` | Desconectar / reconectar (deja de publicar) |
| `F` | Fallo de confirmación (ignora los comandos) |
| `N` | Volver a normal |
| `Q` | Salir |

### ESP32 en Wokwi (zona 1)

Ver `firmware/esp32-zona1/README.md`.

### Herramienta opcional para pruebas: MQTT Explorer

[MQTT Explorer](https://mqtt-explorer.com) (gratuito) permite ver los mensajes y publicar a mano.
Conéctese a `broker.hivemq.com`, puerto `1883`, y revise el tema `fidelitas-sc935-invernadero/#`.

## Usuarios de desarrollo

Se crean automáticamente con la base de datos (solo para desarrollo):

| Correo | Contraseña | Rol |
|---|---|---|
| `admin@invernadero.local` | `Admin123!` | Administrador |
| `operador@invernadero.local` | `Operador123!` | Operador |

## Estructura

```
src/Invernadero.Web/          App principal (Razor Pages, SignalR, servicios de fondo, EF Core + SQLite)
src/Invernadero.Compartido/   DTOs de mensajes MQTT y topics (compartidos por Web y Simulador)
src/Invernadero.Simulador/    Consola que simula las zonas 2 y 3
tests/Invernadero.Tests/      Pruebas xUnit
firmware/esp32-zona1/         Sketch del ESP32 para Wokwi (Fase 1)
docs/                         Requerimientos, especificación técnica y plan de fases
```

## Broker MQTT

Por defecto se usa `broker.hivemq.com:1883` con el prefijo `fidelitas-sc935-invernadero`.
Si el broker no responde, se puede cambiar `Mqtt:Host` en `src/Invernadero.Web/appsettings.json`
(y en el simulador y el firmware) por otro broker público, por ejemplo `test.mosquitto.org`.

## Librerías de terceros incluidas

En `src/Invernadero.Web/wwwroot/lib/` (copiadas localmente, sin CDN): Bootstrap 5, jQuery y jQuery Validation
(plantilla de ASP.NET Core), Bootstrap Icons 1.13.1, Chart.js 4.5.1 y el cliente `@microsoft/signalr` 10.0.11.
