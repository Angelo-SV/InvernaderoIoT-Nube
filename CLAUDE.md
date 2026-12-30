# CLAUDE.md — Invernadero Inteligente con IoT

Contexto permanente del proyecto para Claude Code. Léelo completo al iniciar cada sesión.

> **Esta carpeta es `InvernaderoIoT-Nube`, la copia que se despliega en Azure.** Lee primero la sección
> **11. Versión publicada**: lo que dice ahí manda sobre el resto de este archivo. El proyecto original del
> curso (`InvernaderoIoT`, carpeta hermana) **no se modifica** desde aquí.

## 1. Qué es este proyecto

Proyecto final universitario (Universidad Fidélitas, curso SC-935 Ingeniería del Software, tema "Desarrollo de Aplicaciones con IoT").
Es un **sistema web que monitorea y controla un invernadero pequeño con 3 zonas de cultivo**.

- Cada zona tiene 4 sensores (temperatura, humedad del aire, humedad del suelo, luz) y 3 actuadores (riego, ventilación, iluminación).
- El sistema recibe lecturas por **MQTT**, las valida y guarda, evalúa **reglas automáticas**, envía **comandos** a los dispositivos, genera **alertas** y muestra todo **en tiempo real** en el navegador.
- Los dispositivos son **simulados**: la Zona 1 es un ESP32 en **Wokwi** (simulador en línea). Las zonas 2 y 3 las alimenta un **simulador de consola en C#**.
- Hay 2 roles humanos (**Administrador** y **Operador**) y el **Sistema** actúa como actor automático.

**Restricciones que mandan sobre todo lo demás:**
- Plazo total de ~11 semanas. **El sistema debe quedar completo y funcionando.** Ante la duda, elige la solución más simple que cumpla el requerimiento.
- **Diseño minimalista**: 7 pantallas, Bootstrap 5 con ajustes mínimos, sin animaciones ni librerías de UI adicionales.
- La persona que supervisa el código **no es programadora experta**. El código debe ser claro, comentado donde la lógica no sea obvia, y cada fase debe dejar el sistema compilando, con pruebas pasando y ejecutable.
- Todo corre **localmente en Windows 10/11**. No usar Docker, ni servicios en la nube, salvo el broker MQTT público.

## 2. Documentos de referencia (leer antes de implementar)

| Archivo | Contenido |
|---|---|
| `docs/REQUERIMIENTOS.md` | **Fuente de verdad funcional**: RF, RNF, reglas de negocio (RN) e historias de usuario (HU) con criterios de aceptación. Los IDs de esos documentos son oficiales. |
| `docs/ESPECIFICACION_TECNICA.md` | Arquitectura, temas y mensajes MQTT, modelo de datos, servicios, pantallas, firmware y simulador. |
| `docs/PLAN_DE_FASES.md` | Orden de implementación por fases, con entregables y criterios de "terminado". |

Cuando implementes algo, **cita los IDs** (RF-xx, RN-xx, HU-xx) en los mensajes de commit y en comentarios de las clases clave. Si un requerimiento es ambiguo o contradice otro, **pregunta antes de inventar** y propone una opción concreta.

## 3. Stack (versiones fijas)

| Capa | Tecnología |
|---|---|
| Runtime | **.NET 10 (LTS)**, C# |
| Web | **ASP.NET Core Razor Pages** (sin MVC controllers ni SPA) |
| Tiempo real | **SignalR** (hub único) + cliente JS `@microsoft/signalr` |
| Segundo plano | `BackgroundService` / hosted services |
| MQTT | **MQTTnet 5.x**. Ojo: en v5 **no existe ManagedMqttClient**; la reconexión se implementa manualmente. La fábrica es `MqttClientFactory` (verifica la API contra la versión instalada antes de escribir código). |
| Datos | **EF Core 10 + SQLite** (`Microsoft.EntityFrameworkCore.Sqlite`), migraciones con `dotnet ef` |
| Autenticación | **Cookie authentication** + autorización por roles con claims. **No** usar ASP.NET Core Identity. Contraseñas con `PasswordHasher<Usuario>`. |
| UI | Bootstrap 5 (incluido en la plantilla) + Bootstrap Icons + **Chart.js 4** |
| Pruebas | **xUnit** + `Microsoft.AspNetCore.Mvc.Testing` + `Microsoft.EntityFrameworkCore.Sqlite` (en memoria) + `Microsoft.Extensions.TimeProvider.Testing` |
| Firmware | C++ Arduino para ESP32 en Wokwi: `PubSubClient`, `ArduinoJson`, `DHTesp` |
| Broker | `broker.hivemq.com:1883` (público, sin TLS), configurable |

