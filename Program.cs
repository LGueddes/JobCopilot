using JobCopilot.Components;
using JobCopilot.Data;
using JobCopilot.Services;
using JobCopilot.Services.Connectors;
using JobCopilot.Services.Llm;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Blazor Server
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Banco local SQLite (arquivo jobcopilot.db na pasta do app)
builder.Services.AddDbContextFactory<AppDbContext>(o =>
    o.UseSqlite("Data Source=jobcopilot.db"));

// HTTP
builder.Services.AddHttpClient();
builder.Services.AddHttpClient("remoteok", c =>
{
    // RemoteOK bloqueia requisições sem User-Agent de navegador.
    c.DefaultRequestHeaders.UserAgent.ParseAdd(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) JobCopilot/1.0");
    c.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddHttpClient("linkedin", c =>
{
    // UA de navegador real — o endpoint público de vagas espera isso.
    c.DefaultRequestHeaders.UserAgent.ParseAdd(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36");
    c.Timeout = TimeSpan.FromSeconds(45);
});
builder.Services.AddHttpClient("ollama", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434");
    // O 1º request carrega o modelo na memória e pode demorar ~1min.
    c.Timeout = TimeSpan.FromMinutes(5);
});

// Fontes de vagas (basta adicionar uma linha para plugar novas fontes)
builder.Services.AddScoped<IJobSource, GupySource>();    // principal: vagas BR em português
builder.Services.AddScoped<IJobSource, LinkedInSource>(); // busca pública do LinkedIn (sem login)
// Internacionais (inglês) — desativadas: têm pouquíssima vaga C#/.NET. Reative se quiser.
// builder.Services.AddScoped<IJobSource, RemotiveSource>();
// builder.Services.AddScoped<IJobSource, RemoteOkSource>();

builder.Services.AddScoped<JobService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<ILlmProvider, OllamaProvider>();
builder.Services.AddScoped<FitService>();

var app = builder.Build();

// Cria o banco na primeira execução
using (var scope = app.Services.CreateScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
    using var db = factory.CreateDbContext();
    db.Database.EnsureCreated();

    // Migração leve: adiciona a coluna Dismissed em bancos antigos (EnsureCreated não faz ALTER).
    try { db.Database.ExecuteSqlRaw("ALTER TABLE Jobs ADD COLUMN Dismissed INTEGER NOT NULL DEFAULT 0;"); }
    catch { /* coluna já existe */ }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
