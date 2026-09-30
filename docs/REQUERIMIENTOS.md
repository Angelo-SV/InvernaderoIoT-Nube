# Requerimientos — Invernadero Inteligente con IoT

Fuente oficial: documento "Resumen Propuesta Invernadero Inteligente" del equipo. Los IDs son oficiales y deben citarse en código, commits y pruebas.
La columna **Fase** indica en qué fase de `docs/PLAN_DE_FASES.md` se implementa.

## Módulos

| # | Módulo | Qué incluye |
|---|---|---|
| M1 | Autenticación y usuarios | Inicio y cierre de sesión, 2 roles, gestión de usuarios. |
| M2 | Zonas y perfiles de cultivo | Registro de zonas, perfiles con rangos ideales, asignación. |
| M3 | Ingesta de datos IoT | Recepción MQTT, validación, almacenamiento, detección de desconexión. |
| M4 | Monitoreo en tiempo real | Panel con tarjetas por zona y detalle con gráficas. |
| M5 | Control de actuadores | Encendido/apagado manual y modo Automático/Manual. |
| M6 | Motor de reglas | Riego, ventilación e iluminación automáticos. |
| M7 | Alertas | Alertas por valores fuera de rango y desconexión; atención de alertas. |
| M8 | Historial y reportes | Consultas por fecha, exportación CSV, resumen por zona. |
| M9 | Dispositivo y simulador | Firmware del ESP32 en Wokwi y programa simulador de las zonas 2 y 3. |

## Requerimientos funcionales

| ID | Módulo | Descripción | Fase |
|---|---|---|---|
| RF-01 | M1 | Iniciar sesión con correo y contraseña y cerrar sesión. | 2 |
| RF-02 | M1 | Restringir pantallas y acciones según el rol (Administrador u Operador). | 2 |
| RF-03 | M1 | El Administrador crea usuarios (nombre, correo, rol y contraseña inicial) y edita los datos y el rol de un usuario. | 2 |
| RF-04 | M1 | El Administrador activa o desactiva usuarios (no se eliminan). | 2 |
| RF-05 | M1 | Cada usuario puede cambiar su propia contraseña. | 2 |
| RF-06 | M2 | Registrar zonas (nombre, descripción, identificador del dispositivo y perfil de cultivo). | 2 |
| RF-07 | M2 | Editar los datos de una zona. | 2 |
| RF-08 | M2 | Activar o desactivar una zona (una zona inactiva no se muestra ni se evalúa). | 2 |
| RF-09 | M2 | Crear perfiles de cultivo con rangos mínimo y máximo de temperatura, humedad del aire, humedad del suelo y luz. | 2 |
| RF-10 | M2 | Editar perfiles de cultivo. | 2 |
| RF-11 | M2 | Asignar un perfil de cultivo a una zona. | 2 |
| RF-12 | M2 | Configurar por perfil la duración del riego y el tiempo de espera entre riegos. | 2 |
| RF-13 | M3 | Conectarse al broker MQTT y recibir las lecturas de todas las zonas. | 1 |
| RF-14 | M3 | Validar el formato y los rangos físicos de cada lectura; descartar lecturas inválidas. | 1 |
| RF-15 | M3 | Guardar cada lectura válida con zona, fecha y hora, y valores medidos. | 1 |
| RF-16 | M3 | El sistema debe identificar el dispositivo que originó la medición. | 1 |
| RF-17 | M3 | Recibir y guardar el estado real de los actuadores que reporta el dispositivo. | 1 |
| RF-18 | M3 | Marcar una zona como Desconectada si no envía lecturas durante 60 segundos. | 3 |
| RF-19 | M3 | Reconectarse automáticamente al broker si se pierde la conexión. | 1 |
| RF-20 | M4 | Mostrar un panel con una tarjeta por zona: valores actuales, estado de conexión, modo de operación y estado de actuadores. | 3 |
| RF-21 | M4 | Actualizar el panel en tiempo real sin recargar la página. | 3 |
| RF-22 | M4 | Resaltar con color e ícono los valores fuera del rango del perfil. | 3 |
| RF-23 | M4 | Mostrar el detalle de una zona con gráficas de las últimas 24 horas. | 3 |
| RF-24 | M4 | Mostrar en el panel los últimos 10 eventos del sistema. | 3 |
| RF-25 | M4 | El sistema debe mostrar gráficos históricos de las variables. | 3 y 6 |
| RF-26 | M5 | Encender o apagar manualmente el riego, la ventilación y la iluminación de una zona. | 4 |
| RF-27 | M5 | Cambiar el modo de una zona entre Automático y Manual. | 4 |
| RF-28 | M5 | El operador debe poder activar/desactivar manualmente el riego, la ventilación y la iluminación. *(Ver nota N1.)* | 4 |
| RF-29 | M5 | Enviar los comandos al dispositivo mediante MQTT. | 4 |
| RF-30 | M5 | Mostrar el actuador como Pendiente hasta que el dispositivo confirme; si no confirma en 10 s, informar el fallo. | 4 |
| RF-31 | M5 | Apagar automáticamente un riego manual al cumplir la duración máxima permitida. | 4 |
| RF-32 | M6 | Evaluar las reglas automáticas con cada lectura recibida de zonas en modo Automático. | 4 |
| RF-33 | M6 | Activar y desactivar el riego según la humedad del suelo. | 4 |
| RF-34 | M6 | Activar y desactivar la ventilación según la temperatura, con margen de histéresis. | 4 |
| RF-35 | M6 | Activar y desactivar la iluminación según el nivel de luz y la franja horaria. | 4 |
| RF-36 | M7 | Generar una alerta cuando una variable sale del rango del perfil, con severidad Advertencia o Crítica. | 5 |
| RF-37 | M7 | Generar una alerta cuando una zona queda desconectada. | 5 |
| RF-38 | M7 | Generar una alerta cuando un comando no es confirmado por el dispositivo. | 5 |
| RF-39 | M7 | Evitar alertas duplicadas: una sola alerta activa por zona y variable. | 5 |
| RF-40 | M7 | Listar alertas activas e históricas con filtros por zona, estado y fecha. | 5 |
| RF-41 | M7 | Marcar una alerta como atendida, con comentario opcional. | 5 |
| RF-42 | M7 | Mostrar en el encabezado el número de alertas activas. | 5 |
| RF-43 | M8 | Consultar el historial de lecturas de una zona por rango de fechas, en gráfica. *(Incluye exportación CSV, ver nota N2.)* | 6 |
| RF-44 | M8 | Generar un resumen por zona y periodo: promedio, mínimo, máximo, minutos de riego y cantidad de alertas. | 6 |
| RF-45 | M8 | Estimar el consumo de agua (minutos de riego × caudal configurado). | 6 |
| RF-46 | M9 | El firmware del ESP32 (Wokwi) lee los sensores cada 5 segundos y publica las lecturas en JSON. | 1 |
| RF-47 | M9 | El firmware recibe comandos, activa relés y LEDs, y publica el estado de los actuadores. | 1 |