No agregues paquetes NuGet ni librerías JS fuera de esta lista sin preguntar primero.

## 4. Estructura de la solución

```
InvernaderoIoT/
├── CLAUDE.md
├── InvernaderoIoT.sln
├── docs/                              → requerimientos, especificación, plan
├── src/
│   ├── Invernadero.Web/               → app principal (ASP.NET Core Razor Pages)
│   │   ├── Pages/                     → pantallas (.cshtml + PageModel)
│   │   ├── Hubs/                      → InvernaderoHub (SignalR)
│   │   ├── Servicios/                 → lógica de negocio y servicios en segundo plano
│   │   ├── Datos/                     → InvernaderoDbContext, configuraciones, migraciones, DatosIniciales
│   │   ├── Dominio/                   → entidades y enums
│   │   ├── Mqtt/                      → mensajes (DTO), cliente, topics
│   │   └── wwwroot/js/                → panel.js, zona.js (SignalR + Chart.js)
│   ├── Invernadero.Compartido/        → DTOs de mensajes MQTT y constantes de topics (usados por Web y Simulador)
│   ├── Invernadero.Simulacion/        → dispositivos simulados y su conexión MQTT (los usan la consola y el modo demo)
│   └── Invernadero.Simulador/         → consola que simula las zonas 2 y 3
├── tests/
│   └── Invernadero.Tests/             → xUnit
└── firmware/
    └── esp32-zona1/                   → sketch.ino, diagram.json, libraries.txt (para pegar en Wokwi)
```

## 5. Convenciones de código

- **Idioma**: la interfaz, los mensajes al usuario, los nombres de dominio y los comentarios van en **español**. Se conservan en inglés las piezas propias del framework (`DbContext`, `Hub`, `BackgroundService`, `PageModel`, `OnGet`, etc.).
  - Ejemplos: `Zona`, `PerfilCultivo`, `Lectura`, `Alerta`, `EventoSistema`, `MotorReglas`, `ServicioAlertas`, `IngestaMqttService`.
- Sin tildes ni ñ en identificadores de código (`Configuracion`, `Anio`). Sí en textos de la UI.
- `nullable` habilitado; sin advertencias en compilación (tratar advertencias como errores en `Invernadero.Web` y `Invernadero.Compartido`).
- Async de punta a punta (`async/await`, `CancellationToken` en servicios de fondo).
- Inyección de dependencias estándar. **Los servicios en segundo plano (singleton) crean un scope** con `IServiceScopeFactory` para usar el `DbContext`; nunca inyectes el `DbContext` directamente en un singleton.
- La lógica de reglas y de alertas va en **clases puras** (sin EF, sin MQTT, sin reloj del sistema) que reciben datos y devuelven decisiones, para poder probarlas con xUnit. El tiempo se obtiene con `TimeProvider` (inyectado) para poder simularlo en pruebas.
- **Fechas**: se guardan en **UTC** como `DateTime` (Kind=Utc). **No uses `DateTimeOffset` en entidades** (SQLite no ordena bien ese tipo con EF Core). Se muestran en hora de Costa Rica: `TimeZoneInfo.FindSystemTimeZoneById("America/Costa_Rica")` con respaldo a `"Central America Standard Time"` (RNF-19).
- Configuración en `appsettings.json` (secciones `Mqtt`, `Reglas`, `Invernadero`). Nada de valores mágicos en el código.
- Logs con `ILogger` en español, con niveles adecuados (lecturas inválidas = `Warning`).

## 6. Seguridad (obligatorio, RNF-09 a RNF-13)

- Todas las páginas requieren autenticación salvo `/Login` (política de autorización global + `[AllowAnonymous]` en Login).
- Autorización por rol **en el servidor** (`[Authorize(Roles = "Administrador")]` o convenciones de carpeta), además de ocultar botones.
- Antiforgery activo en todos los formularios y en los handlers POST. Las llamadas del hub SignalR que ejecutan acciones validan el rol en el servidor.
- Solo EF Core / LINQ para consultas; nada de SQL concatenado.
- Mensaje genérico en login fallido ("Correo o contraseña incorrectos").

