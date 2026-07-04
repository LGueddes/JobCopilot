using System.Text;
using JobCopilot.Data;
using JobCopilot.Models;
using Microsoft.EntityFrameworkCore;
using UglyToad.PdfPig;

namespace JobCopilot.Services;

/// <summary>
/// Gerencia o perfil do candidato: extrai texto do currículo (PDF),
/// deriva skills e persiste. Trabalha com um único perfil (Id = 1).
/// </summary>
public class ProfileService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;

    /// <summary>Vocabulário técnico para detecção automática de skills no currículo e nas vagas.</summary>
    public static readonly string[] TechVocabulary =
    [
        "C#", ".NET", "ASP.NET", "ASP.NET Core", "Entity Framework", "EF Core", "Razor", "Blazor",
        "Web API", "APIs REST", "REST", "Minimal API", "gRPC", "SignalR",
        "JavaScript", "TypeScript", "Angular", "React", "Vue", "HTML", "CSS", "Bootstrap", "Tailwind",
        "SQL", "SQL Server", "PostgreSQL", "MySQL", "SQLite", "MongoDB", "Redis",
        "Git", "Azure DevOps", "Azure", "AWS", "GCP", "Docker", "Kubernetes",
        "RabbitMQ", "Kafka", "microsserviços", "microservices", "CI/CD",
        "Postman", "Swagger", "xUnit", "NUnit", "testes unitários", "TDD",
        "Scrum", "Kanban", "Clean Architecture", "SOLID", "DDD", "Inglês"
    ];

    public ProfileService(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<CandidateProfile?> GetAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Profiles.FirstOrDefaultAsync(ct);
    }

    public async Task SaveFromCvAsync(string name, string rawText, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var profile = await db.Profiles.FirstOrDefaultAsync(ct);
        var isNew = profile is null;
        profile ??= new CandidateProfile();

        profile.Name = string.IsNullOrWhiteSpace(name) ? profile.Name : name;
        profile.RawCvText = rawText;
        profile.Skills = string.Join(", ", DetectSkills(rawText));
        profile.UpdatedAt = DateTime.Now;

        if (isNew) db.Profiles.Add(profile);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateSkillsAsync(string skills, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var profile = await db.Profiles.FirstOrDefaultAsync(ct);
        if (profile is null) return;
        profile.Skills = skills;
        profile.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Extrai texto puro de um PDF.</summary>
    public static string ExtractPdfText(Stream pdf)
    {
        using var doc = PdfDocument.Open(pdf);
        var sb = new StringBuilder();
        foreach (var page in doc.GetPages())
            sb.AppendLine(page.Text);
        return sb.ToString();
    }

    public static string ExtractPdfText(string path)
    {
        using var fs = File.OpenRead(path);
        return ExtractPdfText(fs);
    }

    /// <summary>Detecta quais termos do vocabulário aparecem no texto.</summary>
    public static List<string> DetectSkills(string text)
    {
        var lower = text.ToLowerInvariant();
        return TechVocabulary
            .Where(skill => lower.Contains(skill.ToLowerInvariant()))
            .Distinct()
            .ToList();
    }
}
