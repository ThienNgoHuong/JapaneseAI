using System.Linq.Expressions;
using System.Text;
using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;

public static class VocabularyReadingSimilarity
{
    public static string Normalize(string reading)
    {
        var normalized = reading.Trim().Normalize(NormalizationForm.FormKC);
        return string.Concat(normalized.Select(c => c is >= '\u30a1' and <= '\u30f6' ? (char)(c - 0x60) : c));
    }

    public static string[] Prefixes(IEnumerable<string> readings) => readings
        .Select(Normalize)
        .Where(r => r.Length >= 2 && r.All(c => c is >= '\u3041' and <= '\u3096' or '\u30fc'))
        .Distinct().Take(8)
        .SelectMany(r => Enumerable.Range(2, Math.Min(r.Length, 16) - 1).Select(length => r[..length]))
        .Distinct().OrderBy(p => p.Length).ThenBy(p => p, StringComparer.Ordinal).ToArray();

    public static (Expression<Func<Vocabulary, bool>> Matches, Expression<Func<Vocabulary, int>> Score)
        Build(IEnumerable<string> readings)
    {
        var prefixes = Prefixes(readings);
        var parameter = Expression.Parameter(typeof(Vocabulary), "v");
        Expression matches = Expression.Constant(false);
        Expression score = Expression.Constant(0);
        foreach (var prefix in prefixes)
        {
            var katakana = string.Concat(prefix.Select(c => c is >= '\u3041' and <= '\u3096' ? (char)(c + 0x60) : c));
            // Prefixes are kana only, so '%' is the only wildcard and is controlled here.
            var hiraPattern = prefix + "%";
            var kataPattern = katakana + "%";
            Expression<Func<Vocabulary, bool>> predicate = v =>
                EF.Functions.ILike(v.Reading, hiraPattern) || EF.Functions.ILike(v.Reading, kataPattern) ||
                v.Readings.Any(r => EF.Functions.ILike(r.Reading, hiraPattern) || EF.Functions.ILike(r.Reading, kataPattern));
            var body = new ReplaceParameter(predicate.Parameters[0], parameter).Visit(predicate.Body)!;
            if (prefix.Length == 2) matches = Expression.OrElse(matches, body);
            score = Expression.Condition(body, Expression.Constant(prefix.Length), score);
        }
        return (Expression.Lambda<Func<Vocabulary, bool>>(matches, parameter),
            Expression.Lambda<Func<Vocabulary, int>>(score, parameter));
    }

    private sealed class ReplaceParameter(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}
