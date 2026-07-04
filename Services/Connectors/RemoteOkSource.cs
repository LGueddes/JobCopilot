using System.Text.Json;
using System.Text.Json.Serialization;
using JobCopilot.Models;

namespace JobCopilot.Services.Connectors;

/// <summary>
/// RemoteOK — feed público e gratuito de vagas remotas (sem chave).
/// O endpoint não tem busca por texto, então filtramos por palavra-chave localmente.
/// Exige User-Agent (configurado no DI via cliente nomeado "remoteok").
/// </summary>
public class RemoteOkSource : IJobSource
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<RemoteOkSource> _log;

    public RemoteOkSource(IHttpClientFactory httpFactory, ILogger<RemoteOkSource> log)
    {
        _httpFactory = httpFactory;
        _log = log;
    }

    public string Name => "RemoteOK";

    public async Task<IReadOnlyList<JobListing>> SearchAsync(JobSearchQuery query, CancellationToken ct = default)
    {
        var http = _httpFactory.CreateClient("remoteok");

        try
        {
            var all = await http.GetFromJsonAsync<List<RemoteOkJob>>("https://remoteok.com/api", ct);
            if (all is null) return [];

            var terms = query.Keywords
                .Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => t.ToLowerInvariant())
                .ToArray();

            return all
                .Where(j => j.Id is not null && !string.IsNullOrWhiteSpace(j.Position))
                .Where(j => terms.Length == 0 || terms.Any(t =>
                    j.Position!.ToLowerInvariant().Contains(t) ||
                    (j.Tags?.Any(tag => tag.ToLowerInvariant().Contains(t)) ?? false)))
                .Take(query.Limit)
                .Select(j => new JobListing
                {
                    Id = $"{Name}:{j.Id}",
                    Source = Name,
                    ExternalId = j.Id!,
                    Title = j.Position!,
                    Company = j.Company ?? "",
                    Location = string.IsNullOrWhiteSpace(j.Location) ? "Remoto" : j.Location,
                    Url = j.Url ?? "",
                    Description = TextUtil.StripHtml(j.Description),
                    Tags = j.Tags is null ? "" : string.Join(", ", j.Tags),
                    Remote = true,
                    PublishedAt = j.Date,
                    FetchedAt = DateTime.UtcNow,
                })
                .ToList();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Falha ao buscar no RemoteOK");
            return [];
        }
    }

    private class RemoteOkJob
    {
        // O primeiro item do array é um aviso legal e não tem "id" — fica null e é filtrado.
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("position")] public string? Position { get; set; }
        [JsonPropertyName("company")] public string? Company { get; set; }
        [JsonPropertyName("location")] public string? Location { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("description")] public string? Description { get; set; }
        [JsonPropertyName("tags")] public List<string>? Tags { get; set; }
        [JsonPropertyName("date")] public DateTime? Date { get; set; }
    }
}
