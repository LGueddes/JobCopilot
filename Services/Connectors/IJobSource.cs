using JobCopilot.Models;

namespace JobCopilot.Services.Connectors;

/// <summary>Parâmetros de busca compartilhados por todas as fontes.</summary>
public record JobSearchQuery(string Keywords, bool RemoteOnly = true, int Limit = 50);

/// <summary>
/// Contrato de uma fonte de vagas. Cada board (Remotive, RemoteOK, LinkedIn público…)
/// implementa essa interface — basta registrar no DI para entrar no agregador.
/// </summary>
public interface IJobSource
{
    string Name { get; }

    Task<IReadOnlyList<JobListing>> SearchAsync(JobSearchQuery query, CancellationToken ct = default);
}
