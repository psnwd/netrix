using System.Net;
using System.Text;
using Microsoft.VisualStudio.Threading;

namespace Netrix.Utils;

public static class WebUtil
{
    public const string DefaultUserAgent =
        @"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/94.0.4606.61 Safari/537.36 Edg/94.0.992.31";

    private static readonly HttpRequestOptionsKey<int> TimeoutKey = new("Netrix.Timeout");

    // system proxy by default, same as WebRequest
    private static readonly HttpClient Client = new() { Timeout = Timeout.InfiniteTimeSpan };

    // redirects kept visible: some checks are answered by the redirect itself
    // redispatched with the headers visible, some checks are answered by the redirect itself
    private static readonly HttpClient RedirectClient =
        new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };

    // bypasses the system proxy, for checks that must describe the route and not the proxy setting
    private static readonly HttpClient DirectClient =
        new(new HttpClientHandler { UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };

    private static int DefaultGetTimeout => Global.Settings.RequestTimeout;

    public static HttpRequestMessage CreateRequest(string url, int? timeout = null, string? userAgent = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.TryAddWithoutValidation("User-Agent", string.IsNullOrWhiteSpace(userAgent) ? DefaultUserAgent : userAgent);
        req.Headers.TryAddWithoutValidation("Accept", "*/*");
        req.Headers.TryAddWithoutValidation("Accept-Charset", "utf-8");
        req.Options.Set(TimeoutKey, timeout ?? DefaultGetTimeout);
        return req;
    }

    /// <summary>
    ///     Throws <see cref="HttpRequestException" /> on a non-success status (as WebRequest did)
    /// </summary>
    public static async Task<(HttpStatusCode, string)> DownloadStringAsync(HttpRequestMessage req, Encoding? encoding = null, string? proxyServer = null)
    {
        // ponytail: the timeout covers the whole transfer here (WebRequest timed out per read), fine for small text bodies
        using var cts = new CancellationTokenSource(req.Options.TryGetValue(TimeoutKey, out var ms) ? ms : DefaultGetTimeout);
        using var proxied = CreateProxiedClient(proxyServer);
        using var response = await (proxied ?? Client).SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
        response.EnsureSuccessStatusCode();

        await using var input = await response.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(input, encoding ?? Encoding.UTF8);
        return (response.StatusCode, await reader.ReadToEndAsync(cts.Token));
    }

    /// <summary>
    ///     Conditional GET: sends the stored validators, so an unchanged file answers 304 with no body instead
    ///     of a few megabytes again. Returns the validators of the reply for the next call.
    /// </summary>
    /// <param name="maxBytes">
    ///     Stop reading past this size. Block list sources are user supplied URLs; a hostile one used to be
    ///     read into a single string until the process ran out of memory.
    /// </param>
    public static async Task<(HttpStatusCode Status, string Text, string? ETag, string? LastModified)>
        DownloadStringConditionalAsync(string url, string? etag, string? lastModified, int? timeout = null,
            Encoding? encoding = null, int maxBytes = MaxListBytes)
    {
        using var cts = new CancellationTokenSource(timeout ?? DefaultGetTimeout);
        using var req = CreateRequest(url);

        if (!etag.IsNullOrEmpty())
            req.Headers.TryAddWithoutValidation("If-None-Match", etag);
        if (!lastModified.IsNullOrEmpty())
            req.Headers.TryAddWithoutValidation("If-Modified-Since", lastModified);

        using var response = await Client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
        var newETag = response.Headers.ETag?.Tag ?? etag;
        var newLastModified = response.Content.Headers.LastModified?.ToString("R") ?? lastModified;

        if (response.StatusCode == HttpStatusCode.NotModified)
            return (response.StatusCode, string.Empty, newETag, newLastModified);

        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength is { } declared && declared > maxBytes)
            throw TooLarge(declared, maxBytes);

        await using var input = await response.Content.ReadAsStreamAsync(cts.Token);
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cts.Token)) > 0)
        {
            total += read;
            if (total > maxBytes)
                throw TooLarge(total, maxBytes);

            memory.Write(buffer, 0, read);
        }

        return (response.StatusCode, (encoding ?? Encoding.UTF8).GetString(memory.GetBuffer(), 0, (int)memory.Length),
            newETag, newLastModified);
    }

    /// <summary>
    ///     Largest body accepted from a user supplied list URL
    /// </summary>
    public const int MaxListBytes = 64 * 1024 * 1024;

    /// <summary>
    ///     GET without the system proxy. A diagnostic has to describe the tunnel, not whatever WinINET proxy
    ///     happens to be configured.
    /// </summary>
    public static async Task<(HttpStatusCode, string)> DownloadStringDirectAsync(HttpRequestMessage req,
        Encoding? encoding = null)
    {
        using var cts = new CancellationTokenSource(req.Options.TryGetValue(TimeoutKey, out var ms) ? ms : DefaultGetTimeout);
        using var response = await DirectClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
        response.EnsureSuccessStatusCode();

        await using var input = await response.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(input, encoding ?? Encoding.UTF8);
        return (response.StatusCode, await reader.ReadToEndAsync(cts.Token));
    }

    private static InvalidOperationException TooLarge(long size, int maxBytes)
    {
        return new InvalidOperationException(
            $"The response is {size} bytes, more than the {maxBytes / (1024 * 1024)} MB a list may be");
    }

    /// <summary>
    ///     Redirect target of <paramref name="url" /> without following it (the shared client follows redirects).
    ///     Used where the redirect itself carries the information, e.g. GitHub's /releases/latest → /releases/tag/x.
    /// </summary>
    public static async Task<Uri?> GetRedirectLocationAsync(string url, int? timeout = null)
    {
        using var cts = new CancellationTokenSource(timeout ?? DefaultGetTimeout);
        using var req = CreateRequest(url);
        using var response = await RedirectClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);

        if (response.Headers.Location is not { } location)
            return null;

        // Location may be relative to the request
        return location.IsAbsoluteUri ? location : new Uri(new Uri(url), location);
    }

    public static Task DownloadFileAsync(string address, string fileFullPath, IProgress<int>? progress = null)
    {
        return DownloadFileAsync(CreateRequest(address), fileFullPath, progress);
    }

    public static async Task DownloadFileAsync(HttpRequestMessage req, string fileFullPath, IProgress<int>? progress)
    {
        var fileStream = new FileStream(fileFullPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, true);
        await using (fileStream)
        {
            // timeout only limits waiting for the response headers; the body may take as long as it needs
            using var cts = new CancellationTokenSource(req.Options.TryGetValue(TimeoutKey, out var ms) ? ms : DefaultGetTimeout);
            using var response = await Client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            response.EnsureSuccessStatusCode();

            await using var input = await response.Content.ReadAsStreamAsync();
            using var downloadTask = input.CopyToAsync(fileStream);
            if (progress != null && response.Content.Headers.ContentLength is > 0 and var total)
                ReportProgressAsync(total, downloadTask, fileStream, progress, 200).Forget();

            await downloadTask;
        }

        progress?.Report(100);
    }

    private static HttpClient? CreateProxiedClient(string? proxyServer)
    {
        return string.IsNullOrEmpty(proxyServer)
            ? null
            : new HttpClient(new HttpClientHandler { Proxy = new WebProxy(proxyServer) }, true) { Timeout = Timeout.InfiniteTimeSpan };
    }

    private static async Task ReportProgressAsync(long total, IAsyncResult downloadTask, Stream stream, IProgress<int> progress, int interval)
    {
        var n = 0;
        while (!downloadTask.IsCompleted)
        {
            var n1 = (int)((double)stream.Length / total * 100);
            if (n != n1)
            {
                n = n1;
                progress.Report(n);
            }

            await Task.Delay(interval);
        }
    }
}
