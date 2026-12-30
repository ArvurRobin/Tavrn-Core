# Tavrn-Core

Tavrn is a self-hosted, decentralized, open-source chat platform. This repository holds the code that its programs
share.

**Status:** just started. There is no code here yet.

| Library | Content | Used by |
| --- | --- | --- |
| Tavrn.Protocol | Message format, permission levels, version rules | All programs |
| Tavrn.Hosting | Settings, database writer, certificates, login checks, backups, updates, logs | Server, Coordinator |
| Tavrn.Client | What an app needs to talk to a Server | Apps, test client |
| Tavrn.Client.Encryption | End-to-end encryption of direct messages | Installed apps, test client |

Each library is added when the first program needs it.

## How the other repositories use it

[Tavrn-Server](https://github.com/ArvurRobin/Tavrn-Server),
[Tavrn-Network-Coordinator](https://github.com/ArvurRobin/Tavrn-Network-Coordinator) and
[Tavrn-App](https://github.com/ArvurRobin/Tavrn-App) include this repository as a Git submodule in their folder `core`.
Each of them points to one exact version, so a change here reaches a program only when that program moves to the new
version. To build Tavrn, start in one of those repositories.

## Shared rules

This repository also holds the rules that all Tavrn code follows. Breaking one stops the build.

| File | Purpose |
| --- | --- |
| `.editorconfig` | Formatting, naming and style. Every repository has the same copy |
| `build/Tavrn.props` | Build settings for every project |
| `build/BannedSymbols.txt` | Forbidden calls, with the reason for each |
| `Directory.Packages.props` | The version of every library |

## Licence

Tavrn is free software under the [AGPL-3.0](LICENSE). Whoever offers a modified version to others, also as a hosted
service, must publish their changes.

An [extra permission for the App Store](LICENSE-EXCEPTION.md) is planned. It is still a draft, and contributions from
others can only be accepted once it is final.

## Security

Please report security holes [privately](SECURITY.md).
