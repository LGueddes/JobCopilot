namespace JobCopilot.Models;

/// <summary>
/// Uma vaga coletada de alguma fonte (Remotive, RemoteOK, etc.).
/// Os campos de "fit" ficam nulos até a Fase 3 (análise via LLM local).
/// </summary>
public class JobListing
{
    /// <summary>Chave única no formato "{Source}:{ExternalId}".</summary>
    public string Id { get; set; } = "";

    public string Source { get; set; } = "";
    public string ExternalId { get; set; } = "";

    public string Title { get; set; } = "";
    public string Company { get; set; } = "";
    public string Location { get; set; } = "";
    public string Url { get; set; } = "";

    /// <summary>Descrição em texto puro (HTML já removido).</summary>
    public string Description { get; set; } = "";

    /// <summary>Tags separadas por vírgula.</summary>
    public string Tags { get; set; } = "";

    public bool Remote { get; set; } = true;

    public DateTime? PublishedAt { get; set; }
    public DateTime FetchedAt { get; set; } = DateTime.UtcNow;

    // ---- Análise de fit (preenchido na Fase 3) ----
    public int? FitScore { get; set; } // 0-100
    public int? PassProbability { get; set; }   // 0-100
    public string? FitJustification { get; set; }
    public string? FitGaps { get; set; }
    public DateTime? ScoredAt { get; set; }

    /// <summary>Vaga descartada pelo usuário ("Remover"): some do dashboard e não volta em buscas.</summary>
    public bool Dismissed { get; set; }

    /// <summary>Resumo curto para exibir no card (primeiras linhas da descrição).</summary>
    public string ShortDescription =>
        Description.Length <= 280 ? Description : Description[..280].TrimEnd() + "…";
}
