# Especificación técnica — Invernadero Inteligente con IoT

Complementa `docs/REQUERIMIENTOS.md`. Aquí se define **cómo** se construye. Si algo de este documento contradice un requerimiento, manda el requerimiento. En ese caso, avisa del conflicto.

---

## 1. Arquitectura general

```
┌────────────────────┐         ┌──────────────────────────┐
│ ESP32 en Wokwi     │  MQTT   │ Broker público           │
│ (esp32-zona1)      │◄───────►│ broker.hivemq.com:1883   │
└────────────────────┘         └───────────▲──────────────┘
┌────────────────────┐  MQTT               │ MQTT
│ Simulador (consola)│◄────────────────────┤
│ (sim-zona2, -zona3)│                     │
└────────────────────┘                     │
                     ┌─────────────────────┴───────────────────────────────┐
                     │ Invernadero.Web (un solo proceso ASP.NET Core)      │
                     │                                                     │
                     │  IngestaMqttService ──► Channel<MensajeEntrante> ──►│
                     │  ProcesadorMensajesService                          │
                     │     ├─ ValidadorLecturas                            │
                     │     ├─ guarda Lectura / estado actuadores (EF Core) │
                     │     ├─ EstadoZonasCache (memoria)                   │
                     │     ├─ MotorReglas (puro) ──► ServicioComandos ──► MQTT
                     │     ├─ EvaluadorAlertas (puro) ──► ServicioAlertas  │
                     │     └─ NotificadorTiempoReal ──► InvernaderoHub     │
                     │  SupervisorService (cada 1 s): desconexión,         │
                     │     timeouts de comandos, fin de riegos,            │
                     │     riegos programados                              │
                     │  Razor Pages (UI) + POST handlers (acciones)        │
                     └──────────────────────────┬──────────────────────────┘
                                                │ EF Core
                                         ┌──────▼──────┐
                                         │  SQLite     │ invernadero.db
                                         └─────────────┘
```

**Principios:**
- **Un solo proceso web** contiene la interfaz, la ingesta MQTT y los servicios de fondo.
- **SignalR solo empuja datos del servidor al navegador.** Las acciones del usuario (comandos, cambio de modo) se hacen con **POST de Razor Pages** protegidos con antiforgery (RNF-12), llamados con `fetch` y el header `RequestVerificationToken`.
- **La recepción MQTT nunca procesa directamente.** Solo encola en un `Channel<T>` y otro servicio procesa (RNF-07).
- **Las decisiones (reglas y alertas) son funciones puras** que se pueden probar sin base de datos ni MQTT (RNF-16).

---

## 2. Configuración (`appsettings.json` de Invernadero.Web)

```json
{
  "ConnectionStrings": { "Invernadero": "Data Source=invernadero.db" },
  "Mqtt": {
    "Host": "broker.hivemq.com",
    "Puerto": 1883,
    "PrefijoTopics": "fidelitas-sc935-invernadero",
    "ClientIdBase": "invernadero-web",
    "SegundosReintento": 5
  },
  "Reglas": {
    "HisteresisVentilacionC": 2,
    "MargenLuzLx": 100,
    "HoraInicioLuz": "06:00",
    "HoraFinLuz": "18:00",
    "DuracionMaximaRiegoManualMin": 10,
    "SegundosSinLecturasParaDesconexion": 60,
    "SegundosTimeoutComando": 10,
    "DesviacionCriticaTemperaturaC": 5,
    "DesviacionCriticaHumedadPts": 15
  },
  "Invernadero": {
    "ZonaHoraria": "America/Costa_Rica",
    "ZonaHorariaWindows": "Central America Standard Time"
  }
}
```

- Clases de opciones fuertemente tipadas (`OpcionesMqtt`, `OpcionesReglas`, `OpcionesInvernadero`) registradas con `IOptions<T>`.
- Al iniciar, ejecutar `PRAGMA journal_mode=WAL;` en SQLite, para que las escrituras de fondo y las lecturas de la UI no se bloqueen entre sí.
- El `ClientId` MQTT se forma como `{ClientIdBase}-{8 caracteres aleatorios}`, porque el broker público desconecta los clientes con ID duplicado.

---

## 3. MQTT

### 3.1 Topics

