namespace JapaneseAI.BLL.Services;
public record Schedule(string Stage, int IntervalDays, TimeSpan Delay);
public static class SimpleSrs
{
    public static Schedule Next(string stage, int interval, string grade)
    {
        if (grade is not ("Again" or "Hard" or "Good" or "Easy"))
            throw new ArgumentException("Invalid grade.");
        if (stage != "Review")
            return grade switch
            {
                "Again" => new(stage == "Relearning" ? "Relearning" : "Learning", 0, TimeSpan.FromMinutes(1)),
                "Hard" => new(stage == "Relearning" ? "Relearning" : "Learning", 0, TimeSpan.FromMinutes(10)),
                "Good" => new("Review", 1, TimeSpan.FromDays(1)),
                _ => new("Review", 4, TimeSpan.FromDays(4))
            };
        if (grade == "Again")
            return new("Relearning", 1, TimeSpan.FromMinutes(10));
        var days = Math.Clamp((int)Math.Ceiling(Math.Max(1, interval) * (grade == "Hard" ? 1.2 : grade == "Good" ? 2 : 3)), 1, 365);
        return new("Review", days, TimeSpan.FromDays(days));
    }
}
