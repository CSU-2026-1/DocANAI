using System.Net;
using System.Text.Json;
using DocANAI.Worker.Infrastructure.Llm.Ollama;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DocANAI.Worker.Tests.UnitTests.Ollama;

public class OllamaClientTests
{
    private sealed class CapturingHandler : HttpMessageHandler
    {
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            RequestBody = await request.Content!.ReadAsStringAsync(ct);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"response\":\"ok\"}")
            };
        }
    }

    [Test]
    public async Task client_generate_request_contains_num_ctx_in_snake_case()
    {
        var handler = new CapturingHandler();
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://ollama/") };
        var settings = Options.Create(new OllamaSettings { NumCtx = 8192 });
        var client = new OllamaClient(httpClient, settings, NullLogger<OllamaClient>.Instance);

        await client.GenerateAsync("testm", "testp");
        
        using var json = JsonDocument.Parse(handler.RequestBody!);
        var root = json.RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("model").GetString(), Is.EqualTo("testm"));
            Assert.That(root.GetProperty("prompt").GetString(), Is.EqualTo("testp"));
            Assert.That(root.GetProperty("options").GetProperty("num_ctx").GetInt32(), Is.EqualTo(8192));
        });
    }
}