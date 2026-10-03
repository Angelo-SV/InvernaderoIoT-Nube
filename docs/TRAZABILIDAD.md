# Trazabilidad — requerimientos, pruebas y evidencias

Este documento relaciona cada historia de usuario (HU), requerimiento funcional (RF) y no funcional (RNF) de
`docs/REQUERIMIENTOS.md` con la **prueba automática** que lo verifica o con la **evidencia manual**.

- **Pruebas automáticas:** se citan como `Clase.Metodo` del proyecto `tests/Invernadero.Tests` y se ejecutan con `dotnet test`.
- **Evidencia manual:** es un paso de `docs/GUION_DEMO.md` (G1–G9 = filas del guion, en orden) o una verificación en
  Wokwi o en Chrome hecha durante las fases.
- **Estado:** ✔ = cumple y está verificado.

## 1. Historias de usuario

| HU | Criterio de aceptación | Prueba automática | Evidencia manual | Estado |
|---|---|---|---|---|
| HU-01 | 1) Con credenciales válidas entro al panel | `SeguridadTests.LoginCorrecto_EntraAlPanel_HU01` | Captura 01 | ✔ |
| | 2) Credenciales inválidas → mensaje genérico | `SeguridadTests.CredencialesInvalidas_MuestranMensajeGenerico_HU01` | | ✔ |
| | 3) Usuario desactivado no entra | `SeguridadTests.UsuarioDesactivado_NoPuedeIniciarSesion_HU01_RN21` | | ✔ |
| HU-02 | 1) Al cerrar sesión vuelvo al login | `SeguridadTests.CerrarSesion_VuelveAPedirLogin_HU02` | G9 | ✔ |
| | 2) "Atrás" no muestra datos protegidos | `SeguridadTests.PaginasAutenticadas_NoSeGuardanEnCache_HU02` | Verificado en Chrome (Fase 5) | ✔ |
| HU-03 | 1) Correo obligatorio y único | `ServicioUsuariosTests.CorreoRepetido_SinDistinguirMayusculas_Falla_HU03` | | ✔ |
| | 2) Rol obligatorio | `ServicioUsuariosTests.CrearUsuario_GuardaCorreoEnMinusculasYPuedeIniciarSesion_HU03` (rol requerido por el modelo) | | ✔ |
| | 3) Aparece en la lista y puede entrar | `SeguridadTests.AdminCreaUsuarioDesdeLaWeb_YEsePuedeEntrar_HU03` | Captura 10 | ✔ |
| HU-04 | 1) El desactivado no entra | `ServicioUsuariosTests.UsuarioDesactivado_NoValidaCredenciales_YNoSeElimina_RN21` | | ✔ |
| | 2) Sus acciones siguen en la bitácora | `ServicioUsuariosTests.UsuarioDesactivado_NoValidaCredenciales_YNoSeElimina_RN21` (no se borra; los eventos conservan su `UsuarioId`) | | ✔ |
| | 3) No se desactiva al último administrador | `ServicioUsuariosTests.NoSePuedeDesactivarAlUltimoAdministrador_RN22` | | ✔ |
| HU-05 | 1) Nombre y dispositivo obligatorios y únicos | `ServicioZonasPerfilesTests.NombreODispositivoRepetido_Falla_HU05`, `ZonasPerfilesWebTests.CrearZona_ConNombreRepetido_MuestraError_HU05` | | ✔ |
| | 2) Activar o desactivar una zona | `ZonasPerfilesWebTests.DesactivarZona_DesdeLaLista_LaQuitaDelPanel_RF08` | Captura 08 | ✔ |
| | 3) Al instalar existen 3 zonas | `DatosInicialesTests.CreaPerfilesZonasActuadoresYUsuarios_HU05` | | ✔ |
| HU-06 | 1) No se guarda si mínimo ≥ máximo | `ValidadorPerfilTests.MinimoMayorOIgualQueMaximo_EsError_HU06`, `ZonasPerfilesWebTests.CrearPerfil_ConMinimoMayorQueMaximo_MuestraErrorEnEspanol_HU06` | Captura 09 | ✔ |
| | 2) Duración y espera del riego configurables | `ValidadorPerfilTests.DuracionYEsperaDelRiegoFueraDeLimites_SonError_RF12` | | ✔ |
| | 3) Los cambios aplican desde la siguiente lectura | `ServicioZonasPerfilesTests.EditarPerfil_ActualizaLaCopiaEnLaCache_HU06` | | ✔ |
| HU-07 | 1) Cada zona muestra su perfil en el panel | `PanelWebTests.Panel_MuestraUnaTarjetaPorZonaConSuPerfil_RF20` | Captura 02 | ✔ |
| | 2) Una zona no queda sin perfil | `ServicioZonasPerfilesTests.ZonaSinPerfilValido_Falla_HU07`, `ZonasPerfilesWebTests.CrearZona_SinPerfil_MuestraError_HU07` | | ✔ |
| HU-08 | 1) Tarjeta por zona con variables, modo, actuadores y conexión | `PanelWebTests.Panel_MuestraUnaTarjetaPorZonaConSuPerfil_RF20` | G1, captura 02 | ✔ |
| | 2) Cambian sin recargar en ≤ 3 s | `ProcesadorMensajesTests.LecturaValida_SeNotificaConSuEstadoDeRango_RF21_RF22`, `PanelWebTests.Panel_CargaElClienteDeTiempoReal_RF21` | G2; medición RNF-06 (§4) | ✔ |
| | 3) Fuera de rango resaltado | `ClasificadorRangosTests.Temperatura_SeClasificaContraElPerfil_RF22` | G2 | ✔ |
| | 4) Últimos eventos | `PanelWebTests.Panel_MuestraLosUltimosEventos_RF24` | G1 | ✔ |
| HU-09 | 1) Gráfica por variable con mínimo y máximo | `DetalleZonaWebTests.Detalle_DeZonaActiva_MuestraTarjetaPerfilYGraficas_HU09`, `DetalleZonaWebTests.DatosDeGraficas_Traen24HorasConPromediosYLimitesDelPerfil_RF23` | G7, captura 03 | ✔ |
| | 2) Controles desde el detalle | `ControlWebTests.Modo_SeCambiaDesdeElDetalle_YSeGuardaEnLaBd_HU11` | | ✔ |
| HU-10 | 1) Pendiente → estado confirmado | `ServicioComandosTests.ZonaEnLinea_PublicaElComandoYQuedaPendiente_RF29`, `ServicioComandosTests.EstadoConElComandoId_ConfirmaYGuardaElOrigen_RF30` | G5 (LED azul en Wokwi) | ✔ |
| | 2) Sin confirmación en 10 s → error | `SupervisorComandosTests.ComandoSinConfirmar_FallaALos10Segundos_RF30` | Simulador tecla `F` | ✔ |
| | 3) Zona desconectada → controles deshabilitados | `ServicioComandosTests.ZonaDesconectada_RechazaElComando_HU10`, `ControlWebTests.Comando_ConLaZonaSinDatos_DevuelveElError_HU10` | G7 | ✔ |
| | 4) Riego manual se apaga a los 10 min | `SupervisorComandosTests.RiegoManual_SeApagaAlCumplirElMaximo_RN14` | | ✔ |
| | 5) Queda en la bitácora | `ServicioComandosTests.AccionManual_QuedaEnLaBitacoraConElUsuario_RN10` | G5 | ✔ |
| HU-11 | 1) En Manual no se ejecutan reglas | `MotorReglasTests.ModoManual_NoTomaDecisiones_RN11`, `ReglasAutomaticasTests.SueloSecoEnManual_NoHaceNada_RN11` | | ✔ |
| | 2) El modo se ve en la tarjeta | `ControlWebTests.Panel_MuestraBotonesEInterruptorDeModo_HU10_HU11` | G5 | ✔ |
| | 3) Se conserva al reiniciar | `ServicioComandosTests.CambiarModo_SeGuardaEnLaBdYEnLaCache_HU11` | | ✔ |
| HU-12 | 1) Suelo bajo el mínimo en Automático → riego por la duración | `ReglasAutomaticasTests.SueloSecoEnAutomatico_EnciendeElRiego_HU12`, `SupervisorComandosTests.RiegoAutomatico_SeApagaALos2Minutos_RN07` | G6 | ✔ |
| | 2) No se repite antes de la espera | `ReglasAutomaticasTests.CicloDeRiego_DuraDosMinutos_YNoSeRepiteAntesDe15_RN07` | | ✔ |
| | 3) Registrada con su motivo | `ServicioComandosTests.AccionAutomatica_QuedaEnLaBitacoraConReglaYValor_RN05` | G6 | ✔ |
| HU-13 | 1) Se enciende sobre el máximo | `MotorReglasTests.VentilacionSeEnciende_A30_1_ConMaximo30_RN08` | G2 | ✔ |
| | 2) Se apaga 2 °C por debajo | `MotorReglasTests.VentilacionSeApaga_A28_RN08`, `MotorReglasTests.VentilacionSigueEncendida_A28_5_RN08` | | ✔ |
| | 3) Registrada con su motivo | `ServicioComandosTests.AccionAutomatica_QuedaEnLaBitacoraConReglaYValor_RN05` | | ✔ |
| HU-14 | 1) Solo entre 06:00 y 18:00 | `MotorReglasTests.LuzNoSeEnciende_FueraDeLaFranja_RN09`, `ReglasAutomaticasTests.DeNoche_NoEnciendeLaLuz_RN09_N9` | | ✔ |
| | 2) Se apaga al recuperar luz o fuera de franja | `MotorReglasTests.LuzSeApaga_AlLlegarAMinimoMas100_RN09`, `MotorReglasTests.LuzSeApaga_FueraDeLaFranja_RN09` | | ✔ |
| HU-15 | 1) Lectura válida guardada en < 1 s | `ProcesadorMensajesTests.LecturaValida_SeGuardaConZonaDispositivoYFecha_RF15_RF16` | Medición RNF-06 (§4) | ✔ |
| | 2) Inválida se descarta, se registra y la app sigue | `ProcesadorMensajesTests.MensajesInvalidos_NoSeGuardan_YElProcesadorSigue_RNF15`, `ValidadorLecturasTests.*` | JSON inválido desde MQTT Explorer (Fase 1) | ✔ |
| | 3) Reconexión automática al broker | — (requiere red real) | Verificado en la Fase 1 cortando el internet | ✔ |
| HU-16 | 1) A los 60 s → Desconectada + alerta | `SupervisorTests.Con61SegundosSinLecturas_LaZonaPasaADesconectada_RF18`, `AlertasSupervisorTests.ZonaSinLecturas60Segundos_GeneraAlertaCriticaDeDesconexion_HU16` | G7 | ✔ |
| | 2) Al volver → En línea y la alerta se cierra | `SupervisorTests.AlVolverLasLecturas_PasaAEnLineaConSuEvento_HU16`, `AlertasSupervisorTests.AlVolverLaConexion_LaAlertaSeCierraSola_RN19` | G7 | ✔ |
| HU-17 | 1) Zona, variable, valor, umbral y severidad | `AlertasWebTests.Lista_MuestraZonaVariableValorUmbralYSeveridad_HU17` | G4, captura 04 | ✔ |
| | 2) Encabezado con alertas activas | `PanelWebTests.Encabezado_MuestraElNumeroDeAlertasActivas_RF42` | G2 | ✔ |
| | 3) Sin duplicados | `ServicioAlertasTests.VariasLecturasFueraDeRango_NoDuplicanLaAlerta_RN17` | | ✔ |
| HU-18 | 1) Filtros por zona, estado y fecha | `AlertasWebTests.FiltroPorZona_HU18`, `AlertasWebTests.FiltroPorEstado_PorDefectoSoloActivas_HU18`, `AlertasWebTests.FiltroPorFecha_SinResultados_MuestraMensajeClaro_HU18` | G4 | ✔ |
| | 2) Comentario al atender | `AlertasWebTests.Atender_ConComentario_QuedaAtendidaPorElOperador_HU18` | G4, captura 05 | ✔ |
| | 3) Quién y cuándo | `ServicioAlertasTests.AtenderAlerta_GuardaQuienCuandoYComentario_HU18` | | ✔ |
| HU-19 | 1) Zona, variable y fechas → gráfica | `ReportesWebTests.Historial_ConDatos_MuestraLaGrafica_HU19` | G8, captura 06 | ✔ |
| | 2) Sin datos → mensaje claro | `ReportesWebTests.Historial_SinDatos_MuestraMensajeClaro_HU19` | | ✔ |
| HU-20 | 1) Promedio, mínimo y máximo | `ReportesTests.Resumen_PromedioMinimoYMaximo_HU20` | G8, captura 07 | ✔ |
| | 2) Minutos de riego y alertas | `ReportesTests.Resumen_MinutosDeRiegoYLitros_RF44_RF45`, `ReportesTests.Resumen_CuentaSoloLasAlertasDelPeriodo_HU20` | | ✔ |
| | 3) Agua estimada (opcional) | `ReportesWebTests.Resumen_MuestraEstadisticasRiegoYAgua_HU20_HU23` | | ✔ |
| HU-21 | 1) Pide la contraseña actual | `ServicioUsuariosTests.CambiarContrasena_ConActualIncorrecta_Falla_HU21` | | ✔ |
| | 2) Nueva de ≥ 8 caracteres | `ServicioUsuariosTests.CambiarContrasena_NuevaCorta_Falla_HU21` | | ✔ |
| HU-22 | 1) Hora y duración por zona | `DetalleZonaWebTests.RiegoProgramado_SeAgregaDesdeElDetalle_HU22`, `RiegosProgramadosTests.DuracionFueraDeLimites_SeRechaza` | Verificado en Chrome (Fase 6) | ✔ |
| | 2) Queda en la bitácora | `RiegosProgramadosTests.ALaHoraProgramada_RiegaPorLaDuracionYQuedaEnLaBitacora_HU22`, `RiegosProgramadosTests.EnModoManual_SeOmiteYQuedaEnLaBitacora_N7` | | ✔ |
| HU-23 | 1) Estimación de agua usada | `CalculadoraRiegoTests.Litros_SonMinutosPorCaudal_RF45`, `ReportesWebTests.Resumen_MuestraEstadisticasRiegoYAgua_HU20_HU23` | Captura 07 | ✔ |

