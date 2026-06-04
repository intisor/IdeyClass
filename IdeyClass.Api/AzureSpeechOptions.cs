namespace IdeyClass.Api;

public sealed class AzureSpeechOptions
{
    public string ApiKey { get; set; } = string.Empty;

    public string Region { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Region);
}
