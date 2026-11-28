# Local Windows server (`server/runtime/`)

All game binaries live in **`server/runtime/`** (gitignored). Repo scripts + configs stay tracked.

## One-time install

```powershell
cd D:\Project\myprog\rustkibitka
.\deploy\local-install.ps1
```

Downloads SteamCMD, Rust Dedicated (app `258550`), and **Carbon.Windows.Release** into `server/runtime/`.

First run is large (~20–30+ GB) and can take a long time.

Optional validate:

```powershell
.\deploy\local-install.ps1 -Validate
```

## Env

```powershell
Copy-Item .env.local.example .env.local
# edit ports / seed / RCON password if needed
```

## Start / stop

```powershell
.\deploy\local-start.ps1
.\deploy\local-stop.ps1
```

Update then start:

```powershell
.\deploy\local-start.ps1 -UpdateFirst
```

In the Rust client (F1):

```
client.connect 127.0.0.1:28015
```

Local hostname defaults to `FarmKibitka Local` so it is obvious vs the VPS.

## RAM

Close heavy apps. Vanilla local with `maxplayers=10` still wants several GB free. This PC is separate from the shared VPS budget.

## Vs VPS

| | Local | VPS |
|---|---|---|
| Path | `server/runtime/` | `/opt/rustkibitka` |
| Carbon | Windows zip | Linux tar + `carbon.sh` |
| Scripts | `deploy/local-*.ps1` | `deploy/install-*.sh` + systemd |
