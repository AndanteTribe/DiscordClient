#:package ConsoleAppFramework@5.8.1
#:package ProcessX@2.0.0
#:package ZLinq@1.6.1

using System.Text.Json.Nodes;
using ConsoleAppFramework;
using ProcessX;
using ZLinq;
using static ProcessX.Zx;

var app = ConsoleApp.Create();
app.Add("generate", GenerateAsync);
app.Add("pull-request", PullRequestAsync);
await app.RunAsync(args);

static async Task GenerateAsync(string spec, CancellationToken cancellationToken)
{
    const string standardSettings = "packageName=AndanteTribe.Api.Discord,clientClassName=DiscordClient,modelPackage=Model,useDateTimeOffset=true";
    const string statusSettings = standardSettings + ",discordStatusResult=true";
    const string updateSettings = standardSettings + ",discordUpdateModel=true";
    const string generatorDirectory = "tools/openapi-generator";
    var workspace = Directory.GetCurrentDirectory();
    var apiDirectory = Path.Combine(workspace, "src/DiscordClient/Gen/Api");
    var specFile = Path.GetFullPath(spec);
    using var input = File.OpenRead(specFile);
    var document = JsonNode.Parse(input)!.AsObject();

    var directories = (ReadOnlySpan<string>)["src/DiscordClient/Gen", "tests/DiscordClient.Tests/Gen"];
    foreach (var directory in directories)
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The spec has no tags. Preserve the public API groups and split searches with status-specific return types.
    var operationsByTag = document["paths"]!.AsObject().AsValueEnumerable()
        .Select(static path => (Tag: path.Key.Split('/')[1], Methods: path.Value!.AsObject()))
        .SelectMany(
            static path => path.Methods.AsValueEnumerable()
                .Where(static method => method.Key is "get" or "put" or "post" or "delete" or "options" or "head" or "patch" or "trace"),
            static (path, method) => (path.Tag, Operation: method.Value!))
        .ToLookup(static op => op.Tag, static op =>
        {
            var hasStatusResult = op.Operation["responses"]!.AsObject().AsValueEnumerable()
                .Where(static response => response.Key.StartsWith('2'))
                .Select(static response => (string?)response.Value?["content"]?["application/json"]?["schema"]?["$ref"])
                .OfType<string>()
                .Distinct(StringComparer.Ordinal)
                .Skip(1)
                .Any();
            return (Id: op.Operation["operationId"]!.GetValue<string>(), HasStatusResult: hasStatusResult);
        });
    foreach (var group in operationsByTag)
    {
        var batches = group.AsValueEnumerable().ToLookup(static op => op.HasStatusResult, static op => op.Id);
        foreach (var batch in batches)
        {
            var settings = batch.Key switch
            {
                false => standardSettings,
                true when batches.Count > 1 => statusSettings + ",discordPartialGroup=true",
                true => statusSettings,
            };

            var ids = batch.AsValueEnumerable().JoinToString('|');
            var filter = $"FILTER=operationId:{ids},SET_TAGS_FOR_ALL_OPERATIONS={group.Key}";
            string[] inlineOptions = group.Key == "lobbies" ? ["--inline-schema-options", "SKIP_SCHEMA_REUSE=true"] : [];
            var output = batch.Key ? Path.Combine(apiDirectory, "Status") : apiDirectory;
            await run($"""
                openapi-generator-cli generate -g csharp -i {specFile} -o {output} -t templates
                --global-property apis,apiDocs=false,apiTests=false
                --additional-properties {settings}
                -c config.json --openapi-normalizer {filter} {inlineOptions}
                """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);
        }
    }

    await run($"""
        openapi-generator-cli generate -g csharp -i {specFile} -o {workspace} -t templates
        --global-property apis,apiTests=false,apiDocs=false,supportingFiles=DiscordClient.Multipart.g.cs:SearchResults.g.cs:update-models.txt
        --additional-properties {standardSettings}
        -e handlebars -c multipart.json --ignore-file-override multipart.ignore
        """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);

    // Discord's enum titles and wire values are available together before OpenAPI normalization.
    var enums = GetSchemaEnums(document);
    var mappings = enums.AsValueEnumerable().Select(static schema => $"{schema.Key}={schema.Key}").JoinToString(',');
    var enumConfig = Path.GetFullPath("artifacts/openapi/schema-enums.json");
    var config = JsonNode.Parse(File.ReadAllText("tools/openapi-generator/config.json"))!.AsObject();
    config["additionalProperties"]!["discordEnums"] = enums;
    await File.WriteAllTextAsync(enumConfig, config.ToJsonString(), cancellationToken);
    await run($"""
        openapi-generator-cli generate -g csharp -i {specFile} -o {workspace} -t templates
        --global-property models,modelTests=false,modelDocs=false,supportingFiles=SchemaEnums.g.cs
        --additional-properties {standardSettings}
        -c {enumConfig} --schema-mappings {mappings}
        """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);

    // The lobby and poll models need their own options. The shared integration model keeps its creation contract.
    var updateModels = File.ReadLines("artifacts/openapi/update-models.txt")
        .AsValueEnumerable()
        .Select(static line => line.Trim())
        .Where(static name => name is not ("" or "edit_lobby_request" or "PollCreateRequest" or "ApplicationIntegrationTypeConfiguration"))
        .Distinct(StringComparer.Ordinal)
        .Order(StringComparer.Ordinal)
        .JoinToString(':');
    await run($"""
        openapi-generator-cli generate -g csharp -i {specFile} -o {workspace} -t templates
        --global-property models={updateModels},supportingFiles=UpdateJsonSerializerContext.g.cs,modelTests=false,modelDocs=false
        --additional-properties {updateSettings}
        -c config.json --schema-mappings ApplicationTypes=ApplicationTypes,GuildScheduledEventPrivacyLevels=GuildScheduledEventPrivacyLevels
        """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);

    await run($"""
        openapi-generator-cli generate -g csharp -i {specFile} -o {workspace} -t templates
        --global-property models=edit_lobby_request,modelTests=false,modelDocs=false
        --additional-properties {updateSettings}
        -c config.json --inline-schema-options SKIP_SCHEMA_REUSE=true
        """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);

    await run($"""
        openapi-generator-cli generate -g csharp -i {specFile} -o {workspace} -t templates
        --global-property models=PollCreateRequest,modelTests=false,modelDocs=false
        --additional-properties {updateSettings}
        -c config.json --openapi-normalizer SIMPLIFY_ONEOF_ANYOF=false
        --schema-mappings PollCreateRequest_layout_type=PollLayoutTypes
        """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);

    await run($"""
        openapi-generator-cli generate -g csharp -i {specFile} -o {workspace} -t templates
        --global-property models=PollResponse:PurchaseNotificationResponse:WidgetMember,modelTests=false,modelDocs=false
        --additional-properties {standardSettings}
        -c config.json --openapi-normalizer SIMPLIFY_ONEOF_ANYOF=false
        """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);

    await run($"""
        openapi-generator-cli generate -g csharp -i {specFile} -o {workspace} -t templates
        --global-property models=InnerErrors,modelTests=false,modelDocs=false
        --additional-properties {standardSettings},discordErrorModels=true
        -c config.json
        """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);

    await run($"""
        openapi-generator-cli generate -g csharp -i {specFile} -o {workspace} -t templates
        --global-property models,modelDocs=false,modelTests=false,supportingFiles=UnionConverters.g.cs
        --additional-properties {standardSettings}
        -e handlebars -c multipart.json --ignore-file-override model-metadata.ignore
        """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);

    await run($"""
        openapi-generator-cli generate -g csharp -i {specFile} -o {workspace} -t templates
        --global-property models,apis,modelDocs=false,apiDocs=false,modelTests=false,apiTests=false,supportingFiles=DiscordClientJsonSerializerContext.cs:DiscordApiException.g.cs:FileParameter.cs
        --additional-properties {standardSettings}
        -c config.json --ignore-file-override context.ignore
        """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);

    await run($"""
        openapi-generator-cli generate -g csharp -i {specFile} -o {workspace} -t templates
        --global-property apis,apiDocs=false,apiTests=false,supportingFiles=DiscordRestContractTests.g.cs
        --additional-properties {standardSettings}
        -e handlebars -c test-fixtures.json --ignore-file-override multipart.ignore
        """).Cwd(generatorDirectory).Inherit().ExecuteAsync(cancellationToken);
}

