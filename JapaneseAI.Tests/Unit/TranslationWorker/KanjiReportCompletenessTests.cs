using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiReportCompletenessTests
{
    private static readonly int[] SelectedIds = { 1, 6 };

    private static bool IsComplete(IEnumerable<int> reportedIds)
    {
        return SelectedIds.OrderBy(x => x)
            .SequenceEqual(reportedIds.OrderBy(x => x));
    }

    [Theory]
    [InlineData(new int[] { 1, 6 }, true)]
    [InlineData(new int[] { 1 }, false)]
    [InlineData(new int[] { 1, 6, 10 }, false)]
    [InlineData(new int[] { 1, 1 }, false)]
    [InlineData(new int[] { 6, 1 }, true)]
    public void ReportIds_MatchSelectedIds(
        int[] reportedIds,
        bool expected)
    {
        Assert.Equal(expected, IsComplete(reportedIds));
    }
}
