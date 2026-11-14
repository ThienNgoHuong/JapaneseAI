using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

var sourcePath = Path.GetFullPath(
    @"E:\PROJECTS\JapaneseAI\JapaneseAI.TranslationWorker\Program.cs");

var backupPath = sourcePath + ".backup-R9";
var previewPath = sourcePath + ".R9-preview";

if (!File.Exists(sourcePath) || !File.Exists(backupPath))
    throw new Exception("Source or R9 backup missing.");

var source = File.ReadAllText(sourcePath);
var backup = File.ReadAllText(backupPath);

if (source != backup)
    throw new Exception("Program.cs differs from R9 backup.");

var flags = new[]
{
    "TEST_REVIEW_PAYLOAD",
    "TEST_SKIPPED_REPORT",
    "TEST_REPORT_COMPLETENESS",
    "TEST_REPORT_VALIDATOR",
    "TEST_MEANING_COVERAGE",
    "TEST_REVIEW_COVERAGE_POLICY",
    "TEST_AI_REVIEW_EVIDENCE"
};

var tree = CSharpSyntaxTree.ParseText(
    source,
    new CSharpParseOptions(LanguageVersion.Latest));

var root = tree.GetRoot();

var statements = root.DescendantNodes()
    .OfType<IfStatementSyntax>()
    .ToList();

var targets = new List<IfStatementSyntax>();

foreach (var flag in flags)
{
    var matches = statements.Where(node =>
        node.Condition.ToString().Contains(
            $"\"{flag}\"",
            StringComparison.Ordinal)).ToList();

    if (matches.Count != 1)
        throw new Exception(
            $"Expected one block for {flag}, found {matches.Count}.");

    var node = matches[0];

    if (node.Statement is not BlockSyntax)
        throw new Exception($"Unexpected block shape: {flag}");

    if (node.Else != null)
        throw new Exception($"Unexpected else branch: {flag}");

    targets.Add(node);

    Console.WriteLine(
        $"FOUND: {flag} at line " +
        $"{tree.GetLineSpan(node.Span).StartLinePosition.Line + 1}");
}

var spans = targets
    .Select(node => node.FullSpan)
    .OrderByDescending(span => span.Start)
    .ToList();

var result = source;

foreach (var span in spans)
    result = result.Remove(span.Start, span.Length);

foreach (var flag in flags)
{
    if (result.Contains(flag, StringComparison.Ordinal))
        throw new Exception($"Flag still present: {flag}");
}

var requiredFlags = new[]
{
    "TEST_AI_REVIEW_WRITE_LIMIT",
    "TEST_AI_REVIEWER",
    "TEST_CURRENT_DB_SOURCE",
    "TEST_EXISTING_AI_REVIEW",
    "TEST_HUMAN_REVIEW_INTEGRATION",
    "TEST_HUMAN_REVIEW_REAL_DB",
    "TEST_REVIEW_AUDIT",
    "TEST_REVIEW_TRANSACTION",
    "TEST_REVIEW_WRITE_GUARD"
};

foreach (var flag in requiredFlags)
{
    if (!result.Contains(flag, StringComparison.Ordinal))
        throw new Exception($"Required flag missing: {flag}");
}

var newTree = CSharpSyntaxTree.ParseText(
    result,
    new CSharpParseOptions(LanguageVersion.Latest));

var errors = newTree.GetDiagnostics()
    .Where(d => d.Severity == DiagnosticSeverity.Error)
    .ToList();

if (errors.Count > 0)
{
    foreach (var error in errors.Take(10))
        Console.WriteLine(error);

    throw new Exception("Preview contains C# syntax errors.");
}

File.WriteAllText(previewPath, result);

Console.WriteLine();
Console.WriteLine($"Original lines: {source.Split('\n').Length}");
Console.WriteLine($"Preview lines:  {result.Split('\n').Length}");
Console.WriteLine($"Removed lines:  {source.Split('\n').Length - result.Split('\n').Length}");
Console.WriteLine($"Preview file:   {previewPath}");
Console.WriteLine("R9 PREVIEW PASS — Program.cs has not been modified.");
