# Firmware de la Zona 1 — ESP32 en Wokwi

Simula el dispositivo `esp32-zona1` (RF-46, RF-47). No se compila en la computadora: se ejecuta en [wokwi.com](https://wokwi.com).

## Cómo cargarlo en Wokwi

1. Entre a https://wokwi.com e inicie sesión (la cuenta gratuita es suficiente).
2. Cree un proyecto nuevo: **New Project → ESP32** (Arduino).
3. En el editor verá las pestañas `sketch.ino` y `diagram.json`:
   - Reemplace todo el contenido de `sketch.ino` por el de este archivo `sketch.ino`.
   - Reemplace todo el contenido de `diagram.json` por el de este archivo `diagram.json`.
4. Agregue las librerías: menú de pestañas (flecha ▾) → **Library Manager** → botón **+** y busque
   `PubSubClient`, `ArduinoJson` y `DHT sensor library for ESPx`.
   (Equivale a crear un archivo `libraries.txt` con el contenido de este `libraries.txt`.)
5. Presione **▶ Start the simulation**. En el **Serial Monitor** debe ver:
   ```
   Conectando a WiFi... conectado.
   Conectando a MQTT como esp32-zona1-XXXX... conectado.
   Estado publicado: {"dispositivoId":"esp32-zona1","comandoId":null,...}
   Lectura publicada: {"dispositivoId":"esp32-zona1","temperatura":26,...}
   ```
6. Guarde el proyecto (**Save**) para no tener que repetir los pasos.

## Qué mover durante la prueba

| Elemento | Qué representa | Cómo cambiarlo |
|---|---|---|
| DHT22 | Temperatura y humedad del aire | Clic sobre el sensor → deslizadores |
| Potenciómetro | Humedad del suelo (0–100 %) | Girar la perilla |
| Fotorresistencia | Luz (lx) | Clic sobre el sensor → deslizador de lux |
| LED azul (relé) | Riego | Se enciende con un comando |
| LED verde (relé) | Ventilación | Se enciende con un comando |
| LED amarillo | Iluminación | Se enciende con un comando |

## Conexiones

| Elemento | Pin ESP32 |
|---|---|
| DHT22 (SDA) | GPIO 15 |
| Potenciómetro (SIG) | GPIO 34 |
| Fotorresistencia (AO) | GPIO 35 |
| Relé de riego (IN) → LED azul | GPIO 26 |
| Relé de ventilación (IN) → LED verde | GPIO 27 |
| LED amarillo | GPIO 25 |

Se usan pines del ADC1 (32–39) porque el ADC2 no funciona mientras el WiFi está activo.

## Configuración

Las constantes están al inicio de `sketch.ino` y deben coincidir con `appsettings.json` de la web:
`MQTT_HOST`, `MQTT_PORT`, `PREFIJO` (`fidelitas-sc935-invernadero-nube`) y `DISPOSITIVO_ID` (`esp32-zona1`).

## Notas

- **QoS:** PubSubClient solo publica con QoS 0, así que el `estado` se publica con QoS 0 (decisión D6).
  El envío periódico cada 30 s y el tiempo de espera de 10 s de la web cubren un mensaje perdido.
- Si el DHT22 devuelve un valor inválido (NaN), ese ciclo no se publica.
- La luz se calcula con la fórmula de la documentación de Wokwi (GAMMA 0.7, RL10 50), adaptada a 3.3 V y 12 bits.
