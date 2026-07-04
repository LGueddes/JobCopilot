using JobCopilot.Data;
using JobCopilot.Models;
using JobCopilot.Services.Connectors;
using Microsoft.EntityFrameworkCore;

namespace JobCopilot.Services;

/// <summary>
/// Orquestra as fontes de vagas e persiste no banco. Também expõe consultas
/// e o registro de candidaturas usados pela UI.
/// </summary>
public class JobService
{
    private readonly IEnumerable<IJobSource> _sources;
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ILogger<JobService> _log;

    public JobService(
        IEnumerable<IJobSource> sources,
        IDbContextFactory<AppDbContext> dbFactory,
        ILogger<JobService> log)
    {
        _sources = sources;
        _dbFactory = dbFactory;
        _log = log;
    }

    /// <summary>Busca em todas as fontes, deduplica e faz upsert. Retorna o nº de vagas novas.</summary>
    public async Task<int> RefreshAsync(JobSearchQuery query, CancellationToken ct = default)
    {
        var tasks = _sources.Select(s => SafeSearch(s, query, ct));
        var results = await Task.WhenAll(tasks);

        var incoming = results
            .SelectMany(r => r)
            .GroupBy(j => j.Id)
            .Select(g => g.First())
            .ToList();

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var ids = incoming.Select(j => j.Id).ToList();
        var existing = await db.Jobs
            .Where(j => ids.Contains(j.Id))
            .Select(j => j.Id)
            .ToListAsync(ct);
        var existingSet = existing.ToHashSet();

        var novos = 0;
        foreach (var job in incoming)
        {
            if (existingSet.Contains(job.Id)) continue; // mantém score já calculado
            db.Jobs.Add(job);
            novos++;
        }

        await db.SaveChangesAsync(ct);
        _log.LogInformation("Refresh: {Total} vagas recebidas, {Novos} novas", incoming.Count, novos);
        return novos;
    }

    private async Task<IReadOnlyList<JobListing>> SafeSearch(IJobSource s, JobSearchQuery q, CancellationToken ct)
    {
        try { return await s.SearchAsync(q, ct); }
        catch (Exception ex) { _log.LogWarning(ex, "Fonte {Source} falhou", s.Name); return []; }
    }

    /// <summary>
    /// Lista vagas salvas, ordenadas por fit (quando houver) e depois por data.
    /// Vagas já candidatadas são omitidas (ficam só na tela de Candidaturas).
    /// </summary>
    public async Task<List<JobListing>> GetJobsAsync(int take = 200, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var appliedIds = db.Applications.Select(a => a.JobId);
        return await db.Jobs
            .Where(j => !j.Dismissed && !appliedIds.Contains(j.Id))
            .OrderByDescending(j => j.FitScore ?? -1)
            .ThenByDescending(j => j.PublishedAt ?? j.FetchedAt)
            .Take(take)
            .ToListAsync(ct);
    }

    /// <summary>Descarta uma vaga: some do dashboard e não reaparece em buscas futuras.</summary>
    public async Task DismissAsync(string jobId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null) return;
        job.Dismissed = true;
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> CountAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Jobs.CountAsync(ct);
    }

    // ---- Candidaturas (log) ----

    public async Task RegisterApplicationAsync(JobListing job, string status = "Enviada", CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        db.Applications.Add(new JobApplication
        {
            JobId = job.Id,
            JobTitle = job.Title,
            Company = job.Company,
            Url = job.Url,
            Status = status,
            AppliedAt = DateTime.Now,
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<JobApplication>> GetApplicationsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Applications
            .OrderByDescending(a => a.AppliedAt)
            .ToListAsync(ct);
    }

    public async Task<HashSet<string>> GetAppliedJobIdsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ids = await db.Applications.Select(a => a.JobId).Distinct().ToListAsync(ct);
        return ids.ToHashSet();
    }
}
