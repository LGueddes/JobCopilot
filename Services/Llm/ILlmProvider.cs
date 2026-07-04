namespace JobCopilot.Services.Llm;

/// <summary>
/// Abstração de modelo de linguagem. Hoje só temos o Ollama local (grátis);
/// para trocar pela API da Anthropic no futuro, basta implementar isto e
/// registrar a nova classe no Program.cs.
/// </summary>
public interface ILlmProvider
{
    string Model { get; }

    /// <summary>Envia o prompt e retorna a resposta forçada a JSON válido.</summary>
    Task<string> CompleteJsonAsync(string prompt, CancellationToken ct = default);
}