| Topic | Publica → Recibe | QoS |
|---|---|---|
| `{prefijo}/{dispositivoId}/lecturas` | Dispositivo → Web | 0 |
| `{prefijo}/{dispositivoId}/comandos` | Web → Dispositivo | 1 |
| `{prefijo}/{dispositivoId}/estado` | Dispositivo → Web | 1 |

- La web se suscribe a `{prefijo}/+/lecturas` y `{prefijo}/+/estado`.
- Cada dispositivo se suscribe **solo** a su propio `{prefijo}/{dispositivoId}/comandos`.
- Las constantes y los métodos que arman los topics viven en `Invernadero.Compartido/Mqtt/Topics.cs`.
- **Identificación del dispositivo (RF-16):** el `dispositivoId` se toma del topic y debe coincidir con el del JSON. Si no coinciden, el mensaje se descarta con un `Warning`. La zona se busca por `Zona.DispositivoId`.

### 3.2 Mensajes (JSON, propiedades en camelCase)

**Lectura** (el dispositivo la publica cada 5 s):
```json
{ "dispositivoId": "esp32-zona1", "temperatura": 26.4, "humedadAire": 68.0, "humedadSuelo": 41.0, "luz": 820.0 }
```

**Comando** (la web lo publica):
```json
{ "comandoId": "c2f1a9e0-5b7d-4c1e-9a3f-2d8b6e4f1a77", "actuador": "riego", "accion": "encender" }
```
- `actuador`: `riego` | `ventilacion` | `iluminacion`
- `accion`: `encender` | `apagar`

**Estado** (el dispositivo lo publica tras cada comando, al conectarse y cada 30 s):
```json
{ "dispositivoId": "esp32-zona1", "comandoId": "c2f1a9e0-5b7d-4c1e-9a3f-2d8b6e4f1a77", "riego": true, "ventilacion": false, "iluminacion": true }
```
- `comandoId` es `null` cuando el estado no responde a un comando (al conectarse o en el envío periódico).

Los DTOs (`LecturaMensaje`, `ComandoMensaje`, `EstadoMensaje`) y las opciones de serialización (`System.Text.Json`, camelCase) viven en `Invernadero.Compartido`.

### 3.3 Validación de lecturas (RF-14, RN-03, RN-23, RNF-15)

Una lectura se **descarta** (se registra un `Warning` en el log y no se guarda, ni dispara reglas ni alertas) si ocurre cualquiera de estos casos:
1. El JSON es inválido o le falta algún campo.
2. El `dispositivoId` del JSON no coincide con el del topic.
3. No existe una zona con ese `DispositivoId`, o la zona está **inactiva** (RF-08).
4. Algún valor está fuera del rango físico: temperatura −10 a 60, humedades 0 a 100, luz 0 a 100 000.

La validación vive en `ValidadorLecturas` (clase pura) y devuelve un resultado con el motivo del rechazo.

### 3.4 Conexión y reconexión (RF-13, RF-19, RNF-14)

- `IngestaMqttService : BackgroundService`: se conecta, se suscribe y, si se pierde la conexión, **reintenta cada `SegundosReintento`** en un ciclo hasta lograrlo. Al reconectar, vuelve a suscribirse.
- MQTTnet 5.x ya **no incluye ManagedMqttClient**, así que la reconexión se implementa a mano. Hay que verificar la API real de la versión instalada.
- Al recibir un mensaje, solo lo encola en un `Channel<MensajeEntrante>` (acotado, por ejemplo a 1000 elementos, con `DropOldest`) y retorna de inmediato.
- `ServicioPublicacionMqtt` (singleton) expone `PublicarComandoAsync(...)`, usando el mismo cliente conectado.

---

## 4. Modelo de datos (EF Core + SQLite)

Todas las fechas se guardan en UTC como `DateTime`. Los enums se guardan como texto (`HasConversion<string>()`) para que la base de datos sea legible.

### 4.1 Enums
- `Rol`: `Administrador`, `Operador`
- `ModoZona`: `Automatico`, `Manual`
- `TipoActuador`: `Riego`, `Ventilacion`, `Iluminacion`
- `Variable`: `Temperatura`, `HumedadAire`, `HumedadSuelo`, `Luz`
- `EstadoConexion` (solo en memoria): `SinDatos`, `EnLinea`, `Desconectada`
- `TipoAlerta`: `FueraDeRango`, `Desconexion`, `ComandoNoConfirmado`
- `Severidad`: `Advertencia`, `Critica`
- `EstadoAlerta`: `Activa`, `Atendida`
- `OrigenAccion`: `Manual`, `Automatica`, `Programada`
- `TipoEvento`: `AccionManual`, `AccionAutomatica`, `RiegoProgramado`, `CambioModo`, `CambioConfiguracion`, `InicioSesion`, `CierreSesion`, `AlertaGenerada`, `AlertaAtendida`, `Conexion`, `ComandoNoConfirmado`

