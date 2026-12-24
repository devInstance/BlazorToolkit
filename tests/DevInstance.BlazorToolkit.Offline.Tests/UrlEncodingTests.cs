using System.Net;
using DevInstance.BlazorToolkit.Http;
using DevInstance.BlazorToolkit.Http.Extensions;
using Xunit;

namespace DevInstance.BlazorToolkit.Offline.Tests;

public class UrlEncodingTests
{
    public class Item
    {
        public string Id { get; set; } = "";
    }

    private sealed class StubHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            return Task.FromResult(response);
        }
    }

    private sealed class ClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler) { BaseAddress = new Uri("http://localhost/") };
    }

    private static IApiContext<Item> Api(string url = "api/items") =>
        new HttpApiContextFactory(null!).Create<Item>(new HttpClient(), url);

    [Fact]
    public void Builder_EncodesSegmentsNamesAndValues()
    {
        var url = ApiUrlBuilder.Create("api/items").Path("a/b c").Query("x&y", "1+2#3%").Query("ok", 5).ToString();

        Assert.Equal("api/items/a%2Fb%20c?x%26y=1%2B2%233%25&ok=5", url);
    }

    [Fact]
    public void Context_EncodesIdsOfEveryVerb()
    {
        Assert.Equal("api/items/a%2Fb", Api().Get("a/b").Uri);
        Assert.Equal("api/items/a%2Fb", Api().Put(new Item(), "a/b").Uri);
        Assert.Equal("api/items/a%2Fb", Api().Delete("a/b").Uri);
    }

    [Fact]
    public void Extensions_EncodeOnce()
    {
        Assert.Equal("api/items?search=a%26b", Api().Get().Search("a&b").Uri);
        Assert.Equal("api/items?Search=a%26b&Tags=x%2Cy%26z",
            Api().Get().Query(new { Search = "a&b", Tags = new[] { "x", "y&z" } }).Uri);
    }

    [Fact]
    public void Context_KeepsBaseUrlAsIs()
    {
        Assert.Equal("api/items/a%2Fb/log?x=1", Api("api/items/a%2Fb/log?x=1").Get().Uri);
        Assert.Equal("api/other/1", Api().Url("api/other/1").Get().Uri);
    }

    [Fact]
    public async Task CreateDefault_KeepsUrlAsIs_AndValueReachesServerIntact()
    {
        var handler = new StubHandler(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("null") });
        var api = new HttpApiContextFactory(new ClientFactory(handler), "c", "api").CreateDefault<Item>("a/b");

        await api.Get().Search("a&b #1/2+3%").ExecuteAsync();

        Assert.Equal("/api/a/b", handler.RequestUri!.AbsolutePath);
        Assert.Equal("?search=a%26b%20%231%2F2%2B3%25", handler.RequestUri.Query);
    }

    [Fact]
    public async Task EmptySuccessBody_ReturnsDefault()
    {
        IApiContext<Item> NoContent() => new HttpApiContextFactory(null!).Create<Item>(
            new HttpClient(new StubHandler(new HttpResponseMessage(HttpStatusCode.NoContent)))
            { BaseAddress = new Uri("http://localhost/") }, "api/items");

        Assert.Null(await NoContent().Get("1").ExecuteAsync());
        Assert.Null(await NoContent().Post(new Item()).ExecuteAsync());
        Assert.Null(await NoContent().Put(new Item(), "1").ExecuteAsync());
        Assert.False(await NoContent().Delete("1").ExecuteAsync<bool>());
    }
}