## 2. Requerimientos funcionales

| RF | Dónde está | Verificación |
|---|---|---|
| RF-01 | `Pages/Login`, `Pages/Logout` | HU-01, HU-02 |
| RF-02 | Política global + `AuthorizeFolder("/Admin")` en `Program.cs` | `SeguridadTests.OperadorEnPaginaDeAdmin_Recibe403_RNF11`, `SeguridadTests.OperadorNoVeEnlacesDeAdmin_RF02` |
| RF-03, RF-04 | `ServicioUsuarios`, `Pages/Admin/Usuarios` | HU-03, HU-04 |
| RF-05 | `Pages/Cuenta/CambiarContrasena` | HU-21 |
| RF-06, RF-07, RF-08 | `ServicioZonasPerfiles`, `Pages/Admin/ZonasPerfiles/Zona` | HU-05; `ServicioZonasPerfilesTests.EditarZona_CambiaPerfilYDispositivo_EnLaCache_RF07_RF11`, `ServicioZonasPerfilesTests.DesactivarZona_LaQuitaDeLaCache_YSuDispositivoYaNoSeAcepta_RF08` |
| RF-09, RF-10, RF-12 | `ValidadorPerfil`, `Pages/Admin/ZonasPerfiles/Perfil` | HU-06; `ServicioZonasPerfilesTests.CrearPerfil_Valido_SeGuarda_RF09` |
| RF-11 | Campo Perfil de la zona | HU-07; `ServicioZonasPerfilesTests.EditarZona_CambiaPerfilYDispositivo_EnLaCache_RF07_RF11` |
| RF-13 | `IngestaMqttService` | Log "Conectado al broker MQTT… Suscrito a…"; corrida larga (§4) |
| RF-14 | `ValidadorLecturas` | `ValidadorLecturasTests.*_RF14` |
| RF-15, RF-16 | `ProcesadorMensajesService`, `Topics` | `ProcesadorMensajesTests.LecturaValida_SeGuardaConZonaDispositivoYFecha_RF15_RF16`, `TopicsTests.IdentificaElDispositivoYElTipoDesdeElTopic_RF16` |
| RF-17 | `ProcesadorMensajesService` (estado) | `ProcesadorMensajesTests.EstadoConRiegoEncendido_ActualizaActuadorYAbrePeriodo_RF17` |
| RF-18 | `SupervisorService` | HU-16 |
| RF-19 | `IngestaMqttService` (reintento cada 5 s) | HU-15.3 (manual) |
| RF-20 a RF-24 | `Pages/Index`, `_TarjetaZona`, `_UltimosEventos`, `Pages/Zonas/Detalle`, `panel.js`, `zona.js` | HU-08, HU-09 |
| RF-25 | `AgregadorLecturas`, `graficas.js` | `AgregadorLecturasTests.*`; HU-09, HU-19 |
| RF-26, RF-28 (nota N1) | `ServicioComandos`, `PaginaConControles` | HU-10 |
| RF-27 | `ServicioComandos.CambiarModoAsync` | HU-11 |
| RF-29 | `ServicioPublicacionMqtt` | `ServicioComandosTests.ZonaEnLinea_PublicaElComandoYQuedaPendiente_RF29` |
| RF-30 | `EstadoZonasCache`, `SupervisorService` | HU-10.1, HU-10.2 |
| RF-31 | `SupervisorService.RevisarFinDeRiegoAsync` | HU-10.4 |
| RF-32 a RF-35 | `MotorReglas` | HU-12, HU-13, HU-14; `MotorReglasTests.*` |
| RF-36 | `EvaluadorAlertas`, `ServicioAlertas` | `ServicioAlertasTests.LecturaFueraDeRango_CreaUnaAlertaConSuEventoYElTotal_RF36_HU17`, `EvaluadorAlertasTests.*` |
| RF-37 | `SupervisorService` + `ServicioAlertas` | HU-16 |
| RF-38 | `SupervisorService` + `ServicioAlertas` | `AlertasSupervisorTests.ComandoNoConfirmado_GeneraAlertaDeAdvertencia_RF38` |
| RF-39 | `ServicioAlertas` | HU-17.3; `AlertasSupervisorTests.OtroComandoNoConfirmadoDelMismoActuador_NoDuplicaLaAlerta_RN17` |
| RF-40, RF-41 | `Pages/Alertas` | HU-18 |
| RF-42 | `_Layout`, `tiempo-real.js` | HU-17.2 |
| RF-43 (con CSV, nota N2) | `ServicioReportes`, `Pages/Reportes` | HU-19; `ReportesWebTests.Csv_ElAdministradorLoDescarga_ConBomYEncabezado`, `ReportesWebTests.Csv_ElOperadorRecibe403_RNF11` |
| RF-44, RF-45 | `ServicioReportes`, `CalculadoraRiego` | HU-20, HU-23 |
| RF-46, RF-47 | `firmware/esp32-zona1/sketch.ino` | Verificado en Wokwi en la Fase 1 (lecturas cada 5 s, comando → LED → estado); G2, G5 |