## 7. Comandos habituales

```bash
dotnet build                                          # compilar toda la solución
dotnet test                                           # ejecutar pruebas
dotnet run --project src/Invernadero.Web              # levantar la app web
dotnet run --project src/Invernadero.Simulador        # levantar el simulador (zonas 2 y 3)
dotnet ef migrations add <Nombre> --project src/Invernadero.Web
dotnet ef database update --project src/Invernadero.Web
```

Si `dotnet ef` no está instalado: `dotnet tool install --global dotnet-ef`.

## 8. Forma de trabajar (reglas para Claude Code)

1. **Antes de cada fase**: lee `docs/PLAN_DE_FASES.md`, resume lo que vas a hacer y espera confirmación si el cambio toca más de ~10 archivos.
2. **Después de cada cambio significativo**: ejecuta `dotnet build` y `dotnet test`. No declares una tarea terminada si hay errores o pruebas fallando.
3. Trabaja en **pasos pequeños y verificables**. Un commit por funcionalidad, con mensaje en español que cite los IDs: `feat(M6): motor de reglas de riego (RF-33, RN-07)`.
4. No cambies alcance: si algo no está en `docs/REQUERIMIENTOS.md`, **no lo agregues** sin preguntar. Si detectas que falta algo necesario, propónlo.
5. Al terminar una fase, actualiza la sección "Estado" de este archivo y explica en lenguaje sencillo **cómo probar** lo construido (pasos concretos: qué ejecutar, qué abrir, qué mover en Wokwi, qué se debería ver).
6. Si una librería no se comporta como esperas, revisa la versión instalada y su API real antes de reintentar. No adivines firmas de métodos.
7. Mantén el código apto para explicarse en una exposición de 15 minutos: prefiere claridad sobre trucos.

## 9. Datos de desarrollo

Usuarios semilla (solo desarrollo; mostrarlos en el README):
- `admin@invernadero.local` / `Admin123!` — Administrador
- `operador@invernadero.local` / `Operador123!` — Operador

Dispositivos: `esp32-zona1` (Wokwi), `sim-zona2`, `sim-zona3` (simulador).
Prefijo de topics por defecto: `fidelitas-sc935-invernadero` (configurable; debe ser único porque el broker es público).

## 10. Estado del proyecto

> Actualizar al cerrar cada fase.

- [x] Fase 0 — Esqueleto de la solución
- [x] Fase 1 — Datos + ingesta MQTT + simulador + firmware *(verificada: lecturas del simulador y de Wokwi, JSON inválido, comando → estado y reconexión tras cortar internet.)*
- [x] Fase 2 — Autenticación, usuarios, zonas y perfiles
- [x] Fase 3 — Panel en tiempo real y detalle de zona
- [x] Fase 4 — Control manual, modos y motor de reglas
- [x] Fase 5 — Alertas
- [x] Fase 6 — Reportes, CSV, consumo de agua y riego programado
- [x] Fase 7 — Endurecimiento, pruebas finales y README *(corrida continua de 1 h sin pérdidas; README probado clonando en una carpeta nueva.)*

### Decisiones tomadas (aprobadas al iniciar la Fase 0)

