# Todo: P7mLinuxToolbox-ARSSPlugin

Legend: [ ] to do | [x] done. This todo is local to the ARSS plugin repo (not tracked in the host repo).

## Next

- [x] **ARSS-1** — Multi-account / multi-endpoint configuration model
  - Acceptance: plugin settings support multiple named endpoints and multiple accounts (an account belongs to/selects an endpoint). UI and CLI option model can address a selected account without breaking existing single-account defaults.
  - Notes/needs to confirm: account fields (name, username, domain/type-otp-auth, cert-id, type-hsm, endpoint ref); secret handling (never persist passwords/OTPs); backward-compatible migration from current single `aruba-sign.json`.
  - Verify: settings load/save/migration tests + manual smoke test.
  - Implemented: v2 `aruba-sign.json` (endpoints + accounts + defaultAccountId), migration from legacy flat file, username persisted (no password/OTP), `account` plugin option, config/login dropdowns, timeout per endpoint.

- [x] **ARSS-2** — Per-account OTP policy/flow
  - Acceptance: each account can indicate whether OTP is required (or required-by-mode). Sign flow prompts only when needed; non-interactive CLI can pass OTP explicitly; no OTP persisted.
  - Notes/needs to confirm: OTP source modes (prompt now / external / not required) based on real Aruba account types.
  - Verify: option/flow unit tests + manual smoke test.
  - Implemented: per-account `otpRequired` bool (default true). `true` = prompt at sign time or use explicit `otp`; `false` = no prompt / no `otpPwd`. Explicit `otp` option still supported; no OTP persisted.

- [ ] **ARSS-3** — Align with host plugin signing-config contract (Task 20b in host)
  - Acceptance: plugin adopts the host contract for plugin-defined signing config once decided; Config tab exposes account/endpoints management; Sign page can pick configured account.
  - Verify: plugin tests + host integration smoke test.

## Done

- [x] Basic Aruba remote signing plugin (single endpoint/account settings, OTP at sign time, Config/Sign views, tag release zip).