## Requerimientos no funcionales

| ID | Categoría | Descripción | Cómo se verifica |
|---|---|---|---|
| RNF-01 | Usabilidad | La interfaz debe ser minimalista, clara y usable sin capacitación especializada. | Revisión de pantallas; máximo 7 pantallas y un menú de un nivel. |
| RNF-02 | Usabilidad | Toda la interfaz y los mensajes están en español. | Revisión de textos, validaciones y errores. |
| RNF-03 | Usabilidad | Las variables y estados de actuadores deben poder identificarse rápidamente. | Ícono + etiqueta + valor en cada tarjeta. |
| RNF-04 | Rendimiento | El dashboard debe cargar la información principal en 3 segundos o menos. | Medición manual con las herramientas del navegador. |
| RNF-05 | Usabilidad | Los estados no se comunican solo con color: se acompañan de texto o ícono. | Revisión de tarjetas, alertas y botones. |
| RNF-06 | Rendimiento | Un cambio en un sensor se refleja en el panel en 3 segundos o menos. | Mover un control en Wokwi y cronometrar. |
| RNF-07 | Rendimiento | El procesamiento de una medición MQTT no debe bloquear la recepción de nuevas mediciones. | Cola interna (`Channel<T>`) entre recepción y procesamiento. |
| RNF-08 | Rendimiento | Soportar 3 zonas enviando lecturas cada 5 s de forma continua (≈52 000 lecturas por día) sin degradarse. | Simulador corriendo 24 h; índices en BD; gráficas con datos agregados. |
| RNF-09 | Seguridad | Las contraseñas se guardan con hash (PasswordHasher de ASP.NET Core), nunca en texto plano. | Prueba unitaria + revisión de la BD. |
| RNF-10 | Seguridad | Todas las páginas requieren autenticación, excepto la de inicio de sesión. | Política global de autorización; prueba de integración. |
| RNF-11 | Seguridad | La autorización por rol se valida en el servidor, no solo ocultando botones. | Operador intentando abrir una URL de Administrador → 403. |
| RNF-12 | Seguridad | Protección contra CSRF (antiforgery), validación de entradas y consultas parametrizadas vía EF Core. | Revisión de formularios y handlers. |
| RNF-13 | Seguridad | Las consultas a la base de datos deben utilizar mecanismos seguros que eviten inyección SQL. | Solo LINQ/EF Core; sin SQL concatenado. |
| RNF-14 | Confiabilidad | Reconexión automática al broker con reintentos cada 5 segundos. | Desconectar la red y volver a conectarla. |
| RNF-15 | Confiabilidad | Una lectura mal formada nunca detiene la aplicación. | Publicar JSON inválido desde MQTT Explorer. |
| RNF-16 | Mantenibilidad | Separación por capas: interfaz, servicios de negocio (reglas, alertas) y acceso a datos. | Estructura de carpetas; reglas en clases puras. |
| RNF-17 | Escalabilidad | El modelo de datos debe permitir agregar dispositivos posteriormente sin rediseñar todo el sistema. | Zonas y dispositivos se agregan por configuración/datos, no por código. |
| RNF-18 | Compatibilidad | Funciona en las versiones actuales de Chrome, Edge y Firefox. | Prueba manual en los tres navegadores. |
| RNF-19 | Datos | Fechas guardadas en UTC y mostradas en hora de Costa Rica (UTC-6). | Revisión de BD y de la UI. |

