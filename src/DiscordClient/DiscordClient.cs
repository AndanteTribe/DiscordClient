using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;

namespace AndanteTribe.Api.Discord;

/// <summary>
/// A client for the Discord REST API.
/// </summary>
public partial class DiscordClient : IDisposable
{
    private int _isDisposed;

    /// <summary>
    /// Gets the underlying HTTP client.
    /// </summary>
    public HttpClient HttpClient { get; }

    /// <summary>
    /// Gets whether <see cref="Dispose"/> has been called.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref _isDisposed) != 0;

    /// <summary>
    /// Gets or initializes the Discord API token, without the authentication scheme.
    /// </summary>
    /// <remarks>
    /// Defaults to the <c>DISCORD_TOKEN</c> environment variable, or an empty string when it is not set.
    /// </remarks>
    public string ApiToken
    {
        get => HttpClient.DefaultRequestHeaders.Authorization?.Parameter ?? "";
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            HttpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(AuthenticationScheme, value);
        }
    }

    /// <summary>
    /// Gets or initializes the authentication scheme. Defaults to <c>Bot</c>;
    /// use <c>Bearer</c> for an OAuth2 access token.
    /// </summary>
    public string AuthenticationScheme
    {
        get => HttpClient.DefaultRequestHeaders.Authorization?.Scheme ?? field;
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            if (HttpClient.DefaultRequestHeaders.Authorization?.Parameter is { } token)
            {
                HttpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(value, token);
            }
            field = value;
        }
    } = "Bot";

    /// <summary>
    /// Gets or initializes the timeout for each send attempt. Defaults to five minutes.
    /// </summary>
    /// <remarks>
    /// Retry delays are outside the timeout. Use <see cref="System.Threading.Timeout.InfiniteTimeSpan"/>
    /// to disable the timeout.
    /// </remarks>
    public TimeSpan Timeout
    {
        get;
        init
        {
            if (value != System.Threading.Timeout.InfiniteTimeSpan && (value <= TimeSpan.Zero || value.TotalMilliseconds > uint.MaxValue - 1d))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            field = value;
        }
    } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Gets or initializes the maximum number of send attempts, including the initial attempt.
    /// Defaults to three. Set to one to disable retries.
    /// </summary>
    public uint MaxRetries
    {
        get;
        init
        {
            if (value == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "MaxRetries must be greater than zero.");
            }
            field = value;
        }
    } = 3;

    /// <summary>
    /// Initializes a new client with the default HTTP message handler.
    /// </summary>
    public DiscordClient() : this(new HttpClientHandler())
    {
    }

    /// <summary>
    /// Initializes a new client with a custom HTTP message handler.
    /// </summary>
    /// <param name="handler">The handler used to send requests.</param>
    /// <param name="disposeHandler">Whether disposing the client also disposes the handler.</param>
    public DiscordClient(HttpMessageHandler handler, bool disposeHandler = true)
    {
        HttpClient = new HttpClient(handler, disposeHandler)
        {
            Timeout = System.Threading.Timeout.InfiniteTimeSpan
        };
        var version = typeof(DiscordClient).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "DiscordBot (https://github.com/AndanteTribe/DiscordClient, " + version + ")");
        HttpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var token = Environment.GetEnvironmentVariable("DISCORD_TOKEN");
        if (!string.IsNullOrWhiteSpace(token))
        {
            ApiToken = token;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ThrowIfDisposed()
    {
        if (IsDisposed)
        {
            throw new ObjectDisposedException(nameof(DiscordClient));
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ThrowIfNullArgument<T>(T argument, string paramName)
    {
        if (argument is null)
        {
            throw new ArgumentNullException(paramName);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ValueTask<HttpResponseMessage> SendCoreAsync(HttpMethod method, string uri, CancellationToken cancellationToken)
        => SendCoreAsync(method, uri, null, false, cancellationToken);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ValueTask<HttpResponseMessage> SendCoreAsync(HttpMethod method, string uri, HttpContent? content, CancellationToken cancellationToken)
        => SendCoreAsync(method, uri, content, false, cancellationToken);

    private async ValueTask<HttpResponseMessage> SendCoreAsync(
        HttpMethod method, string uri, HttpContent? content, bool disposeResponse, CancellationToken cancellationToken)
    {
        var retryDelay = TimeSpan.Zero;
        for (var i = MaxRetries; i > 0; i--)
        {
            if (retryDelay > TimeSpan.Zero && !IsDisposed)
            {
                // For performance, disposal intentionally does not interrupt this delay.
                await Task.Delay(retryDelay, cancellationToken).ConfigureAwait(false);
            }
            ThrowIfDisposed();

            using var timeoutScope = TimeoutTokenSourcePool.Rent(out var timeoutTokenSource);
            using var __ = cancellationToken.UnsafeRegister(static state =>
                ((CancellationTokenSource)state!).Cancel(), timeoutTokenSource);

            timeoutScope.CancelAfter(Timeout);

            HttpResponseMessage? response = null;
            try
            {
                var request = new HttpRequestMessage(method, uri);
                if (content != null)
                {
                    request.Content = content;
                }

                try
                {
                    response = await HttpClient.SendAsync(request, timeoutTokenSource.Token).ConfigureAwait(false);
                }
                finally
                {
                    try
                    {
                        request.Content = null; // To reuse it, exclude it before discarding the request.
                        request.Dispose();
                    }
                    catch (Exception ex) when (response is { IsSuccessStatusCode: true })
                    {
                        Debug.WriteLine($"Failed to dispose the request after HTTP {(int)response.StatusCode}: {ex}");
                    }
                }

                if (i > 1 && response.IsRetryStatusCode())
                {
                    retryDelay = response.GetRetryDelay();
                    continue;
                }

                try
                {
                    return response.EnsureSuccessStatusCode();
                }
                catch (HttpRequestException e)
                {
                    ThrowIfResponseHasDetails(e.Message, response.StatusCode, response.Content);
                    throw;
                }
            }
            catch (OperationCanceledException e) when (timeoutTokenSource.IsCancellationRequested)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException(e.Message, e, cancellationToken);
                }

                throw new TimeoutException(
                    $"The request was canceled due to the configured Timeout of {Timeout.TotalSeconds} seconds elapsing.",
                    e);
            }
            finally
            {
                if (response != null && (disposeResponse || !response.IsSuccessStatusCode))
                {
                    response.Dispose();
                }
            }
        }

        throw new InvalidOperationException("MaxRetries must be greater than zero.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    partial void ThrowIfResponseHasDetails(string message, HttpStatusCode statusCode, HttpContent? content);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
        {
            return;
        }

        HttpClient.Dispose();
        GC.SuppressFinalize(this);
    }
}