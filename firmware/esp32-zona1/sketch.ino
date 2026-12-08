/*
 * Invernadero Inteligente con IoT — Firmware de la Zona 1 (ESP32 en Wokwi)
 * RF-46: lee los sensores cada 5 s y publica la lectura en JSON por MQTT.
 * RF-47: recibe comandos, activa relés y LEDs, y publica el estado de los actuadores.
 * Especificación: docs/ESPECIFICACION_TECNICA.md §3 y §9.
 *
 * Nota (decisión D6): PubSubClient solo publica con QoS 0, así que el estado se publica con QoS 0.
 * El envío periódico cada 30 s y el timeout de 10 s de la web cubren un mensaje perdido.
 */
#include <WiFi.h>
#include <PubSubClient.h>
#include <ArduinoJson.h>
#include "DHTesp.h"

// ---------- Configuración (debe coincidir con appsettings.json de la web) ----------
const char* WIFI_SSID      = "Wokwi-GUEST";
const char* WIFI_PASSWORD  = "";
const int   WIFI_CANAL     = 6;               // acelera la conexión en Wokwi

const char* MQTT_HOST      = "broker.hivemq.com";
const int   MQTT_PORT      = 1883;
const char* PREFIJO        = "fidelitas-sc935-invernadero-nube";
const char* DISPOSITIVO_ID = "esp32-zona1";

const unsigned long INTERVALO_MS        = 5000;   // lecturas cada 5 s (RF-46)
const unsigned long ESTADO_PERIODICO_MS = 30000;  // estado cada 30 s
const unsigned long REINTENTO_MQTT_MS   = 5000;   // reconexión no bloqueante cada 5 s

// ---------- Pines (ADC1 = GPIO 32-39, porque el ADC2 no funciona con WiFi activo) ----------
const int PIN_DHT         = 15;  // DHT22: temperatura + humedad del aire
const int PIN_SUELO       = 34;  // potenciómetro: humedad del suelo
const int PIN_LUZ         = 35;  // fotorresistencia (salida AO)
const int PIN_RIEGO       = 26;  // relé + LED azul
const int PIN_VENTILACION = 27;  // relé + LED verde
const int PIN_ILUMINACION = 25;  // LED amarillo

// ---------- Constantes de la fotorresistencia (documentación de Wokwi) ----------
const float GAMMA = 0.7;
const float RL10  = 50;
const float VOLTAJE_ADC = 3.3;
const float MAXIMO_ADC  = 4095.0;
const float LUZ_MAXIMA  = 100000.0;

// ---------- Estado global ----------
WiFiClient wifiCliente;
PubSubClient mqtt(wifiCliente);
DHTesp dht;

char topicLecturas[96];
char topicComandos[96];
char topicEstado[96];

bool riego = false;
bool ventilacion = false;
bool iluminacion = false;

unsigned long ultimaLectura = 0;
unsigned long ultimoEstado = 0;
unsigned long ultimoIntentoMqtt = 0;

// Aplica el estado de las variables a los pines.
void aplicarSalidas() {
  digitalWrite(PIN_RIEGO, riego ? HIGH : LOW);
  digitalWrite(PIN_VENTILACION, ventilacion ? HIGH : LOW);
  digitalWrite(PIN_ILUMINACION, iluminacion ? HIGH : LOW);
}

// Publica el estado de los actuadores. comandoId es NULL si no responde a un comando.
void publicarEstado(const char* comandoId) {
  JsonDocument doc;
  doc["dispositivoId"] = DISPOSITIVO_ID;
  if (comandoId != NULL) {
    doc["comandoId"] = comandoId;
  } else {
    doc["comandoId"] = nullptr;
  }
  doc["riego"] = riego;
  doc["ventilacion"] = ventilacion;
  doc["iluminacion"] = iluminacion;

  char buffer[256];
  serializeJson(doc, buffer);
  mqtt.publish(topicEstado, buffer);
  Serial.print("Estado publicado: ");
  Serial.println(buffer);
}

// Convierte la lectura de la fotorresistencia a lux (fórmula de Wokwi adaptada a 3.3 V y 12 bits).
float leerLux() {
  int analogico = analogRead(PIN_LUZ);
  float voltaje = analogico / MAXIMO_ADC * VOLTAJE_ADC;
  if (voltaje >= VOLTAJE_ADC - 0.001) {
    return 0;                                   // oscuridad total
  }
  float resistencia = 2000 * voltaje / (1 - voltaje / VOLTAJE_ADC);
  if (resistencia <= 0) {
    return LUZ_MAXIMA;                          // luz máxima
  }
  float lux = pow(RL10 * 1e3 * pow(10, GAMMA) / resistencia, (1 / GAMMA));
  return constrain(lux, 0, LUZ_MAXIMA);
}

