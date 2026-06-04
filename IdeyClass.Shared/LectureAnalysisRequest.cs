namespace IdeyClass.Shared;

public sealed record LectureAnalysisRequest(
    string CourseCode,
    string LectureTitle,
    string Transcript,
    int TargetSectionCount = 4);