## 3. Requerimientos no funcionales

| RNF | Cómo se verifica (oficial) | Evidencia | Estado |
|---|---|---|---|
| RNF-01 Usabilidad | Máximo 7 pantallas y menú de un nivel | Siete pantallas: Login, Panel, Detalle, Alertas, Reportes, Usuarios, Zonas y perfiles. Hay dos auxiliares: Cambiar contraseña y Acceso denegado. El menú es de un nivel (`_Layout`). Capturas 01–11. | ✔ |
| RNF-02 Español | Revisión de textos, validaciones y errores | Interfaz, validaciones (`CulturaYMensajes`) y errores en español. `HumoTests.DireccionInexistente_MuestraPaginaEnEspanol_RNF02`, `ZonasPerfilesWebTests.CrearPerfil_ConMinimoMayorQueMaximo_MuestraErrorEnEspanol_HU06` | ✔ |
| RNF-03 Identificación rápida | Ícono + etiqueta + valor en cada tarjeta | `_TarjetaZona.cshtml`; captura 02 | ✔ |
| RNF-04 Panel en ≤ 3 s | Medición con las herramientas del navegador | Ver §4 | ✔ |
| RNF-05 No solo color | Revisión de tarjetas, alertas y botones | Cada estado lleva ícono y texto ("Alto", "En línea", "Pendiente", "Crítica"…); capturas 02 y 04 | ✔ |
| RNF-06 Sensor → panel en ≤ 3 s | Mover un control en Wokwi y cronometrar | Ver §4; G2 | ✔ |
| RNF-07 No bloquear la recepción | `Channel<T>` entre recepción y procesamiento | `Program.cs` (canal acotado de 1000, `DropOldest`); `IngestaMqttService` solo encola | ✔ |
| RNF-08 3 zonas cada 5 s sin degradarse | Simulador continuo; índices; gráficas agregadas | `RendimientoTests.*` (≈155 000 lecturas); índice `(ZonaId, FechaUtc)`; corrida larga (§4) | ✔ |
| RNF-09 Hash de contraseñas | Prueba unitaria + revisión de la BD | `DatosInicialesTests.ContrasenaSeGuardaConHash_RNF09` | ✔ |
| RNF-10 Autenticación obligatoria | Política global; prueba de integración | `SeguridadTests.Anonimo_EsRedirigidoAlLogin_RNF10`, `PanelWebTests.HubDeTiempoReal_ExigeSesion_RNF10`, `HumoTests.DireccionInexistente_SinSesion_LlevaAlLogin_RNF10` | ✔ |
| RNF-11 Rol validado en el servidor | Operador en URL de Admin → 403 | `SeguridadTests.OperadorEnPaginaDeAdmin_Recibe403_RNF11`, `SeguridadTests.OperadorNoPuedeEnviarFormulariosDeAdmin_RNF11`, `ReportesWebTests.Csv_ElOperadorRecibe403_RNF11`; captura 11 | ✔ |
| RNF-12 CSRF y validación | Revisión de formularios y handlers | Antiforgery en todos los POST (también en `fetch`): `SeguridadTests.PostSinTokenAntiforgery_EsRechazado_RNF12`, `ControlWebTests.Comando_SinToken_EsRechazado_RNF12`, `AlertasWebTests.Atender_SinToken_EsRechazado_RNF12`, `DetalleZonaWebTests.RiegoProgramado_SinToken_EsRechazado_RNF12` | ✔ |
| RNF-13 Sin inyección SQL | Solo LINQ/EF Core | `GuardiaSqlTests.ElCodigoNoUsaSqlEscritoAMano_RNF13`. La única excepción es el `PRAGMA journal_mode=WAL;` constante. | ✔ |
| RNF-14 Reconexión cada 5 s | Desconectar la red y reconectar | `Mqtt:SegundosReintento = 5`. Verificado en la Fase 1 cortando el internet. | ✔ |
| RNF-15 Lectura mal formada no detiene la app | JSON inválido desde MQTT Explorer | `ProcesadorMensajesTests.MensajesInvalidos_NoSeGuardan_YElProcesadorSigue_RNF15`. Verificado en la Fase 1. | ✔ |
| RNF-16 Separación por capas | Estructura; reglas en clases puras | Capas en carpetas: `Pages` (interfaz), `Servicios` (negocio), `Datos` (acceso a datos). Clases puras: `MotorReglas`, `EvaluadorAlertas`, `ValidadorLecturas`, `ValidadorPerfil`, `ClasificadorRangos`, `AgregadorLecturas` y `CalculadoraRiego`. | ✔ |
| RNF-17 Agregar dispositivos sin rediseñar | Por configuración/datos | `ZonasPerfilesWebTests.CrearZona_DesdeElFormulario_ApareceEnLaListaYEnElPanel_HU05` (zona nueva con sus 3 actuadores, sin código) | ✔ |
| RNF-18 Chrome, Edge y Firefox | Prueba manual en los tres | Chrome: verificado con la extensión de Claude en Chrome (Fases 5–7). Edge y Firefox: ver la lista de comprobación del §5. | Chrome ✔ · Edge/Firefox: pendiente del equipo |
| RNF-19 UTC en BD, hora CR en la UI | Revisión de BD y UI | Convertidor `ConvertidorFechaUtc` en `InvernaderoDbContext`; `HoraCostaRica`. `ReportesTests.Csv_TieneBomEncabezadoHoraLocalYPuntoDecimal` | ✔ |

