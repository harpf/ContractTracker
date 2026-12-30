# Code signing policy

> **Status:** Code signing through the SignPath Foundation is **not active yet**. Until
> it is, releases are **not signed**. This includes all releases so far, up to and including 1.0.0. Windows may show a SmartScreen warning during
> installation (see the [README](README.md#install)).

Once signing is active, the following applies:

Free code signing provided by [SignPath.io](https://about.signpath.io),
certificate by [SignPath Foundation](https://signpath.org).

## What is signed

Only files built from the source code in this repository are signed:

- the Windows installer `LevITec.ContractTracker-win-Setup.exe`
- the program files it contains, such as `ContractTracker.Desktop.exe`
- the update packages published with each release

Third-party components that ship with the app (for example the .NET runtime, Avalonia,
SQLCipher and Velopack) keep their original signature or remain unsigned. They are never
re-signed with the ContractTracker certificate.

## How releases are built

- Every release is built automatically by GitHub Actions from a version tag (`vX.Y.Z`)
  in this repository. The build definition is
  [`.github/workflows/release.yml`](.github/workflows/release.yml).
- The build runs all automated tests first. If a test fails, nothing is published.
- No release is built or signed on a personal computer.
- Every signing request is approved manually before the files are signed.

## Team roles

ContractTracker is currently maintained by one person, the owner of this repository.

| Role | Members |
|---|---|
| Committers and reviewers | [harpf](https://github.com/harpf) (repository owner) |
| Approvers | [harpf](https://github.com/harpf) (repository owner) |

- **Committers** may change the source code without further review.
- **Reviewers:** a committer reviews every change from anyone else (for example a pull
  request) before it is merged. Changes to build scripts and to the GitHub Actions
  workflows get particular attention.
- **Approvers** decide whether a release may be signed and approve each signing request.

All team members use multi-factor authentication for GitHub and SignPath.

## Privacy

ContractTracker has no user account, no telemetry and no cloud service of its own. The
only network connection is the update check against the GitHub releases of this project.
Details are in the [privacy policy](PRIVACY.md).

## Reporting a problem

If you think a signed file was not built from this repository, or that it behaves in a
way not described here, please open an issue in this repository.
