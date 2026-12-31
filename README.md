# Tavrn-Core

Tavrn is a self-hosted, decentralized, open-source chat platform. This repository holds the code that its programs
share.

**Status:** early. Tavrn.Hosting is the only library so far. It has the settings file, data folder, technical log and
database, and the parts for a safe login: keys, passwords, authenticator codes, one-time codes, recovery file, and limits
against guessing.

| Library | Content | Used by |
| --- | --- | --- |
| Tavrn.Protocol | Message format, permission levels, version rules | All programs |
| Tavrn.Hosting | Settings, database writer, certificates, login checks, backups, updates, logs | Node, Coordinator |
| Tavrn.Client | What an app needs to talk to a Node | Apps, test client |
| Tavrn.Client.Encryption | End-to-end encryption of direct messages | Installed apps, test client |

Each library is added when the first program needs it.

## How the other repositories use it

[Tavrn-Node](https://github.com/ArvurRobin/Tavrn-Node),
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
| `build/Tavrn.NativeProgram.props` | Build and memory settings for the programs Tavrn ships |
| `build/BannedSymbols.txt` | Forbidden calls, with the reason for each |
| `Directory.Packages.props` | The version of every library |

`tests/Tavrn.Testing` holds helpers that the tests of all repositories share.

## Build and test

You need [Git](https://git-scm.com) and the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0).

```shell
dotnet build
dotnet test
```

## Measuring tools

**Load generator:** opens many connections, sends messages and shows how long they take to reach everyone. Given a
process ID, it also shows the memory and CPU of that program. This example uses 200 connections and 10 messages per
second for 30 seconds:

```shell
dotnet run -c Release --project tools/Tavrn.LoadGenerator -- ws://127.0.0.1:8080/connect 200 10 30 4711
```

It speaks a simple stand-in format until Tavrn's own message format exists.

**Benchmarks:** measure the time and memory of single functions.

```shell
dotnet run -c Release --project benchmarks/Tavrn.Core.Benchmarks -- --filter '*'
```

## Licence

Tavrn is free software under the [AGPL-3.0](LICENSE). Whoever offers a modified version to others, also as a hosted
service, must publish their changes.

An [extra permission for the App Store](LICENSE-EXCEPTION.md) is planned. It is still a draft, and contributions from
others can only be accepted once it is final.

## Security

Please report security holes [privately](SECURITY.md).
