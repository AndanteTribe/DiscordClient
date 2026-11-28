using System.Net;

namespace AndanteTribe.Api.Discord;

/// <summary>
/// An HTTP failure with a structured error returned by Discord.
/// </summary>
public sealed partial class DiscordApiException : HttpRequestException
{
#if NETSTANDARD2_1
    /// <summary>
    /// Gets the HTTP status code to be returned with the exception.
    /// </summary>
    /// <value>
    /// An HTTP status code if the exception represents a non-successful result, otherwise <c>null</c>.
    /// </value>
    public HttpStatusCode? StatusCode { get; }
#endif

    internal DiscordApiException(string message, HttpStatusCode statusCode)
#if NETSTANDARD2_1
        : base(message)
#else
        : base(message, null, statusCode)
#endif
    {
#if NETSTANDARD2_1
        StatusCode = statusCode;
#endif
    }
}