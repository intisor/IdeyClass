using IdeyClass.Api;
using IdeyClass.Shared;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<OpenRouterOptions>(builder.Configuration.GetSection("OpenRouter"));
builder.Services.Configure<AzureSpeechOptions>(builder.Configuration.GetSection("AzureSpeech"));
builder.Services.AddSingleton<LocalLectureIntelligence>();
builder.Services.AddHttpClient<OpenRouterLectureIntelligence>();
builder.Services.AddHttpClient();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5113"];

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseCors();

app.MapGet("/api/intelligence/health", (
    IOptions<OpenRouterOptions> options,
    IOptions<AzureSpeechOptions> speechOptions) =>
{
    var configured = options.Value.IsConfigured;
    var speechConfigured = speechOptions.Value.IsConfigured;

    return new IntelligenceHealthResponse(
        configured,
        Provider: "OpenRouter",
        options.Value.Model,
        $"OpenRouter: {(configured ? "Configured" : "Missing")}. AzureSpeech: {(speechConfigured ? "Configured" : "Missing")}.",
        SpeechConfigured: speechConfigured);
});

app.MapGet("/api/speech/token", async (
    IOptions<AzureSpeechOptions> speechOptions,
    IHttpClientFactory httpClientFactory,
    CancellationToken cancellationToken) =>
{
    var options = speechOptions.Value;
    if (!options.IsConfigured)
    {
        return Results.BadRequest(new { message = "Azure Speech is not configured on the server." });
    }

    try
    {
        var client = httpClientFactory.CreateClient();
        var requestUrl = $"https://{options.Region}.api.cognitive.microsoft.com/sts/v1.0/issueToken";

        using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl);
        request.Headers.Add("Ocp-Apim-Subscription-Key", options.ApiKey);

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            return Results.Problem($"Azure returned status {(int)response.StatusCode}: {detail}");
        }

        var token = await response.Content.ReadAsStringAsync(cancellationToken);
        return Results.Ok(new { token, region = options.Region });
    }
    catch (Exception ex)
    {
        return Results.Problem($"Failed to issue Azure Speech token: {ex.Message}");
    }
});

app.MapPost("/api/lectures/analyze", async (
    LectureAnalysisRequest request,
    OpenRouterLectureIntelligence intelligence,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Transcript))
    {
        return Results.BadRequest(new { message = "Transcript is required." });
    }

    var notes = await intelligence.AnalyzeAsync(request, cancellationToken);
    return Results.Ok(notes);
});

app.Run();
