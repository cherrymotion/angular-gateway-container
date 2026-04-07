# Copilot Prompt — Coherent POC v2
## Self-contained .NET 10, kein Docker, Kestrel hostet Angular

Du bist ein erfahrener Fullstack-Entwickler. Erstelle eine vollständige Demo-Applikation namens "coherent-poc" als Proof of Concept für den Betrieb auf einem VxWorks Helix Linux Guest. Es gibt keinen Docker-Daemon auf dem Zielsystem. Die Anwendung besteht aus einer einzigen self-contained .NET 10 Binary, die alles enthält: den ASP.NET Core Gateway, den VxWorks-Tcl-Simulator als BackgroundService, und die Angular 20 App als statische Dateien via Kestrel.

## Zielarchitektur

Eine einzige ausführbare Datei: `CoherentGateway` (self-contained, linux-x64)
Kestrel hostet:
- Die Angular App als statische Dateien aus `wwwroot/`
- Die REST API unter `/api/`
- Swagger UI unter `/swagger`

Der `TclStubService` läuft als .NET `BackgroundService` im selben Prozess.
Konfigurierbar via Umgebungsvariable `ENABLE_STUB=true|false` und `Machine__Host` / `Machine__Port`.

## Projektstruktur

```
coherent-poc/
├── gateway/
│   ├── CoherentGateway.csproj
│   ├── Program.cs
│   ├── appsettings.json
│   ├── Controllers/
│   │   └── LaserController.cs
│   └── Services/
│       ├── TclStubService.cs
│       └── TclClient.cs
├── portal/
│   ├── package.json
│   ├── angular.json
│   ├── tsconfig.json
│   └── src/
│       └── app/
│           ├── app.component.ts
│           ├── app.component.html
│           ├── app.component.scss
│           └── laser.service.ts
├── build.sh
└── deploy.sh
```

---

## 1. gateway/CoherentGateway.csproj

- TargetFramework: `net10.0`
- Nullable: `enable`
- NuGet: `Swashbuckle.AspNetCore`
- KEIN SelfContained oder RuntimeIdentifier im csproj — das wird beim publish-Aufruf in `build.sh` gesetzt

---

## 2. gateway/appsettings.json

```json
{
  "Machine": {
    "Host": "127.0.0.1",
    "Port": 4000
  },
  "EnableStub": true,
  "Kestrel": {
    "Endpoints": {
      "Http": {
        "Url": "http://0.0.0.0:8080"
      }
    }
  }
}
```

---

## 3. gateway/Services/TclStubService.cs

Implementiere einen .NET `BackgroundService`, der einen TCP-Server auf Port 4000 startet.
Nur aktiv wenn Konfiguration `"EnableStub": true` (bzw. Umgebungsvariable `ENABLE_STUB=true`).

Unterstützte Kommandos (newline-terminiert, plaintext):
- `SET PulseEnergy <float>` → speichert Wert intern, antwortet `"ack OK\n"`
- `GET PulseEnergy`         → antwortet `"PulseEnergy <wert>\n"`
- `SET Voltage <float>`     → speichert Wert intern, antwortet `"ack OK\n"`
- `GET Voltage`             → antwortet `"Voltage <wert>\n"`
- `SET Temperature <float>` → speichert Wert intern, antwortet `"ack OK\n"`
- `GET Temperature`         → antwortet `"Temperature <wert>\n"`
- Unbekannte Kommandos      → antwortet `"error unknown command\n"`

Startwerte: PulseEnergy=10.0, Voltage=200.0, Temperature=35.0
Thread-sicherer Zugriff auf die Werte via `lock` oder `Interlocked`.
Robust gegen Verbindungsabbrüche. `ILogger`-Logging aller empfangenen Kommandos.
`TcpListener` auf `127.0.0.1:4000`. `CancellationToken` korrekt propagieren.

---

## 4. gateway/Services/TclClient.cs

Kein Singleton — stateless Hilfsklasse mit einer statischen async Methode:

```csharp
Task<string> SendCommandAsync(string host, int port, string command, CancellationToken ct)
```

Öffnet pro Aufruf eine neue `TcpClient`-Verbindung, sendet `"command\n"`, liest Antwort bis `"\n"`, schließt Verbindung.
Timeout: 3 Sekunden via `CancellationTokenSource`.
Wirft `TclCommunicationException` (eigene Exception-Klasse) bei Fehler oder Timeout.

---

## 5. gateway/Controllers/LaserController.cs

`[ApiController]`, `[Route("api/laser")]`
Liest `Machine__Host` und `Machine__Port` aus `IConfiguration`.

Endpunkte:

**GET /api/laser/values**
Ruft sequenziell `GET PulseEnergy`, `GET Voltage`, `GET Temperature` ab.
Gibt zurück: `{ pulseEnergy: float, voltage: float, temperature: float }`

**POST /api/laser/pulse-energy**
Body: `{ "value": float }`
Sendet: `SET PulseEnergy <value>`
Gibt 200 OK oder 502 bei `TclCommunicationException` zurück.

**POST /api/laser/voltage**
Body: `{ "value": float }`
Sendet: `SET Voltage <value>`

**POST /api/laser/temperature**
Body: `{ "value": float }`
Sendet: `SET Temperature <value>`

Alle Fehler via `ProblemDetails` zurückgeben.

---

## 6. gateway/Program.cs

