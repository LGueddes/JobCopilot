using System.Text;
using System.Text.Json;
using JobCopilot.Data;
using JobCopilot.Models;
using JobCopilot.Services.Llm;
using Microsoft.EntityFrameworkCore;

namespace JobCopilot.Services;

/// <summary>
/// Calcula a adequação (fit) entre o perfil e cada vaga:
/// um score determinístico rápido (overlap de skills) e a análise rica via LLM local.
/// </summary>
public class FitService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILlmProvider _llm;
    private readonly ILogger<FitService> _log;

    public FitService(IDbContextFactory<AppDbContext> dbFactory, ILlmProvider llm, ILogger<FitService> log)
    {
        _dbFactory = dbFactory;
        _llm = llm;
        _log = log;
    }

    /// <summary>Score 0-100 = % das skills do perfil que aparecem no texto da vaga.</summary>
    public static int DeterministicScore(CandidateProfile profile, JobListing job)
    {
        var skills = profile.Skills
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        if (skills.Count == 0) return 0;

        var haystack = $"{job.Title} {job.Description}".ToLowerInvariant();
        var matches = skills.Count(s => haystack.Contains(s.ToLowerInvariant()));
        return (int)Math.Round(100.0 * matches / skills.Count);
    }

    /// <summary>Analisa uma vaga via LLM e persiste fit, probabilidade, justificativa e lacunas.</summary>
    public async Task AnalyzeAsync(string jobId, CandidateProfile profile, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null) return;

        var prompt = BuildPrompt(profile, job);
        var jsonText = await _llm.CompleteJsonAsync(prompt, ct);

        if (TryParse(jsonText, out var result))
        {
            job.FitScore = result.Fit;
            job.PassProbability = result.Probabilidade;
            job.FitJustification = result.Justificativa;
            job.FitGaps = result.Lacunas;
            job.ScoredAt = DateTime.Now;
            await db.SaveChangesAsync(ct);
        }
        else
        {
            _log.LogWarning("Não consegui parsear a resposta do LLM para a vaga {Id}: {Json}", jobId, jsonText);
        }
    }

    /// <summary>Analisa todas as vagas ainda sem score. Reporta progresso (atual, total).</summary>
    public async Task AnalyzePendingAsync(CandidateProfile profile, Action<int, int>? progress = null, CancellationToken ct = default)
    {
        List<string> pendingIds;
        await using (var db = await _dbFactory.CreateDbContextAsync(ct))
        {
            pendingIds = await db.Jobs
                .Where(j => j.ScoredAt == null)
                .OrderByDescending(j => j.PublishedAt ?? j.FetchedAt)
                .Select(j => j.Id)
                .ToListAsync(ct);
        }

        var total = pendingIds.Count;
        for (var i = 0; i < total; i++)
        {
            ct.ThrowIfCancellationRequested();
            await AnalyzeAsync(pendingIds[i], profile, ct);
            progress?.Invoke(i + 1, total);
        }
    }

    private static string BuildPrompt(CandidateProfile profile, JobListing job)
    {
        var cvTrim = profile.RawCvText.Length > 1500 ? profile.RawCvText[..1500] : profile.RawCvText;
        var descTrim = job.Description.Length > 2500 ? job.Description[..2500] : job.Description;

        var sb = new StringBuilder();
        sb.AppendLine("Você é um avaliador técnico de RH especializado em vagas de tecnologia no Brasil.");
        sb.AppendLine("Avalie a adequação do CANDIDATO à VAGA e responda SOMENTE em JSON com as chaves:");
        sb.AppendLine("- \"fit\": inteiro 0-100 (quanto o perfil casa com os requisitos técnicos)");
        sb.AppendLine("- \"probabilidade\": inteiro 0-100 (chance realista de passar na triagem)");
        sb.AppendLine("- \"justificativa\": string em português, 1 a 2 frases");
        sb.AppendLine("- \"lacunas\": array de strings em português (requisitos que o candidato NÃO atende)");
        sb.AppendLine("Seja realista: se a vaga exige senioridade acima da do candidato ou idioma que ele não tem (ex.: inglês), reduza a probabilidade e cite na lacuna.");
        sb.AppendLine();
        sb.AppendLine($"CANDIDATO (skills: {profile.Skills}):");
        sb.AppendLine(cvTrim);
        sb.AppendLine();
        sb.AppendLine($"VAGA: {job.Title} — {job.Company}");
        sb.AppendLine(descTrim);
        return sb.ToString();
    }

    private record FitResult(int Fit, int Probabilidade, string Justificativa, string Lacunas);

    private static bool TryParse(string json, out FitResult result)
    {
        result = new FitResult(0, 0, "", "");
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var fit = GetInt(root, "fit");
            var prob = GetInt(root, "probabilidade");
            var just = GetString(root, "justificativa");

            var lacunas = "";
            if (root.TryGetProperty("lacunas", out var lac))
            {
                lacunas = lac.ValueKind == JsonValueKind.Array
                    ? string.Join("; ", lac.EnumerateArray().Select(e => e.ToString()))
                    : lac.ToString();
            }

            result = new FitResult(fit, prob, just, lacunas);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static int GetInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var el)) return 0;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var n)) return n;
        if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out var s)) return s;
        return 0;
    }

    private static string GetString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var el) ? el.ToString() : "";
}
