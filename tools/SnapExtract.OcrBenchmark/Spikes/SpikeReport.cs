using System.Text;

namespace SnapExtract.OcrBenchmark.Spikes;

internal sealed class SpikeReport(string title)
{
    private readonly List<(string Check, string Result, string Detail)> _rows = [];
    private readonly List<string> _notes = [];

    public bool AllPassed => _rows.All(r => r.Result is "PASS" or "INFO");

    public void Pass(string check, string detail = "") => Add(check, "PASS", detail);
    public void Fail(string check, string detail) => Add(check, "FAIL", detail);
    public void Info(string check, string detail) => Add(check, "INFO", detail);
    public void Blocked(string check, string detail) => Add(check, "BLOCKED", detail);
    public void Note(string note) => _notes.Add(note);

    // Exceptions are reported by type and message only; spike inputs are synthetic and contain no user content.
    public void Fail(string check, Exception ex) => Fail(check, $"{ex.GetType().Name}: {ex.Message.ReplaceLineEndings(" ")}");

    public string ToMarkdown()
    {
        var md = new StringBuilder();
        md.AppendLine($"# {title}").AppendLine();
        md.AppendLine($"Generated: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}").AppendLine();
        md.AppendLine("| Check | Result | Detail |").AppendLine("|---|---|---|");
        foreach (var (check, result, detail) in _rows)
        {
            md.AppendLine($"| {check} | {result} | {detail.Replace("|", "\\|")} |");
        }

        if (_notes.Count > 0)
        {
            md.AppendLine().AppendLine("## Notes").AppendLine();
            foreach (var note in _notes)
            {
                md.AppendLine($"- {note}");
            }
        }

        return md.ToString();
    }

    public void Write(string? path)
    {
        var markdown = ToMarkdown();
        Console.WriteLine(markdown);
        if (path is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, markdown);
        }
    }

    private void Add(string check, string result, string detail)
    {
        _rows.Add((check, result, detail));
        Console.WriteLine($"[{result}] {check}");
    }
}