static JsonObject GetSchemaEnums(JsonObject document)
{
    var queryReferences = new HashSet<string>(StringComparer.Ordinal);
    foreach (var (_, item) in document["paths"]!.AsObject())
    {
        var path = item!.AsObject();
        foreach (var owner in path.AsValueEnumerable().Select(static p => p.Value).OfType<JsonObject>().Prepend(path))
        {
            if (owner["parameters"] is not JsonArray parameters)
            {
                continue;
            }
            foreach (var parameter in parameters)
            {
                if ((string?)parameter!["in"] == "query")
                {
                    CollectQueryReferences(parameter["schema"]!);
                }
            }
        }
    }
    var enums = new JsonObject();
    foreach (var (name, schema) in document["components"]!["schemas"]!.AsObject())
    {
        if (schema?["oneOf"] is not JsonArray { Count: > 0 } alternatives ||
            alternatives[0] is not JsonObject first || !first.ContainsKey("const"))
        {
            continue;
        }
        var isQuery = queryReferences.Contains($"#/components/schemas/{name}");
        var isString = first["const"]!.GetValueKind() == System.Text.Json.JsonValueKind.String;
        var members = new JsonArray();
        foreach (var alternative in alternatives)
        {
            var value = alternative!["const"]!;
            var title = alternative["title"]!.GetValue<string>();
            // lambda.lowercase escapes C# keywords (e.g. STRING -> varString) before Pascal casing.
            JsonNode member = new JsonObject
            {
                ["title"] = title,
                ["lowercaseTitle"] = title.ToLowerInvariant(),
                ["literal"] = value.ToJsonString(),
            };
            if (isQuery && isString)
            {
                member["queryValue"] = Uri.EscapeDataString(value.GetValue<string>());
            }
            members.Add(member);
        }
        enums[name] = new JsonObject { ["isQuery"] = isQuery, ["isString"] = isString, ["members"] = members };
    }
    return enums;

    void CollectQueryReferences(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            if ((string?)obj["$ref"] is { } reference)
            {
                queryReferences.Add(reference);
            }
            foreach (var child in obj.AsValueEnumerable().Select(static p => p.Value).OfType<JsonNode>())
            {
                CollectQueryReferences(child);
            }
        }
        else if (node is JsonArray array)
        {
            foreach (var child in array.AsValueEnumerable().OfType<JsonNode>())
            {
                CollectQueryReferences(child);
            }
        }
    }
}