## Reglas de negocio

| ID | Regla |
|---|---|
| RN-01 | Cada zona tiene un único perfil de cultivo asignado; un mismo perfil puede usarse en varias zonas. |
| RN-02 | Los valores de umbrales deben ser configurables por cultivo. |
| RN-03 | En un perfil, el mínimo de cada variable debe ser menor que el máximo, y ambos deben estar dentro de los rangos físicos válidos (temperatura −10 a 60 °C, humedades 0 a 100 %, luz 0 a 100 000 lx). |
| RN-04 | Cada lectura debe tener fecha/hora, variable, valor y dispositivo de origen. |
| RN-05 | Toda acción automática debe registrar la regla que la originó, el valor observado y la fecha/hora. |
| RN-06 | En modo automático, las reglas pueden cambiar el estado de los actuadores. |
| RN-07 | **Riego automático:** si la humedad del suelo es menor que el mínimo, el riego está apagado y ya pasó el tiempo de espera desde el último riego (15 min por defecto), se activa el riego durante la duración configurada (2 min por defecto). Se apaga al cumplirse la duración. |
| RN-08 | **Ventilación automática:** se enciende si la temperatura supera el máximo y se apaga cuando baja 2 °C por debajo del máximo (histéresis). |
| RN-09 | **Iluminación automática:** se enciende si la luz es menor que el mínimo y la hora está entre 06:00 y 18:00; se apaga fuera de esa franja o cuando la luz supera el mínimo más un margen de 100 lx. |
| RN-10 | Toda acción manual debe registrar usuario, actuador, acción y fecha/hora. |
| RN-11 | En modo **Manual**, el sistema no ejecuta acciones automáticas en la zona, pero sí sigue generando alertas. |
| RN-12 | Al pasar de Manual a Automático, las reglas se evalúan con la siguiente lectura recibida. |
| RN-13 | El riego debe tener una duración máxima configurable. |
| RN-14 | Un riego encendido manualmente se apaga solo después de 10 minutos como máximo (protección contra olvidos). |
| RN-15 | Una alerta se genera cuando la variable supera o queda por debajo del límite definido según el tipo de regla. |
| RN-16 | Severidad de alertas: **Advertencia** si el valor sale del rango; **Crítica** si se aleja más de 5 °C (temperatura) o 15 puntos porcentuales (humedades) del límite. |
| RN-17 | Solo puede existir una alerta activa por zona y variable; mientras siga activa no se crean duplicados. |
| RN-18 | Una alerta se cierra cuando un usuario la marca como atendida o, en el caso de desconexión, cuando la zona se restablece. |
| RN-19 | Una zona sin lecturas durante 60 s pasa a **Desconectada** y genera una alerta; al recibir una nueva lectura vuelve a **En línea** y esa alerta se cierra automáticamente. |
| RN-20 | Solo el Administrador gestiona usuarios, zonas y perfiles. El Operador monitorea, controla actuadores y atiende alertas. |
| RN-21 | Los usuarios no se eliminan, se desactivan. Un usuario desactivado no puede iniciar sesión. |
| RN-22 | No se puede desactivar al último administrador activo. |
| RN-23 | Las lecturas fuera de los rangos físicos válidos se descartan y no disparan reglas ni alertas. |

## Historias de usuario

