# Plan de fases — Invernadero Inteligente con IoT

Cada fase deja el sistema **compilando, con pruebas pasando y ejecutable**. No se empieza una fase sin cerrar la anterior.
Relación con Scrum: Sprint 1 = Fases 0 y 1 · Sprint 2 = Fases 2 y 3 · Sprint 3 = Fase 4 · Sprint 4 = Fases 5 y 6 · Sprint 5 = Fase 7.

Hitos académicos: **Avance 1** en la semana VI (fin del Sprint 1) · **Avance 2** en la semana X (fin del Sprint 3) · **Entrega final** en la semana XIV.

---

## Fase 0 — Esqueleto de la solución

**Objetivo:** estructura lista para trabajar.

- [ ] Crear `InvernaderoIoT.sln` con los proyectos `Invernadero.Web` (webapp Razor Pages), `Invernadero.Compartido` (classlib), `Invernadero.Simulador` (console) y `Invernadero.Tests` (xunit), todos en .NET 10, con sus referencias.
- [ ] Instalar los paquetes NuGet del stack (ver `CLAUDE.md` §3), sin agregar otros.
- [ ] Crear `appsettings.json` con las secciones de `ESPECIFICACION_TECNICA.md` §2 y las clases de opciones.
- [ ] Hacer un layout base en español con Bootstrap 5 + Bootstrap Icons, la barra superior vacía y la paleta definida.
- [ ] Preparar un `.gitignore` de .NET que excluya `*.db`, `*.db-shm`, `*.db-wal`, `bin/` y `obj/`.
- [ ] Hacer un `README.md` inicial (requisitos y cómo ejecutar).
- [ ] Hacer el commit inicial.

**Terminado cuando:** `dotnet build` y `dotnet test` pasan, y `dotnet run --project src/Invernadero.Web` muestra una página en español.

---

## Fase 1 — Datos, ingesta MQTT, simulador y firmware

**IDs:** RF-13 a RF-17, RF-19, RF-46, RF-47, HU-15, RNF-07, RNF-14, RNF-15, RNF-17, RN-04, RN-23.

- [ ] Crear las entidades y enums (`ESPECIFICACION_TECNICA.md` §4), el `InvernaderoDbContext`, las configuraciones Fluent y los índices.
- [ ] Crear la migración inicial y los `DatosIniciales` (perfiles, zonas, actuadores y usuarios con hash).
- [ ] Activar SQLite en modo WAL al arrancar.
- [ ] En `Invernadero.Compartido`: DTOs de mensajes, `Topics`, opciones JSON.
- [ ] `IngestaMqttService` (conexión, suscripción, reconexión cada 5 s) + `Channel<MensajeEntrante>`.
- [ ] `ServicioPublicacionMqtt`.
- [ ] `ValidadorLecturas` (puro) con sus pruebas.
- [ ] `EstadoZonasCache`, inicializada desde la BD.
- [ ] `ProcesadorMensajesService`: guardar lecturas; procesar estados (tabla `Actuador`, `PeriodoRiego`, caché).
- [ ] Simulador completo (`ESPECIFICACION_TECNICA.md` §8), incluidos los escenarios por teclado.
- [ ] Firmware en `firmware/esp32-zona1/` (sketch, diagram.json, libraries.txt y README con los pasos para Wokwi).
- [ ] Página temporal `/Diagnostico` (solo en desarrollo) que liste las últimas 20 lecturas y el estado de la caché. Se elimina en la fase 3.

**Terminado cuando:**
1. Con la web y el simulador corriendo, aparecen lecturas de `sim-zona2` y `sim-zona3` en la BD cada 5 s.
2. Con el proyecto en Wokwi corriendo, aparecen lecturas de `esp32-zona1`.
3. Si se publica un JSON inválido desde MQTT Explorer, la app registra un Warning y sigue funcionando.
4. Si se corta el internet y luego vuelve, la app se reconecta sola.
5. Si se publica un comando manual desde MQTT Explorer al simulador, este responde con un `estado` que la web guarda.
6. Pasan las pruebas de `ValidadorLecturasTests`.

