# Deployment state ledger

Last verified: **2026-08-31, Europe/London**

This file records mutable production facts. Update it after every client release, backend deployment, credential rotation, domain/tunnel change, or completed security control. Do not place secrets or live setup codes here.

## Current source and client release

| Item | Current state |
| --- | --- |
| Repository | `https://github.com/stackwill/easydictate-windows` |
| Branch | `main` |
| Production code baseline | `fb9ae8d` — Improve client recovery and diagnostic reporting |
| Baseline Windows CI | Passed for `fb9ae8d`; run `33445385270` |
| Public client version | `0.2.2` |
| Release source commit | `fb9ae8d` |
| Installer | `https://reallycool.lol/download` |
| Update feed | `https://reallycool.lol/updates` |
| Full-package SHA-256 | `1D46A64AD2874779F1A54C1A0981C10EF876BAD94C54A34A8848A89B3BAE49EB` |
| 0.2.1→0.2.2 delta SHA-256 | `B60C9CC4AF5D389CAB96D6C98644ED96FE2AA9C5FAA0124595E74B9B3780F689` |
| Installer SHA-256 | `787F61A07CC878567BA279F90EB30D033C7BAE48F231FEDE19E8F1076F7BA895` |
| Signing | Unsigned pilot; Windows unknown-publisher warning expected |

## Current backend deployment

| Item | Current state |
| --- | --- |
| Backend host | `will@192.168.1.35` |
| Active build directory | `/home/will/.local/share/reallycool-backend/versions/20260828-5` |
| Service | `reallycool-backend.service`, active as a lingering user service |
| Listener | `0.0.0.0:9003` on the private LAN |
| Public domain | `https://reallycool.lol` |
| Cloudflare Tunnel LXC | `192.168.1.109` |
| Cloudflare origin route | `http://192.168.1.35:9003` |
| Credential state | Configured; values not recorded here |
| Data permissions | Directory `700`; provider-key files `600` |
| Setup-code format | Four space-separated EFF-list words; approximately 51.7 bits |
| Wordlist | 7,776 unique entries; pinned SHA-256 verified; file mode `600` |
| Unused setup codes at verification | `0` |

## Verified evidence

- Full solution Release build: zero warnings and zero errors, including the Windows diagnostic test project.
- Dependency vulnerability query: no known vulnerable NuGet packages.
- Client failure tests cover connectivity, timeouts, invalid or expired setup, provider authentication, rate limiting, microphone, clipboard, filesystem, malformed service responses, corrupt settings recovery, and diagnostic secret redaction.
- Live four-word setup-code exchange returned and decrypted the expected credentials without printing the phrase or credentials.
- Public health returned `status: ok` and `enrollmentReady: true`.
- Invalid enrollment requests returned `400`; the ninth request in the rate-limit test returned `429`.
- Public responses included HSTS, `X-Content-Type-Options: nosniff`, and `X-Frame-Options: DENY`.
- A direct request with an untrusted Host header returned `400`.
- Velopack downloaded `0.2.2` from the public feed and verified its checksum.
- The public feed contains the immutable `0.2.2` full package and the `0.2.1`→`0.2.2` delta package.
- A browser-style installer GET returned the current 79,486,430-byte setup executable with the expected security headers.
- A second attempt to promote `0.2.0` was rejected as immutable.
- GitHub Windows CI completed successfully for the recorded production code baseline in run `33445385270`.
- Backend service remained active on build `20260828-5`; data directory mode was `700` and both provider-key files remained `600` after the client release.
- Private setup-code helper installed as `/home/will/.local/bin/new-setup-code.sh`, owned by `will` with mode `700`; shell syntax and invalid-input handling were verified without creating a live code.

## Open controls and required follow-up

### 1. Restrict the origin port

**Status: unresolved.** A non-interactive `sudo -n ufw status verbose` check was unavailable on 2026-08-31, so the origin rule has not been claimed as complete. Confirm the permitted sudo command set and whether UFW is installed before changing firewall state.

Port 9003 should accept traffic only from the Cloudflare Tunnel LXC at `192.168.1.109`. Give that LXC a static DHCP reservation or static address first. Before enabling or changing UFW, preserve SSH access and ensure Proxmox console access exists. Inspect the existing firewall configuration, allow SSH, allow TCP 9003 from `192.168.1.109`, deny other TCP 9003 traffic, then verify the public endpoints and direct-LAN rejection. Do not blindly enable UFW on a remote host without an SSH-safe rule and recovery path.

### 2. Code-sign releases

**Status: not implemented; explicitly accepted for the pilot only.** Obtain a trusted Windows code-signing certificate, protect its private key, integrate signing into Velopack packaging, and remove the ability to publish with `-AllowUnsigned` before wider or long-term distribution.

### 3. Perform a clean update transition test

**Status: 0.2.2 full and 0.2.1-to-0.2.2 delta packages were produced, promoted, downloaded, and checksum-verified, but the installed transition was interrupted before application. The maintainer will perform the documented clean-machine acceptance test before the important recipient session.** Confirm background discovery/download, restart application, credential retention, settings retention, history retention, and rollback-by-higher-version behaviour before relying on unattended updates for the important recipient.

### 4. Establish off-LXC encrypted backups

**Status: procedure documented but backup destination not configured.** Back up the mutable backend data securely outside the backend LXC and test restoration without exposing provider keys.

## How to update this ledger

Replace mutable rows rather than appending contradictory snapshots. Keep prior state in Git history. Record exact commits, versions, paths, CI results, and verification facts. If something was not tested, say so explicitly in **Open controls and required follow-up**.
