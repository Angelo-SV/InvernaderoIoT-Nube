# Invernadero Inteligente con IoT

Proyecto final del curso **SC-935 Ingeniería del Software** (Universidad Fidélitas), tema "Desarrollo de Aplicaciones con IoT".

Sistema web que **monitorea y controla un invernadero de 3 zonas**. Cada zona tiene 4 sensores (temperatura,
humedad del aire, humedad del suelo y luz) y 3 actuadores (riego, ventilación e iluminación). Los dispositivos son
simulados: la **Zona 1** es un ESP32 en [Wokwi](https://wokwi.com) y las **Zonas 2 y 3** las alimenta un simulador de consola.

> Estado: **completo (Fases 0 a 7)** y **publicado en Azure App Service**. Ver `docs/PLAN_DE_FASES.md`,
> `docs/TRAZABILIDAD.md` y `docs/DESPLIEGUE_AZURE.md`.

## Pruébalo en línea

**https://invernadero-iot-angelo.azurewebsites.net**

| Correo | Contraseña | Rol |
|---|---|---|
| `demo@invernadero.local` | `DemoInvernadero2026` | Operador |

- Con el rol **Operador** puede ver el panel en tiempo real, el detalle de cada zona, las alertas y los reportes,
  cambiar el modo de una zona y encender o apagar actuadores. La administración (usuarios, zonas y perfiles) es
  solo del Administrador, que no es una cuenta pública.
- Los datos vienen de dispositivos simulados (el simulador de consola y el ESP32 en Wokwi). Si al entrar las
  zonas aparecen como "Desconectada" o "Sin datos", es porque los simuladores no están encendidos en ese momento;
  el historial, las alertas y los reportes anteriores siguen disponibles.
- Esta versión publicada usa su propio prefijo MQTT (`fidelitas-sc935-invernadero-nube`) y corre en un servidor
  Linux de Azure (plan B1, región West US 3). Cómo se desplegó, paso a paso y con los problemas que hubo:
  [`docs/DESPLIEGUE_AZURE.md`](docs/DESPLIEGUE_AZURE.md).

## Cómo funciona

```
 ESP32 en Wokwi (Zona 1) ─┐                         ┌─> SQLite (lecturas, alertas, eventos…)
                          ├─ MQTT ─> broker.hivemq ─┤
 Simulador (Zonas 2 y 3) ─┘   <── comandos ───────  └─> App web (ASP.NET Core) ─ SignalR ─> navegador
```

1. Los dispositivos publican una **lectura cada 5 s** en `fidelitas-sc935-invernadero-nube/{dispositivo}/lecturas`.
2. La web la **valida y guarda**, evalúa **alertas** y, si la zona está en **Automático**, las **reglas** (riego,
   ventilación, luz).
3. Si una regla o un usuario decide cambiar un actuador, la web publica un **comando**. El dispositivo lo aplica y responde
   con su **estado**.
4. Todo cambio se envía al navegador **en tiempo real**, sin recargar la página.

## Requisitos

| Qué | Para qué | Cómo comprobarlo |
|---|---|---|
| Windows 10 u 11 | Sistema operativo del proyecto | — |
| [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) | Compilar y ejecutar | `dotnet --version` → `10.0.x` |
| Git | Clonar el repositorio | `git --version` |
| Internet | Usar el broker MQTT público `broker.hivemq.com` | — |
| Un navegador actual (Chrome, Edge o Firefox) | Usar el sistema | — |
| Cuenta gratuita en [wokwi.com](https://wokwi.com) | Solo para la Zona 1 (opcional) | — |

No hace falta instalar SQL Server, Docker ni Node.js: la base de datos es un archivo SQLite que se crea solo.

## Instalación y primera ejecución (unos 10 minutos)

Abra una terminal (PowerShell) y ejecute:

```powershell
git clone https://github.com/Angelo-SV/InvernaderoIoT-Nube.git
cd InvernaderoIoT-Nube
dotnet build        # compila toda la solución; debe terminar con "0 Errores"
dotnet test         # ejecuta ~300 pruebas automáticas; deben pasar todas
```

**1. Levante la aplicación web** (deje esta terminal abierta):

```powershell
dotnet run --project src/Invernadero.Web
```

Cuando vea `Now listening on: http://localhost:5209` y `Conectado al broker MQTT…`, abra
**http://localhost:5209** e inicie sesión con un usuario de prueba:

| Correo | Contraseña | Rol |
|---|---|---|
| `admin@invernadero.local` | `Admin123!` | Administrador |
| `operador@invernadero.local` | `Operador123!` | Operador |

> Estos dos usuarios **solo existen en su PC** (ambiente *Development*, el que usa `dotnet run`). La versión
> publicada corre en *Production*, donde no se crean: ahí el Administrador tiene una contraseña privada que se
> configura en Azure, y la única cuenta pública es la del usuario demo de "Pruébalo en línea".

Verá el **Panel** con las 3 zonas en "Sin datos": todavía ningún dispositivo está enviando lecturas.

**2. Levante el simulador** en **otra** terminal:

```powershell
dotnet run --project src/Invernadero.Simulador
```

A los pocos segundos, las **Zonas 2 y 3** pasan a **En línea** y sus valores cambian cada 5 s, sin recargar la página.

**3. (Opcional) Levante la Zona 1 en Wokwi:** siga `firmware/esp32-zona1/README.md`. En unos 5 minutos la Zona 1
también queda En línea. Si no tiene tiempo para Wokwi, vea "Sin Wokwi" en **Solución de problemas**.

Para detener la web o el simulador, presione `Ctrl+C` en su terminal. En el simulador también sirve la tecla `Q`.

## Qué puede hacer cada rol

| Pantalla | Ruta | Operador | Administrador |
|---|---|---|---|
| Inicio de sesión | `/Login` | ✔ | ✔ |
| **Panel**: una tarjeta por zona en tiempo real, con controles Encender/Apagar, modo Automático/Manual y los últimos 10 eventos | `/` | ✔ | ✔ |
| **Detalle de zona**: gráficas de 24 h con los límites del perfil, controles, eventos de la zona y riegos programados | `/Zonas/Detalle/{id}` | ✔ | ✔ |
| **Alertas**: activas e históricas, con filtros por zona, estado y fechas, y el botón "Atender" con un comentario | `/Alertas` | ✔ | ✔ |
| **Reportes**: historial por fechas (gráfica) y resumen por zona (promedios, riego, alertas, agua) | `/Reportes` | ✔ | ✔ |
| Exportar CSV del historial | `/Reportes` | — | ✔ |
| **Usuarios**: crear, editar, activar/desactivar y restablecer contraseña | `/Admin/Usuarios` | — (403) | ✔ |
| **Zonas y perfiles**: zonas (dispositivo, perfil, caudal) y perfiles de cultivo (rangos, riego) | `/Admin/ZonasPerfiles` | — (403) | ✔ |
| Cambiar la propia contraseña (menú del usuario) | `/Cuenta/CambiarContrasena` | ✔ | ✔ |

La sesión expira tras 30 minutos sin uso. Todas las fechas se muestran en **hora de Costa Rica**.

### Reglas automáticas (zonas en modo Automático)

- **Riego:** se enciende si el suelo está bajo el mínimo del perfil. Dura lo que diga el perfil (2 min por defecto)
  y no se repite antes del tiempo de espera (15 min).
- **Ventilación:** se enciende sobre el máximo de temperatura y se apaga 2 °C por debajo del máximo.
- **Iluminación:** se enciende si falta luz, solo de 06:00 a 18:00. Se apaga fuera de esa franja o con el mínimo + 100 lx.
- **Riego manual:** se apaga solo a los 10 minutos como máximo.
- **Comandos:** si el dispositivo no confirma uno en 10 s, se muestra como fallido y se genera una alerta.
- **Modo Manual:** las reglas no actúan, pero las alertas siguen funcionando.
- **Riegos programados:** se crean desde el Detalle de zona (hora y duración). Se ejecutan solo con la zona en
  Automático y En línea, dentro de los 5 minutos siguientes a su hora; si no, quedan como "omitidos" en la bitácora.

### Alertas

- **Fuera de rango:** son de **Advertencia**; pasan a **Crítica** si el valor se aleja más de 5 °C o 15 puntos de humedad
  del límite. La luz solo se evalúa de 06:00 a 18:00.
- **Zona desconectada** (60 s sin lecturas): **Crítica**. Se cierra sola cuando la zona vuelve.
- **Comando no confirmado:** **Advertencia**.
- Hay **una sola alerta activa por zona y variable**. El encabezado muestra cuántas alertas activas hay.

## Simulador (Zonas 2 y 3)

Publica una lectura por dispositivo cada 5 s y responde a los comandos como un dispositivo real.
Con la ventana del simulador activa, use estas teclas:

| Tecla | Acción |
|---|---|
| `2` / `3` | Seleccionar `sim-zona2` / `sim-zona3` (las teclas siguientes afectan a la zona seleccionada) |
| `C` | Calor extremo: +12 °C durante 2 minutos (genera alerta y, en Automático, enciende la ventilación) |
| `S` | Sequía: el suelo baja 3 puntos por lectura hasta 15 % (en Automático, se activa el riego) |
| `D` | Desconectar o reconectar (deja de publicar; a los 60 s la zona queda Desconectada) |
| `F` | Fallo de confirmación: ignora los comandos (a los 10 s el comando aparece como fallido) |
| `N` | Volver a normal |
| `Q` | Salir |

## Configuración

Todo se configura en `src/Invernadero.Web/appsettings.json`, sin tocar el código:

| Sección | Qué contiene |
|---|---|
| `ConnectionStrings:Invernadero` | Archivo de la base de datos (`invernadero.db`) |
| `Mqtt` | Broker (`Host`, `Puerto`), `PrefijoTopics` y segundos entre reintentos de conexión |
| `Reglas` | Histéresis, franja de luz, duración máxima del riego manual, segundos para desconexión y para comandos, umbrales de alerta crítica, ventana de riego programado |
| `Invernadero` | Zona horaria, minutos de sesión, modo WAL de SQLite y (solo en Production) el usuario demo |

En **Production** (Azure) se suman `appsettings.Production.json` (WAL apagado y usuario demo) y variables de entorno
que no van en el repositorio, como la contraseña inicial del Administrador (`Invernadero__ContrasenaAdminInicial`)
y la ruta de la base de datos (`ConnectionStrings__Invernadero`). Ver `docs/DESPLIEGUE_AZURE.md`.

El simulador tiene su propio `src/Invernadero.Simulador/appsettings.json` (broker, prefijo, intervalo y dispositivos).
El ESP32 tiene sus constantes al inicio de `firmware/esp32-zona1/sketch.ino`.
**El broker y el prefijo deben ser iguales en los tres.**

## Solución de problemas

| Problema | Solución |
|---|---|
| `dotnet` no se reconoce, o `dotnet --version` no muestra `10.0.x` | Instale el .NET SDK 10 y abra una terminal nueva. |
| `dotnet build` falla con "el proceso no puede obtener acceso al archivo" o "being used by another process" | La web o el simulador siguen abiertos. Deténgalos con `Ctrl+C` o con `Get-Process Invernadero.Web, Invernadero.Simulador \| Stop-Process` y compile de nuevo. |
| "address already in use" en el puerto 5209 | Ya hay otra copia de la web abierta: ciérrela, o use otro puerto con `dotnet run --project src/Invernadero.Web --urls http://localhost:5300`. |
| Las zonas siguen en "Sin datos" | Revise que el simulador diga `Conectado a broker.hivemq.com`, y que el broker y el prefijo sean iguales en la web y en el simulador. |
| El broker público no responde | Cambie `Mqtt:Host` a otro broker público, por ejemplo `test.mosquitto.org`, en los `appsettings.json` de la web y del simulador y en `MQTT_HOST` del sketch. |
| Mis zonas reciben datos "extraños" | El broker es público. Cambie `PrefijoTopics` por uno propio (por ejemplo, agregue sus iniciales) en los tres lugares. |
| Wokwi no conecta al WiFi o al broker | Revise que el sketch use la red `Wokwi-GUEST`. Detenga la simulación y vuelva a iniciarla. |
| **Sin Wokwi**: quiero ver la Zona 1 con datos | Agregue `{ "DispositivoId": "esp32-zona1", "TempBase": 24, "HumAireBase": 65, "HumSueloInicial": 58, "LuzPico": 1200 }` a la lista `Dispositivos` del `appsettings.json` del simulador. La tecla `1` la selecciona. |
| Quiero empezar con la base de datos limpia | Detenga la web y borre `src/Invernadero.Web/invernadero.db`, `invernadero.db-shm` e `invernadero.db-wal`. Al arrancar se crean de nuevo con los datos iniciales (3 zonas, 3 perfiles y 2 usuarios). |
| El CSV se abre en Excel con todo en una sola columna | El archivo usa coma como separador y punto decimal, y Excel en español espera punto y coma. En Excel use **Datos → Desde el texto/CSV**, elija el archivo, seleccione **Delimitador: Coma** y **Cargar**. En **Archivo → Opciones → Avanzadas** puede indicar el punto como separador decimal. |
| Quiero usar HTTPS en desarrollo | Ejecute una vez `dotnet dev-certs https --trust` y luego `dotnet run --project src/Invernadero.Web --launch-profile https` (https://localhost:7023). |

## Pruebas

```powershell
dotnet test                                             # todas las pruebas (~300)
dotnet test --filter "Categoria!=Rendimiento"           # sin las pruebas de rendimiento (~155 000 lecturas)
dotnet test --filter "FullyQualifiedName~AlertasWeb"    # solo una clase de pruebas
```

- **Pruebas unitarias:** clases puras como `MotorReglas`, `EvaluadorAlertas`, `ValidadorLecturas` y `CalculadoraRiego`.
- **Pruebas de servicios:** usan SQLite en memoria y un reloj simulado.
- **Pruebas de integración:** levantan la web completa (`WebApplicationFactory`).
- **Trazabilidad:** `docs/TRAZABILIDAD.md` indica qué prueba o evidencia cubre cada HU, RF y RNF.

## Herramienta opcional: MQTT Explorer

[MQTT Explorer](https://mqtt-explorer.com) (gratuito) muestra los mensajes y permite publicar a mano, por ejemplo un JSON
inválido para comprobar que la web lo descarta. Conéctese a `broker.hivemq.com`, puerto `1883`, y revise el tema
`fidelitas-sc935-invernadero-nube/#`.

## Estructura del repositorio

```
src/Invernadero.Web/          App principal: Razor Pages, SignalR, servicios en segundo plano, EF Core + SQLite
  Pages/                      Pantallas (.cshtml + PageModel)
  Servicios/                  Lógica de negocio (reglas, alertas, comandos, reportes) y servicios de fondo
  Datos/ Dominio/ Mqtt/       Base de datos, entidades y conexión MQTT
  wwwroot/js/                 Tiempo real (SignalR) y gráficas (Chart.js)
src/Invernadero.Compartido/   Mensajes MQTT y topics, compartidos por la web y el simulador
src/Invernadero.Simulador/    Consola que simula las Zonas 2 y 3
tests/Invernadero.Tests/      Pruebas xUnit
firmware/esp32-zona1/         Sketch del ESP32 para Wokwi
docs/                         Requerimientos, especificación, plan de fases, trazabilidad, guion de demo y capturas
```

## Documentación

| Documento | Contenido |
|---|---|
| `docs/REQUERIMIENTOS.md` | RF, RNF, reglas de negocio e historias de usuario (IDs oficiales) |
| `docs/ESPECIFICACION_TECNICA.md` | Arquitectura, MQTT, modelo de datos, servicios y pantallas |
| `docs/PLAN_DE_FASES.md` | Fases de implementación |
| `docs/TRAZABILIDAD.md` | Cada requerimiento con su prueba o evidencia, y las mediciones de rendimiento |
| `docs/DESPLIEGUE_AZURE.md` | Cómo se publicó en Azure App Service desde cero: comandos, región, cuota, MFA, costos y problemas resueltos |
| `docs/GUION_DEMO.md` | Guion de la demostración de 5 minutos |
| `docs/capturas/` | Capturas de cada pantalla |
| `docs/Manual_de_usuario.docx` | Manual de usuario en Word, con capturas, para quien usa el sistema por primera vez |
| `docs/Guia_del_codigo.docx` | Guía en Word que explica qué hace cada parte del código (web, simulador y firmware) |
| `docs/Guia_Wokwi_ESP32.docx` | Guía en Word de la Zona 1: qué es el ESP32 y Wokwi, el circuito, los sensores, el código del firmware y la automatización |
| `docs/Guia_Simulador.docx` | Guía en Word del simulador de las Zonas 2 y 3: cómo calcula sus lecturas, cómo responde a los comandos, los escenarios de prueba y su código |

## Librerías de terceros

- **Servidor (NuGet):** MQTTnet 5, Entity Framework Core 10 con SQLite.
- **Pruebas:** xUnit, `Microsoft.AspNetCore.Mvc.Testing` y `Microsoft.Extensions.TimeProvider.Testing`.
- **Navegador:** copias locales en `src/Invernadero.Web/wwwroot/lib/`, sin CDN:
  - Bootstrap 5, jQuery y jQuery Validation (de la plantilla);
  - Bootstrap Icons 1.13.1;
  - Chart.js 4.5.1;
  - `@microsoft/signalr` 10.0.11.
- **Firmware:** PubSubClient, ArduinoJson y DHT sensor library for ESPx.
