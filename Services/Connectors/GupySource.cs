using System.Text.Json;
using System.Text.Json.Serialization;
using JobCopilot.Models;

namespace JobCopilot.Services.Connectors;

/// <summary>
/// Gupy — maior plataforma de ATS do Brasil. API pública de busca (sem login),
/// com vagas em português e filtro de modalidade (remoto/híbrido/presencial).
/// Melhor fonte para o perfil C#/.NET júnior brasileiro.
/// </summary>
public class GupySource : IJobSource
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<GupySource> _log;

    public GupySource(IHttpClientFactory httpFactory, ILogger<GupySource> log)
    {
        _httpFactory = httpFactory;
        _log = log;
    }

    public string Name => "Gupy";

    public async Task<IReadOnlyList<JobListing>> SearchAsync(JobSearchQuery query, CancellationToken ct = default)
    {
        var http = _httpFactory.CreateClient("remoteok"); // reaproveita o User-Agent de navegador
        var url = $"https://employability-portal.gupy.io/api/v1/jobs?jobName={Uri.EscapeDataString(query.Keywords)}&limit=100";

        try
        {
            var resp = await http.GetFromJsonAsync<GupyResponse>(url, ct);
            if (resp?.Data is null) return [];

            var terms = query.Keywords
                .Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => t.ToLowerInvariant())
                .Where(t => t.Length > 1)
                .ToArray();

            return resp.Data
                .Where(j => !query.RemoteOnly || j.WorkplaceType == "remote")
                .Where(j => IsRelevant(j, terms))
                .Take(query.Limit)
                .Select(j => new JobListing
                {
                    Id = $"{Name}:{j.Id}",
                    Source = Name,
                    ExternalId = j.Id.ToString(),
                    Title = j.Name,
                    Company = j.Company ?? "",
                    Location = j.WorkplaceType == "remote"
                        ? "Remoto"
                        : $"{j.City}, {j.State}".Trim(' ', ','),
                    Url = j.JobUrl,
                    Description = TextUtil.StripHtml(j.Description),
                    Tags = "",
                    Remote = j.WorkplaceType == "remote",
                    PublishedAt = j.PublishedDate,
                    FetchedAt = DateTime.UtcNow,
                })
                .ToList();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Falha ao buscar na Gupy");
            return [];
        }
    }

    /// <summary>A busca da Gupy é frouxa; mantém só vagas que citam algum termo no título/descrição.</summary>
    private static bool IsRelevant(GupyJob j, string[] terms)
    {
        if (terms.Length == 0) return true;
        var haystack = $"{j.Name} {j.Description}".ToLowerInvariant();
        return terms.Any(t => haystack.Contains(t));
    }

    private class GupyResponse
    {
        [JsonPropertyName("data")] public List<GupyJob> Data { get; set; } = [];
    }

    private class GupyJob
    {
        [JsonPropertyName("id")] public long Id { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("description")] public string Description { get; set; } = "";
        [JsonPropertyName("careerPageName")] public string? Company { get; set; }
        [JsonPropertyName("jobUrl")] public string JobUrl { get; set; } = "";
        [JsonPropertyName("workplaceType")] public string? WorkplaceType { get; set; } // remote | hybrid | on-site
        [JsonPropertyName("city")] public string? City { get; set; }
        [JsonPropertyName("state")] public string? State { get; set; }
        [JsonPropertyName("publishedDate")] public DateTime? PublishedDate { get; set; }
    }
}
