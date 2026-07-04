# JobCopilot

Copiloto local de busca de vagas remotas. Busca vagas em boards públicos,
lista uma abaixo da outra com link e descrição, e mantém um log das suas
candidaturas. Construído em .NET 9 / Blazor Server + SQLite, rodando 100% local.

## Como rodar

```powershell
cd S:\Work\Automatizacao
& "C:\Program Files\dotnet\dotnet.exe" run --urls http://localhost:5005
```

Depois abra http://localhost:5005 no navegador.

- **Vagas** (`/`): digite palavras-chave (ex.: `C#`, `.NET`) e clique em *Buscar vagas*.
  As vagas são salvas no banco e ficam listadas com link, tags e descrição.
  *Abrir vaga ↗* abre o anúncio; *Registrei candidatura* grava no log.
- **Candidaturas** (`/log`): histórico com vaga, empresa, status, data/hora e link.

O banco fica em `jobcopilot.db` (SQLite, criado automaticamente na 1ª execução).

## Problemas comuns

**Erro ao compilar/rodar: "JobCopilot.exe ... used by another process / bloqueado por JobCopilot (PID)"**
Já existe uma instância rodando travando o `.exe`. Só pode haver **uma por vez**.
- Terminal: **Ctrl+C** na janela onde rodou antes.
- Rider: botão **Stop** (■) antes de dar Run de novo.
- Não rode no CLI e no Rider ao mesmo tempo.
- Para forçar: `Get-Process JobCopilot -ErrorAction SilentlyContinue | Stop-Process -Force`

## Arquitetura

```
Components/Pages/   -> UI Blazor (Home = Vagas, Log = Candidaturas)
Services/Connectors -> IJobSource + RemotiveSource, RemoteOkSource
Services/JobService -> agrega fontes, deduplica, persiste, registra candidaturas
Data/AppDbContext   -> EF Core + SQLite
Models/             -> JobListing, JobApplication, CandidateProfile
```

Para adicionar uma nova fonte de vagas: implemente `IJobSource` e registre uma
linha em `Program.cs` (`AddScoped<IJobSource, MinhaFonte>()`).

## Fluxo de uso

1. **Meu Perfil** (`/perfil`): importe seu CV (PDF) do disco ou por upload. O texto é
   extraído (PdfPig) e as skills detectadas automaticamente (edite se quiser).
2. **Vagas** (`/`): busque, depois clique **Analisar pendentes (IA)** (lote) ou
   **Analisar fit** por vaga. Cada vaga ganha **Fit %**, **probabilidade de passar**,
   justificativa e **lacunas**. A lista se reordena pelas melhores.
3. **Registrei candidatura** → vai pro log em **Candidaturas** (`/log`).

## Roteiro

- [x] **Fase 1** — Busca + Dashboard + persistência (fonte: Gupy)
- [x] **Fase 2** — Import do currículo (PDF) + perfil + detecção de skills
- [x] **Fase 3** — Análise via LLM local (Ollama `qwen3:8b`): fit %, probabilidade, lacunas
- [x] **Fase 4** — Geração de currículo sob medida em PDF (QuestPDF)
- [x] **Fase 5 (básica)** — Log de candidaturas
- [x] **Fase 1.5** — Conector LinkedIn público (sem login, geoId Brasil) p/ vagas em PT
- [ ] Paginação/mais resultados; ajuste fino de senioridade no fit (opcional)

## Notas

- As fontes atuais (Remotive/RemoteOK) são **internacionais/inglês**. A relevância
  por palavra-chave é grosseira de propósito — a Fase 3 (fit via LLM) é quem vai
  ranquear de verdade e sinalizar exigência de inglês como lacuna.
- Nada aqui automatiza sua conta do LinkedIn: o clique final de candidatar é seu.
