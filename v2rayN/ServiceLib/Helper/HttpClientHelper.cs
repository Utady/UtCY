using System.Net.Http.Headers;
using System.Net.Mime;

namespace ServiceLib.Helper;

/// <summary>
/// </summary>
public class HttpClientHelper
{
    private static readonly Lazy<HttpClientHelper> _instance = new(() =>
    {
        SocketsHttpHandler handler = new() { UseCookies = false };
        HttpClientHelper helper = new(new HttpClient(handler));
        return helper;
    });

    public static HttpClientHelper Instance => _instance.Value;
    private readonly HttpClient httpClient;

    private HttpClientHelper(HttpClient httpClient)
    {
        this.httpClient = httpClient;
    }

    /// <param name="bearer">Password for the control port of a core</param>
    public async Task<string?> TryGetAsync(string url, CancellationToken cancellationToken = default, string? bearer = null)
    {
        if (url.IsNullOrEmpty())
        {
            return null;
        }

        try
        {
            using var response = await SendAsync(HttpMethod.Get, url, null, bearer, cancellationToken);
            return await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    public async Task<string?> GetAsync(string url)
    {
        if (url.IsNullOrEmpty())
        {
            return null;
        }
        return await httpClient.GetStringAsync(url);
    }

    public async Task PutAsync(string url, Dictionary<string, string> headers, string? bearer = null)
    {
        var jsonContent = JsonUtils.Serialize(headers);
        var content = new StringContent(jsonContent, Encoding.UTF8, MediaTypeNames.Application.Json);

        using var response = await SendAsync(HttpMethod.Put, url, content, bearer);
    }

    public async Task PatchAsync(string url, Dictionary<string, string> headers, string? bearer = null)
    {
        var myContent = JsonUtils.Serialize(headers);
        var buffer = Encoding.UTF8.GetBytes(myContent);
        var byteContent = new ByteArrayContent(buffer);
        byteContent.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var response = await SendAsync(HttpMethod.Patch, url, byteContent, bearer);
    }

    public async Task DeleteAsync(string url, string? bearer = null)
    {
        using var response = await SendAsync(HttpMethod.Delete, url, null, bearer);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, HttpContent? content, string? bearer, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(method, url) { Content = content };
        if (bearer.IsNotEmpty())
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }
        return await httpClient.SendAsync(request, cancellationToken);
    }
}
