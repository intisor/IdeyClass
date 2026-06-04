namespace IdeyClass.Shared;

public sealed record IntelligenceHealthResponse(
    bool Configured,
    string Provider,
    string Model,
    string Message,
    bool SpeechConfigured = false);