### 4.2 Entidades

| Entidad | Campos | Restricciones / índices |
|---|---|---|
| **Usuario** | Id, Nombre (100), Correo (150), HashContrasena, Rol, Activo, FechaCreacionUtc | Correo único (sin distinguir mayúsculas; guardar en minúsculas) |
| **PerfilCultivo** | Id, Nombre (50), TempMin, TempMax, HumAireMin, HumAireMax, HumSueloMin, HumSueloMax, LuzMin, LuzMax, DuracionRiegoMin (int, def. 2), EsperaRiegoMin (int, def. 15) | Nombre único. Mín < Máx y dentro de rangos físicos (RN-03) |
| **Zona** | Id, Nombre (50), Descripcion (200, opcional), DispositivoId (50), PerfilCultivoId (obligatorio), Modo, Activa, CaudalLitrosPorMinuto (def. 2.0) | Nombre y DispositivoId únicos. FK obligatoria a perfil (HU-07) |
| **Lectura** | Id (long), ZonaId, DispositivoId, FechaUtc, Temperatura, HumedadAire, HumedadSuelo, Luz | Índice (ZonaId, FechaUtc). Una fila por mensaje con las 4 variables (RN-04) |
| **Actuador** | Id, ZonaId, Tipo, Encendido, UltimoCambioUtc | Único (ZonaId, Tipo). Guarda el **último estado confirmado** |
| **PeriodoRiego** | Id, ZonaId, InicioUtc, FinUtc (null si sigue activo), Origen | Índice (ZonaId, InicioUtc). Sirve para minutos de riego y agua (RF-44, RF-45) |
| **RiegoProgramado** | Id, ZonaId, HoraLocal (`TimeOnly`), DuracionMin, Activo, UltimaEjecucionFechaLocal (`DateOnly?`) | Fase 6 (HU-22) |
| **Alerta** | Id, ZonaId, Tipo, Variable (null), Actuador (null), ValorObservado (null), Umbral (null), Severidad, Estado, Mensaje (300), FechaCreacionUtc, FechaAtencionUtc (null), AtendidaPorUsuarioId (null), Comentario (500, null) | Índice (ZonaId, Estado). Deduplicación en lógica (RN-17) |
| **EventoSistema** | Id (long), FechaUtc, ZonaId (null), UsuarioId (null = "Sistema"), Tipo, Actuador (null), Accion (null), Regla (null, p. ej. "RN-07"), ValorObservado (null), Descripcion (300) | Índice (FechaUtc). Cumple RN-05 y RN-10 |

### 4.3 Datos iniciales (`DatosIniciales.cs`, se aplican si la BD está vacía)

**Perfiles de cultivo** (LuzMax por defecto 20 000 lx):

| Perfil | Temp (°C) | Hum. aire (%) | Hum. suelo (%) | Luz (lx) | Riego |
|---|---|---|---|---|---|
| Tomate | 18 – 30 | 60 – 80 | 35 – 70 | 600 – 20 000 | 2 min, espera 15 min |
| Lechuga | 15 – 24 | 60 – 85 | 45 – 80 | 400 – 20 000 | 2 min, espera 15 min |
| Fresa | 15 – 26 | 60 – 80 | 40 – 75 | 500 – 20 000 | 2 min, espera 15 min |

**Zonas** (todas activas, en modo Automático, con caudal de 2.0 L/min, y con sus 3 actuadores apagados):

| Zona | Nombre | Dispositivo | Perfil |
|---|---|---|---|
| 1 | Zona 1 · Tomate | esp32-zona1 | Tomate |
| 2 | Zona 2 · Lechuga | sim-zona2 | Lechuga |
| 3 | Zona 3 · Fresa | sim-zona3 | Fresa |

**Usuarios:** los usuarios de desarrollo indicados en `CLAUDE.md` §9.