- **D1** — Se agregó `Microsoft.EntityFrameworkCore.Design` (necesario para `dotnet ef`).
- **D2** — Bootstrap Icons 1.13.1, Chart.js 4.5.1 y `@microsoft/signalr` 10.0.11 están copiados en `wwwroot/lib/` (sin npm, libman ni CDN).
- **D3** — La rama principal es `main`.
- **D4** — La solución usa el formato `.sln` (`dotnet new sln --format sln`).
- **D5** — El simulador lee su `appsettings.json` con `System.Text.Json` (sin paquetes de configuración).
- **D6** — El ESP32 (PubSubClient) publica `estado` con QoS 0; web y simulador usan QoS 1.
- **D7** — Una zona en `SinDatos` no genera alerta, pero sus controles se deshabilitan igual que en `Desconectada`.
- **D8** — El hub SignalR no expone métodos; las acciones van por POST con antiforgery.
- Las clases de opciones viven en `src/Invernadero.Web/Configuracion/`.
- **Fase 1:** la `FechaUtc` de una lectura es la hora de recepción en el servidor; las migraciones se aplican solas al arrancar; mientras no existan comandos propios (Fase 4), un `PeriodoRiego` abierto por un estado tiene origen `Manual`; `EstadoZonasCache` solo tiene los campos de la Fase 1 (los de comandos pendientes llegan en la Fase 4); `HoraCostaRica` (Servicios) convierte UTC a hora local para la UI.
- **Fase 2:** la cookie se valida en cada solicitud (`ValidacionSesion`): un usuario desactivado o con otro rol queda fuera de inmediato. Cultura `es-CR` con **punto decimal** (`CulturaYMensajes`) y letras del español sin codificar en el HTML. "Restablecer contraseña" = campo opcional al editar un usuario. Límites: contraseña ≥ 8, riego 1–60 min, espera 0–1440 min, caudal (0, 100] L/min; el `DispositivoId` solo admite letras, números, `-` y `_` (va dentro de los topics). Perfiles y zonas no se borran. `ServicioEventos` ya existe (solo guarda; la notificación por SignalR llega en la Fase 3). Las páginas de Admin devuelven errores de negocio con `ResultadoOperacion` y mensajes con `TempData["Mensaje"]`/`TempData["Error"]`.
- **Fase 3:** `INotificadorTiempoReal` (con `NotificadorFalso` en pruebas) envía `lectura`, `estadoZona`, `actuador` y `evento`; en `lectura`, `fueraDeRango` viaja como `"normal" | "bajo" | "alto"` (no booleano) para mostrar la dirección. Los textos de estados están en `TextosInterfaz`. Las gráficas del Detalle se recargan cada 5 min (la tarjeta sí es en vivo). "Últimos eventos" incluye todos los tipos. Las tarjetas (`_TarjetaZona`) y la lista de eventos (`_UltimosEventos`) son partials compartidos por Panel y Detalle; `panel.js` sirve a ambos. `/Diagnostico` se eliminó. Los mensajes de commit con comillas dobles se escriben con `git commit -F archivo` (PowerShell 5.1 rompe esos argumentos).
- **Fase 4:** `MotorReglas` (puro) devuelve `DecisionRegla` con regla, valor y motivo; lo ejecuta `ProcesadorMensajesService` con cada lectura en Automático. `ServicioComandos` envía comandos (pendiente atómico en `EstadoZonasCache.IntentarMarcarPendiente`, idempotente, sin broker → rechazo inmediato) y cambia el modo (guardado en BD). Confirmación solo por `comandoId`. Un cambio de actuador que no viene de un comando se trata como manual (se apaga a los 10 min). El supervisor apaga el riego por duración (perfil / máximo manual / programa) también en modo Manual, y el apagado lo registra el Sistema como `AccionAutomatica` con RN-07 o RN-14. Comando no confirmado → `comandoFallido` + evento `ComandoNoConfirmado`. Controles: `PaginaConControles` (handlers `Comando` y `Modo` compartidos por Panel y Detalle). En Automático las reglas pueden revertir acciones manuales (texto de ayuda en la tarjeta). Pruebas de integración con `EntornoComandos`, `PublicadorFalso` y `NotificadorFalso`.
- **Fase 5 (decisiones del usuario):** la alerta de luz solo se evalúa de 06:00 a 18:00 hora CR (de noche la luz natural siempre está bajo el mínimo); Desconexión = Crítica, Comando no confirmado = Advertencia. `EvaluadorAlertas` (puro) + `ServicioAlertas` (deduplica por zona+variable o zona+actuador; eleva Advertencia→Crítica, nunca baja; atender no impide que la siguiente lectura cree otra si sigue fuera de rango). Las alertas se evalúan en cada lectura en cualquier modo (RN-11), antes de las reglas. La conexión SignalR vive en el layout (`tiempo-real.js`, `window.tiempoReal`) para que el contador de alertas se actualice en todas las pantallas; `panel.js` la reutiliza. `/Alertas` muestra máximo 200 filas; filtros de fecha = días completos en hora CR.
- **Fase 6 (decisiones del usuario):** al desconectarse una zona con el riego encendido, su `PeriodoRiego` se cierra a la hora de la última lectura y se reabre al volver si sigue regando; los riegos programados solo se ejecutan en la ventana [hora, hora + 5 min) (`Reglas:MinutosVentanaRiegoProgramado`) y si no se puede quedan "omitidos" en la bitácora; el Resumen lo ven todos los roles (CSV solo Admin, validado en el servidor). `ServicioReportes` (historial máx. 31 días, cubetas 5 min ≤ 2 días / 1 h > 2 días; resumen con GROUP BY; CSV UTF-8 con BOM escrito fila por fila), `CalculadoraRiego` (pura), `ServicioRiegosProgramados`. `graficas.js` es el componente de gráfica compartido por `zona.js` y `reportes.js` (N8). Promedios con redondeo `MidpointRounding.AwayFromZero`. Los archivos estáticos son públicos (`MapStaticAssets().AllowAnonymous()`). En el Detalle la tarjeta no usa `h-100`.
- **Fase 7 (decisiones del usuario):**
  - La corrida larga (RNF-08) duró **1 hora**, sobre una copia publicada con su propia BD y el prefijo `fidelitas-sc935-invernadero-prueba`.
  - El CSV mantiene la coma, y el README explica cómo abrirlo en Excel en español.
  - `UseHttpsRedirection` solo se aplica fuera de Desarrollo.
  - Se agregaron:
    - una página 404 en español (`UseStatusCodePagesWithReExecute` → `/Error?codigo=404`);
    - `RendimientoTests` (categoría `Rendimiento`, ≈155 000 lecturas);
    - `GuardiaSqlTests` (RNF-13).
  - Documentación: `docs/TRAZABILIDAD.md` (HU/RF/RNF → pruebas y mediciones), `docs/GUION_DEMO.md`, `docs/capturas/`, `docs/Manual_de_usuario.docx`, `docs/Guia_del_codigo.docx`, `docs/Guia_Wokwi_ESP32.docx` y `docs/Guia_Simulador.docx`.
  - Los Word se generaron con python-docx desde un script fuera del repo; para cambiarlos, edítelos en Word.
