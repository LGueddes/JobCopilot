namespace JobCopilot.Models;

/// <summary>
/// Perfil do candidato, montado a partir do currículo (PDF) e/ou export do LinkedIn (Fase 2).
/// Por enquanto guardamos um único perfil (Id = 1).
/// </summary>
public class CandidateProfile
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Texto bruto extraído do currículo.</summary>
    public string RawCvText { get; set; } = "";

    /// <summary>Skills separadas por vírgula (usadas no score determinístico da Fase 2).</summary>
    public string Skills { get; set; } = "";

    public string Summary { get; set; } = "";

    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
