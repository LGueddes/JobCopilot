namespace JobCopilot.Models;

/// <summary>
/// Registro de uma candidatura (o "log" da interface): qual vaga, link, data/hora e status.
/// </summary>
public class JobApplication
{
    public int Id { get; set; }

    public string JobId { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string Company { get; set; } = "";
    public string Url { get; set; } = "";

    public DateTime AppliedAt { get; set; } = DateTime.Now;

    /// <summary>Enviada, Aberta, Em análise, Resposta, Recusada…</summary>
    public string Status { get; set; } = "Enviada";

    public string? Notes { get; set; }
}
