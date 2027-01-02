# Tavrn-Core

Tavrn is a self-hosted, decentralized, open-source chat platform. This repository holds the code that its programs
share.

**Status:** early. Tavrn.Hosting has the settings file, data folder, technical log and database, and the parts for a
safe login: keys, passwords, authenticator codes, one-time codes, recovery file, and limits against guessing. It also
has the parts for encrypted backups and for signed updates that are undone if they do not work. Tavrn.Protocol has the
message format of the live connection and splits messages into their formatting, and Tavrn.Client keeps an app connected
to a Node.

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

## The release key

`tools/Tavrn.ReleaseTool` creates the key for signing releases and signs them. It never uses the internet and is meant for
a computer without a connection. [Releasing the Tavrn Node](https://github.com/ArvurRobin/Tavrn-Node/blob/main/docs/releasing.md)
describes how to use it.

## The live connection

Each app keeps one WebSocket open to its Node. The files in
[`src/Tavrn.Protocol/Messages`](src/Tavrn.Protocol/Messages) describe every message in
[Protocol Buffers](https://protobuf.dev) format, and start with the rules for changing them. The C# code for them is
generated while building.

`NodeClient` in Tavrn.Client does the work for an app: it checks the key of the Node before anything is sent, connects
again after a lost connection, continues with the first missed event and repeats unanswered requests without doing
anything twice.

## Formatted messages

Nodes store the text of a message the way it was typed. `FormattedText` in Tavrn.Protocol splits it into bold text, code,
quotes, mentions and so on, so that it looks the same in all apps.
[How messages are formatted](docs/message-formatting.md) lists everything that people can type.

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

It speaks a simple stand-in format until a Node can pass on chat messages.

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
