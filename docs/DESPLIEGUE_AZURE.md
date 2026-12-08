# Despliegue en Azure App Service (Etapa 3)

Guía para publicar **esta copia** (`InvernaderoIoT-Nube`) en Azure App Service Linux, plan **B1**.
Todos los comandos son de **PowerShell** y se ejecutan desde la carpeta de la copia:

```powershell
cd "C:\Users\assv9\Desktop\Portafolio de Proyectos\InvernaderoIoT-Nube"
```

> 💳 = este paso **gasta crédito** de Azure for Students.
> 🔑 = este paso necesita **tu** inicio de sesión o **tu** contraseña.

## Resumen de lo que se va a crear

| Recurso | Nombre sugerido | Para qué |
|---|---|---|
| Grupo de recursos | `rg-invernadero` | "Carpeta" que agrupa todo; borrarlo borra todo |
| Plan de App Service | `plan-invernadero` (Linux, B1) | El servidor. **Es lo que cobra** (≈ US$13/mes) |
| Aplicación web | `invernadero-iot-angelo` (debe ser único en todo Azure) | La app; queda en `https://<nombre>.azurewebsites.net` |

**Costo aproximado:** el B1 Linux cuesta unos **US$13 al mes** (se cobra por hora, ≈ US$0.018/h). Con los
US$100 de Azure for Students alcanza para unos 7 meses. Detener la app **no** detiene el cobro: lo que cobra
es el plan (ver "Cómo dejar de gastar" al final).

---

## Paso 1 — Iniciar sesión 🔑

```powershell
az login
```

Se abre el navegador; entra con la cuenta de Azure for Students. Luego confirma la suscripción:

```powershell
az account show --query "{suscripcion:name, estado:state}" -o table
```

Debe decir **Azure for Students** y **Enabled**.

## Paso 2 — Elegir la región

Costa Rica no tiene región de Azure. Las recomendadas (más cercanas y con buen precio) son
**South Central US** (`southcentralus`, Texas) o **East US 2** (`eastus2`).

Azure for Students a veces limita las regiones. Para ver cuáles permite tu suscripción:

```powershell
az policy assignment list --query "[].{politica:displayName, regiones:parameters.listOfAllowedLocations.value}" -o json
```

Si sale una lista de regiones, elige `southcentralus` si está; si no, `eastus2` o la primera de EE. UU. de la lista.
Si sale vacío (`[]`), no hay límite: usa `southcentralus`.

## Paso 3 — Definir los nombres (solo variables, no gasta nada)

Cambia `invernadero-iot-angelo` si al crear la app Azure dice que el nombre ya existe.

```powershell
$rg = "rg-invernadero"; $plan = "plan-invernadero"; $app = "invernadero-iot-angelo"; $region = "southcentralus"
```

> Si cierras PowerShell, vuelve a ejecutar esta línea antes de seguir.

## Paso 4 — Confirmar que Azure tiene .NET 10 en Linux

```powershell
az webapp list-runtimes --os linux -o tsv | Select-String "DOTNETCORE"
```

Debe aparecer **`DOTNETCORE:10.0`**. Si no aparece, **detente aquí** y avísame (habría que usar otra versión
o un contenedor).

## Paso 5 — Crear el grupo de recursos (gratis)

```powershell
az group create --name $rg --location $region -o table
```

Si dice que la región no está permitida, vuelve al Paso 2 y elige otra.

## Paso 6 — Crear el plan B1 Linux 💳

**Desde aquí empieza a cobrar** (≈ US$0.018 por hora).

```powershell
az appservice plan create --resource-group $rg --name $plan --is-linux --sku B1 -o table
```

## Paso 7 — Crear la aplicación web 💳

```powershell
az webapp create --resource-group $rg --plan $plan --name $app --runtime "DOTNETCORE:10.0" -o table
```

Si dice que el nombre ya está en uso, cambia `$app` (Paso 3) y repite este paso.

## Paso 8 — Ajustes del servidor

Always On (para que los servicios de fondo y MQTT no se duerman), WebSockets (para SignalR),
solo HTTPS, y el comando con el que arranca la app:

```powershell
az webapp config set --resource-group $rg --name $app --always-on true --web-sockets-enabled true --startup-file "dotnet Invernadero.Web.dll" -o none
```

```powershell
az webapp update --resource-group $rg --name $app --https-only true -o none
```

La app debe correr con **una sola instancia** (es la opción por defecto del B1; no actives el escalado).

## Paso 9 — Variables de entorno (sin la contraseña)

```powershell
az webapp config appsettings set --resource-group $rg --name $app -o none --settings "ASPNETCORE_ENVIRONMENT=Production" "ConnectionStrings__Invernadero=Data Source=/home/data/invernadero.db" "Invernadero__UsarWal=false" "Mqtt__PrefijoTopics=fidelitas-sc935-invernadero-nube" "WEBSITES_ENABLE_APP_SERVICE_STORAGE=true"
```

| Variable | Qué hace |
|---|---|
| `ASPNETCORE_ENVIRONMENT=Production` | Modo producción: sin usuarios de desarrollo, con HTTPS |
| `ConnectionStrings__Invernadero` | La BD en `/home/data`, que **no se borra** al reiniciar o republicar |
| `Invernadero__UsarWal=false` | SQLite en modo normal (en `/home` el modo WAL da errores) |
| `Mqtt__PrefijoTopics` | Prefijo propio de la nube (no choca con la web local del curso) |
| `WEBSITES_ENABLE_APP_SERVICE_STORAGE=true` | Asegura que `/home` sea almacenamiento persistente |

## Paso 10 — Contraseña del Administrador 🔑

