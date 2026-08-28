# Deployment state ledger

Last verified: **2026-08-28, Europe/London**

This file records mutable production facts. Update it after every client release, backend deployment, credential rotation, domain/tunnel change, or completed security control. Do not place secrets or live setup codes here.

## Current source and client release

| Item | Current state |
| --- | --- |
| Repository | `https://github.com/stackwill/easydictate-windows` |
| Branch | `main` |
| Production code baseline | `af13ff0` — Make published releases immutable |
| Baseline Windows CI | Passed for `af13ff0`; run `33190150278` |
| Public client version | `0.2.0` |
| Release source commit | `d3d378fbe165b3f052c45d0ac1845608a8a108b9` |
| Installer | `https://reallycool.lol/download` |
| Update feed | `https://reallycool.lol/updates` |
| Package SHA-256 | `29495C8164C3F25D67B4976D569EDFBDF91DFB644655728F53380A7DC293FD67` |
| Signing | Unsigned pilot; Windows unknown-publisher warning expected |

The two source commits after the 0.2.0 package affect the release verifier and backend release immutability, not the packaged Windows app.

## Current backend deployment

| Item | Current state |
| --- | --- |
| Backend host | `will@192.168.1.35` |
| Active build directory | `/home/will/.local/share/reallycool-backend/versions/20260828-4` |
| Service | `reallycool-backend.service`, active as a lingering user service |
| Listener | `0.0.0.0:9003` on the private LAN |
| Public domain | `https://reallycool.lol` |
| Cloudflare Tunnel LXC | `192.168.1.109` |
| Cloudflare origin route | `http://192.168.1.35:9003` |
| Credential state | Configured; values not recorded here |
| Data permissions | Directory `700`; provider-key files `600` |
| Unused setup codes at verification | `0` |

## Verified evidence

- Full solution Release build: zero warnings and zero errors.
- Dependency vulnerability query: no known vulnerable NuGet packages.
- Live setup-code exchange returned and decrypted the expected credentials without printing them.
- Public health returned `status: ok` and `enrollmentReady: true`.
- Invalid enrollment requests returned `400`; the ninth request in the rate-limit test returned `429`.
- Public responses included HSTS, `X-Content-Type-Options: nosniff`, and `X-Frame-Options: DENY`.
- A direct request with an untrusted Host header returned `400`.
- Velopack downloaded `0.2.0` from the public feed and verified its checksum.
- A one-byte ranged installer download succeeded.
- A second attempt to promote `0.2.0` was rejected as immutable.
- GitHub Windows CI completed successfully for the recorded production code baseline.

## Open controls and required follow-up

### 1. Restrict the origin port

**Status: blocked by sudo configuration.** `sudo -n` for user `will` still reports that a password is required.

Port 9003 should accept traffic only from the Cloudflare Tunnel LXC at `192.168.1.109`. Give that LXC a static DHCP reservation or static address first. Before enabling or changing UFW, preserve SSH access and ensure Proxmox console access exists. Inspect the existing firewall configuration, allow SSH, allow TCP 9003 from `192.168.1.109`, deny other TCP 9003 traffic, then verify the public endpoints and direct-LAN rejection. Do not blindly enable UFW on a remote host without an SSH-safe rule and recovery path.

### 2. Code-sign releases

**Status: not implemented; explicitly accepted for the pilot only.** Obtain a trusted Windows code-signing certificate, protect its private key, integrate signing into Velopack packaging, and remove the ability to publish with `-AllowUnsigned` before wider or long-term distribution.

### 3. Perform a clean update transition test

**Status: package/feed integrity verified, but a complete installed 0.2.0-to-newer-version transition has not yet been exercised on a clean Windows account.** Before sending the first update to the important recipient, install 0.2.0 on a clean account, publish a genuine higher test release, confirm background discovery/download, restart application, credential retention, settings retention, history retention, and rollback-by-higher-version behaviour.

### 4. Establish off-LXC encrypted backups

**Status: procedure documented but backup destination not configured.** Back up the mutable backend data securely outside the backend LXC and test restoration without exposing provider keys.

## How to update this ledger

Replace mutable rows rather than appending contradictory snapshots. Keep prior state in Git history. Record exact commits, versions, paths, CI results, and verification facts. If something was not tested, say so explicitly in **Open controls and required follow-up**.
