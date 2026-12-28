using System.Text.Json;
using System.Text.RegularExpressions;

namespace Gara.Api.Core;

/// <summary>
/// Dịch thông báo gửi cho người dùng sang tiếng Anh khi yêu cầu có Accept-Language: en.
/// Câu tiếng Việt là khóa (I18n.English.json); câu có {0}, {1} được so bằng mẫu, phần điền vào cũng được dịch nếu có trong từ điển.
/// Không có bản dịch thì giữ tiếng Việt.
/// </summary>
public static class I18n
{
    private static readonly Dictionary<string, string> Exact;
    private static readonly List<(Regex Re, string En)> Patterns;

    static I18n()
    {
        using var s = typeof(I18n).Assembly.GetManifestResourceStream("Gara.Api.Core.I18n.English.json")!;
        Exact = JsonSerializer.Deserialize<Dictionary<string, string>>(s)!;
        // Mẫu dài trước, để mẫu cụ thể thắng mẫu chung ("Câu truy vấn lỗi: {0} (gần ký tự {1})" trước "Câu truy vấn lỗi: {0}").
        Patterns = [.. Exact.Where(x => x.Key.Contains("{0}")).OrderByDescending(x => x.Key.Length)
            .Select(x => (new Regex("^" + Regex.Replace(Regex.Escape(x.Key), @"\\\{(\d)}", m => $"(?<p{m.Groups[1].Value}>.+?)") + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant), x.Value))];
    }

    public static bool WantsEnglish(HttpContext? http) => http?.Request.Headers.AcceptLanguage.ToString().TrimStart().StartsWith("en", StringComparison.OrdinalIgnoreCase) == true;

    public static string En(string vi)
    {
        if (string.IsNullOrEmpty(vi)) return vi;
        if (Exact.TryGetValue(vi, out var e)) return e;
        foreach (var (re, en) in Patterns)
        {
            var m = re.Match(vi);
            if (!m.Success) continue;
            return Regex.Replace(en, @"\{(\d)\}", x => m.Groups["p" + x.Groups[1].Value] is { Success: true } g ? Word(g.Value) : x.Value);
        }
        return vi;
    }
    /// <summary>Phần điền vào mẫu: tên trường, tên đối tượng... dịch nếu có, giữ nguyên chữ hoa đầu câu.</summary>
    private static string Word(string v)
    {
        if (Exact.TryGetValue(v, out var e)) return e;
        if (v.Length > 1 && Exact.TryGetValue(char.ToLower(v[0]) + v[1..], out e)) return char.ToUpper(e[0]) + e[1..];
        return v;
    }
}
