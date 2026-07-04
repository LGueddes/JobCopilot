using System.Text.Json;
using System.Text.Json.Serialization;
using JobCopilot.Models;

namespace JobCopilot.Services.Connectors;

/// <summary>
/// Remotive — API pública e gratuita de vagas remotas (sem chave).
/// Doc: https://github.com/remotive-com/remote-jobs-api
/// </summary>
public class RemotiveSource : IJobSource
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<RemotiveSource> _log;

    public RemotiveSource(IHttpClientFactory httpFactory, ILogger<RemotiveSource> log)
    {
        _httpFactory = httpFactory;
        _log = log;
    }

    public string Name => "Remotive";

    public async Task<IReadOnlyList<JobListing>> SearchAsync(JobSearchQuery query, CancellationToken ct = default)
    {
        var http = _httpFactory.CreateClient();
        var url = $"https://remotive.com/api/remote-jobs?search={Uri.EscapeDataString(query.Keywords)}&limit={query.Limit}";

        try
        {
            var resp = await http.GetFromJsonAsync<RemotiveResponse>(url, ct);
            if (resp?.Jobs is null) return [];

            return resp.Jobs.Select(j => new JobListing
            {
                Id = $"{Name}:{j.Id}",
                Source = Name,
                ExternalId = j.Id.ToString(),
                Title = j.Title,
                Company = j.Company,
                Location = string.IsNullOrWhiteSpace(j.Location) ? "Remoto" : j.Location,
                Url = j.Url,
                Description = TextUtil.StripHtml(j.Description),
                Tags = string.Join(", ", j.Tags),
                Remote = true,
                PublishedAt = j.PublicationDate,
                FetchedAt = DateTime.UtcNow,
            }).ToList();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Falha ao buscar na Remotive");
            return [];
        }
    }

    private class RemotiveResponse
    {
        [JsonPropertyName("jobs")] public List<RemotiveJob> Jobs { get; set; } = [];
    }

    private class RemotiveJob
    {
        [JsonPropertyName("id")] public long Id { get; set; }
        [JsonPropertyName("url")] public string Url { get; set; } = "";
        [JsonPropertyName("title")] public string Title { get; set; } = "";
        [JsonPropertyName("company_name")] public string Company { get; set; } = "";
        [JsonPropertyName("candidate_required_location")] public string Location { get; set; } = "";
        [JsonPropertyName("publication_date")] public DateTime? PublicationDate { get; set; }
        [JsonPropertyName("description")] public string Description { get; set; } = "";
        [JsonPropertyName("tags")] public List<string> Tags { get; set; } = [];
    }
}