## 4. Mediciones

Se tomaron el 2026-10-02 en la PC de desarrollo (Windows 11) como **referencia**: no son un banco de pruebas formal.

### Corrida continua (RNF-08)

Se usó una copia publicada (`dotnet publish -c Release`) en una carpeta aparte, con su propia base de datos y el
prefijo `fidelitas-sc935-invernadero-prueba`. El simulador publicó las **3 zonas cada 5 s** durante **1 hora** (decisión del equipo).

| Medición | Resultado |
|---|---|
| Duración | 18:08 a 19:10 (≈ 1 hora) |
| Lecturas guardadas | 694 por zona en los primeros 57 min 45 s: **exactamente las esperadas** (una cada 5 s), sin pérdidas ni huecos. Al detenerla: 732 por zona. |
| Acciones automáticas | 19 (9 riegos completos por RN-07, cada uno apagado a los 2 min) |
| Alertas | 3 (humedad del suelo bajo el mínimo, una por zona, sin duplicados) |
| Errores en el log | 0. Hubo un solo aviso, esperado: «Failed to determine the https port», porque la copia publicada corría en Production solo con http. |
| CPU del proceso web | 39,5 s de CPU en 58 min (≈ 1 % de un núcleo) |
| Memoria del proceso web | 131 MB a los 12 min. A los 58 min, 29 MB: Windows recortó la memoria porque al equipo le quedaban ≈ 240 MB libres por otras aplicaciones. No hubo crecimiento sostenido. |
| Tamaño de la BD | ≈ 4,9 MB (archivo más WAL) para ≈ 2 200 lecturas y sus eventos |
| Tiempos de respuesta al final | Panel 0,26 s; gráficas, Alertas y Reportes por debajo de 0,3 s (ver la tabla siguiente) |

