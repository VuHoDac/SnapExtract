using System.Globalization;
using System.Text;

namespace SnapExtract.OcrBenchmark.Metrics;

internal static class TextMetrics
{
    // NFC + collapse all whitespace (incl. line breaks) to one space; layout differences are not recognition errors.
    public static string Normalize(string text)
    {
        var nfc = text.Normalize(NormalizationForm.FormC);
        var builder = new StringBuilder(nfc.Length);
        var pendingSpace = false;
        foreach (var ch in nfc)
        {
            if (char.IsWhiteSpace(ch))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }

    public static int CharEdits(string reference, string hypothesis)
        => Levenshtein(reference.AsSpan(), hypothesis.AsSpan());

    public static int TokenEdits(IReadOnlyList<string> reference, IReadOnlyList<string> hypothesis)
    {
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        int Id(string token) => ids.TryGetValue(token, out var id) ? id : ids[token] = ids.Count;
        var a = reference.Select(Id).ToArray();
        var b = hypothesis.Select(Id).ToArray();
        return Levenshtein<int>(a, b);
    }

    public static int Levenshtein<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b)
        where T : IEquatable<T>
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1].Equals(b[j - 1]) ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    // Base letter without tone/mark; Vietnamese đ/Đ has no decomposition so it is mapped explicitly.
    public static char StripDiacritic(char ch)
    {
        if (ch is 'đ')
        {
            return 'd';
        }

        if (ch is 'Đ')
        {
            return 'D';
        }

        var decomposed = ch.ToString().Normalize(NormalizationForm.FormD);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                return c;
            }
        }

        return ch;
    }

    public static bool HasDiacritic(char ch) => char.IsLetter(ch) && StripDiacritic(ch) != ch;

    public static int CountDiacritics(string text) => text.Count(HasDiacritic);

    /// <summary>
    /// Aligns two words character by character. Reference counts reference letters carrying a diacritic;
    /// Errors counts aligned pairs with the same base letter but a different/missing/spurious mark; Exact counts
    /// reference diacritic letters reproduced exactly.
    /// </summary>
    public static (int Errors, int Reference, int Exact) DiacriticErrors(string reference, string hypothesis)
    {
        var n = reference.Length;
        var m = hypothesis.Length;
        var d = new int[n + 1, m + 1];
        for (var i = 0; i <= n; i++)
        {
            d[i, 0] = i;
        }

        for (var j = 0; j <= m; j++)
        {
            d[0, j] = j;
        }

        for (var i = 1; i <= n; i++)
        {
            for (var j = 1; j <= m; j++)
            {
                var cost = reference[i - 1] == hypothesis[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            }
        }

        int errors = 0, refCount = 0, exact = 0;
        int x = n, y = m;
        while (x > 0 || y > 0)
        {
            if (x > 0 && y > 0 && d[x, y] == d[x - 1, y - 1] + (reference[x - 1] == hypothesis[y - 1] ? 0 : 1))
            {
                var r = reference[x - 1];
                var h = hypothesis[y - 1];
                var sameBase = char.ToLowerInvariant(StripDiacritic(r)) == char.ToLowerInvariant(StripDiacritic(h));
                if (HasDiacritic(r))
                {
                    refCount++;
                    if (r == h)
                    {
                        exact++;
                    }
                    else if (sameBase)
                    {
                        errors++;
                    }
                }
                else if (r != h && sameBase && HasDiacritic(h))
                {
                    errors++;
                }

                x--;
                y--;
            }
            else if (x > 0 && d[x, y] == d[x - 1, y] + 1)
            {
                if (HasDiacritic(reference[x - 1]))
                {
                    refCount++;
                }

                x--;
            }
            else
            {
                y--;
            }
        }

        return (errors, refCount, exact);
    }
}