- `builder.Services.AddControllers()`
- `builder.Services.AddEndpointsApiExplorer()`
- `builder.Services.AddSwaggerGen()`
- CORS: AllowAnyOrigin, AllowAnyMethod, AllowAnyHeader (POC)
- `TclStubService` nur registrieren wenn `EnableStub == true`
- `app.UseDefaultFiles()` + `app.UseStaticFiles()` — serviert Angular aus `wwwroot/`
- `app.MapControllers()`
- `app.MapSwagger()` + `app.UseSwaggerUI()`
- Fallback-Route: alle nicht-API-Requests → `wwwroot/index.html` (für Angular Router)

Fallback korrekt implementieren — nur wenn Pfad nicht mit `/api` oder `/swagger` beginnt:

```csharp
app.MapFallbackToFile("index.html");
```

---

## 7. portal/ — Angular 20 App

Standalone Components, keine NgModules.
`HttpClient` via `provideHttpClient()`.
Keine UI-Bibliothek — minimales eigenes CSS.

**laser.service.ts:**
- `getValues(): Observable<{pulseEnergy: number, voltage: number, temperature: number}>`
- `setValue(param: 'pulse-energy'|'voltage'|'temperature', value: number): Observable<void>`
- `API_BASE = '/api/laser'` (relativ zu Kestrel)

**app.component.ts:**
- Signals: `pulseEnergy`, `voltage`, `temperature` (number), je ein `errorSignal` pro Feld
- `loadValues()` ruft `getValues()` auf und aktualisiert Signals
- `setParam(param, inputRef)` ruft `setValue()` auf, leert das Input-Feld, ruft `loadValues()` auf
- `ngOnInit`: `loadValues()` aufrufen

**app.component.html** — Layout als CSS-Grid:
Drei Zeilen, jede Zeile:
`[ Label (120px) ] [ Input number + Einheit placeholder ] [ Set-Button ] [ Angezeigter Wert + Einheit ]`

Einheiten: PulseEnergy → mJ, Voltage → V, Temperature → °C
Fehlermeldung klein unter der Zeile falls `errorSignal` gesetzt.

Build-Output: `dist/portal/browser/` (Angular 20 default)

---

## 8. build.sh

```bash
#!/bin/bash
set -e

echo "==> Angular bauen..."
cd portal
npm ci
npx ng build --configuration=production --output-path=../gateway/wwwroot
cd ..

echo "==> .NET self-contained publishen..."
dotnet publish gateway/CoherentGateway.csproj \
  --configuration Release \
  --runtime linux-x64 \
  --self-contained true \
  --output ./dist
# Angular-Output liegt bereits in gateway/wwwroot und wird vom publish mitkopiert

echo "==> Fertig. Artefakte in ./dist/"
echo "    Starten mit: ./dist/CoherentGateway"
```

---

## 9. deploy.sh — für Ubuntu VPS / Helix Linux Guest

```bash
#!/bin/bash
set -e

DEPLOY_DIR="/opt/coherent"
SERVICE_USER="coherent"

echo "==> System vorbereiten..."
apt-get update -qq
apt-get install -y -qq libicu-dev

# User anlegen falls nicht vorhanden
id "$SERVICE_USER" &>/dev/null || useradd -r -s /bin/false "$SERVICE_USER"

echo "==> Artefakte deployen..."
mkdir -p "$DEPLOY_DIR"
cp -r ./dist/* "$DEPLOY_DIR/"
chown -R "$SERVICE_USER:$SERVICE_USER" "$DEPLOY_DIR"
chmod +x "$DEPLOY_DIR/CoherentGateway"

echo "==> systemd Service einrichten..."
cat > /etc/systemd/system/coherent.service << EOF
[Unit]
Description=Coherent POC Gateway
After=network.target

[Service]
Type=simple
User=$SERVICE_USER
WorkingDirectory=$DEPLOY_DIR
ExecStart=$DEPLOY_DIR/CoherentGateway
Restart=on-failure
RestartSec=5
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=ENABLE_STUB=true
# Gegen echte VxWorks Hardware: ENABLE_STUB=false + Machine__Host setzen:
# Environment=ENABLE_STUB=false
# Environment=Machine__Host=192.168.10.50
# Environment=Machine__Port=4000

[Install]
WantedBy=multi-user.target
EOF

systemctl daemon-reload
systemctl enable coherent
systemctl restart coherent

echo "==> Firewall Port 8080 freigeben..."
if command -v ufw &>/dev/null && ufw status | grep -q "Status: active"; then
  ufw allow 8080/tcp
fi

echo ""
echo "Coherent POC läuft auf http://$(hostname -I | awk '{print $1}'):8080"
echo "  Swagger:   http://$(hostname -I | awk '{print $1}'):8080/swagger"
echo "  Logs:      journalctl -u coherent -f"
echo "  Status:    systemctl status coherent"
```

---

## Qualitätsanforderungen

- Kein Platzhaltercode, keine TODOs — alles vollständig implementiert
- Alle Dateien vollständig ausgeben, keine Auslassungen
- Angular: strikte TypeScript-Typisierung, kein `any`
- .NET: nullable reference types aktiviert, keine Warnings
- Das `dist/`-Verzeichnis nach publish enthält ALLES — `CoherentGateway` binary + `wwwroot/` — und ist direkt deploybar
- Portabel auf jedem linux-x64 Host ohne installierten .NET Runtime: self-contained bedeutet die Runtime ist eingebettet
- Auf dem Helix Linux Guest: `ENABLE_STUB=false` + `Machine__Host` auf VxWorks-VNIC-IP setzen