Las 24 h que sugiere la especificación se reemplazaron por 1 hora, por decisión del equipo. El volumen de un día
completo (≈ 52 000 lecturas por día) y de varios días se comprueba con `RendimientoTests`. Para repetir la corrida
larga basta con dejar la web y el simulador encendidos el tiempo deseado y revisar Reportes → Resumen.

### Pruebas automáticas de volumen (RNF-08)

`RendimientoTests` crea un archivo SQLite con unas 155 000 lecturas:
- Zonas 1 y 3: 1 día cada una.
- Zona 2: 7 días.

Esto equivale a 3 días completos del invernadero a una lectura cada 5 s.

| Consulta | Tiempo medido | Límite de la prueba |
|---|---|---|
| Gráficas de 24 h del Detalle (3 zonas, 288 puntos c/u) | ≈ 450 ms las tres | 2 s c/u |
| Historial de Reportes de 1 día y de 7 días (cubetas de 1 h) | ≈ 520 ms ambos | 2 s c/u |
| Resumen de 7 días de las 3 zonas | ≈ 230 ms | 2 s |
| CSV de 1 día (17 280 filas) | ≈ 170 ms | 2 s |

### Carga del Panel (RNF-04) y latencia en tiempo real (RNF-06)

Medido en Chrome sobre la copia publicada (Release), con sesión de Administrador y las 3 zonas enviando datos.

