# DiscordClient

[![NuGet](https://img.shields.io/nuget/v/AndanteTribe.DiscordClient.svg)](https://www.nuget.org/packages/AndanteTribe.DiscordClient/) [![Release](https://img.shields.io/github/v/release/AndanteTribe/DiscordClient.svg)](https://github.com/AndanteTribe/DiscordClient/releases) [![License](https://img.shields.io/github/license/AndanteTribe/DiscordClient.svg)](./LICENSE)

[English](./README.md) | 日本語

## 概要

**DiscordClient** は、[Discord API](https://discord.com/developers/docs) 向けの型付き API クライアントです。非同期 API メソッドとリクエスト・レスポンスのモデルは、Discord の OpenAPI 仕様から生成されています。

- ユーザー、チャンネル、ギルド、インタラクション、Webhook など、リソースごとに API がまとまっています。
- .NET 10 と .NET 11 で Native AOT に対応し、JSON のシリアル化にはソース生成された `System.Text.Json` のメタデータを使います。
- `Optional<T>` を使うと、更新リクエストでフィールドを省略する場合と、明示的に `null` を送る場合を区別できます。

## インストール

### 動作要件

パッケージは .NET Standard 2.1、.NET 10、.NET 11 を対象としています。ソースからビルドする場合や C# 15 のユニオン機能を使う場合は、.NET 11 SDK に含まれるコンパイラーなど、C# 15 に対応するコンパイラーが必要です。使用する SDK で C# 15 がプレビューの場合は、プロジェクトファイルに `<LangVersion>preview</LangVersion>` を設定してください。

### NuGet

NuGet から [AndanteTribe.DiscordClient](https://www.nuget.org/packages/AndanteTribe.DiscordClient/) をインストールします。

#### .NET CLI

```sh
dotnet add package AndanteTribe.DiscordClient
```

#### Package Manager

```powershell
Install-Package AndanteTribe.DiscordClient
```

### Unity

Unity では [NuGetForUnity](https://github.com/GlitchEnzo/NuGetForUnity) を使って `AndanteTribe.DiscordClient` をインストールできます。NuGetForUnity の導入手順は、[NuGetForUnity の README](https://github.com/GlitchEnzo/NuGetForUnity#readme) を参照してください。

**Unity 6.7（`6000.7`）以上**が必要です。Unity 6.7（`6000.7`）または Unity 7.0（`7000.0`）では、次のいずれかの方法で `-langversion:preview` を指定してください。

- `Assets/csc.rsp` に `-langversion:preview` を1行追加します。
- **Edit > Project Settings > Player > Other Settings > Script Compilation > Additional Compiler Arguments** に `-langversion:preview` を追加し、**Apply** を選択します。

## クイックスタート

オブジェクト初期化子で `ApiToken` にボットトークンを設定します。クライアントは既定で `Bot` 認証スキームを使うため、トークンに `Bot` プレフィックスを付ける必要はありません。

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

同じクライアントでメッセージを送信するには、ファイルの先頭に `using AndanteTribe.Api.Discord.Model;` を追加し、送信先のチャンネル ID と `MessageCreateRequest` を渡します。

```csharp
var message = await client.ChannelsApi.CreateMessageAsync(
    "YOUR_CHANNEL_ID",
    new MessageCreateRequest { Content = "Hello from DiscordClient!" });
```

## API リファレンス

- [`DiscordClient`](./src/DiscordClient/DiscordClient.cs) — 認証、リクエストのタイムアウト、試行回数を設定します。トークンを明示的に渡す場合は `ApiToken` を指定し、OAuth2 アクセストークンを使う場合は `AuthenticationScheme` に `"Bearer"` を指定します。
- [REST API インターフェース](./src/DiscordClient/Gen/Api) — 各操作に対応する HTTP メソッドとパスを確認できます。
- [リクエスト・レスポンスモデル](./src/DiscordClient/Gen/Model) — Discord API のペイロードに対応する型です。
- [`Optional<T>`](./src/DiscordClient/Optional.cs) — 更新フィールドを未設定にすると送信時に省略されます。`null` を許すフィールドに `null` を代入すると、JSON に明示的な `null` が含まれます。

## ライセンス

このライブラリは [MIT ライセンス](./LICENSE) で公開されています。