> Nota: RF-09 pide mínimo y máximo también para la luz, por eso se agrega `LuzMax`, aunque el resumen del equipo solo muestre la luz mínima.

---

## 5. Servicios y lógica

### 5.1 `EstadoZonasCache` (singleton, en memoria)

Mantiene el estado vivo de cada zona activa, para no consultar la BD en cada lectura:
- Datos de la zona y **copia del perfil**. Se recargan cuando el Administrador edita una zona o un perfil (método `RecargarAsync(zonaId)`), lo que cumple HU-06.3.
- Última lectura y `UltimaLecturaUtc`, y `EstadoConexion`.
- Por actuador: `EncendidoConfirmado`, `Pendiente`, `ComandoIdPendiente`, `AccionPendiente`, `EnviadoUtc`, `EncendidoDesdeUtc`, `OrigenEncendido`, `DuracionObjetivo` (para apagados automáticos).
- `UltimoFinRiegoUtc` (para el tiempo de espera de RN-07).
- Es seguro para hilos (`lock` por zona o `ConcurrentDictionary` con objetos inmutables). Se inicializa desde la BD al arrancar.

### 5.2 `ProcesadorMensajesService : BackgroundService`

Consume el `Channel`. Por cada **lectura**:
1. Validar (§3.3). Si es inválida, registra un `Warning` y continúa con la siguiente.
2. Guardar la `Lectura` (crear un scope y un `DbContext` por mensaje).
3. Actualizar la caché. Si la zona estaba `Desconectada`, pasa a `EnLinea`, se registra un evento `Conexion` y se cierra la alerta de desconexión (RN-19). Esto último es de la fase 5.
4. Notificar al navegador: `lectura` y, si cambió, `estadoZona`.
5. Fase 5: `EvaluadorAlertas` → `ServicioAlertas` (siempre, aunque la zona esté en modo Manual; RN-11).
6. Fase 4: si la zona está en modo **Automático**, se ejecuta `MotorReglas` y por cada decisión se llama a `ServicioComandos.EnviarAsync(..., origen: Automatica, regla, valor)`.

Por cada **estado**:
1. Validar el JSON y el dispositivo.
2. Por cada actuador cuyo valor cambió respecto al confirmado: actualizar la tabla `Actuador`, la caché y `PeriodoRiego` (abrir un periodo al encender el riego y cerrarlo al apagarlo). Si el riego se apaga, se actualiza `UltimoFinRiegoUtc`.
3. Si `comandoId` coincide con uno pendiente, se limpia `Pendiente`.
4. Notificar `actuador` al navegador.

### 5.3 `MotorReglas` (clase pura, RF-32 a RF-35, RN-06 a RN-09, RN-11, RN-12)

```
Entrada:  EntradaReglas { Modo, Perfil, Lectura, EstadoActuadores (confirmado + pendiente por tipo),
                          UltimoFinRiegoUtc, AhoraUtc, HoraLocalCostaRica, OpcionesReglas }
Salida:   IReadOnlyList<DecisionRegla { Actuador, Accion, Regla, ValorObservado, Motivo }>
```

- Si `Modo == Manual`, la salida es una **lista vacía** (RN-11).
- Si un actuador tiene un comando **pendiente**, no se toman decisiones sobre ese actuador.
- **Riego (RN-07):** encender si el riego está apagado, `HumedadSuelo < HumSueloMin` y (`UltimoFinRiegoUtc` es null o `AhoraUtc − UltimoFinRiegoUtc ≥ EsperaRiegoMin`). El motor **no** apaga el riego: lo apaga el `SupervisorService` al cumplirse `DuracionRiegoMin`.
- **Ventilación (RN-08):** encender si está apagada y `Temperatura > TempMax`. Apagar si está encendida y `Temperatura ≤ TempMax − HisteresisVentilacionC`.
- **Iluminación (RN-09):** `dentroFranja = HoraInicioLuz ≤ horaCR < HoraFinLuz`. Encender si está apagada, `dentroFranja` y `Luz < LuzMin`. Apagar si está encendida y (`!dentroFranja` o `Luz ≥ LuzMin + MargenLuzLx`).
- El `Motivo` es legible, por ejemplo: `"Humedad del suelo 28 % < mínimo 35 % (RN-07)"`.
- RN-12 se cumple sin código adicional, porque el motor corre con la siguiente lectura después de cambiar a Automático.

