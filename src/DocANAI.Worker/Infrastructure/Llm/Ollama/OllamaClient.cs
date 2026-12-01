using System.Net;
using System.Text;
using System.Text.Json;
using DocANAI.Worker.Infrastructure.Llm.Ollama.Models;
using Microsoft.Extensions.Options;

namespace DocANAI.Worker.Infrastructure.Llm.Ollama;

public sealed class OllamaClient(
    HttpClient httpClient,
    IOptions<OllamaSettings> options,
    ILogger<OllamaClient> logger) : IOllamaClient, IEmbeddingClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private readonly OllamaSettings _settings = options.Value;

    public async Task PullModelAsync(string model, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(_settings.PullTimeoutSeconds));
        
        var payload = new OllamaPullModelRequest
        {
            Model = model
        };
        
        var result = await PostAsync<OllamaPullModelRequest, OllamaPullModelResponse>("api/pull", payload, cts.Token)
            .ConfigureAwait(false);
        
        if (result?.Status != "success")
            throw new InvalidOperationException($"Ollama failed to pull model '{model}', status: '{result?.Status}'");
    }
    
    public async Task<List<string>> GetAvailableModelsAsync(CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(_settings.GetAvailableModelsTimeoutSeconds));
        
        using var response = await httpClient.GetAsync("api/tags", cts.Token).ConfigureAwait(false);
        
        var result = await ReadResponseAsync<OllamaGetAvailableModelsResponse>(response, cts.Token).ConfigureAwait(false);

        return result?.Models.Select(m => m.Name).ToList() ?? [];
    }
    
    public async Task<string> GenerateAsync(string model, string prompt, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
        
        var ollamaOptions = new OllamaGenerateQueryOptions
        {
            NumCtx = _settings.NumCtx
        };
        
        var payload = new OllamaGenerateRequest
        {
            Model = model,
            Prompt = prompt,
            Stream = false,
            Options = ollamaOptions
        };

        var attempt = 0;
        Exception? lastException = null;

        while (attempt < _settings.MaxRetries)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(_settings.GenerateTimeoutSeconds));
            attempt++;

            try
            {
                var result = await PostAsync<OllamaGenerateRequest, OllamaGenerateResponse>("api/generate", payload, cts.Token)
                    .ConfigureAwait(false);

                if (string.IsNullOrWhiteSpace(result?.Response))
                    throw new InvalidOperationException("Ollama returned an empty response");

                return result.Response.Trim();
            }
            catch (Exception ex) when (attempt < _settings.MaxRetries && IsTransient(ex))
            {
                lastException = ex;
                logger.LogWarning(
                    ex,
                    "Ollama request failed (attempt {Attempt}/{MaxRetries}), retrying in {Delay}s",
                    attempt,
                    _settings.MaxRetries,
                    _settings.RetryDelaySeconds);

                await Task.Delay(TimeSpan.FromSeconds(_settings.RetryDelaySeconds), ct).ConfigureAwait(false);
            }
        }

        throw new InvalidOperationException(
            $"Ollama request failed after {_settings.MaxRetries} attempts",
            lastException);
    }
    
    private async Task<TResponse?> PostAsync<TRequest, TResponse>(string path, TRequest payload, CancellationToken ct)
    {
        using var content = new StringContent(
            JsonSerializer.Serialize(payload, JsonOptions),
            Encoding.UTF8,
            "application/json");

        using var response = await httpClient.PostAsync(path, content, ct).ConfigureAwait(false);

        return await ReadResponseAsync<TResponse>(response, ct).ConfigureAwait(false);
    }

    private static async Task<TResponse?> ReadResponseAsync<TResponse>(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new HttpRequestException(
                $"Ollama returned {(int)response.StatusCode}: {errorBody}",
                null,
                response.StatusCode);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        return await JsonSerializer.DeserializeAsync<TResponse>(stream, JsonOptions, ct).ConfigureAwait(false);
    }
    
    private static bool IsTransient(Exception ex) =>
        ex is HttpRequestException httpEx && (
            httpEx.StatusCode is null
            or HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or >= HttpStatusCode.InternalServerError)
        || ex is TaskCanceledException
        || ex is IOException;

    public async Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(texts);

        if (texts.Count == 0) return [];
        if (string.IsNullOrWhiteSpace(_settings.EmbeddingModel))
            throw new InvalidOperationException("Embedding model is not configured");

        var result = new List<float[]>(texts.Count);
        
        foreach (var batch in texts.Chunk(_settings.EmbeddingBatchSize))
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(_settings.EmbeddingTimeoutSeconds));

            var payload = new OllamaEmbedRequest()
            {
                Model = _settings.EmbeddingModel,
                Input = batch.ToList(),
                Truncate = false
            };
            
            var response = await PostAsync<OllamaEmbedRequest, OllamaEmbedResponse>("api/embed", payload, cts.Token)
                .ConfigureAwait(false);
            
            if (response is null || response.Embeddings.Count != batch.Length)
                throw new InvalidOperationException($"Embeddings count mismatch. Ollama returned {response?.Embeddings.Count ?? 0} embeddings for {batch.Length} texts");
            
            result.AddRange(response.Embeddings);
        }
        
        return result;
    }
}
