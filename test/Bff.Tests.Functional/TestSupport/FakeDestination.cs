using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Yarp.ReverseProxy.Forwarder;

namespace Desic.Bff.Tests.Functional.TestSupport;

// stands in for the api and the frontend's dev server, recording the requests the bff forwards to them
public sealed class FakeDestination : HttpMessageHandler, IForwarderHttpClientFactory
{
    public ConcurrentQueue<HttpRequestMessage> Requests { get; } = [];
    public Dictionary<string, string> ResponseHeaders { get; } = [];

    public HttpMessageInvoker CreateClient(ForwarderHttpClientContext context) => new(this, disposeHandler: false);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create("forwarded") };
        foreach (var (name, value) in ResponseHeaders) response.Headers.TryAddWithoutValidation(name, value);
        return Task.FromResult(response);
    }
}