### 5.4 `ServicioComandos` (RF-26 a RF-31, RF-29, RN-10)

`EnviarAsync(zonaId, actuador, accion, origen, usuarioId?, regla?, valor?, duracionObjetivo?)`:
1. Rechaza el comando si la zona está `Desconectada` (HU-10.3) o si ya hay un comando pendiente para ese actuador.
2. Si la acción coincide con el estado confirmado, no hace nada (es idempotente).
3. Genera `comandoId`, marca el actuador como `Pendiente` en la caché, publica el comando por MQTT y notifica `actuador` (pendiente = true).
4. Registra un `EventoSistema`: `AccionManual` (con usuario, RN-10) o `AccionAutomatica` (con regla y valor, RN-05) o `RiegoProgramado`.
5. Guarda en la caché el `OrigenEncendido` y la `DuracionObjetivo`:
   - riego automático → `DuracionRiegoMin` del perfil
   - riego manual → `DuracionMaximaRiegoManualMin` (RN-14)
   - riego programado → duración del programa

### 5.5 `SupervisorService : BackgroundService` (cada 1 s, con `PeriodicTimer`)

- **Desconexión (RF-18, RN-19):** si `AhoraUtc − UltimaLecturaUtc > SegundosSinLecturasParaDesconexion` y el estado es `EnLinea`, cambia a `Desconectada`, notifica `estadoZona` y registra un evento. En la fase 5 también crea una alerta de desconexión.
- **Timeout de comandos (RF-30):** un comando pendiente con más de `SegundosTimeoutComando` se limpia (el actuador queda en su último estado confirmado) y se notifica `comandoFallido` con un mensaje en español. En la fase 5 también crea una alerta `ComandoNoConfirmado` (RF-38).
- **Fin de riego (RN-07, RN-14, RF-31):** si el riego está encendido y `AhoraUtc − EncendidoDesdeUtc ≥ DuracionObjetivo`, envía `apagar` con el mismo origen. Aplica aunque la zona haya pasado a Manual, como protección.
- **Riego programado (fase 6, HU-22):** si la hora local de Costa Rica alcanza `HoraLocal`, `UltimaEjecucionFechaLocal` es distinta de hoy, la zona está en modo **Automático** y **EnLinea**, y el riego está apagado, entonces envía `encender` con origen `Programada` y actualiza `UltimaEjecucionFechaLocal`.

### 5.6 `EvaluadorAlertas` (clase pura, RF-36, RN-15, RN-16) y `ServicioAlertas` (RF-37 a RF-39, RN-17 a RN-19)

- **Fuera de rango:** para cada variable se compara con su mín y máx del perfil.
  - `desviacion = valor < min ? min − valor : valor − max`
  - **Crítica** si la desviación es mayor que `DesviacionCriticaTemperaturaC` (temperatura) o mayor que `DesviacionCriticaHumedadPts` (humedades). En los demás casos, **Advertencia**. La luz siempre es **Advertencia**, porque RN-16 no define una severidad crítica para ella.
- **Deduplicación (RN-17):** si ya existe una alerta **Activa** con la misma (Zona, Tipo, Variable o Actuador), no se crea otra. Si la nueva severidad es mayor, se **eleva** la severidad de la alerta existente y se actualiza el valor.
- **Cierre (RN-18):** las alertas de fuera de rango y de comando no confirmado solo se cierran cuando un usuario las atiende. Las de desconexión se cierran solas al volver la conexión, con el comentario "Cerrada automáticamente al restablecerse la conexión".
- Cada alerta nueva registra un evento `AlertaGenerada` y notifica `alertasActivas` (el total) y `evento`.

### 5.7 `NotificadorTiempoReal` y `InvernaderoHub`

- Hub: `InvernaderoHub` en `/hubs/invernadero`, con `[Authorize]`. No expone métodos para los clientes.
- `NotificadorTiempoReal` envuelve `IHubContext<InvernaderoHub>` y envía estos eventos a todos los clientes:

| Evento | Payload |
|---|---|
| `lectura` | `{ zonaId, fechaLocal, temperatura, humedadAire, humedadSuelo, luz, fueraDeRango: { temperatura, humedadAire, humedadSuelo, luz } }` |
| `estadoZona` | `{ zonaId, conexion, modo }` |
| `actuador` | `{ zonaId, tipo, encendido, pendiente }` |
| `evento` | `{ fechaLocal, zonaId, zonaNombre, descripcion }` |
| `alertasActivas` | `{ total }` |
| `comandoFallido` | `{ zonaId, tipo, mensaje }` |

