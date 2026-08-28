## Scope and risk

- [ ] I described the user-visible outcome and affected components.
- [ ] I reviewed failure and abuse cases for credentials, enrollment, networking, updates, installation, or native input where relevant.
- [ ] I preserved unrelated user changes and avoided unrelated cleanup.

## Verification

- [ ] `scripts/verify-windows.ps1` passed, or the reason it could not run is documented.
- [ ] The changed behaviour was exercised on the relevant Windows/runtime environment.
- [ ] `git diff --check` passed.
- [ ] Dependency vulnerability checks and secret scanning were run where relevant.
- [ ] Logs, errors, screenshots, and committed files contain no provider keys, setup codes, or dictated text.

## Release and operations

- [ ] This change does not require a customer release or backend deployment.
- [ ] If it does, the new immutable SemVer, CI result, production checks, and clean install/update result are recorded.
- [ ] `docs/DEPLOYMENT_STATE.md` reflects every changed production fact and any untested or blocked control.

See `AGENTS.md` and `docs/MAINTAINER_RUNBOOK.md`; those gates take precedence over this summary checklist.
