<!-- SPDX-License-Identifier: MIT -->
<!-- Copyright (c) 2026 Cristian Antonioli (crisim) -->

# P7mLinuxToolbox Plugin — Aruba Remote Sign

ArubaSignService remote-signing plugin for [P7mLinuxToolbox](https://github.com/crisim/P7mLinuxToolbox)
(`aruba-sign`). Targets the consumer product with one document at a time; business tenants reuse
the same binary with different options.

## Layout

- Sign form: **username + password only**. The OTP is requested at sign time, so it cannot expire
  while the form sits open.
- Config page: **endpoint (Server 1), Server 2 failover, domain, certificate id, HSM type**.
  The plugin persists these itself in `~/.config/P7mLinuxToolbox/aruba-sign.json`; the host only
  renders the view. No credentials, passwords, or OTPs are ever written there.
- Consumer defaults: production endpoint
  `https://arss.arubapec.it/ArubaSignService/ArubaSignService`, `domain=firma`, `cert-id=AS0`,
  `type-hsm=COSIGN`, 60 s timeout.
- Business override: same build, different settings (e.g. `domain=fr<Name>`, custom `base-url`,
  optional `server2`). Demo endpoint: `https://arss.demo.firma-automatica.it/ArubaSignService/ArubaSignService`.

## CLI

```bash
# install: copy the built DLL into <host>/plugins/aruba-sign/
# GUI default: <Gui bin dir>/plugins/ ; CLI default: ./plugins or --plugins-dir
dotnet run --project src/P7mLinuxToolbox.Cli -c Release -- \
  sign input.pdf output.p7m --plugin aruba-sign \
  --plugin-opt username=... --plugin-opt password=... --plugin-opt otp=123456
```

Explicit `--plugin-opt` values (`base-url`, `server2`, `domain`, `cert-id`, `type-hsm`,
`timeout-seconds`, `otp`) override the persisted Config-page settings. `otp` may be omitted for an
interactive host, which prompts at sign time. Endpoints must be HTTPS; `http://` is accepted only
for on-prem servers and is flagged as insecure.

## Build and test

```bash
dotnet build P7mPluginAruba.slnx -c Release --nologo
dotnet test P7mPluginAruba.slnx -c Release --nologo
```

Live tests against a real Aruba account are opt-in (env-gated) and never committed with secrets;
offline unit tests use deterministic XML fixtures.

## Host contract reference

The plugin builds against the released host plugin-contracts package:

```xml
<PackageReference Include="P7mLinuxToolbox.PluginContracts" Version="0.4.2" />
```

For local host development, swap that line for a `ProjectReference` to the host checkout. The
plugin DLL must never be deployed together with a copy of `P7mLinuxToolbox.PluginContracts.dll`;
the host supplies the contracts at runtime. Avalonia must stay exactly at the host version
(currently `12.0.4`) or the host ignores the plugin views.

## Packaging rules

- **Version match is mandatory.** `Directory.Build.props` sets `<Version>0.4.2</Version>`, matching
  the host plugin-contracts release line (lockstep with the app). `PluginLoader` compares
  informational versions (build metadata after `+` is ignored) and discards a plugin on mismatch.
- **One folder per plugin.** Deploy `plugins/aruba-sign/P7mLinuxToolbox.Plugin.Aruba.dll` (plus any
  private dependencies). Do not copy Core, Avalonia, `CommunityToolkit.Mvvm`, or BCL DLLs: the host
  supplies them.
- **View models** use `CommunityToolkit.Mvvm.ObservableObject` 8.4.2, the same version the host
  loads. The plugin folder does not need to contain the toolkit assembly.
- **Private dependencies** (if added later) go in the same `aruba-sign/` folder and load in the
  plugin's isolated `AssemblyLoadContext`; anything else falls back to assemblies already available
  to the host.

## Release

- `scripts/package-release.sh <version>` builds
  `artifacts/release/<version>/assets/P7mLinuxToolbox.Plugin.Aruba-<version>.zip` with the
  `plugins/aruba-sign/` layout (plus `README.md`, `LICENSE`) and a `SHA256SUMS.txt` (git-ignored).
- Pushing a tag `v*` runs the same script in CI and attaches the zip to a GitHub Release
  (the `release` job in `.github/workflows/build.yml`).

## License

MIT. See [LICENSE](LICENSE).
