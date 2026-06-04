using IdeyClass.Api;
using IdeyClass.Shared;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<OpenRouterOptions>(builder.Configuration.GetSection("OpenRouter"));
builder.Services.AddSingleton<LocalLectureIntelligence>();
builder.Services.AddHttpClient<OpenRouterLectureIntelligence>();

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

app.MapGet("/api/intelligence/health", (IOptions<OpenRouterOptions> options) =>
{
    var configured = options.Value.IsConfigured;

    return new IntelligenceHealthResponse(
        configured,
        Provider: "OpenRouter",
        options.Value.Model,
        configured
            ? "OpenRouter is configured. AI notes are available."
            : "OpenRouter key is missing. The API will use local fallback notes.");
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