- **Validación en Chrome:** con la extensión de Claude en Chrome se pueden validar las pantallas. Los clics por coordenadas fallan a menudo en páginas largas; es más confiable `find` + clic por referencia en formularios cortos, o `form.requestSubmit(boton)` desde JavaScript. Nunca descargar archivos al disco del usuario: el CSV se valida con `fetch` dentro de la página.
- Versiones fijadas: MQTTnet 5.2.0.1603, EF Core 10.0.12, Mvc.Testing 10.0.12, TimeProvider.Testing 10.10.0, xUnit 2.9.3.

## 11. Versión publicada

Esta copia (`InvernaderoIoT-Nube`, repo `Angelo-SV/InvernaderoIoT-Nube`) es la versión de portafolio que
**sí se despliega en Azure App Service (Linux)**. Solo aquí se levanta la restricción de §1 "todo corre
localmente"; el resto de las reglas (stack, convenciones, seguridad, forma de trabajo de §8) siguen igual.

- **No tocar el original**: la carpeta hermana `InvernaderoIoT` (repo `Angelo-SV/InvernaderoIoT`) queda tal
  como se entregó en el curso. Todo el trabajo de despliegue va aquí.
- **Ambientes**: `Development` = como en el curso (usuarios semilla de §9). `Production` = Azure (y la prueba
  local en modo Production).
- **Base de datos**: la ruta sale de `ConnectionStrings__Invernadero`. En Azure:
  `Data Source=/home/data/invernadero.db` (carpeta persistente; se crea si no existe).
  `/home` es un disco de red, por eso en Azure el modo WAL se apaga con `Invernadero__UsarWal=false`.
  La app corre con **una sola instancia** (la caché de zonas y los servicios de fondo viven en memoria).
- **Proxy HTTPS**: Azure termina el HTTPS en su proxy; la app lee `X-Forwarded-For/Proto` (`UseForwardedHeaders`)
  antes de `UseHttpsRedirection`.
- **Usuarios en Production**: no se crean los usuarios de §9. Se crean:
  - el **Administrador** `admin@invernadero.local`, con la contraseña de la variable de entorno
    `Invernadero__ContrasenaAdminInicial` (obligatoria la primera vez; nunca va en el repo);
  - un **usuario demo** con rol **Operador** (`Invernadero:UsuarioDemo` en `appsettings.Production.json`),
    el único que aparece en el README.
