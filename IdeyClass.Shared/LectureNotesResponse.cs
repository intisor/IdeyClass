namespace IdeyClass.Shared;

public sealed record LectureNotesResponse(
    string Title,
    string Summary,
    IReadOnlyList<LectureConcept> Concepts,
    IReadOnlyList<LectureSection> Sections,
    string Markdown,
    string Provider,
    string Model,
    bool UsedFallback,
    string StatusMessage);

public sealed record LectureConcept(string Name, string Definition);

public sealed record LectureSection(string Label, string Text, string Explanation);
