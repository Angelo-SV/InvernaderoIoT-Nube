# Despliegue en Azure App Service

Cómo se publicó este proyecto (`InvernaderoIoT-Nube`) en **Azure App Service Linux, plan B1**, y cómo
repetirlo **desde cero**. Incluye los problemas reales que aparecieron la primera vez (MFA, regiones
permitidas, cuota, publicar la carpeta equivocada) y cómo se resolvieron.

Resultado: **https://invernadero-iot-angelo.azurewebsites.net** (plan B1 en **West US 3**).

> 💳 = el paso **gasta crédito** de Azure.
> 🔑 = el paso necesita **su** inicio de sesión o **su** contraseña.
> Todos los comandos son de **PowerShell** (Windows 10/11). Ejecútelos **en orden y en la misma ventana**.

---

## 1. Cómo queda armado

```
 Navegador ──HTTPS──> Proxy de Azure ──HTTP──> App web (.NET 10, Linux) ──> SQLite en /home/data (persistente)
                                                      │  ▲
                          simulador de las 3 zonas ───┤  │ MQTT (prefijo propio de Azure)
                          (modo demo, misma app)      ▼  │
                                                broker.hivemq.com
```

Con el **modo demo** la propia app simula los dispositivos y publica por MQTT, así que no depende de su PC. El
simulador de consola y Wokwi quedan para la versión local.

| Recurso de Azure | Nombre usado | Para qué |
|---|---|---|
| Grupo de recursos | `rg-invernadero` (North Central US) | "Carpeta" que agrupa todo; borrarlo borra todo |
| Plan de App Service | `plan-invernadero` (Linux, **B1**, **West US 3**, 1 instancia) | El servidor. **Es lo que cobra** |
| Aplicación web | `invernadero-iot-angelo` | La app; su nombre forma la URL y debe ser único en todo Azure |

El grupo y el plan pueden estar en regiones distintas: eso pasó aquí por la cuota (ver §4, Paso 5).

**Qué se cambió en el código para poder publicar** (todo ya está en este repositorio; detalle en `CLAUDE.md` §11):

| Cambio | Por qué |
|---|---|
| Ruta de la BD por variable de entorno, y la carpeta se crea sola | En Azure la BD va en `/home/data`, la única carpeta que no se borra al reiniciar o republicar |
| Modo WAL de SQLite configurable (apagado en Production) | `/home` es un disco de red y WAL da errores de bloqueo ahí |
| `UseForwardedHeaders` | Azure recibe el HTTPS y pasa la solicitud por HTTP; sin esto la app redirigiría en ciclo |
| Usuarios de Production: admin con contraseña de variable de entorno + usuario demo | Que en internet no existan las contraseñas de desarrollo publicadas en el README |
| Prefijo MQTT de Azure solo en una variable de entorno | Que quien clone el repositorio no publique datos en la app en vivo |
| Modo demo (`Demo__Activo`) | Que las 3 zonas tengan datos sin depender de un PC ni de Wokwi |
| Borrado de lecturas de más de 35 días | Que la base de datos no crezca sin límite (≈ 52 000 lecturas por día) |
| Regreso a Automático a los 30 min y contraseña demo fija | Que un visitante no deje la app inservible para los demás |
| Log de la zona horaria al arrancar | Confirmar que en Linux se usa `America/Costa_Rica` |

---

## 2. Costo y crédito

- **B1 Linux ≈ US$13 al mes** (se cobra por hora, ≈ US$0.018/h, esté o no en uso).
- **Azure for Students** da **US$100** de crédito por **12 meses**, sin tarjeta de crédito. Con el B1 alcanza
  para unos **7 meses**.
- **No se puede gastar más del crédito**: la suscripción de estudiante tiene un límite de gasto. Cuando se acaba
  el crédito (o pasan los 12 meses), Azure **deshabilita la suscripción y detiene los recursos**; no cobra nada.
  Solo cobraría si usted la convierte a "pago por uso" con una tarjeta. Mientras está deshabilitada, los datos
  se conservan un tiempo limitado y luego se borran.
- `az webapp stop` **no** detiene el cobro: lo que cobra es el **plan**. Para dejar de gastar hay que borrar
  el plan o el grupo (§8).
