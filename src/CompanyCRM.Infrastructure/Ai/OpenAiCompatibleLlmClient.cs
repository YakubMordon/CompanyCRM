using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CompanyCRM.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CompanyCRM.Infrastructure.Ai;

public class OpenAiCompatibleLlmClient(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<OpenAiCompatibleLlmClient> logger) : ILlmClient
{
    private string? ApiKey => configuration["Ai:ApiKey"];
    private string BaseUrl => (configuration["Ai:BaseUrl"] ?? "https://api.openai.com/v1").TrimEnd('/');
    public string ModelName => configuration["Ai:Model"] ?? "gpt-4o-mini";

    public bool IsSimulatedMode =>
        string.IsNullOrWhiteSpace(ApiKey) ||
        bool.TryParse(configuration["Ai:UseSimulatedMode"], out var sim) && sim;

    public async Task<LlmCompletionResult> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken ct = default)
    {
        if (IsSimulatedMode)
        {
            logger.LogDebug("[AI Simulator] Generating deterministic completion for prompt ({Length} chars).", userPrompt.Length);
            return new LlmCompletionResult(
                Content: string.Empty,
                IsSimulated: true,
                ModelUsed: "companycrm-ai-simulator-v1");
        }

        var payload = new
        {
            model = ModelName,
            temperature = 0.2,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var response = await httpClient.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("LLM API returned {StatusCode}: {Body}. Falling back to deterministic simulator.", response.StatusCode, body);
            return new LlmCompletionResult(
                Content: string.Empty,
                IsSimulated: true,
                ModelUsed: "companycrm-ai-simulator-v1");
        }

        using var doc = JsonDocument.Parse(body);
        var content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? string.Empty;

        return new LlmCompletionResult(
            Content: content,
            IsSimulated: false,
            ModelUsed: ModelName);
    }
}