- El cliente JS (`wwwroot/js/panel.js`, `zona.js`) usa `withAutomaticReconnect()` y muestra un indicador discreto de "Reconectando…".

### 5.8 `ServicioEventos`

`RegistrarAsync(tipo, descripcion, zonaId?, usuarioId?, actuador?, accion?, regla?, valor?)`. Guarda el evento y notifica `evento`. La descripción se escribe en lenguaje natural, por ejemplo `"Sistema encendió RIEGO en Zona 3 · Fresa: humedad del suelo 28 % < mínimo 35 %"`.

---

## 6. Autenticación y autorización (M1)

- `AddAuthentication(CookieAuthenticationDefaults...)` con `LoginPath = "/Login"`, `AccessDeniedPath = "/AccesoDenegado"`, `SlidingExpiration`, `ExpireTimeSpan = 30 min`, `HttpOnly`, `SameSite=Strict`.
- `FallbackPolicy` que exige un usuario autenticado (RNF-10). `/Login` y `/AccesoDenegado` llevan `[AllowAnonymous]`.
- Convención: la carpeta `Pages/Admin` requiere el rol `Administrador` (`AuthorizeFolder("/Admin", "SoloAdministrador")`), lo que cumple RNF-11.
- Claims: `NameIdentifier` (Id), `Name` (Nombre), `Email`, `Role`.
- Login: busca el correo en minúsculas y verifica `Activo` y el hash. Si algo falla, muestra un mensaje genérico (HU-01.2). Registra un evento `InicioSesion`.
- Logout por POST. Se agregan headers `Cache-Control: no-store` en las páginas autenticadas para que "atrás" no muestre datos (HU-02.2).
- Cambiar contraseña (RF-05, HU-21): pide la contraseña actual; la nueva debe tener al menos 8 caracteres.
- RN-22: no permitir desactivar (ni cambiar a Operador) al último Administrador activo.

---

## 7. Pantallas (7 + auxiliares)

Layout común: barra superior con el nombre del sistema, un menú de un nivel (los enlaces de Admin solo se ven con ese rol), un **badge de alertas activas** (RF-42) y un menú de usuario con "Cambiar contraseña" y "Cerrar sesión". Se usa Bootstrap 5 con una paleta corta: verde (normal/marca), gris (texto), ámbar (advertencia) y rojo (crítico). Cada estado lleva **ícono + texto** (RNF-05).

| # | Ruta | Rol | Contenido | RF / HU |
|---|---|---|---|---|
| 1 | `/Login` | Anónimo | Correo, contraseña y botón Entrar. | RF-01, HU-01 |
| 2 | `/` (Panel) | Todos | Una tarjeta por zona activa con las 4 variables (ícono + valor + unidad), valores fuera de rango resaltados, estado de conexión, modo con interruptor, 3 botones de actuador (Encendido / Apagado / Pendiente…) y el perfil. Debajo, los **últimos 10 eventos**. | RF-20 a RF-24, RF-26, RF-27, HU-08, HU-10, HU-11 |
| 3 | `/Zonas/Detalle/{id}` | Todos | 4 gráficas Chart.js de 24 h (una por variable) con líneas punteadas de mín/máx del perfil; controles y modo; datos del perfil; últimos eventos de la zona; sección "Riegos programados" (fase 6). | RF-23, RF-25, HU-09, HU-22 |
| 4 | `/Alertas` | Todos | Filtros (zona, estado, desde, hasta); tabla con severidad, tipo, zona, variable, valor, umbral, fecha y estado; botón "Atender" que abre un modal con comentario opcional. | RF-40, RF-41, HU-18 |
| 5 | `/Reportes` | Todos (CSV solo Admin) | Pestaña **Historial**: zona, variable y rango de fechas, con gráfica y botón "Exportar CSV" (Admin). Pestaña **Resumen**: periodo, y por zona promedio/mín/máx por variable, minutos de riego, cantidad de alertas y **litros estimados**. | RF-43 a RF-45, HU-19, HU-20, HU-23 |
| 6 | `/Admin/ZonasPerfiles` | Administrador | Dos tablas (Zonas y Perfiles) con crear/editar en subpáginas o modales; activar/desactivar zona; asignar perfil; caudal. | RF-06 a RF-12, HU-05 a HU-07 |
| 7 | `/Admin/Usuarios` | Administrador | Lista, crear, editar (nombre, correo, rol), activar/desactivar, restablecer contraseña inicial. | RF-03, RF-04, HU-03, HU-04 |
| — | `/Cuenta/CambiarContrasena` | Todos | Página auxiliar. | RF-05, HU-21 |
| — | `/AccesoDenegado` | Todos | Página auxiliar (403). | RNF-11 |