- Recomendado: en el portal, **Cost Management → Presupuestos**, cree un presupuesto (por ejemplo US$15/mes)
  con aviso por correo al 80 %.

---

## 3. Antes de empezar (una sola vez)

**Herramientas** (luego cierre y abra PowerShell):

```powershell
winget install Microsoft.DotNet.SDK.10
```

```powershell
winget install Microsoft.AzureCLI
```

Comprobación: `dotnet --version` debe mostrar `10.0.x` y `az version` debe responder.

**Código:** clone el repositorio y **entre a su carpeta**. Todos los pasos siguientes se ejecutan ahí:

```powershell
git clone https://github.com/Angelo-SV/InvernaderoIoT-Nube.git
```

```powershell
cd InvernaderoIoT-Nube
```

> ⚠️ **Problema real:** la primera vez se publicó desde la carpeta del proyecto original del curso
> (`InvernaderoIoT`), que no tiene los cambios de producción. La app se caía al arrancar (el registro de la
> plataforma mostraba `Container exited with exit code 134 during startup`) y Azure la reintentaba sin fin. **Revise que la ruta del prompt termine en `InvernaderoIoT-Nube`.**

**Compruebe que todo compila y pasa las pruebas:**

```powershell
dotnet build; dotnet test
```

---

## 4. Crear la infraestructura

### Paso 1 — Iniciar sesión 🔑

```powershell
az login
```

```powershell
az account show --query "{suscripcion:name, estado:state}" -o table
```

Debe decir **Azure for Students** y **Enabled**.

> ⚠️ **Problema real — MFA:** el primer comando que crea algo falló con
> `AADSTS50076 ... you must use multi-factor authentication`. Las cuentas universitarias exigen verificación en
> dos pasos para crear recursos. **Solución:** ejecutar `az logout` y luego **el `az login` completo que muestra el
> propio mensaje de error** (trae `--tenant`, `--scope` y `--claims-challenge`), y aprobar la verificación en el
> navegador. Si dice que no tiene métodos de MFA, regístrelos en <https://aka.ms/mfasetup>.

### Paso 2 — Ver qué regiones permite su suscripción

```powershell
az policy assignment list --query "[].{politica:displayName, regiones:parameters.listOfAllowedLocations.value}" -o json
```

> ⚠️ **Problema real — regiones:** la suscripción solo permitía `centralus`, `northcentralus`, `canadacentral`,
> `westus` y `westus3` (no South Central US ni East US 2, que eran las recomendadas). Si la lista sale vacía,
> no hay límite. Costa Rica no tiene región propia; cualquiera de EE. UU. funciona bien.

### Paso 3 — Definir los nombres

Cambie `$app` por un nombre propio (minúsculas, números y guiones): forma la URL y debe ser único en Azure.
`$region` es la región del **grupo**: use la primera de su lista del Paso 2.
`$regionesPlan` son las regiones donde se intentará crear el **plan** (las de su lista, en orden de preferencia).

```powershell
$rg = "rg-invernadero"; $plan = "plan-invernadero"; $app = "invernadero-iot-angelo"; $region = "northcentralus"; $regionesPlan = "northcentralus","centralus","westus3","westus","canadacentral"
```

> Si cierra PowerShell, vuelva a ejecutar esta línea (y `cd InvernaderoIoT-Nube`) antes de seguir.

### Paso 4 — Confirmar que Azure tiene .NET 10 en Linux y crear el grupo

```powershell
az webapp list-runtimes --os linux -o tsv | Select-String "DOTNETCORE:10"
```

Debe aparecer `DOTNETCORE:10.0`. Luego (gratis):

```powershell
az group create --name $rg --location $region -o table
```

### Paso 5 — Crear el plan B1 Linux 💳

Desde aquí **empieza el cobro**. El comando prueba las regiones de `$regionesPlan` en orden y se detiene en la
primera que funciona:

```powershell
foreach ($r in $regionesPlan) { Write-Host "Probando $r..."; az appservice plan create --resource-group $rg --name $plan --is-linux --sku B1 --location $r -o table; if ($LASTEXITCODE -eq 0) { Write-Host "Plan creado en $r"; break } }
```