| ID | Historia | Criterios de aceptación | Fase |
|---|---|---|---|
| HU-01 | Como **usuario**, quiero iniciar sesión con mi correo y contraseña para acceder al sistema de forma segura. | 1) Con credenciales válidas entro al panel. 2) Con credenciales inválidas veo un mensaje genérico, sin revelar qué dato falló. 3) Un usuario desactivado no puede entrar. | 2 |
| HU-02 | Como **usuario**, quiero cerrar sesión para que nadie use mi cuenta en un equipo compartido. | 1) Al cerrar sesión vuelvo al inicio de sesión. 2) Si presiono "atrás" en el navegador no veo datos protegidos. | 2 |
| HU-03 | Como **administrador**, quiero crear y editar usuarios con un rol para controlar quién usa el sistema. | 1) El correo es obligatorio y único. 2) El rol es obligatorio (Administrador u Operador). 3) El usuario aparece en la lista y puede iniciar sesión. | 2 |
| HU-04 | Como **administrador**, quiero desactivar usuarios para quitar el acceso sin perder su historial. | 1) El usuario desactivado no puede entrar. 2) Sus acciones siguen visibles en la bitácora. 3) No se permite desactivar al último administrador. | 2 |
| HU-05 | Como **administrador**, quiero registrar y editar las zonas del invernadero para reflejar cómo está organizado. | 1) Nombre e identificador de dispositivo son obligatorios y únicos. 2) Puedo activar o desactivar una zona. 3) Al instalar el sistema ya existen 3 zonas de ejemplo. | 2 |
| HU-06 | Como **administrador**, quiero definir perfiles de cultivo con rangos ideales para que el sistema sepa qué condiciones buscar. | 1) No se guarda un perfil si algún mínimo es mayor o igual que su máximo. 2) Puedo configurar duración y espera del riego. 3) Los cambios aplican a las zonas con ese perfil desde la siguiente lectura. | 2 |
| HU-07 | Como **administrador**, quiero asignar un perfil a cada zona para adaptar las reglas a cada cultivo. | 1) Cada zona muestra su perfil en el panel. 2) Una zona no puede quedar sin perfil. | 2 |
| HU-08 | Como **operador**, quiero ver en un panel el estado actual de todas las zonas para saber de un vistazo si algo anda mal. | 1) Veo una tarjeta por zona con las 4 variables, modo, actuadores y conexión. 2) Los valores cambian sin recargar, en 3 s o menos. 3) Los valores fuera de rango aparecen resaltados. 4) Veo los últimos eventos del sistema. | 3 |
| HU-09 | Como **operador**, quiero ver el detalle de una zona con gráficas de las últimas 24 h para entender su comportamiento. | 1) Hay una gráfica por variable con líneas de mínimo y máximo del perfil. 2) Desde el detalle puedo usar los controles de la zona. | 3 |
| HU-10 | Como **operador**, quiero encender o apagar manualmente el riego, la ventilación y la luz de una zona para actuar ante una situación. | 1) Al presionar un control, pasa a Pendiente y luego al estado confirmado por el dispositivo. 2) Si no hay confirmación en 10 s, veo un mensaje de error. 3) Si la zona está desconectada, los controles están deshabilitados. 4) Un riego manual se apaga solo a los 10 min. 5) La acción queda en la bitácora. | 4 |
| HU-11 | Como **operador**, quiero cambiar una zona entre modo Automático y Manual para decidir cuándo manda el sistema y cuándo mando yo. | 1) En Manual el sistema no ejecuta reglas en esa zona. 2) El modo se ve en la tarjeta. 3) El modo se conserva si la aplicación se reinicia. | 4 |
| HU-12 | Como **operador**, quiero que el sistema riegue automáticamente cuando el suelo esté seco para no depender de horarios fijos ni desperdiciar agua. | 1) Dado una zona en Automático con suelo bajo el mínimo, cuando llega una lectura, entonces se activa el riego por la duración configurada. 2) No se repite el riego antes del tiempo de espera. 3) La acción queda registrada con su motivo. | 4 |
| HU-13 | Como **operador**, quiero que la ventilación se active sola cuando haga demasiado calor para proteger el cultivo. | 1) Se enciende al superar el máximo. 2) Se apaga al bajar 2 °C por debajo del máximo. 3) La acción queda registrada con su motivo. | 4 |
| HU-14 | Como **operador**, quiero que la luz de crecimiento se encienda cuando falte luz durante el día para mantener el crecimiento de las plantas. | 1) Solo actúa entre 06:00 y 18:00. 2) Se apaga al recuperar el nivel de luz o fuera de la franja horaria. | 4 |
| HU-15 | Como **sistema**, necesito recibir, validar y guardar las lecturas enviadas por MQTT para que la información sea confiable. | 1) Una lectura válida queda guardada en menos de 1 s. 2) Una lectura inválida se descarta, se registra en el log y la aplicación sigue funcionando. 3) Si se cae la conexión al broker, se reconecta sola. | 1 |
| HU-16 | Como **operador**, quiero saber cuándo una zona deja de enviar datos para revisar el dispositivo a tiempo. | 1) A los 60 s sin lecturas la zona aparece como Desconectada y se genera una alerta. 2) Al volver los datos, la zona pasa a En línea y la alerta se cierra sola. | 3 y 5 |
| HU-17 | Como **operador**, quiero recibir alertas en pantalla cuando una variable salga de rango para reaccionar rápido. | 1) La alerta indica zona, variable, valor, umbral y severidad. 2) El encabezado muestra cuántas alertas activas hay. 3) No se generan alertas duplicadas para la misma zona y variable. | 5 |
| HU-18 | Como **operador**, quiero consultar las alertas y marcarlas como atendidas para llevar control de lo que ya se resolvió. | 1) Puedo filtrar por zona, estado y fecha. 2) Al marcarla como atendida puedo agregar un comentario. 3) Queda registrado quién la atendió y cuándo. | 5 |
| HU-19 | Como **operador**, quiero consultar el historial de una zona por rango de fechas para analizar su comportamiento. | 1) Elijo zona, variable y fechas, y veo la gráfica. 2) Si no hay datos en el rango, veo un mensaje claro. | 6 |
| HU-20 | Como **administrador**, quiero un resumen por zona y periodo para evaluar el desempeño del invernadero. | 1) Muestra promedio, mínimo y máximo por variable. 2) Muestra minutos de riego y cantidad de alertas. 3) Opcional: estimación de agua usada. | 6 |
| HU-21 | Como **usuario**, quiero cambiar mi contraseña para mantener mi cuenta segura. | 1) Debo ingresar la contraseña actual. 2) La nueva debe tener al menos 8 caracteres. | 2 |
| HU-22 | Como **operador**, quiero programar riegos por horario para complementar las reglas automáticas. | 1) Defino hora y duración por zona. 2) El riego programado queda en la bitácora. | 6 |
| HU-23 | Como **usuario**, quiero consultar el consumo estimado de agua para conocer el uso de riego. | 1) Muestra la estimación de agua usada. | 6 |

