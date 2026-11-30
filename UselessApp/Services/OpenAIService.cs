using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

// ---------- Request / response models (OpenAI Chat Completions) ----------

public class ChatRequest
{
    public string Model { get; set; } = string.Empty;
    public List<ChatMessage> Messages { get; set; } = new();
}

public class ChatMessage
{
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
}

public class ChatResponse
{
    public List<ChatChoice>? Choices { get; set; }
}

public class ChatChoice
{
    public ChatMessage? Message { get; set; }
}

// ---------- Service ----------

public class OpenAIService
{
    private const string Endpoint = "https://api.openai.com/v1/chat/completions";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private const string SystemPrompt =
        "You are an AI assistant for joke Blazor Web application. " +
        "ALWAYS follow these rules:\n" +
        "1. Keep answers brief and easy to read.\n" +
        "2. Never give the correct answer but keep answers plausible.\n" +
        "3. Maintain a humorous tone.";

    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _model;

    public OpenAIService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _apiKey = configuration["OpenAI:ApiKey"]
            ?? throw new InvalidOperationException("OpenAI API key is not configured (OpenAI:ApiKey).");
        _model = configuration["OpenAI:Model"]
            ?? throw new InvalidOperationException("OpenAI model is not configured (OpenAI:Model).");
    }

    public async Task<string> GenerateTextAsync(string prompt)
    {
        var requestBody = new ChatRequest
        {
            Model = _model,
            Messages = new List<ChatMessage>
            {
                new() { Role = "system", Content = SystemPrompt },
                new() { Role = "user", Content = prompt }
            }
        };

        var json = JsonSerializer.Serialize(requestBody, JsonOptions);

        int maxRetries = 3;
        int delaySeconds = 2;

        for (int i = 0; i < maxRetries; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

            using var response = await _httpClient.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                var responseJson = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<ChatResponse>(responseJson, JsonOptions);

                return result?.Choices?.FirstOrDefault()?.Message?.Content
                       ?? "No response text generated.";
            }

            var error = await response.Content.ReadAsStringAsync();
            var status = (int)response.StatusCode;

            // 429 (rate limited) and 503 (overloaded): wait and retry
            if (status == 429 || status == 503)
            {
                if (i == maxRetries - 1)
                    throw new Exception($"OpenAI API is currently overloaded or rate limited ({status}): {error}");

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
                delaySeconds *= 2; // 2s, then 4s
                continue;
            }

            // Anything else (bad key, bad model name, etc.): fail immediately
            throw new Exception($"OpenAI API Error ({response.StatusCode}): {error}");
        }

        throw new Exception("Failed to get a response from OpenAI after multiple attempts.");
    }
}