> ⚠️ **Problema real — cuota:** en `northcentralus` y `centralus` falló con
> `Operation cannot be completed without additional quota ... Current Limit (B1 App Service instances): 0`.
> Azure asigna a cada suscripción una cuota de servidores **por región**, y en algunas es 0. Se creó en
> **`westus3`**. Si fallan todas: pida cuota en <https://aka.ms/azure-quota> (proveedor **App Service**, límite
> **B1** = 1 en una región permitida; es gratis, pero puede tardar o ser rechazada).

### Paso 6 — Crear la aplicación web 💳

La app se crea en la región del plan.

```powershell
az webapp create --resource-group $rg --plan $plan --name $app --runtime "DOTNETCORE:10.0" -o table
```

Si dice que el nombre ya existe, cambie `$app` (Paso 3) y repita.

### Paso 7 — Ajustes del servidor

Always On (que MQTT y los servicios de fondo no se duerman), WebSockets (SignalR), comando de arranque y solo HTTPS:

```powershell
az webapp config set --resource-group $rg --name $app --always-on true --web-sockets-enabled true --startup-file "dotnet Invernadero.Web.dll" -o none
```

```powershell
az webapp update --resource-group $rg --name $app --https-only true -o none
```

La app debe correr con **una sola instancia** (la caché de zonas vive en memoria): no active el escalado.

### Paso 8 — Variables de entorno

Primero, un prefijo MQTT único, que no debe escribirse en el repositorio:

```powershell
$prefijo = "invernadero-" + [guid]::NewGuid().ToString("N").Substring(0, 12)
```

```powershell
az webapp config appsettings set --resource-group $rg --name $app -o none --settings "ASPNETCORE_ENVIRONMENT=Production" "ConnectionStrings__Invernadero=Data Source=/home/data/invernadero.db" "Invernadero__UsarWal=false" "Mqtt__PrefijoTopics=$prefijo" "Demo__Activo=true" "WEBSITES_ENABLE_APP_SERVICE_STORAGE=true"
```

| Variable | Qué hace |
|---|---|
| `ASPNETCORE_ENVIRONMENT=Production` | Modo producción: sin usuarios de desarrollo, HTTPS obligatorio |
| `ConnectionStrings__Invernadero` | La BD en `/home/data` (persistente) |
| `Invernadero__UsarWal=false` | SQLite en modo normal (también viene en `appsettings.Production.json`) |
| `Mqtt__PrefijoTopics` | Prefijo propio de Azure (distinto al del repositorio) |
| `Demo__Activo=true` | La app simula las 3 zonas |
| `WEBSITES_ENABLE_APP_SERVICE_STORAGE=true` | Asegura que `/home` sea persistente |

### Paso 9 — Contraseña del Administrador 🔑

Hágalo **en el portal**, para que la contraseña no quede en el historial de PowerShell:

1. <https://portal.azure.com> → busque su app.
2. **Configuración → Variables de entorno → Configuración de la aplicación → + Agregar**.
3. Nombre: `Invernadero__ContrasenaAdminInicial` · Valor: una contraseña propia de **8 caracteres o más**.
4. **Aplicar** y confirmar.

Con ella entra como `admin@invernadero.local`. Solo se usa la **primera vez** (BD vacía); después se cambia desde
la app (menú del usuario). Si falta, la app no arranca y el registro dice `Falta la contraseña inicial del Administrador`.

Para revisar los nombres de las variables (no comparta la salida con valores):

```powershell
az webapp config appsettings list --resource-group $rg --name $app --query "[].name" -o tsv
```

Deben aparecer 7 nombres.

---

## 5. Publicar (y republicar)

Repita estos pasos cada vez que cambie el código. **Desde la carpeta `InvernaderoIoT-Nube`.**

**1. Compilar en una carpeta limpia, fuera del repositorio:**

```powershell
Remove-Item "$env:TEMP\invernadero-publicado" -Recurse -Force -ErrorAction SilentlyContinue; dotnet publish src/Invernadero.Web -c Release -o "$env:TEMP\invernadero-publicado"
```

**2. Comprobar que es la versión de la nube** (debe decir `True` y mostrar `invernadero-iot-local`):

```powershell
Test-Path "$env:TEMP\invernadero-publicado\appsettings.Production.json"; Select-String -Path "$env:TEMP\invernadero-publicado\appsettings.json" -Pattern "PrefijoTopics"
```

Si dice `False` o muestra otro prefijo, está en la carpeta equivocada: deténgase.

