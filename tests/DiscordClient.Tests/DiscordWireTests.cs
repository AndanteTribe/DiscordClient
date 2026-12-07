using System.Net;
using System.Text;
using System.Text.Json;
using AndanteTribe.Api.Discord;
using AndanteTribe.Api.Discord.Client;
using AndanteTribe.Api.Discord.Model;
using Client = AndanteTribe.Api.Discord.DiscordClient;

namespace DiscordClient.Tests;

public class DiscordWireTests
{
    [Fact]
    public void MaxRetriesMustBePositive()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>("value", () =>
        {
            using var client = new Client { MaxRetries = 0 };
        });
        Assert.Equal(0u, error.ActualValue);
    }

    [Fact]
    public void UpdateFieldValueTypesHaveGeneratedJsonContracts()
    {
        var valueTypes = typeof(Client).Assembly.GetExportedTypes()
            .SelectMany(type => type.GetProperties()).Select(property => property.PropertyType)
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Optional<>))
            .Select(type => type.GetGenericArguments()[0]).Distinct();
        foreach (var type in valueTypes)
        {
            Assert.NotNull(DiscordClientJsonSerializerContext.Default.GetTypeInfo(type));
        }
    }

    [Fact]
    public void PublicUnionsHaveNoRawJsonCase()
    {
        var unions = typeof(Client).Assembly.GetExportedTypes()
            .Where(type => type.GetInterface("System.Runtime.CompilerServices.IUnion") != null);
        Assert.NotEmpty(unions);
        Assert.All(unions, type => Assert.Null(type.GetConstructor([typeof(JsonElement)])));
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"content":"hello"}""", "Multiple")]
    [InlineData("42", "No")]
    public void UntaggedUnionRequiresOneMatchingCase(string json, string reason)
    {
        Assert.False(JsonSerializer.IsReflectionEnabledByDefault);
        var contract = DiscordClientJsonSerializerContext.Default.ExecuteWebhookRequest;
        var error = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(json, contract));
        Assert.Contains($"{reason} {nameof(ExecuteWebhookRequest)}", error.Message);
    }

    [Fact]
    public void UniqueWebhookPropertySelectsCreateCase()
    {
        var value = JsonSerializer.Deserialize("""{"content":"hello","username":"news"}""",
            DiscordClientJsonSerializerContext.Default.ExecuteWebhookRequest);
        Assert.Equal("news", Assert.IsType<IncomingWebhookRequestPartial>(value.Value).Username);
    }

    private sealed record DerivedWebhookRequest(string Extra) : IncomingWebhookRequestPartial;

    [Fact]
    public void DerivedWebhookRequestWritesOnlyDeclaredCaseProperties()
    {
        var request = new ExecuteWebhookRequest(new DerivedWebhookRequest("local") { Username = "news" });
        var json = JsonSerializer.Serialize(request, DiscordClientJsonSerializerContext.Default.ExecuteWebhookRequest);
        Assert.Equal(/*lang=json,strict*/ """{"username":"news"}""", json);
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"max_age":0}""", 0)]
    [InlineData(/*lang=json,strict*/ """{"max_age":2592001}""", 2592001)]
    [InlineData(/*lang=json,strict*/ """{"max_age":5184000}""", 5184000)]
    [InlineData(/*lang=json,strict*/ """{"max_age":60,"unique":true}""", 60)]
    [InlineData(/*lang=json,strict*/ """{"max_age":null,"unique":true}""", null)]
    [InlineData(/*lang=json,strict*/ """{"unique":true}""", null)]
    public void GuildInviteMatchesByAgeOrGuildProperty(string json, int? expectedAge)
    {
        var invite = JsonSerializer.Deserialize(json, DiscordClientJsonSerializerContext.Default.CreateChannelInviteRequest);
        Assert.Equal(expectedAge, Assert.IsType<CreateGuildInviteRequest>(invite.Value).MaxAge);
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"max_age":1}""", "Multiple")]
    [InlineData(/*lang=json,strict*/ """{"max_age":2592000}""", "Multiple")]
    [InlineData(/*lang=json,strict*/ """{"max_age":null}""", "Multiple")]
    [InlineData("{}", "Multiple")]
    [InlineData(/*lang=json,strict*/ """{"max_age":-1}""", "No")]
    [InlineData(/*lang=json,strict*/ """{"max_age":5184001,"unique":true}""", "No")]
    public void InviteRejectsAmbiguousOrOutOfRangeAge(string json, string reason)
    {
        var contract = DiscordClientJsonSerializerContext.Default.CreateChannelInviteRequest;
        var error = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(json, contract));
        Assert.Contains($"{reason} {nameof(CreateChannelInviteRequest)}", error.Message);
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"entity_type":2}""", typeof(VoiceScheduledEventPatchRequestPartial))]
    [InlineData(/*lang=json,strict*/ """{"entity_metadata":{"location":"Hall"}}""", typeof(ExternalScheduledEventPatchRequestPartial))]
    [InlineData(/*lang=json,strict*/ """{"entity_type":null,"entity_metadata":{"location":"Hall"}}""", typeof(ExternalScheduledEventPatchRequestPartial))]
    public void ScheduledEventUsesTagOrMetadata(string json, Type expected)
    {
        var value = JsonSerializer.Deserialize(json, DiscordClientJsonSerializerContext.Default.UpdateGuildScheduledEventRequest);
        Assert.IsType(expected, value.Value);
    }

    [Fact]
    public void ShapeSelectionUsesOnlyDirectPropertiesWithExactNames()
    {
        var context = DiscordClientJsonSerializerContext.Default;
        var json = """{"extra":{"entity_type":2},"entity_metadata":{"location":"Hall"}}""";
        var result = JsonSerializer.Deserialize(json, context.UpdateGuildScheduledEventRequest);
        _ = Assert.IsType<ExternalScheduledEventPatchRequestPartial>(result.Value);

        var webhook = JsonSerializer.Deserialize("""{"user\u006eame":"news"}""", context.ExecuteWebhookRequest);
        Assert.Equal("news", Assert.IsType<IncomingWebhookRequestPartial>(webhook.Value).Username);
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("""{"USERNAME":"news"}""", context.ExecuteWebhookRequest));
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("""{"extra":{"username":"news"}}""", context.ExecuteWebhookRequest));
    }

    [Fact]
    public void AutoModerationPatchWithoutTagRequiresDistinctiveMetadata()
    {
        var contract = DiscordClientJsonSerializerContext.Default.UpdateAutoModerationRuleRequest;
        var value = JsonSerializer.Deserialize("""{"trigger_metadata":{"mention_total_limit":5}}""", contract);
        _ = Assert.IsType<MentionSpamUpsertRequestPartial>(value.Value);
        // Both the keyword and user-profile schemas declare keyword_filter.
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("""{"trigger_metadata":{"keyword_filter":["spam"]}}""", contract));
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"choices":[{"name":"one","value":"1"}]}""", typeof(InteractionApplicationCommandAutocompleteCallbackStringData))]
    [InlineData(/*lang=json,strict*/ """{"choices":[{"name":"one","value":1},{"name":"half","value":0.5}]}""", typeof(InteractionApplicationCommandAutocompleteCallbackNumberData))]
    [InlineData(/*lang=json,strict*/ """{"choices":[{"name":"one","value":1}]}""", null)]
    [InlineData(/*lang=json,strict*/ """{"choices":[{"name":"one","value":"1"},{"name":"half","value":0.5}]}""", null)]
    [InlineData(/*lang=json,strict*/ """{"choices":[]}""", null)]
    public void AutocompleteRequiresOneChoiceTypeForTheWholeArray(string json, Type? expected)
    {
        var contract = DiscordClientJsonSerializerContext.Default.ApplicationCommandAutocompleteCallbackRequestData;
        if (expected == null)
        {
            _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(json, contract));
        }
        else
        {
            Assert.IsType(expected, JsonSerializer.Deserialize(json, contract).Value);
        }
    }

    [Theory]
    [InlineData("42", typeof(long))]
    [InlineData("\"42\"", typeof(string))]
    public void NoncePreservesTheMatchingPrimitiveCase(string json, Type expected)
    {
        var contract = DiscordClientJsonSerializerContext.Default.MessageCreateRequestNonce;
        var nonce = JsonSerializer.Deserialize(json, contract);
        Assert.IsType(expected, nonce.Value);
        Assert.Equal(json, JsonSerializer.Serialize(nonce, contract));
    }

    [Fact]
    public void RoleIdsUnionReadsArrayAndWritesNullCase()
    {
        var contract = DiscordClientJsonSerializerContext.Default.CreateGuildInviteRequestRoleIds;
        var roles = JsonSerializer.Deserialize("""["123","456"]""", contract);
        Assert.Equal(["123", "456"], Assert.IsType<List<string>>(roles.Value));
        Assert.Equal("null", JsonSerializer.Serialize(JsonSerializer.Deserialize("null", contract), contract));
    }

    [Fact]
    public void UntaggedUnionConsumesOnlyTheMatchingValue()
    {
        var reader = new Utf8JsonReader(/*lang=json,strict*/ """[{"name":{"_errors":[]}},42]"""u8);
        Assert.True(reader.Read()); // array
        Assert.True(reader.Read()); // first element
        var errors = JsonSerializer.Deserialize(ref reader, DiscordClientJsonSerializerContext.Default.ErrorDetails);
        var fields = Assert.IsType<Dictionary<string, ErrorDetails>>(errors.Value);
        Assert.Empty(Assert.IsType<InnerErrors>(fields["name"].Value).Errors);
        Assert.Equal(JsonTokenType.EndObject, reader.TokenType);
        Assert.True(reader.Read());
        Assert.Equal(42, reader.GetInt32());
    }

    [Fact]
    public void InnerErrorsRejectsExtraPropertiesEvenThroughUnion()
    {
        const string json = """{"_errors":[],"field":{"_errors":[]}}""";
        var context = DiscordClientJsonSerializerContext.Default;
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(json, context.InnerErrors));
        _ = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(json, context.ErrorDetails));

        // Only InnerErrors is closed; an Error in its array may have additional fields.
        var leaf = JsonSerializer.Deserialize("""{"_errors":[{"code":42,"message":"invalid","extra":true}]}""", context.ErrorDetails);
        Assert.Equal(42, Assert.Single(Assert.IsType<InnerErrors>(leaf.Value).Errors).Code);
    }

    [Fact]
    public void UnionCasesRespectNumberHandling()
    {
        var options = new JsonSerializerOptions(DiscordClientJsonSerializerContext.Default.Options)
        {
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
                | System.Text.Json.Serialization.JsonNumberHandling.WriteAsString
        };
        var errors = JsonSerializer.Deserialize<ErrorDetails>("""{"_errors":[{"code":"42","message":"invalid"}]}""", options);
        Assert.Equal(42, Assert.Single(Assert.IsType<InnerErrors>(errors.Value).Errors).Code);
        MessageCreateRequestNonce nonce = 42L;
        Assert.Equal("\"42\"", JsonSerializer.Serialize(nonce, options));
    }

    [Fact]
    public async Task UpdateDistinguishesOmittedNullAndFalse()
    {
        using var client = new Client(new Handler(async request =>
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsByteArrayAsync());
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("description").ValueKind);
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("afk_channel_id").ValueKind);
            Assert.False(json.RootElement.TryGetProperty("region", out _));
            Assert.False(json.RootElement.GetProperty("premium_progress_bar_enabled").GetBoolean());
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }));
        var update = new GuildPatchRequestPartial { Description = null, AfkChannelId = null, PremiumProgressBarEnabled = false };
        Assert.False(update.Region.HasValue);
        Assert.True(update.Description.HasValue);
        Assert.Null(update.Description.Value);
        Assert.True(update.PremiumProgressBarEnabled.HasValue);
        _ = await Assert.ThrowsAsync<HttpRequestException>(async () => await client.GuildsApi.UpdateGuildAsync("1", update));
    }

    [Fact]
    public async Task NoContentOperationExposesDiscordErrorDetails()
    {
        const string json = /*lang=json,strict*/ """{"code":50035,"message":"Invalid Form Body","errors":{"name":{"_errors":[{"code":42,"message":"Invalid name"}]}}}""";
        using var client = new Client(new Handler(_ => Task.FromResult(JsonResponse(HttpStatusCode.BadRequest, json))));

        var error = await Assert.ThrowsAsync<DiscordApiException>(async () => await client.ChannelsApi.DeleteMessageAsync("1", "2"));
        Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
        using var response = new HttpResponseMessage(HttpStatusCode.BadRequest);
        var httpError = Assert.Throws<HttpRequestException>(response.EnsureSuccessStatusCode);
        Assert.Equal(httpError.Message, error.Message);
        Assert.Equal(50035, error.Error.Code);
        Assert.Equal("Invalid Form Body", error.Error.Message);
        var fields = Assert.IsType<Dictionary<string, ErrorDetails>>(error.Error.Errors!.Value.Value);
        Assert.Equal("Invalid name", Assert.Single(Assert.IsType<InnerErrors>(fields["name"].Value).Errors).Message);
    }

    [Theory]
    [InlineData("<html>Forbidden</html>")]
    [InlineData(/*lang=json,strict*/ """{"message":"Missing code"}""")]
    public async Task UnrecognizedErrorBodyPreservesHttpFailure(string body)
    {
        using var client = new Client(new Handler(_ => Task.FromResult(JsonResponse(HttpStatusCode.Forbidden, body))));
        var error = await Assert.ThrowsAsync<HttpRequestException>(async () => await client.ChannelsApi.DeleteMessageAsync("1", "2"));
        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
    }

    [Fact]
    public void EditLobbyCanClearOrOmitName()
    {
        var context = DiscordClientJsonSerializerContext.Default.EditLobbyRequest;
        Assert.Equal("{}", JsonSerializer.Serialize(new EditLobbyRequest(), context));
        Assert.Equal(/*lang=json,strict*/ """{"name":null}""", JsonSerializer.Serialize(new EditLobbyRequest { Name = null }, context));
    }

    [Theory]
    [InlineData(1, typeof(GuildIncomingWebhookResponse))]
    [InlineData(2, typeof(ChannelFollowerWebhookResponse))]
    [InlineData(3, typeof(ApplicationIncomingWebhookResponse))]
    public async Task WebhookUsesTypeProperty(int type, Type expected)
    {
        using var client = new Client(new Handler(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK,
            $$"""{"extra":[{"type":99}],"application_id":null,"avatar":null,"channel_id":"1","id":"2","name":"test","type":{{type}}}"""))));
        var webhook = await client.WebhooksApi.GetWebhookByTokenAsync("2", "sample");
        Assert.IsType(expected, webhook.Value);
    }

    [Fact]
    public void ActivityLocationUsesStringKindProperty()
    {
        var location = JsonSerializer.Deserialize("""{"id":"1","channel_id":"2","kind":"pc"}""",
            DiscordClientJsonSerializerContext.Default.EmbeddedActivityInstanceLocation);
        Assert.Equal("2", Assert.IsType<PrivateChannelLocation>(location.Value).ChannelId);
    }

    [Fact]
    public void NonNullableStringTagRejectsExplicitNull()
    {
        var contract = DiscordClientJsonSerializerContext.Default.EmbeddedActivityInstanceLocation;
        var error = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("""{"kind":null}""", contract));
        Assert.Contains("Expected String for property 'kind'", error.Message);
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"type":42}""", "42")]
    [InlineData("{}", "Missing")]
    [InlineData(/*lang=json,strict*/ """{"type":"1"}""", "Int32")]
    [InlineData(/*lang=json,strict*/ """{"type":null}""", "Int32")]
    public async Task WebhookRejectsInvalidOrMissingType(string json, string reason)
    {
        using var client = new Client(new Handler(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, json))));
        var error = await Assert.ThrowsAsync<JsonException>(async () => await client.WebhooksApi.GetWebhookByTokenAsync("2", "sample"));
        Assert.Contains("type", error.Message);
        Assert.Contains(reason, error.Message);
    }

    [Fact]
    public async Task InviteListDistinguishesKnownTypeAndNull()
    {
        using var client = new Client(new Handler(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK,
            /*lang=json,strict*/
                                 """[{"type":2,"code":"friend","expires_at":null,"channel":null},null]"""))));
        var invites = await client.ChannelsApi.ListChannelInvitesAsync("1");
        Assert.Collection(invites!,
            invite => Assert.Equal("friend", Assert.IsType<FriendInviteResponse>(invite.Value).Code),
            invite => Assert.Null(invite.Value));
    }

    [Fact]
    public async Task SearchReturnsIndexingStatusAndEncodesRepeatedQueryParameters()
    {
        using var client = new Client(new Handler(request =>
        {
            Assert.Equal("?sort_by=timestamp&content=two%20words&author_id=1&author_id=2&author_type=-bot&author_type=-37&pinned=false",
                request.RequestUri!.Query);
            return Task.FromResult(JsonResponse(HttpStatusCode.Accepted,
                /*lang=json,strict*/
                                     """{"message":"indexing","code":110000,"documents_indexed":4,"retry_after":2}"""));
        }));
        var result = await client.GuildsApi.GuildSearchAsync("1", sortBy: SortingMode.Timestamp,
            content: "two words", authorId: ["1", "2"], authorType: [AuthorType.NoBot, (AuthorType)(-37)], pinned: false);
        Assert.Equal(2, Assert.IsType<SearchIndexNotReadyResponse>(result.Value).RetryAfter);
    }

    [Fact]
    public async Task EntitlementQueryWritesScalarAndListUnionCases()
    {
        var queries = new List<string>();
        using var client = new Client(new Handler(request =>
        {
            queries.Add(request.RequestUri!.Query);
            return Task.FromResult(JsonResponse(HttpStatusCode.OK, "[]"));
        }));
        _ = await client.ApplicationsApi.GetEntitlementsAsync("1", skuIds: "1,2");
        _ = await client.ApplicationsApi.GetEntitlementsAsync("1", skuIds: new List<string> { "1/2", null! }, limit: 0);
        _ = await client.ApplicationsApi.GetEntitlementsAsync("1", skuIds: new List<string>());
        _ = await client.ApplicationsApi.GetEntitlementsAsync("1", skuIds: default(GetEntitlementsSkuIdsParameter));
        Assert.Equal(new[] { "?sku_ids=1%2C2", "?sku_ids=1%2F2&sku_ids=&limit=0", "", "" }, queries);
    }

    [Fact]
    public async Task PinsQueryEscapesRoundTripOffset()
    {
        using var client = new Client(new Handler(request =>
        {
            Assert.Equal("?before=2026-01-02T03%3A04%3A05.0000000%2B05%3A30", request.RequestUri!.Query);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
        }));
        _ = await Assert.ThrowsAsync<HttpRequestException>(async () => await client.ChannelsApi.ListPinsAsync(
            "1", before: new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromMinutes(330))));
    }

    [Fact]
    public async Task ThreadSearchReturnsIndexingStatus()
    {
        using var client = new Client(new Handler(_ => Task.FromResult(JsonResponse(HttpStatusCode.Accepted,
            /*lang=json,strict*/
                                 """{"message":"indexing","code":110000,"documents_indexed":4,"retry_after":2}"""))));
        var result = await client.ChannelsApi.ThreadSearchAsync("1");
        Assert.Equal(2, Assert.IsType<SearchIndexNotReadyResponse>(result.Value).RetryAfter);
    }

    [Fact]
    public async Task WidgetReturnsBinaryWithoutTextDecoding()
    {
        byte[] png = [0x89, 0x50, 0x4e, 0x47, 0, 0xff];
        using var client = new Client(new Handler(_ => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(png) })));
        Assert.Null(client.HttpClient.BaseAddress);
        Assert.Equal(png, await client.GuildsApi.GetGuildWidgetPngAsync("1"));
    }

    [Theory]
    [InlineData("text/html", "ok", "ok")]
    [InlineData("application/json", "\"accepted\"", "accepted")]
    [InlineData("application/json", "null", null)]
    public async Task SlackWebhookReadsAcknowledgementInOneSend(string mediaType, string body, string? expected)
    {
        var sends = 0;
        using var client = new Client(new Handler(_ =>
        {
            sends++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, mediaType)
            });
        }));
        var result = await client.WebhooksApi.ExecuteSlackCompatibleWebhookAsync("2", "sample", new SlackWebhook { Text = "hello" });
        Assert.Equal(expected, result);
        Assert.Equal(1, sends);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "text/html", "<html>error</html>")]
    [InlineData(HttpStatusCode.OK, "text/plain", "ok")]
    [InlineData(HttpStatusCode.OK, "application/json", "ok")]
    [InlineData(HttpStatusCode.Created, "text/html", "ok")]
    public async Task SlackWebhookRejectsUnexpectedNonJsonResponse(HttpStatusCode status, string mediaType, string body)
    {
        using var client = new Client(new Handler(_ => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, mediaType)
        })));
        _ = await Assert.ThrowsAsync<JsonException>(async () =>
            await client.WebhooksApi.ExecuteSlackCompatibleWebhookAsync("2", "sample", new SlackWebhook { Text = "hello" }));
    }

    [Fact]
    public async Task WebhookReplaysJsonAndAcceptsNoContent()
    {
        var attempts = new List<byte[]>();
        using var client = new Client(new Handler(async request =>
        {
            Assert.Equal("application/json", request.Content!.Headers.ContentType!.MediaType);
            attempts.Add(await request.Content.ReadAsByteArrayAsync());
            return new HttpResponseMessage(attempts.Count == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NoContent);
        }));
        var payload = new IncomingWebhookRequestPartial { Content = "hello" };
        var result = await client.WebhooksApi.ExecuteWebhookAsync("2", "sample", payload);
        Assert.Null(result);
        Assert.Equal(2, attempts.Count);
        Assert.Equal(attempts[0], attempts[1]);
        Assert.Equal(/*lang=json,strict*/ """{"content":"hello"}""", Encoding.UTF8.GetString(attempts[0]));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "42")]
    [InlineData(HttpStatusCode.NoContent, null)]
    public async Task WebhookFileUploadWithWaitFalseUsesResponseStatus(HttpStatusCode status, string? expectedId)
    {
        const string message = /*lang=json,strict*/ """
            {
              "id":"42","channel_id":"1","webhook_id":"2","type":0,"content":"hello",
              "author":{"id":"2","username":"hook","avatar":null,"discriminator":"0000",
                        "public_flags":0,"flags":0,"global_name":null,"primary_guild":null},
              "attachments":[{"id":"3","filename":"sample.bin","size":1,
                              "url":"https://example.com/sample.bin","proxy_url":"https://example.com/sample.bin"}],
              "timestamp":"2026-01-01T00:00:00Z","edited_timestamp":null,"flags":0,"pinned":false,
              "mention_everyone":false,"tts":false,"mentions":[],"mention_roles":[],"embeds":[],"components":[]
            }
            """;
        using var client = new Client(new Handler(async request =>
        {
            Assert.Equal("?wait=false", request.RequestUri!.Query);
            var form = Assert.IsType<MultipartFormDataContent>(request.Content);
            var file = Assert.Single(form, part => part.Headers.ContentDisposition!.Name!.Trim('"') == "files[0]");
            Assert.Equal("*"u8.ToArray(), await file.ReadAsByteArrayAsync());
            return status == HttpStatusCode.OK ? JsonResponse(status, message) : new HttpResponseMessage(status);
        }));
        var result = await client.WebhooksApi.ExecuteWebhookAsync("2", "sample", [new FileParameter([42], "sample.bin")],
            new IncomingWebhookRequestPartial { Content = "hello" }, wait: false);
        if (expectedId is null)
        {
            Assert.Null(result);
        }
        else
        {
            Assert.Equal(expectedId, Assert.IsType<MessageResponse>(result).Id);
        }
    }

    [Fact]
    public async Task StickerSendsNamedBinaryPart()
    {
        using var client = new Client(new Handler(async request =>
        {
            var form = Assert.IsType<MultipartFormDataContent>(request.Content);
            var file = Assert.Single(form, part => part.Headers.ContentDisposition!.Name!.Trim('"') == "file");
            Assert.Equal("sample.png", file.Headers.ContentDisposition!.FileName!.Trim('"'));
            Assert.Equal("image/png", file.Headers.ContentType!.MediaType);
            Assert.Equal(new byte[] { 0, 255 }, await file.ReadAsByteArrayAsync());
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }));
        _ = await Assert.ThrowsAsync<HttpRequestException>(async () => await client.GuildsApi.CreateGuildStickerAsync(
            "1", "sticker", "tag", new FileParameter([0, 255], "sample.png", "image/png")));
    }

    [Fact]
    public async Task InviteReplaysFileWithDefaultHeaders()
    {
        var bytes = "user_id\n123\n"u8.ToArray();
        var upload = new FileParameter(bytes);
        Assert.Same(bytes, upload.Content);
        var attempts = new List<byte[]>();
        using var client = new Client(new Handler(async request =>
        {
            var form = Assert.IsType<MultipartFormDataContent>(request.Content);
            var part = Assert.Single(form);
            Assert.Equal("target_users_file", part.Headers.ContentDisposition!.Name!.Trim('"'));
            Assert.Equal("target_users_file", part.Headers.ContentDisposition.FileName!.Trim('"'));
            Assert.Equal("application/octet-stream", part.Headers.ContentType!.MediaType);
            Assert.Equal(bytes, await part.ReadAsByteArrayAsync());
            attempts.Add(await form.ReadAsByteArrayAsync());
            return new HttpResponseMessage(attempts.Count == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NoContent);
        }));
        await client.InvitesApi.UpdateInviteTargetUsersAsync("sample", upload);
        Assert.Equal(2, attempts.Count);
        Assert.Equal(attempts[0], attempts[1]);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
    }
}