static async Task PullRequestAsync(string repository, string baseBranch, CancellationToken cancellationToken)
{
    _ = await run("git add -A -- src/DiscordClient/Gen tests/DiscordClient.Tests/Gen").ExecuteAsync(cancellationToken);
    var stagedDiff = run("git diff --cached --quiet").NoThrow();
    var stagedResult = await stagedDiff.ExecuteAsync(cancellationToken);
    if (stagedResult.ExitCode is not (0 or 1))
    {
        throw new ProcessErrorException(stagedDiff.ToString(), stagedResult);
    }

    if (stagedResult.ExitCode == 0)
    {
        Console.WriteLine("Generated sources are up to date.");
        return;
    }

    var baseSha = (await run("git rev-parse HEAD").Quiet().ExecuteAsync(cancellationToken)).StdOut;
    var branch = $"github-actions/openapi-update-{baseSha}";
    var remoteTree = (await run($"git for-each-ref --format=%(tree) refs/remotes/origin/{branch}").Quiet().ExecuteAsync(cancellationToken)).StdOut;
    var stagedTree = (await run("git write-tree").Quiet().ExecuteAsync(cancellationToken)).StdOut;
    if (remoteTree != stagedTree)
    {
        _ = await run("gh auth setup-git").ExecuteAsync(cancellationToken);
        _ = await run("git -c user.name=github-actions[bot] -c user.email=41898282+github-actions[bot]@users.noreply.github.com commit -m 'Regenerate Discord REST client and contract tests'").ExecuteAsync(cancellationToken);
        _ = await run($"git push --force-with-lease origin HEAD:refs/heads/{branch}").ExecuteAsync(cancellationToken);
    }

    var existing = await run($"gh pr list --repo {repository} --state open --base {baseBranch} --head {branch} --json isCrossRepository --jq 'any(.[]; .isCrossRepository == false)'").Quiet().ExecuteAsync(cancellationToken);
    if (existing.StdOut == "false")
    {
        _ = await run($"gh pr create --repo {repository} --base {baseBranch} --head {branch} --title 'Regenerate Discord REST client' --body ''").ExecuteAsync(cancellationToken);
    }
}