using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using IdeyClass.Shared;
using Microsoft.Extensions.Options;

namespace IdeyClass.Api;

public sealed class OpenRouterLectureIntelligence(
    HttpClient httpClient,
    IOptions<OpenRouterOptions> options,
    LocalLectureIntelligence localFallback)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly OpenRouterOptions _options = options.Value;

    public async Task<LectureNotesResponse> AnalyzeAsync(LectureAnalysisRequest request, CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured)
        {
            return localFallback.Analyze(
                request,
                "OpenRouter key is not configured yet, so the API used the local fallback.");
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _options.Endpoint);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        httpRequest.Headers.TryAddWithoutValidation("HTTP-Referer", _options.HttpReferer);
        httpRequest.Headers.TryAddWithoutValidation("X-OpenRouter-Title", _options.AppTitle);
        httpRequest.Content = JsonContent.Create(BuildOpenRouterRequest(request, _options.Model), options: JsonOptions);

        using var response = await httpClient.SendAsync(httpRequest, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var fallback = localFallback.Analyze(
                request,
                $"OpenRouter returned {(int)response.StatusCode}; local fallback was used.");

            return fallback with
            {
                Provider = "OpenRouter",
                Model = _options.Model,
                StatusMessage = $"{fallback.StatusMessage} Response: {TrimForStatus(responseText)}"
            };
        }

        var completion = JsonSerializer.Deserialize<OpenRouterResponse>(responseText, JsonOptions);
        var content = completion?.Choices.FirstOrDefault()?.Message.Content;

        if (string.IsNullOrWhiteSpace(content))
        {
            return localFallback.Analyze(
                request,
                "OpenRouter returned an empty response; local fallback was used.");
        }

        try
        {
            var aiNotes = JsonSerializer.Deserialize<AiLectureNotes>(ExtractJsonObject(content), JsonOptions)
                ?? throw new JsonException("The model response did not match the expected schema.");

            var title = LocalLectureIntelligence.BuildTitle(request.CourseCode, request.LectureTitle);
            var concepts = aiNotes.Concepts
                .Select(concept => new LectureConcept(concept.Name, concept.Definition))
                .ToList();
            var sections = aiNotes.Sections
                .Select(section => new LectureSection(section.Label, section.Text, section.Explanation))
                .ToList();
            var markdown = LocalLectureIntelligence.BuildMarkdown(title, aiNotes.Summary, concepts, sections);

            return new LectureNotesResponse(
                title,
                aiNotes.Summary,
                concepts,
                sections,
                markdown,
                Provider: "OpenRouter",
                Model: completion?.Model ?? _options.Model,
                UsedFallback: false,
                StatusMessage: "Generated with OpenRouter.");
        }
        catch (JsonException)
        {
            return localFallback.Analyze(
                request,
                "OpenRouter responded, but the JSON could not be parsed; local fallback was used.");
        }
    }

    private static object BuildOpenRouterRequest(LectureAnalysisRequest request, string model)
    {
        return new
        {
            model,
            temperature = 0.2,
            max_tokens = 1800,
            messages = new[]
            {
                new
                {
                    role = "system",
                    content = """
                        You analyze university lecture transcripts and produce concise study notes.
                        Return strict JSON only. Do not wrap the JSON in markdown.
                        Schema:
                        {
                          "summary": "2-3 sentence overview",
                          "concepts": [{ "name": "Concept", "definition": "plain-language definition" }],
                          "sections": [{ "label": "Section title", "text": "section notes", "explanation": "why this matters" }]
                        }
                        """
                },
                new
                {
                    role = "user",
                    content = $"""
                        Course: {request.CourseCode}
                        Lecture title: {request.LectureTitle}
                        Target sections: {Math.Clamp(request.TargetSectionCount, 2, 8)}

                        Transcript:
                        {request.Transcript}
                        """
                }
            }
        };
    }

    private static string ExtractJsonObject(string content)
    {
        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');

        if (start < 0 || end <= start)
        {
            throw new JsonException("No JSON object was found in the model response.");
        }

        return content[start..(end + 1)];
    }

    private static string TrimForStatus(string text)
    {
        return text.Length <= 240 ? text : text[..240] + "...";
    }

    private sealed record OpenRouterResponse(
        [property: JsonPropertyName("choices")] IReadOnlyList<OpenRouterChoice> Choices,
        [property: JsonPropertyName("model")] string? Model);

    private sealed record OpenRouterChoice(
        [property: JsonPropertyName("message")] OpenRouterMessage Message);

    private sealed record OpenRouterMessage(
        [property: JsonPropertyName("content")] string? Content);

    private sealed record AiLectureNotes(
        string Summary,
        IReadOnlyList<AiConcept> Concepts,
        IReadOnlyList<AiSection> Sections);

    private sealed record AiConcept(string Name, string Definition);

    private sealed record AiSection(string Label, string Text, string Explanation);
}