| Medición | Resultado | Requisito |
|---|---|---|
| **RNF-04:** carga del Panel (`performance` de navegación) | Primer byte 22 ms; DOM listo 123 ms; carga completa 261 ms (9 archivos); SignalR conectado a los 129 ms | ≤ 3 s |
| **RNF-04:** Panel y sus archivos por HTTP (`curl`) | 0,31 s en total | ≤ 3 s |
| **RNF-06:** del servidor al navegador (hora de recepción guardada → llegada del evento `lectura`) | 8 – 30 ms (18 lecturas en 30 s) | |
| **RNF-06:** del simulador al servidor por el broker público (log del simulador con resolución de 1 s → `FechaUtc`) | Menos de 1,1 s | |
| **RNF-06:** total, del sensor al panel | ≈ 1 s | ≤ 3 s |
| Otras páginas por HTTP: Detalle 0,14 s · datos de gráficas 0,12 s · Alertas 0,24 s · Reportes 0,21 s (primera solicitud) | | |

## 5. Lista de comprobación manual para Edge y Firefox (RNF-18)

Con la web y el simulador en marcha, abra http://localhost:5209 en cada navegador y marque:

- [ ] Inicia sesión y el Panel muestra las 3 tarjetas con estilos e íconos.
- [ ] Los valores cambian cada 5 s sin recargar y el indicador de conexión no muestra errores.
- [ ] Encender/Apagar un actuador pasa por Pendiente y llega a Encendido/Apagado.
- [ ] El Detalle de una zona muestra las 4 gráficas.
- [ ] Alertas: filtrar y atender una alerta (se abre el cuadro de comentario).
- [ ] Reportes: el Historial muestra la gráfica y el Resumen la tabla.
- [ ] Cerrar sesión y presionar "Atrás": no se ven datos.
