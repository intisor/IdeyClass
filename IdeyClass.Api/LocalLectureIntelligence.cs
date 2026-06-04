using System.Text;
using System.Text.RegularExpressions;
using IdeyClass.Shared;

namespace IdeyClass.Api;

public sealed class LocalLectureIntelligence
{
    public LectureNotesResponse Analyze(LectureAnalysisRequest request, string statusMessage)
    {
        var sections = BuildSections(request.Transcript, request.TargetSectionCount);
        var concepts = ExtractConcepts(request.Transcript);
        var title = BuildTitle(request.CourseCode, request.LectureTitle);
        var summary = BuildSummary(sections);
        var markdown = BuildMarkdown(title, summary, concepts, sections);

        return new LectureNotesResponse(
            title,
            summary,
            concepts,
            sections,
            markdown,
            Provider: "Local",
            Model: "extractive-fallback",
            UsedFallback: true,
            statusMessage);
    }

    public static string BuildTitle(string courseCode, string lectureTitle)
    {
        var course = string.IsNullOrWhiteSpace(courseCode) ? "Untitled Course" : courseCode.Trim();
        var title = string.IsNullOrWhiteSpace(lectureTitle) ? "Lecture Notes" : lectureTitle.Trim();
        return $"{course} - {title}";
    }

    public static List<LectureSection> BuildSections(string transcript, int targetSectionCount)
    {
        var sentences = Regex.Split(transcript.Trim(), @"(?<=[.!?])\s+")
            .Where(sentence => !string.IsNullOrWhiteSpace(sentence))
            .ToList();

        if (sentences.Count == 0)
        {
            return [];
        }

        var sectionCount = Math.Clamp(targetSectionCount, 2, 8);
        var sectionSize = Math.Max(1, (int)Math.Ceiling(sentences.Count / (double)sectionCount));
        var sections = new List<LectureSection>();

        for (var i = 0; i < sentences.Count; i += sectionSize)
        {
            var text = string.Join(" ", sentences.Skip(i).Take(sectionSize));
            sections.Add(new LectureSection(
                $"Section {sections.Count + 1}",
                text,
                "Review this segment and connect it to the surrounding lecture context."));
        }

        return sections;
    }

    public static List<LectureConcept> ExtractConcepts(string transcript)
    {
        var stopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "about", "after", "again", "also", "class", "could", "discussed", "example", "explained",
            "final", "first", "from", "have", "into", "lecture", "lecturer", "their", "there", "these",
            "today", "value", "when", "while", "with", "would"
        };

        return Regex.Matches(transcript.ToLowerInvariant(), @"\b[a-z][a-z]{4,}\b")
            .Select(match => match.Value)
            .Where(word => !stopWords.Contains(word))
            .GroupBy(word => word)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .Take(6)
            .Select(group => new LectureConcept(
                ToTitleCase(group.Key),
                $"Appears {group.Count()} time{(group.Count() == 1 ? string.Empty : "s")} in this transcript."))
            .ToList();
    }

    public static string BuildSummary(IReadOnlyList<LectureSection> sections)
    {
        var first = sections.FirstOrDefault()?.Text ?? "No transcript content available.";
        var words = first.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(32);
        return string.Join(" ", words).TrimEnd('.', ',', ';') + ".";
    }

    public static string BuildMarkdown(
        string title,
        string summary,
        IReadOnlyList<LectureConcept> concepts,
        IReadOnlyList<LectureSection> sections)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"# {title}");
        builder.AppendLine();
        builder.AppendLine($"**Summary:** {summary}");
        builder.AppendLine();
        builder.AppendLine("## Key Concepts");

        foreach (var concept in concepts)
        {
            builder.AppendLine($"- **{concept.Name}:** {concept.Definition}");
        }

        builder.AppendLine();
        builder.AppendLine("## Notes by Section");

        foreach (var section in sections)
        {
            builder.AppendLine($"### {section.Label}");
            builder.AppendLine(section.Text);
            builder.AppendLine();
            builder.AppendLine($"_Why it matters:_ {section.Explanation}");
            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static string ToTitleCase(string text)
    {
        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}