---

## Fase 2 — Autenticación, usuarios, zonas y perfiles

**IDs:** RF-01 a RF-12, HU-01 a HU-07, HU-21, RN-01 a RN-03, RN-20 a RN-22, RNF-09 a RNF-13.

- [ ] Autenticación por cookies, `FallbackPolicy`, `AuthorizeFolder("/Admin")`, `/Login`, logout por POST, `/AccesoDenegado`, header `no-store`.
- [ ] `/Admin/Usuarios`: listar, crear, editar, activar/desactivar y restablecer contraseña. Aplica RN-21 y RN-22.
- [ ] `/Cuenta/CambiarContrasena` (RF-05, HU-21).
- [ ] `/Admin/ZonasPerfiles`: CRUD de perfiles con validación RN-03 (mín < máx y rangos físicos); CRUD de zonas (nombre y dispositivo únicos, perfil obligatorio, caudal); activar/desactivar zona.
- [ ] Recargar la caché al editar una zona o un perfil (HU-06.3). Una zona desactivada sale de la caché (RF-08).
- [ ] Registrar eventos `InicioSesion`, `CierreSesion` y `CambioConfiguracion`.
- [ ] Menú según el rol. Todos los mensajes de validación en español.
- [ ] Pruebas: `SeguridadTests`.

**Terminado cuando:** se cumplen todos los criterios de aceptación de HU-01 a HU-07 y HU-21, y un Operador que escribe `/Admin/Usuarios` en la barra de direcciones recibe 403.

---

## Fase 3 — Panel en tiempo real y detalle de zona

**IDs:** RF-18, RF-20 a RF-25, HU-08, HU-09, HU-16 (parte de estado), RNF-01 a RNF-06.

- [ ] `InvernaderoHub` + `NotificadorTiempoReal`, conectados al procesador.
- [ ] `ServicioEventos`.
- [ ] Panel `/`: tarjetas por zona desde la caché; actualización con SignalR; resaltado de valores fuera de rango con ícono y texto; estado de conexión; modo (solo lectura en esta fase); estado de actuadores; últimos 10 eventos.
- [ ] `SupervisorService` con la detección de desconexión (RF-18), que notifica `estadoZona`.
- [ ] `/Zonas/Detalle/{id}`: 4 gráficas de 24 h (cubetas de 5 min) con líneas de mín/máx; datos del perfil; eventos de la zona.
- [ ] Hora de Costa Rica en toda la UI.
- [ ] Eliminar `/Diagnostico`.

**Terminado cuando:**
1. Al mover el DHT22 en Wokwi, la tarjeta de la Zona 1 cambia en 3 s o menos, sin recargar.
2. Si se sube la temperatura por encima del máximo, el valor se ve resaltado con ícono.
3. Con la tecla `D` en el simulador, la zona pasa a "Desconectada" a los 60 s, y vuelve a "En línea" al reconectar.
4. El detalle muestra las gráficas de 24 h con datos reales del simulador.

---

## Fase 4 — Control manual, modos y motor de reglas

**IDs:** RF-26 a RF-35, HU-10 a HU-14, RN-05 a RN-14.

- [ ] `ServicioComandos` (comandos pendientes, idempotencia, rechazo si la zona está desconectada, registro de eventos RN-05 y RN-10).
- [ ] Handlers POST `Comando` y `Modo` en el Panel y el Detalle (fetch + antiforgery). Botones con los estados Encendido / Apagado / Pendiente…, deshabilitados si la zona está desconectada.
- [ ] El modo se guarda en la BD (HU-11.3).
- [ ] `SupervisorService`: timeout de comandos a los 10 s (notificación `comandoFallido`) y fin de riego automático y manual (RN-07, RN-14, RF-31).
- [ ] `MotorReglas` (puro), integrado en el procesador solo para zonas en modo Automático.
- [ ] `PeriodoRiego` abierto y cerrado según los estados confirmados.
- [ ] Pruebas: `MotorReglasTests` completas.