- **MQTT**: el repo trae el prefijo `invernadero-iot-local` (web, simulador y firmware). El de Azure es otro y
  existe **solo** en la variable `Mqtt__PrefijoTopics`: no escribirlo en el repo. Así, quien clone el proyecto no
  publica datos en la app en vivo, y la web local y la de Azure nunca mandan comandos a los mismos dispositivos.
- **Modo demo** (`Demo__Activo=true`, apagado por defecto): `SimuladorDemoService` simula las 3 zonas de
  `Demo:Dispositivos` dentro de la web, con su propio cliente MQTT y pasando por el broker real. Usa
  `MotorSimulacion` (proyecto `Invernadero.Simulacion`), el mismo código que la consola. Wokwi se conserva para la
  versión local. No encender el modo demo con el simulador de consola o Wokwi usando el mismo prefijo.
- **Fuera de los requerimientos del curso, aprobado por el usuario (29/12/2026)**; solo activo en Production:
  - `Invernadero:DiasRetencionLecturas` = 35: `RetencionLecturasService` borra cada hora las lecturas más viejas
    (alertas, eventos y riegos se conservan). Los reportes consultan 31 días como máximo.
  - `Reglas:MinutosMaximoModoManual` = 30: el supervisor devuelve la zona a Automático.
  - La cuenta demo no puede cambiar su propia contraseña (el Administrador sí puede restablecerla).
- **Secretos**: nada de contraseñas reales, cadenas de Azure ni perfiles de publicación en el repo; van como
  variables de entorno (Configuración de la App Service).

### Estado de la publicación

- [x] Etapa 1 — Repos en GitHub (original tal cual + esta copia con licencia MIT).
- [x] Etapa 2 — Ajustes de producción: BD configurable con WAL opcional, forwarded headers, prueba de
  zona horaria IANA, usuarios de Production (admin por variable de entorno + demo), prefijo MQTT `-nube`.
  *(Verificada en local con `ASPNETCORE_ENVIRONMENT=Production` sobre la app publicada: login demo y admin,
  panel en vivo con el simulador, comando manual confirmado y alerta de temperatura.)*
- [x] Etapa 3 — Publicada en **https://invernadero-iot-angelo.azurewebsites.net** (guía y bitácora de problemas:
  `docs/DESPLIEGUE_AZURE.md`). README con "Pruébalo en línea" (solo el usuario demo; los usuarios de §9 quedan
  documentados como "solo en su PC"). *(Verificada desde la URL pública: 3 zonas en vivo — simulador + copia de
  Wokwi con prefijo `-nube` —, SignalR por WebSocket, comando manual, alertas, reglas, CSV, HTTPS/HSTS y accesos
  sin sesión.)*
  - Recursos: grupo `rg-invernadero` (northcentralus) y plan `plan-invernadero` B1 Linux en **westus3** con la app
    `invernadero-iot-angelo` (1 instancia, Always On, WebSockets, solo HTTPS, arranque `dotnet Invernadero.Web.dll`).
  - La suscripción Azure for Students solo permite centralus, northcentralus, canadacentral, westus y westus3, y
    tenía cuota B1 = 0 en northcentralus y centralus. La cuenta exige MFA para crear recursos.
  - Se publica con `dotnet publish` + zip con `tar` (no `Compress-Archive`) + `az webapp deploy`, **siempre desde
    esta carpeta**, con `az webapp deploy ... --track-status false`. Sin esa opción el comando se queda en
    "Starting the site…" aunque Azure ya dio el sitio por arrancado (registro de plataforma: `Site startup probe
    succeeded after 39.5 seconds`); el arranque (~40 s) se confirma con `az webapp log tail`. No hace falta cambiar
    código: la redirección al Login no afecta al chequeo de arranque de Azure.
  - Wokwi: el proyecto original queda con el prefijo del curso; la Zona 1 de la nube usa una copia ("Save a copy")
    con el prefijo `-nube`.
- [ ] Etapa 4 — Modo demo programado en la rama `modo-demo` *(verificado en local en modo Production, sobre la app
  publicada y con el broker real)*. Falta publicarlo en Azure, el README de GitHub y el plan para F1.
- La versión entregada en el curso está marcada con la etiqueta `v1.0-curso`.
- Nota: `RendimientoTests.HistorialDeReportes_1Dia_Y_7Dias_EsRapido_RNF08` falla de vez en cuando al correr
  toda la suite en paralelo (límite de 2 s); también pasa en el original. Sola, siempre pasa.