**Acciones desde el Panel y el Detalle:** handlers POST `OnPostComandoAsync(zonaId, actuador, accion)` y `OnPostModoAsync(zonaId, modo)`, que devuelven `JsonResult` y se llaman con `fetch` + `RequestVerificationToken`. Pueden usarlos el Operador y el Administrador. Los controles se deshabilitan si la zona está Desconectada o si el actuador está Pendiente.

**Gráficas y rendimiento (RNF-04, RNF-08):**
- 24 h: se agregan en C# en **cubetas de 5 min** (promedio), unos 288 puntos por variable.
- Rango del historial: ≤ 2 días → cubetas de 5 min; > 2 días → cubetas de 1 h.
- El Panel carga el estado inicial desde la caché (no desde la BD) para responder rápido.

**CSV (RF-43, nota N2):** columnas `FechaHoraCostaRica, Zona, Temperatura, HumedadAire, HumedadSuelo, Luz`, en UTF-8 con BOM (para que Excel muestre bien las tildes), separador coma y punto decimal.

---

## 8. Simulador (`Invernadero.Simulador`, M9)

Aplicación de consola .NET 10 que referencia `Invernadero.Compartido` y usa MQTTnet 5.x. Tiene su propio `appsettings.json`:

```json
{
  "Mqtt": { "Host": "broker.hivemq.com", "Puerto": 1883, "PrefijoTopics": "fidelitas-sc935-invernadero" },
  "IntervaloSegundos": 5,
  "Dispositivos": [
    { "DispositivoId": "sim-zona2", "TempBase": 20, "HumAireBase": 72, "HumSueloInicial": 62, "LuzPico": 900 },
    { "DispositivoId": "sim-zona3", "TempBase": 22, "HumAireBase": 68, "HumSueloInicial": 55, "LuzPico": 850 }
  ]
}
```

**Comportamiento por dispositivo** (cada `IntervaloSegundos`):
- **Temperatura:** `TempBase + 5·sin(ciclo diario según la hora de Costa Rica, con pico a las 14:00) + ruido(±0.3)`. Si la ventilación está encendida, baja 0.3 °C por tick respecto a la tendencia (hasta −6 °C).
- **Humedad del aire:** se mueve en sentido inverso a la temperatura alrededor de `HumAireBase`, con ruido de ±1.
- **Humedad del suelo:** baja 0.15 puntos por tick (0.3 si la temperatura pasa de 28 °C). Si el riego está encendido, sube 1.5 por tick. Se limita a 0–100.
- **Luz:** curva de día (cerca de 20 lx de noche y `LuzPico` al mediodía) con ruido. **La lámpara de crecimiento no modifica la lectura**, porque el sensor mide luz natural. Así se evita que la regla RN-09 encienda y apague sin parar.
- **Comandos:** se suscribe a sus topics de comandos. Al recibir uno, aplica el cambio y publica `estado` con el `comandoId` después de un retraso aleatorio de 300 a 800 ms. También publica `estado` al conectarse y cada 30 s.
- **Reconexión:** igual que la web (reintento cada 5 s).

**Escenarios de prueba por teclado** (se aplican al dispositivo seleccionado):

| Tecla | Acción |
|---|---|
| `2` / `3` | Seleccionar sim-zona2 / sim-zona3 |
| `C` | **Calor extremo**: +12 °C durante 2 minutos |
| `S` | **Sequía**: la humedad del suelo baja 3 puntos por tick hasta 15 % |
| `D` | **Desconectar / reconectar**: deja de publicar (prueba de RN-19) |
| `F` | **Fallo de confirmación**: ignora los comandos (prueba de RF-30 y RF-38) |
| `N` | Volver a normal |
| `Q` | Salir |

La consola muestra una línea por tick con los valores publicados y el estado de los actuadores de cada dispositivo.

