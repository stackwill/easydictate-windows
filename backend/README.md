# ReallyCool backend operations

The complete operating, deployment, recovery, and incident procedures are in [`docs/MAINTAINER_RUNBOOK.md`](../docs/MAINTAINER_RUNBOOK.md). Mutable production facts and open controls are maintained in [`docs/DEPLOYMENT_STATE.md`](../docs/DEPLOYMENT_STATE.md).

This small ASP.NET Core service has two jobs: serve Velopack releases and exchange a short-lived, single-use setup code for the two provider credentials. It listens on private port 9003; the separate Cloudflare Tunnel publishes `https://reallycool.lol` and provides TLS.

The service never exposes an administrative web route. Administration requires the `will` SSH account. It runs as an unprivileged user service with systemd hardening, and its data is stored under `/home/will/.local/share/reallycool-backend/data`.

## Routine commands

```bash
systemctl --user status reallycool-backend
journalctl --user -u reallycool-backend --since today

REALLYCOOL_DATA_DIR=$HOME/.local/share/reallycool-backend/data \
  $HOME/.local/share/reallycool-backend/app/reallycool-backend status

REALLYCOOL_DATA_DIR=$HOME/.local/share/reallycool-backend/data \
  $HOME/.local/share/reallycool-backend/app/reallycool-backend create-code 1
```

Setup codes contain four independently selected words from [EFF's 7,776-word long passphrase list](https://www.eff.org/deeplinks/2016/07/new-wordlists-random-passphrases), providing about 51.7 bits of randomness. The official list is downloaded once, verified against a pinned SHA-256 checksum, and cached in the protected data directory. Send codes only to the intended recipient and expire them quickly. The server stores only a hash of an unused code. Redemption is rate-limited and bound to the requesting device key; the provider credentials are encrypted for that device in addition to HTTPS transport. Attribution and checksum details are in [`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md).

## Credential rotation

Run the Windows provisioning helper from the administrator account that already has both keys in Credential Manager:

```powershell
.\.dotnet\dotnet.exe run --project tools\ReallyCool.Provisioner -- will@192.168.1.35
```

Then confirm `https://reallycool.lol/healthz` reports `enrollmentReady: true`. The helper sends keys on SSH standard input and never prints them or places them in command arguments.

## Failure behaviour

Already configured clients talk directly to Groq and OpenRouter, so dictation continues if this backend or Cloudflare Tunnel is down. During an outage, new setup and application updates pause. A database is intentionally unnecessary at this scale; the enrollment JSON file is protected by an exclusive lock and atomic replacement.
