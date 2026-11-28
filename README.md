# DiscordClient

[![NuGet](https://img.shields.io/nuget/v/AndanteTribe.DiscordClient.svg)](https://www.nuget.org/packages/AndanteTribe.DiscordClient/) [![Release](https://img.shields.io/github/v/release/AndanteTribe/DiscordClient.svg)](https://github.com/AndanteTribe/DiscordClient/releases) [![License](https://img.shields.io/github/license/AndanteTribe/DiscordClient.svg)](./LICENSE)

English | [日本語](./README_JA.md)

## Overview

**DiscordClient** is a strongly typed [Discord API](https://discord.com/developers/docs) client. Its async API methods and request and response models are generated from Discord's OpenAPI specification.

- APIs are grouped by resource, including users, channels, guilds, interactions, and webhooks.
- Supports Native AOT on .NET 10 and .NET 11 and uses source-generated `System.Text.Json` metadata for JSON serialization.
- `Optional<T>` lets update requests distinguish an omitted field from an explicit `null`.

## Installation

### Requirements

The package targets .NET Standard 2.1, .NET 10, and .NET 11. Building from source or using C# 15 union features requires a compiler that supports C# 15, such as the compiler in the .NET 11 SDK. If C# 15 is still a preview in your SDK, set `<LangVersion>preview</LangVersion>` in your project file.

### NuGet

Install [AndanteTribe.DiscordClient](https://www.nuget.org/packages/AndanteTribe.DiscordClient/) from NuGet.

#### .NET CLI

```sh
dotnet add package AndanteTribe.DiscordClient
```

#### Package Manager

```powershell
Install-Package AndanteTribe.DiscordClient
```

### Unity

You can install `AndanteTribe.DiscordClient` in Unity by using [NuGetForUnity](https://github.com/GlitchEnzo/NuGetForUnity). For setup instructions, see the [NuGetForUnity README](https://github.com/GlitchEnzo/NuGetForUnity#readme).

Unity projects require **Unity 6.7 (`6000.7`) or later**. On Unity 6.7 (`6000.7`) and Unity 7.0 (`7000.0`), enable the preview language version by passing `-langversion:preview` in one of these ways:

- Add `-langversion:preview` on its own line in `Assets/csc.rsp`.
- In **Edit > Project Settings > Player > Other Settings > Script Compilation > Additional Compiler Arguments**, add `-langversion:preview` and select **Apply**.

## Quick Start

Set `ApiToken` in the object initializer to your bot token, without the `Bot` prefix. The client uses the `Bot` authentication scheme by default.

```csharp
using System;
using AndanteTribe.Api.Discord;

using var client = new DiscordClient
{
    ApiToken = "YOUR_BOT_TOKEN"
};

var bot = await client.UsersApi.GetMyUserAsync();
Console.WriteLine(bot.Username);
```

To send a message with the same client, import `AndanteTribe.Api.Discord.Model` at the top of your file and pass the target channel ID and a `MessageCreateRequest`:

```csharp
var message = await client.ChannelsApi.CreateMessageAsync(
    "YOUR_CHANNEL_ID",
    new MessageCreateRequest { Content = "Hello from DiscordClient!" });
```

## API Reference

- [`DiscordClient`](./src/DiscordClient/DiscordClient.cs) — configures authentication, request timeouts, and retry attempts. Set `ApiToken` to supply a token explicitly, and set `AuthenticationScheme` to `"Bearer"` when using an OAuth2 access token.
- [REST API interfaces](./src/DiscordClient/Gen/Api) — each interface documents the HTTP method and route for its operations.
- [Request and response models](./src/DiscordClient/Gen/Model) — strongly typed models for Discord API payloads.
- [`Optional<T>`](./src/DiscordClient/Optional.cs) — leave an update field unset to omit it, or assign `null` to send an explicit JSON `null` where the field allows it.

## License

This library is licensed under the [MIT License](./LICENSE).