Hazlo **en el portal** (así la contraseña no queda en el historial de PowerShell):

1. Entra a <https://portal.azure.com> → busca tu app (`invernadero-iot-angelo`).
2. Menú **Configuración → Variables de entorno** → pestaña **Configuración de la aplicación** → **+ Agregar**.
3. Nombre: `Invernadero__ContrasenaAdminInicial` · Valor: una contraseña tuya de **al menos 8 caracteres**.
4. **Aplicar** y confirmar.

Guárdala en un lugar seguro: con ella entras como `admin@invernadero.local`. Solo se usa la **primera vez**
(cuando la BD está vacía); después puedes cambiarla desde la app (menú del usuario) y la variable ya no importa.

Para revisar que todas las variables quedaron (los valores aparecen; no compartas esa salida):

```powershell
az webapp config appsettings list --resource-group $rg --name $app --query "[].name" -o tsv
```

## Paso 11 — Publicar la aplicación

Compila en modo Release en una carpeta temporal (fuera del repo):

```powershell
dotnet publish src/Invernadero.Web -c Release -o "$env:TEMP\invernadero-publicado"
```

Arma el zip. Se usa `tar` (viene con Windows) y no `Compress-Archive`, porque este último, en
PowerShell 5.1, guarda las rutas con `\` y Linux no las entiende:

```powershell
Remove-Item "$env:TEMP\invernadero.zip" -ErrorAction SilentlyContinue; tar -a -cf "$env:TEMP\invernadero.zip" -C "$env:TEMP\invernadero-publicado" .
```

Súbelo:

```powershell
az webapp deploy --resource-group $rg --name $app --src-path "$env:TEMP\invernadero.zip" --type zip
```

Tarda 1–3 minutos. Para **republicar** después de un cambio, repite los tres comandos de este paso.

## Paso 12 — Revisar que arrancó (registros)

Activa los registros y míralos en vivo (Ctrl+C para salir):

```powershell
az webapp log config --resource-group $rg --name $app --docker-container-logging filesystem -o none
```

```powershell
az webapp log tail --resource-group $rg --name $app
```

Abre la app en el navegador (siguiente paso) para que arranque y busca en el registro:

- `Zona horaria para mostrar fechas: America/Costa_Rica` ✅
- `Hosting environment: Production` ✅
- `Conectado al broker MQTT broker.hivemq.com:1883 ... fidelitas-sc935-invernadero-nube/+/lecturas` ✅

Si ves `Falta la contraseña inicial del Administrador`, revisa el Paso 10 y reinicia:
`az webapp restart --resource-group $rg --name $app`.

## Paso 13 — Prueba final desde la URL pública

```powershell
start "https://$app.azurewebsites.net"
```

1. **Login demo:** `demo@invernadero.local` / `DemoInvernadero2026` → se ve el Panel (zonas en "Sin datos").
2. **Simulador** en tu PC, desde la carpeta de la **copia** (otra ventana de PowerShell):

   ```powershell
   cd "C:\Users\assv9\Desktop\Portafolio de Proyectos\InvernaderoIoT-Nube"; dotnet run --project src/Invernadero.Simulador
   ```

   En unos 5 s las Zonas 2 y 3 pasan a **En línea** y los valores cambian solos.
3. **Comando manual:** en la Zona 2 cambia el modo a **Manual** y pulsa **Encender** en Ventilación. En la
   consola del simulador debe salir `comando recibido → encender ventilacion` y en la web el actuador queda encendido.
4. **Alerta:** cierra sesión y entra como `admin@invernadero.local` (tu contraseña del Paso 10). En
   **Zonas y perfiles** edita **Lechuga** y baja la *Temperatura máxima* a un valor menor que la temperatura
   actual de la Zona 2 (por ejemplo 16). En unos segundos el contador de **Alertas activas** sube y en
   `/Alertas` aparece "Temperatura … supera el máximo …". Luego deja Lechuga como estaba (24).
5. **(Opcional) Zona 1 con Wokwi:** en tu proyecto de Wokwi haz **Save a copy** y, en la copia, cambia la línea
   `const char* PREFIJO = "fidelitas-sc935-invernadero";` por
   `const char* PREFIJO = "fidelitas-sc935-invernadero-nube";`. Al darle Play, la Zona 1 pasa a En línea.
   Tu proyecto original de Wokwi queda igual para la presentación local.

Cuando todo esto funcione, el siguiente paso (conmigo) es poner la URL y el usuario demo en el README.

---

## Problemas comunes

| Síntoma | Qué revisar |
|---|---|
| "Application Error" o la página no carga | `az webapp log tail ...` (Paso 12): el error real sale ahí |
| El panel no se actualiza solo ("Tiempo real" no activo) | WebSockets activado (Paso 8) |
| Las zonas siguen en "Sin datos" con el simulador corriendo | ¿El simulador corre desde la carpeta **-Nube**? Su consola debe decir "Conectado a broker.hivemq.com" |
| La app tarda en abrir la primera vez | Normal tras publicar o reiniciar (arranque en frío, ~30 s) |
| Después de republicar hay que iniciar sesión de nuevo | Normal: se reinicia la app. Los datos no se pierden (están en `/home/data`) |

## Cómo dejar de gastar crédito

- **Pausar del todo** (borra la app y la BD de Azure; el código sigue en GitHub):

  ```powershell
  az group delete --name rg-invernadero --yes
  ```

- `az webapp stop` **no** detiene el cobro del plan B1.
- Recomendado: en el portal, **Cost Management → Presupuestos**, crea un presupuesto de, por ejemplo, US$15/mes
  con aviso por correo al 80 %.