// Lee los sensores y publica la lectura (RF-46).
void publicarLectura() {
  TempAndHumidity th = dht.getTempAndHumidity();
  if (isnan(th.temperature) || isnan(th.humidity)) {
    Serial.println("DHT22 sin lectura válida; no se publica este ciclo.");
    return;
  }

  // Potenciómetro 0-4095 -> 0-100 %
  float humedadSuelo = analogRead(PIN_SUELO) / MAXIMO_ADC * 100.0;
  float luz = leerLux();

  JsonDocument doc;
  doc["dispositivoId"] = DISPOSITIVO_ID;
  doc["temperatura"]  = round(th.temperature * 10) / 10.0;
  doc["humedadAire"]  = round(th.humidity * 10) / 10.0;
  doc["humedadSuelo"] = round(humedadSuelo * 10) / 10.0;
  doc["luz"]          = round(luz);

  char buffer[256];
  serializeJson(doc, buffer);
  mqtt.publish(topicLecturas, buffer);
  Serial.print("Lectura publicada: ");
  Serial.println(buffer);
}

// Se ejecuta cuando llega un comando (RF-47).
void alRecibirComando(char* topic, byte* payload, unsigned int longitud) {
  JsonDocument doc;
  DeserializationError error = deserializeJson(doc, payload, longitud);
  if (error) {
    Serial.print("Comando con JSON inválido: ");
    Serial.println(error.c_str());
    return;
  }

  // Se copian los textos antes de publicar, porque PubSubClient reutiliza su buffer.
  String comandoId = doc["comandoId"] | "";
  String actuador  = doc["actuador"] | "";
  String accion    = doc["accion"] | "";

  bool encender;
  if (accion == "encender") {
    encender = true;
  } else if (accion == "apagar") {
    encender = false;
  } else {
    Serial.println("Acción desconocida: " + accion);
    return;
  }

  if (actuador == "riego") {
    riego = encender;
  } else if (actuador == "ventilacion") {
    ventilacion = encender;
  } else if (actuador == "iluminacion") {
    iluminacion = encender;
  } else {
    Serial.println("Actuador desconocido: " + actuador);
    return;
  }

  Serial.println("Comando recibido: " + accion + " " + actuador + " (" + comandoId + ")");
  aplicarSalidas();
  publicarEstado(comandoId.length() > 0 ? comandoId.c_str() : NULL);
}

// Intenta conectar al broker una vez (sin bloquear el ciclo principal).
void intentarConectarMqtt() {
  char clientId[32];
  snprintf(clientId, sizeof(clientId), "%s-%04X", DISPOSITIVO_ID, (unsigned int)(esp_random() & 0xFFFF));

  Serial.print("Conectando a MQTT como ");
  Serial.print(clientId);
  Serial.print("... ");

  if (mqtt.connect(clientId)) {
    Serial.println("conectado.");
    mqtt.subscribe(topicComandos, 1);
    publicarEstado(NULL);            // informa el estado al conectarse
  } else {
    Serial.print("falló (código ");
    Serial.print(mqtt.state());
    Serial.println("). Se reintenta en 5 s.");
  }
}

void setup() {
  Serial.begin(115200);

  pinMode(PIN_RIEGO, OUTPUT);
  pinMode(PIN_VENTILACION, OUTPUT);
  pinMode(PIN_ILUMINACION, OUTPUT);
  aplicarSalidas();

  dht.setup(PIN_DHT, DHTesp::DHT22);

  snprintf(topicLecturas, sizeof(topicLecturas), "%s/%s/lecturas", PREFIJO, DISPOSITIVO_ID);
  snprintf(topicComandos, sizeof(topicComandos), "%s/%s/comandos", PREFIJO, DISPOSITIVO_ID);
  snprintf(topicEstado,   sizeof(topicEstado),   "%s/%s/estado",   PREFIJO, DISPOSITIVO_ID);

  Serial.print("Conectando a WiFi");
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD, WIFI_CANAL);
  while (WiFi.status() != WL_CONNECTED) {
    delay(250);
    Serial.print(".");
  }
  Serial.println(" conectado.");

  mqtt.setServer(MQTT_HOST, MQTT_PORT);
  mqtt.setCallback(alRecibirComando);
  mqtt.setBufferSize(512);
}

void loop() {
  unsigned long ahora = millis();

  // Reconexión no bloqueante: un intento cada 5 s.
  if (!mqtt.connected()) {
    if (ultimoIntentoMqtt == 0 || ahora - ultimoIntentoMqtt >= REINTENTO_MQTT_MS) {
      ultimoIntentoMqtt = ahora;
      intentarConectarMqtt();
    }
    return;
  }

  mqtt.loop();

  if (ahora - ultimaLectura >= INTERVALO_MS) {
    ultimaLectura = ahora;
    publicarLectura();
  }

  if (ahora - ultimoEstado >= ESTADO_PERIODICO_MS) {
    ultimoEstado = ahora;
    publicarEstado(NULL);
  }
}
