using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JobCopilot.Services.Llm;

/// <summary>
/// Provider que conversa com o Ollama local (http://localhost:11434).
/// Usa format=json e think=false para devolver JSON limpo sem o "raciocínio" do qwen3.
/// </summary>
public class OllamaProvider : ILlmProvider
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<OllamaProvider> _log;

    public string Model { get; }

    public OllamaProvider(IHttpClientFactory httpFactory, IConfiguration cfg, ILogger<OllamaProvider> log)
    {
        _httpFactory = httpFactory;
        _log = log;
        Model = cfg["Ollama:Model"] ?? "qwen3:8b";
    }

    public async Task<string> CompleteJsonAsync(string prompt, CancellationToken ct = default)
    {
        var http = _httpFactory.CreateClient("ollama");

        var body = new
        {
            model = Model,
            stream = false,
            format = "json",
            think = false,
            options = new { temperature = 0.2 },
            messages = new[]
            {
                new { role = "user", content = "/no_think\n" + prompt }
            }
        };

        var json = JsonSerializer.Serialize(body);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var resp = await http.PostAsync("/api/chat", content, ct);
        resp.EnsureSuccessStatusCode();

        var raw = await resp.Content.ReadAsStringAsync(ct);
        var parsed = JsonSerializer.Deserialize<OllamaChatResponse>(raw);
        var text = parsed?.Message?.Content ?? "";

        if (string.IsNullOrWhiteSpace(text))
            _log.LogWarning("Ollama retornou conteúdo vazio. Raw: {Raw}", raw);

        return text;
    }

    private class OllamaChatResponse
    {
        [JsonPropertyName("message")] public OllamaMessage? Message { get; set; }
    }

    private class OllamaMessage
    {
        [JsonPropertyName("content")] public string? Content { get; set; }
    }
}