---

## 9. Firmware ESP32 en Wokwi (`firmware/esp32-zona1/`, RF-46, RF-47)

Archivos: `sketch.ino`, `diagram.json`, `libraries.txt` y `README.md` (con los pasos para pegarlo en wokwi.com). El firmware **no se compila localmente**: se prueba en Wokwi.

**Placa:** `wokwi-esp32-devkit-v1`.

| Elemento | Parte de Wokwi | Pin ESP32 |
|---|---|---|
| Temperatura + humedad del aire | `wokwi-dht22` | GPIO 15 |
| Humedad del suelo | `wokwi-potentiometer` | GPIO 34 (ADC1) |
| Luz | `wokwi-photoresistor-sensor` (salida AO) | GPIO 35 (ADC1) |
| Riego | `wokwi-relay-module` + LED azul | GPIO 26 |
| Ventilación | `wokwi-relay-module` + LED verde | GPIO 27 |
| Iluminación | LED amarillo + resistencia 220 Ω | GPIO 25 |

- **Se usan pines ADC1 (32–39)**, porque el ADC2 no funciona mientras el WiFi está activo.
- `libraries.txt`: `PubSubClient`, `ArduinoJson`, `DHT sensor library for ESPx`.
- WiFi: `WiFi.begin("Wokwi-GUEST", "", 6);`
- Constantes al inicio del sketch: `MQTT_HOST`, `MQTT_PORT`, `PREFIJO`, `DISPOSITIVO_ID = "esp32-zona1"`, `INTERVALO_MS = 5000`.
- ClientId: `"esp32-zona1-" + 4 hex aleatorios`. `mqtt.setBufferSize(512)`.
- Reconexión **no bloqueante** cada 5 s. Al conectar, se suscribe a su topic de comandos y publica `estado` (comandoId null).
- Cada 5 s:
  - lee el DHT22 (si lee NaN, no publica ese ciclo)
  - convierte el potenciómetro 0–4095 a 0–100 %
  - convierte la LDR a lux con la fórmula de la documentación de Wokwi (GAMMA 0.7, RL10 50), adaptada a 3.3 V y 12 bits
  - publica la lectura
- Callback de comando: parsea con ArduinoJson, cambia el pin correspondiente y publica `estado` con el `comandoId`. También publica `estado` cada 30 s.
- Imprime por `Serial` cada lectura publicada y cada comando recibido, para la demo.

---

## 10. Pruebas (xUnit)

Paquetes adicionales permitidos en `Invernadero.Tests`: `Microsoft.AspNetCore.Mvc.Testing`, `Microsoft.EntityFrameworkCore.Sqlite` y `Microsoft.Extensions.TimeProvider.Testing` (para `FakeTimeProvider`).

| Clase de prueba | Casos mínimos |
|---|---|
| `ValidadorLecturasTests` | JSON inválido; campo faltante; dispositivo no coincide; zona inexistente o inactiva; cada variable en el límite exacto y fuera de él (RN-03, RN-23). |
| `MotorReglasTests` | Modo Manual → sin decisiones; riego enciende bajo el mínimo; riego no enciende dentro de la espera; actuador pendiente → sin decisión; ventilación: enciende a 30.1 con máx 30, sigue encendida a 28.5, apaga a 28.0; luz: no enciende fuera de franja, apaga fuera de franja, apaga al llegar a mín + 100. Se usa `FakeTimeProvider` o una hora inyectada. |
| `EvaluadorAlertasTests` | Advertencia vs Crítica en los límites (5 °C y 15 pts); luz siempre Advertencia; valor dentro de rango → sin alerta. |
| `ServicioAlertasTests` (SQLite en memoria) | Sin duplicados (RN-17); elevación de severidad; cierre automático de desconexión (RN-19). |
| `SeguridadTests` (`WebApplicationFactory`) | Anónimo → redirige a /Login; Operador en /Admin/Usuarios → 403; hash de contraseña válido; usuario desactivado no inicia sesión; no se puede desactivar al último administrador. |
| `ReportesTests` | Promedio/mín/máx; minutos de riego desde `PeriodoRiego`; litros = minutos × caudal. |

Las pruebas usan **nombres descriptivos en español** que citan el ID, por ejemplo `RiegoSeEnciende_CuandoSueloBajoMinimo_RN07`.
