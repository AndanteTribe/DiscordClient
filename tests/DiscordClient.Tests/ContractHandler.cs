using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AndanteTribe.Api.Discord;

namespace DiscordClient.Tests;

internal sealed class ContractHandler(string method, string route, string query, int status,
    string? responseType = null, string? responseBody = null, string? requestBody = null) : HttpMessageHandler
{
    internal bool Received { get; private set; }

    internal static T Body<T>(string fixture) =>
        JsonSerializer.Deserialize<T>(fixture, DiscordClientJsonSerializerContext.Default.Options)!;

    internal void AssertResult<T>(T value)
    {
        if (responseType == "application/json")
        {
            var actual = JsonSerializer.SerializeToNode(value, DiscordClientJsonSerializerContext.Default.Options);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(responseBody!), actual), actual?.ToJsonString());
        }
        else if (value is byte[] bytes)
        {
            Assert.Equal(Encoding.UTF8.GetBytes(responseBody!), bytes);
        }
        else
        {
            Assert.Equal(responseBody, Assert.IsType<string>(value));
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Assert.Equal(method, request.Method.Method);
        Assert.Equal(route, request.RequestUri!.GetLeftPart(UriPartial.Path));
        Assert.Equal(query, request.RequestUri.Query.TrimStart('?'));
        if (requestBody != null)
        {
            Assert.Equal("application/json", request.Content?.Headers.ContentType?.MediaType);
            var actual = await request.Content!.ReadAsStringAsync(cancellationToken);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(requestBody), JsonNode.Parse(actual)), actual);
        }
        Received = true;
        var response = new HttpResponseMessage((HttpStatusCode)status);
        if (responseBody != null)
        {
            response.Content = new StringContent(responseBody, Encoding.UTF8, responseType);
        }
        return response;
    }
}
