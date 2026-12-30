namespace JapaneseAI.BLL.Translation.Models;
public sealed class KanjiHumanReviewDecision
{
    public int KanjiId
    {
        get; set;
    }
    public string Kanji { get; set; } = string.Empty;
    // Approved, Rejected hoặc NeedsCorrection
    public string Decision { get; set; } = string.Empty;
    // Ghi chú của người kiểm duyệt
    public string ReviewerNote { get; set; } = string.Empty;
    // Danh sách nghĩa được đề xuất sửa
    public List<string> CorrectedMeanings { get; set; } = new();
    // Thời gian tạo quyết định (UTC)
    public DateTime DecidedAtUtc { get; set; } = DateTime.UtcNow;
    // Hash của nội dung bản dịch được kiểm duyệt
    public string SourceHash { get; set; } = string.Empty;
}
