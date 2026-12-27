using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace AI.Service;

public sealed class ModelClient(IHttpClientFactory clients, IConfiguration config)
{
    public int EmbeddingDimensions
    {
        get
        {
            var setting = config["AI:EmbeddingDimensions"];
            if (string.IsNullOrWhiteSpace(setting)) return 1536;
            if (!int.TryParse(setting, out var dimensions) || dimensions is < 1 or > 1998)
                throw new InvalidOperationException("AI:EmbeddingDimensions must be between 1 and 1998.");
            return dimensions;
        }
    }

    private async Task<JsonNode> PostAsync(string path, object body, CancellationToken ct)
    {
        var key = config["AI:ApiKey"];
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("Set AI__ApiKey before using the model provider.");
        using var request = new HttpRequestMessage(HttpMethod.Post,
            (config["AI:BaseUrl"] ?? "https://api.openai.com/v1").TrimEnd('/') + "/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Content = JsonContent.Create(body);
        using var response = await clients.CreateClient("model").SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken: ct))!;
    }

    public async Task<float[]> EmbedAsync(string text, CancellationToken ct)
    {
        var result = await PostAsync("embeddings", new
        {
            model = config["AI:EmbeddingModel"] ?? "text-embedding-3-small",
            input = text
        }, ct);
        var values = result["data"]![0]!["embedding"]!.AsArray().Select(x => x!.GetValue<float>()).ToArray();
        if (values.Length != EmbeddingDimensions)
            throw new InvalidOperationException($"The embedding model returned {values.Length} dimensions; expected {EmbeddingDimensions}.");
        return values;
    }

    public Task<JsonNode> RespondAsync(object input, object? tools, string instructions, CancellationToken ct) =>
        PostAsync("responses", new
        {
            model = config["AI:ChatModel"] ?? "gpt-4o-mini",
            input,
            tools,
            instructions,
            store = false
        }, ct);

    public static string ReadText(JsonNode response) => string.Join("\n",
        response["output"]!.AsArray()
            .Where(x => (string?)x?["type"] == "message")
            .SelectMany(x => x!["content"]!.AsArray())
            .Where(x => (string?)x?["type"] == "output_text")
            .Select(x => (string?)x?["text"] ?? ""));
}
