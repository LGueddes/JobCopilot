using System.Net;
using HtmlAgilityPack;
using JobCopilot.Models;

namespace JobCopilot.Services.Connectors;

/// <summary>
/// LinkedIn — busca PÚBLICA de vagas (endpoint "jobs-guest", SEM login e sem usar a conta
/// do usuário). Lê só listagens públicas + a descrição pública de cada vaga.
/// Não automatiza candidatura: o clique final continua sendo do usuário.
/// </summary>
public class LinkedInSource : IJobSource
{
    private const string GeoIdBrasil = "106057199";
    private const int PagesToFetch = 3;   // ~10 vagas por página
    private const int MaxDescriptions = 20; // limite de detalhes p/ não martelar o LinkedIn

    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<LinkedInSource> _log;

    public LinkedInSource(IHttpClientFactory httpFactory, ILogger<LinkedInSource> log)
    {
        _httpFactory = httpFactory;
        _log = log;
    }

    public string Name => "LinkedIn";

    public async Task<IReadOnlyList<JobListing>> SearchAsync(JobSearchQuery query, CancellationToken ct = default)
    {
        var http = _httpFactory.CreateClient("linkedin");
        var found = new Dictionary<string, JobListing>();

        try
        {
            for (var page = 0; page < PagesToFetch; page++)
            {
                var start = page * 10;
                var url = "https://www.linkedin.com/jobs-guest/jobs/api/seeMoreJobPostings/search" +
                          $"?keywords={Uri.EscapeDataString(query.Keywords)}&location=Brazil&geoId={GeoIdBrasil}" +
                          (query.RemoteOnly ? "&f_WT=2" : "") +
                          $"&start={start}";

                var html = await http.GetStringAsync(url, ct);
                var cards = ParseCards(html);
                if (cards.Count == 0) break;

                foreach (var job in cards)
                    found.TryAdd(job.Id, job);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Falha ao buscar no LinkedIn");
        }

        // Filtra relevância antes de gastar requests buscando descrição
        var terms = query.Keywords
            .Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.ToLowerInvariant()).Where(t => t.Length > 1).ToArray();

        var relevant = found.Values
            .Where(j => terms.Length == 0 || terms.Any(t => j.Title.ToLowerInvariant().Contains(t)))
            .Take(query.Limit)
            .ToList();

        // Enriquece com a descrição pública (até um limite)
        var enriched = 0;
        foreach (var job in relevant)
        {
            if (enriched >= MaxDescriptions) break;
            var desc = await FetchDescriptionAsync(http, job.ExternalId, ct);
            if (!string.IsNullOrWhiteSpace(desc))
            {
                job.Description = desc;
                enriched++;
            }
            await Task.Delay(350, ct); // intervalo leve para reduzir rate-limit do LinkedIn
        }

        return relevant;
    }

    private static List<JobListing> ParseCards(string html)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        var nodes = doc.DocumentNode.SelectNodes("//div[contains(@class,'base-search-card')]");
        var list = new List<JobListing>();
        if (nodes is null) return list;

        foreach (var node in nodes)
        {
            var urn = node.GetAttributeValue("data-entity-urn", "");
            var id = urn.Contains(':') ? urn[(urn.LastIndexOf(':') + 1)..] : urn;
            if (string.IsNullOrWhiteSpace(id)) continue;

            var title = Text(node.SelectSingleNode(".//h3[contains(@class,'base-search-card__title')]"));
            var company = Text(node.SelectSingleNode(".//h4[contains(@class,'base-search-card__subtitle')]"));
            var location = Text(node.SelectSingleNode(".//span[contains(@class,'job-search-card__location')]"));
            var href = node.SelectSingleNode(".//a[contains(@class,'base-card__full-link')]")
                ?.GetAttributeValue("href", "") ?? "";
            var date = node.SelectSingleNode(".//time")?.GetAttributeValue("datetime", "");

            DateTime? published = DateTime.TryParse(date, out var d) ? d : null;

            list.Add(new JobListing
            {
                Id = $"LinkedIn:{id}",
                Source = "LinkedIn",
                ExternalId = id,
                Title = title,
                Company = company,
                Location = string.IsNullOrWhiteSpace(location) ? "Brasil" : location,
                Url = CleanUrl(href),
                Description = title, // substituído pela descrição real no enriquecimento
                Tags = "",
                Remote = true,
                PublishedAt = published,
                FetchedAt = DateTime.UtcNow,
            });
        }
        return list;
    }

    private async Task<string?> FetchDescriptionAsync(HttpClient http, string id, CancellationToken ct)
    {
        try
        {
            var html = await http.GetStringAsync(
                $"https://www.linkedin.com/jobs-guest/jobs/api/jobPosting/{id}", ct);
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            var markup = doc.DocumentNode
                .SelectSingleNode("//div[contains(@class,'show-more-less-html__markup')]");
            return markup is null ? null : TextUtil.StripHtml(markup.InnerHtml);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Sem descrição para a vaga {Id} do LinkedIn", id);
            return null;
        }
    }

    private static string Text(HtmlNode? node) =>
        node is null ? "" : WebUtility.HtmlDecode(node.InnerText).Trim();

    private static string CleanUrl(string href)
    {
        var decoded = WebUtility.HtmlDecode(href);
        var q = decoded.IndexOf('?');
        return q > 0 ? decoded[..q] : decoded;
    }
}