**Terminado cuando:**
1. Al encender el riego de la Zona 1 desde la web, el botón pasa a Pendiente, luego a Encendido, y el LED azul se enciende en Wokwi.
2. Con la tecla `F` en el simulador, el comando muestra un error a los 10 s.
3. Con la Zona 1 en Automático y el potenciómetro bajo el mínimo, el riego se enciende solo, se apaga a los 2 min y no vuelve a encenderse antes de 15 min.
4. En modo Manual, las reglas no actúan.
5. Un riego manual se apaga solo al cumplir el máximo configurado.
6. Cada acción aparece en "Últimos eventos" con su motivo.

---

## Fase 5 — Alertas

**IDs:** RF-36 a RF-42, HU-16 (alerta), HU-17, HU-18, RN-15 a RN-19.

- [ ] `EvaluadorAlertas` (puro) y `ServicioAlertas` (deduplicación, elevación de severidad, cierre automático de desconexión).
- [ ] Alertas por desconexión y por comando no confirmado, desde el `SupervisorService`.
- [ ] Badge del encabezado con el total de alertas activas, actualizado en tiempo real.
- [ ] `/Alertas`: filtros y modal "Atender" con comentario. Registra quién atendió y cuándo, y genera el evento `AlertaAtendida`.
- [ ] Pruebas: `EvaluadorAlertasTests` y `ServicioAlertasTests`.

**Terminado cuando:** se cumplen los criterios de aceptación de HU-16, HU-17 y HU-18, y el escenario `C` (calor extremo) del simulador genera **una sola** alerta, que escala a Crítica si la desviación supera 5 °C.

---

## Fase 6 — Reportes, CSV, consumo de agua y riego programado

**IDs:** RF-25, RF-43 a RF-45, HU-19, HU-20, HU-22, HU-23.

- [ ] `/Reportes`, pestaña Historial: zona, variable y rango, con gráfica agregada y mensaje claro si no hay datos. Botón CSV solo para el Administrador.
- [ ] `/Reportes`, pestaña Resumen: por periodo y zona, promedio/mín/máx, minutos de riego, cantidad de alertas y litros estimados (RF-45, HU-23).
- [ ] `RiegoProgramado`: CRUD en el Detalle de zona y ejecución en el `SupervisorService` (solo en modo Automático y con la zona en línea; nota N7).
- [ ] Pruebas: `ReportesTests`.

**Terminado cuando:** se cumplen los criterios de aceptación de HU-19, HU-20, HU-22 y HU-23, y el CSV se abre en Excel con las tildes correctas.

---

## Fase 7 — Endurecimiento y cierre

- [ ] Revisar uno por uno los RNF-01 a RNF-19 con la columna "Cómo se verifica" y corregir lo que falte.
- [ ] Revisar que todas las HU cumplan sus criterios de aceptación, y dejar una tabla de trazabilidad HU → pruebas/evidencia en `docs/TRAZABILIDAD.md`.
- [ ] Dejar el simulador corriendo varias horas y revisar el rendimiento del panel y las gráficas (RNF-08).
- [ ] `README.md` final: requisitos, instalación, ejecución, credenciales, pasos para Wokwi, solución de problemas.
- [ ] `docs/GUION_DEMO.md`: guion de 5 minutos para la exposición (qué mover en Wokwi y qué teclas usar en el simulador).
- [ ] Guardar capturas de cada pantalla en `docs/capturas/` para el paper.
- [ ] Limpiar código, comentarios y advertencias.
- [ ] Actualizar el estado en `CLAUDE.md`.

**Terminado cuando:** una persona que no conoce el proyecto puede clonarlo, seguir el README y ver el sistema funcionando en menos de 15 minutos.
