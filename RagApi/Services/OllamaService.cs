using OllamaSharp;
using OllamaSharp.Models;

namespace RagApi.Services;

public class OllamaService
{
    private readonly OllamaApiClient _client;

    public OllamaService(IConfiguration config)
    {
        var baseUrl = config["OllamaBaseUrl"] ?? "http://localhost:11434";
        _client = new OllamaApiClient(baseUrl);
    }

    public async Task<float[]> EmbedAsync(string model, string text)
    {
        var request = new EmbedRequest
        {
            Model = model,
            Input = [text]
        };
        var response = await _client.EmbedAsync(request);
        return response.Embeddings[0].Select(d => (float)d).ToArray();
    }

    public async Task<string> GenerateAsync(string model, string prompt)
    {
        var request = new GenerateRequest
        {
            Model = model,
            Prompt = prompt,
            Stream = false
        };

        var fullResponse = new System.Text.StringBuilder();
        await foreach (var chunk in _client.GenerateAsync(request))
        {
            if (chunk?.Response is not null)
                fullResponse.Append(chunk.Response);
        }
        return fullResponse.ToString();
    }

    public async Task<List<string>> ListModelsAsync()
    {
        var models = await _client.ListLocalModelsAsync();
        return models.Select(m => m.Name).ToList();
    }
}