**3. Armar el zip** con `tar` (viene con Windows). No use `Compress-Archive`: en PowerShell 5.1 guarda las rutas
con `\` y Linux no las entiende.

```powershell
Remove-Item "$env:TEMP\invernadero.zip" -ErrorAction SilentlyContinue; tar -a -cf "$env:TEMP\invernadero.zip" -C "$env:TEMP\invernadero-publicado" .
```

**4. Subir** (termina en unos segundos, cuando el paquete queda instalado):

```powershell
az webapp deploy --resource-group $rg --name $app --src-path "$env:TEMP\invernadero.zip" --type zip --track-status false
```

**5. Confirmar el arranque en el registro** (§6). La app tarda unos **40 s** en arrancar (aplica migraciones y se
conecta al broker). Está lista cuando aparecen `Application started` y `Conectado al broker MQTT…` con la hora
de esta publicación.

> ⚠️ **Problema real — "Starting the site…" sin fin:** sin `--track-status false`, el comando se quedó minutos
> repitiendo `Status: Starting the site...` aunque la app ya funcionaba. El registro de la plataforma (Kudu →
> `LogFiles/…_docker.log`) mostró que Azure **sí** la dio por arrancada (`Site startup probe succeeded after
> 39.5 seconds` → `Site started`): el que no se enteraba era el seguimiento del comando `az`. Por eso se desactiva
> ese seguimiento y el arranque se confirma en el registro. Si alguna vez usa el comando sin la opción y se queda
> esperando, `Ctrl+C` (responda `S`) no cancela la publicación.

---

### Pasar una app ya publicada al modo demo (una sola vez)

Si la app se publicó antes de que existiera el modo demo, republique con los pasos de arriba y después defina las
dos variables nuevas. El prefijo anterior estuvo escrito en el repositorio, por eso se cambia:

```powershell
$prefijo = "invernadero-" + [guid]::NewGuid().ToString("N").Substring(0, 12)
```

```powershell
az webapp config appsettings set --resource-group $rg --name $app -o none --settings "Mqtt__PrefijoTopics=$prefijo" "Demo__Activo=true"
```

Azure reinicia la app sola. La base de datos, los usuarios y las contraseñas no cambian.

---

## 6. Revisar que arrancó

Activar los registros (una sola vez) y verlos en vivo (`Ctrl+C` para salir):

```powershell
az webapp log config --resource-group $rg --name $app --docker-container-logging filesystem -o none
```

```powershell
az webapp log tail --resource-group $rg --name $app
```

Debe aparecer:

- `Zona horaria para mostrar fechas: America/Costa_Rica`
- `Application started` y `Hosting environment: Production`
- `Conectado al broker MQTT ... Suscrito a <su prefijo>/+/lecturas ...`
- `Modo demo activo: la web simula esp32-zona1, sim-zona2, sim-zona3.` y `Demo: Conectado a broker.hivemq.com...`

Si la app no aparece en ese registro, mire el **registro de la plataforma**, que dice si Azure pudo arrancar el
contenedor: en el portal, su app → **Herramientas de desarrollo → Herramientas avanzadas → Ir** (Kudu) →
**Debug console → Bash**, y ejecute `tail -n 40 /home/LogFiles/*_docker.log`. Lo normal es terminar en
`Site startup probe succeeded …` y `Site started`; si dice `Container exited with exit code …`, la app se cae al
arrancar.

El aviso `Failed to determine the https port for redirect` es **normal** en Azure: el HTTPS lo maneja el proxy
y la opción "solo HTTPS" del Paso 7.

Para reiniciar la app (por ejemplo, después de cambiar una variable):

```powershell
az webapp restart --resource-group $rg --name $app
```

---

## 7. Prueba final

```powershell
start "https://$app.azurewebsites.net"
```

1. **Seguridad:** intente entrar con `admin@invernadero.local` / `Admin123!` (contraseña de desarrollo).
   **Debe fallar** con "Correo o contraseña incorrectos".
2. **Admin:** entre con su contraseña del Paso 9. En **Usuarios** solo deben estar el Administrador y el Usuario demo.
3. **Las 3 zonas** pasan a **En línea** unos segundos después del arranque, con su PC sin correr nada.
4. **Wokwi y el simulador de consola** no se usan con la app de Azure: usan el prefijo del repositorio y sirven para
   la versión local. Si se conectaran con el prefijo de Azure, la zona recibiría datos de dos fuentes a la vez.
5. **Comando manual:** en la Zona 2 cambie el modo a **Manual** y pulse **Encender** en Ventilación. En un
   segundo la web muestra el actuador encendido. A los 30 minutos la zona vuelve sola a Automático.
6. **Alerta:** como admin, en **Zonas y perfiles** edite **Lechuga** y baje la *Temperatura máxima* por debajo de la
   temperatura actual de la Zona 2. En segundos sube el contador de **Alertas activas**. Después devuélvala a 24.
7. **Rol Operador:** entre como `demo@invernadero.local`: no deben verse "Zonas y perfiles" ni "Usuarios", y
   `/Admin/Usuarios` debe mostrar "Acceso denegado".
8. **Persistencia (opcional):** reinicie la app (§6); las lecturas, alertas y eventos anteriores deben seguir ahí.

### Validaciones hechas en la primera publicación

(Con el simulador de consola y Wokwi, antes del modo demo.)

| Prueba | Resultado |
|---|---|
| Panel en tiempo real | Las 3 zonas se actualizan cada 5 s sin recargar |
| SignalR | Conectado por WebSocket seguro (`wss://…/hubs/invernadero`) |
| Detalle de zona | Las 4 gráficas cargan con datos; sin errores en la consola |
| Páginas | Alertas, Reportes, Zonas y perfiles y Usuarios → 200; dirección inexistente → página 404 en español |
| CSV (Admin) | Se genera con fechas en hora de Costa Rica |
| Usuarios | Solo `admin@` y `demo@`; los de desarrollo no existen |
| HTTPS | `http://` → `https://` (301) y HSTS activo |
| Sin sesión | Admin, Alertas y CSV redirigen al Login; el hub de SignalR responde 401 |
| Reglas y alertas | Alertas Advertencia y Crítica; la regla de ventilación (RN-08) enciende y apaga sola |
| Configuración en Azure | Always On, WebSockets, runtime `DOTNETCORE:10.0`, solo HTTPS, 1 instancia, 6 variables |

---

## 8. Problemas comunes

| Síntoma | Causa probable y solución |
|---|---|
| `AADSTS50076 ... multi-factor authentication` | Cuenta con MFA obligatorio: `az logout` y el `az login` que muestra el error (Paso 1) |
| `RequestDisallowedByPolicy` o región no permitida | Use una región de la lista del Paso 2 |
| `Operation cannot be completed without additional quota` | Cuota 0 en esa región: pruebe otra (Paso 5) o pida cuota |
| `Website with given name ... already exists` | El nombre de la app ya existe en Azure: cambie `$app` |
| "Starting the site…" sin fin al publicar | Falta `--track-status false` (§5, paso 4). `Ctrl+C` y revise el registro |
| El registro de la plataforma dice `Container exited with exit code 134 during startup` | La app se cae al arrancar. Revise `az webapp log tail`; si el paquete no trae `appsettings.Production.json`, se publicó el proyecto original del curso (no sabe crear `/home/data`): publique desde `InvernaderoIoT-Nube` (§5, paso 2) |
| `Falta la contraseña inicial del Administrador` | Falta la variable del Paso 9; agréguela y reinicie |
| El panel no se actualiza solo | WebSockets apagado (Paso 7) |
| Las 3 zonas en "Sin datos" en Azure | Falta la variable `Demo__Activo=true` (Paso 8), o el broker no responde: mire en el registro las líneas `Demo:` |
| Una zona extra en "Sin datos" o "Desconectada" | El modo demo solo simula las 3 zonas iniciales: desactívela en **Zonas y perfiles** |
| La primera carga tarda | Normal tras publicar o reiniciar (~30–45 s) |
| Tras republicar hay que iniciar sesión otra vez | Normal: la app se reinicia. Los datos siguen en `/home/data` |

---

## 9. Dejar de gastar crédito o borrar todo

Borrar todo (app, plan y BD de Azure; el código sigue en GitHub). **No se puede deshacer**:

```powershell
az group delete --name rg-invernadero --yes
```

Para volver a publicar más adelante, repita esta guía desde §4 (unos 15 minutos).
