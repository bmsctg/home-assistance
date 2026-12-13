# P1Watch

Polls a HomeWizard P1 Meter (local API v1) and sends a push/Telegram/email alert when household
consumption stays above a threshold. It runs as a .NET 10 worker in Docker on a Raspberry Pi.

## Design

```
PowerMonitorWorker (BackgroundService, PeriodicTimer)
 ├─ IMeterReader        → HomeWizardMeterReader      GET /api/v1/data → active_power_w
 ├─ MeterHealthMonitor  → debounced "meter unreachable" / "reachable again"
 ├─ IAlertPolicy        → ThresholdAlertPolicy       Idle → Pending → Active (min duration, hysteresis, cooldown)
 ├─ AlertNotificationFactory → decision → Notification (text only)
 └─ INotifier           → CompositeNotifier → [ntfy | Telegram | Email]  (keyed DI, failures isolated per channel)
```

* **Policy is pure**: it uses only reading timestamps, so it is deterministic and unit-tested without clocks.
* **Data gaps**: if the meter drops out while an episode is pending, the window restarts (`MaxSampleGap`).
  That way an outage is never counted as minutes of high usage.
* **Cooldown** applies across episodes. A suppressed episode still enters `Active`, so hysteresis holds and
  the episode's "cleared" message is suppressed too.
* **Fail fast**: options are validated on start. Unexpected exceptions stop the host, and Docker restarts it.
* Reads with transport or payload errors are wrapped in `MeterReadException`, so the worker never sees HTTP or JSON types.

## Run on the Pi

Requires a 64-bit OS (Raspberry Pi OS 64-bit) and Docker with the compose plugin.

```bash
cp .env.example .env    # set at least the ntfy topic
docker compose up -d --build
docker compose logs -f
```

Building directly on a Pi 4/5 takes a few minutes. To build on your dev machine and copy the image instead:

```bash
docker buildx build --platform linux/arm64 -t p1watch:latest --load .
docker save p1watch:latest | ssh pi@raspberrypi 'docker load'
```

The Dockerfile cross-publishes (`--platform=$BUILDPLATFORM` + `-a $TARGETARCH`), so the SDK stage runs
natively rather than under QEMU emulation.

## Run on Windows without Docker

Use this when Docker isn't an option (for example, hardware virtualization is disabled). It runs as a Windows service:
it starts at boot without anyone logging in, and Windows restarts it after a crash.

1. Publish a self-contained build (no .NET needed on the target PC):

   ```bash
   dotnet publish src/P1Watch/P1Watch.csproj -c Release -r win-x64 --self-contained \
     -p:UseAppHost=true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o ../P1Watch-windows
   cp deploy/windows/*.ps1 ../P1Watch-windows/
   ```

2. Copy `deploy/windows/appsettings.Production.example.json` to `../P1Watch-windows/appsettings.Production.json`
   and fill it in. This file holds your secrets: don't commit it.
3. Copy the folder to the target PC. In an **administrator** PowerShell inside it, run
   `powershell -ExecutionPolicy Bypass -File .\install.ps1`. Run the same script again to update.

The service runs as `LocalService` from `C:\Program Files\P1Watch`. Warnings and alerts go to Event Viewer →
Windows Logs → Application (source `P1Watch`). To remove it, run `uninstall.ps1`.

## Configure

All settings live in `appsettings.json` and can be overridden with environment variables in `.env`
(`P1Watch__Alert__TriggerKw=4.5`). Key settings:

| Setting | Default | Purpose |
|---|---|---|
| `Meter:PollInterval` | 5 s | Polling period |
| `Meter:OfflineAfter` | 2 min | Failures must persist this long before an "unreachable" alert |
| `Alert:TriggerKw` / `ClearKw` | 2.0 / 1.5 | Start threshold and hysteresis release |
| `Alert:MinDuration` | 3 min | Time above trigger before alerting |
| `Alert:Cooldown` | 30 min | At most one alert per period |
| `Alert:NotifyOnClear` | true | Send "back to normal" with duration and peak |

Notification channels: enable any combination. At least one is required.

* **ntfy**: install the ntfy app and subscribe to your topic. On public ntfy.sh the topic name is the only
  secret, so make it long and random.
* **Telegram**: create a bot with @BotFather, message it once, then read your chat id from `getUpdates`.
* **Email**: SMTP via MailKit (`Security`: `StartTls`, `SslOnConnect`, `Auto` or `None`).

## Test

```bash
dotnet test
```

## Notes

* Give the meter a DHCP reservation on the router. mDNS names (`*.local`) usually don't resolve inside Docker bridge networks.
* API v1 has no authentication and is LAN-only. Keep it that way: don't port-forward it.
* For more detail in `docker logs`, set `Logging__LogLevel__P1Watch=Trace` to log every reading.