## Notas de interpretación (decisiones tomadas para implementar)

Estas notas resuelven huecos o duplicados del documento del equipo. Si el equipo decide otra cosa, se actualiza aquí primero.

- **N1 — RF-28 duplica RF-26.** Se implementan como una sola funcionalidad (control manual de actuadores), que también cumple HU-10. En la trazabilidad se citan ambos.
- **N2 — Exportación CSV.** Aparece en el módulo M8 y en la pantalla Reportes ("CSV: Admin") pero no tiene RF propio. Se implementa como parte de **RF-43**, disponible solo para el Administrador.
- **N3 — Simulador (M9).** No tiene RF propio; su comportamiento está definido en `docs/ESPECIFICACION_TECNICA.md` §8 y respalda RF-13 a RF-19 y RNF-08. RF-46 y RF-47 decían "M10": se corrigen a **M9**.
- **N4 — Bitácora.** HU-04 y HU-10 mencionan la bitácora, pero no hay pantalla de bitácora en la lista de 7 pantallas. Se implementa la **tabla `EventoSistema`** (cumple RN-05 y RN-10) y se muestra en "Últimos eventos" del Panel (RF-24) y en el Detalle de zona. No se crea una pantalla aparte.
- **N5 — RN-13 y RN-14.** La duración máxima del riego manual es **configurable** en `appsettings.json` (`Reglas:DuracionMaximaRiegoManualMin`), con valor por defecto **10 minutos**.
- **N6 — Caudal para RF-45 y HU-23.** Cada zona tiene un campo `CaudalLitrosPorMinuto` (por defecto 2.0), editable en Zonas y perfiles.
- **N7 — Riego programado (HU-22).** No tiene RF propio. Se implementa en la fase 6 con la entidad `RiegoProgramado`. Por RN-11, **solo se ejecuta si la zona está en modo Automático** y la zona está en línea. Se configura desde el Detalle de zona.
- **N8 — RF-25 y RF-43.** Las gráficas de 24 h del Detalle de zona (RF-23/RF-25) se hacen en la fase 3. La consulta por rango de fechas (RF-43/HU-19) se hace en la fase 6 y reutiliza el mismo componente de gráfica.
- **N9 — Iluminación y franja horaria (RN-09).** La franja 06:00–18:00 se evalúa en **hora de Costa Rica**.
