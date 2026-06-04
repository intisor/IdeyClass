namespace IdeyClass.Api;

public sealed class OpenRouterOptions
{
    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "openrouter/auto";

    public string Endpoint { get; set; } = "https://openrouter.ai/api/v1/chat/completions";

    public string HttpReferer { get; set; } = "http://localhost:5113";

    public string AppTitle { get; set; } = "Get Class Context";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
