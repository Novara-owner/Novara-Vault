# Code signing policy

<p align="center"><strong>English</strong> · <a href="CODE_SIGNING_POLICY.zh-CN.md">简体中文</a></p>

> See also: [Verifying your download](VERIFYING.md) — the checks you can run yourself. · [Build Provenance](PROVENANCE.md) — how a release is produced. · [Privacy Policy](../PRIVACY.md)

**Last updated:** 2026-12-05

**Novara does not provide Authenticode code signing.** There is no Authenticode certificate for this project, and the installer is not signed with one. Windows can therefore show a SmartScreen warning on first run, and the publisher shown by Windows is not a verified identity.

That is a deliberate, stated limit rather than an oversight: verify the bytes instead of trusting a Windows publisher name.

## What is signed

- **Sigstore (keyless).** From 10.1 on, the release workflow signs the Windows installer and the container image with [Sigstore](https://www.sigstore.dev/) in keyless mode. The installer's signature ships as `signature.bundle` on the release page; the image signature is stored in the registry. Each signature carries a short-lived certificate that pins the repository, workflow file and tag, and is recorded in the public transparency log.
- **SHA-256.** Every release ships `SHA256SUMS` for the installer, and `latest.json` carries the same hash for the in-app updater.
- **SBOM.** Every server release ships an SPDX SBOM generated with Syft.
- **Authenticode: none.** No release is Authenticode-signed, and earlier releases were not signed retrospectively.

The exact verification commands are in [VERIFYING.md](VERIFYING.md).

## Roles and release approval

Novara is maintained by a single GitHub account ([@Novara-owner](https://github.com/Novara-owner)), which authors, reviews and releases changes. Release artifacts are built by the repository's CI workflow ([`.github/workflows/ci.yml`](../.github/workflows/ci.yml)) from the tagged source; the Sigstore signature is produced by that same workflow. There is no separate Authenticode signing request or certificate approval step, because no Authenticode certificate exists.

## Privacy

The project's privacy policy is [PRIVACY.md](../PRIVACY.md) ([简体中文](../PRIVACY.zh-CN.md)). In short: Novara is local-first, and it transfers no information to us or to any third party unless you ask it to.

## Status

No Authenticode signature is provided now, and 14.0 does not add one. The Windows installer may trigger SmartScreen on first run; use "More info → Run anyway" only after verifying the SHA-256 and, for 10.1 and later, the Sigstore signature. Installers released before 10.1 have no `signature.bundle` and were not signed retrospectively.

## Related documents

- [Verifying your download](VERIFYING.md) — the checks themselves
- [Build Provenance](PROVENANCE.md) — the pipeline, what every release ships, and what we do not claim
- [PRIVACY.md](../PRIVACY.md) — what the application does with your data
- [LICENSE.md](../LICENSE.md) — MIT
