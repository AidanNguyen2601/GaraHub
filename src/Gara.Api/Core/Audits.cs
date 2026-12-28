using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Gara.Api.Data;

namespace Gara.Api.Core;

/// <summary>Phân loại, tìm mã đối tượng và so sánh thay đổi cho nhật ký thao tác.</summary>
public static partial class Audits
{
    /// <summary>Nhóm thao tác và tên hiển thị.</summary>
    public static readonly (string Kind, string Name)[] Kinds =
    [
        ("Login", "Đăng nhập"), ("Job", "Lệnh sửa chữa"), ("Shop", "Xưởng, giờ công"), ("Stock", "Kho, mua hàng"), ("Money", "Thu chi, công nợ"),
        ("Pay", "Công thợ"), ("Customer", "Khách, xe, lịch hẹn"), ("Catalog", "Danh mục, thiết lập"), ("Access", "Tài khoản, phân quyền"), ("Report", "Báo cáo, dashboard"), ("System", "Hệ thống"),
    ];
    private static readonly (string Kind, string[] Words)[] Rules =
    [
        ("Login", ["đăng nhập", "đăng xuất", "đổi mật khẩu"]),
        ("Access", ["tài khoản", "mật khẩu", "nhóm quyền", "phân quyền"]),
        ("Report", ["báo cáo", "dashboard"]),
        ("Pay", ["bảng công", "thưởng", "phạt"]),
        ("Shop", ["giờ công", "chấm công", "phân việc", "nhận việc", "công đoạn", "kiểm tra", "yêu cầu của thợ"]),
        ("Stock", ["kho", "đơn mua", "hàng mua", "phụ tùng", "kiểm kê", "mặt hàng", "hủy hàng", "xuất dùng", "nhà cung cấp"]),
        ("Money", ["thu tiền", "hoàn tiền", "phiếu thu", "thu nợ", "hóa đơn", "đối tác"]),
        ("Job", ["lệnh", "báo giá", "hạng mục", "giao xe", "tiếp nhận", "hẹn giao"]),
        ("Customer", ["khách", "xe", "lịch", "cuộc gọi", "đánh giá"]),
        ("Catalog", ["thêm", "sửa", "xóa", "chi nhánh", "khoang", "thuế", "công việc"]),
    ];
    public static string KindOf(string action)
    {
        var a = action.ToLowerInvariant();
        foreach (var (kind, words) in Rules) if (words.Any(a.Contains)) return kind;
        return "System";
    }

    [GeneratedRegex(@"^([A-Z]{2,4}-[A-Z0-9]+-\d+|[A-Z]{2,4}\d*-\d+)\b")] private static partial Regex Code();
    /// <summary>Mã đối tượng ở đầu chi tiết, ví dụ "LS-TD26-00038: ...".</summary>
    public static string RefOf(string detail) => Code().Match(detail) is { Success: true } m ? m.Value : "";

    public static string IpOf(HttpContext? http) => (http?.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim() ?? http?.Connection.RemoteIpAddress?.ToString() ?? "").Cut(60);

    /// <summary>So từng trường của hai bản ghi, bỏ trường bí mật và đối tượng con. Trả mỗi dòng "Trường: cũ → mới".</summary>
    public static string Diff(object? before, object? after)
    {
        if (before is null || after is null) return "";
        var lines = new List<string>();
        foreach (var p in after.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!p.CanRead || p.IsDefined(typeof(JsonIgnoreAttribute), true) || p.Name is "Id" or "BranchId" || p.GetIndexParameters().Length > 0) continue;
            var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            var simple = t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(DateOnly) || t == typeof(TimeOnly) || t == typeof(DateTimeOffset) || t == typeof(DateTime) || t == typeof(Guid);
            var list = !simple && typeof(IEnumerable).IsAssignableFrom(t) && t.IsGenericType && t.GetGenericArguments()[0] is var g && (g.IsPrimitive || g == typeof(string) || g.IsEnum);
            if (!simple && !list) continue;
            var (a, b) = (Show(p.GetValue(before)), Show(p.GetValue(after)));
            if (a != b) lines.Add($"{p.Name}: {(a == "" ? "(trống)" : a)} → {(b == "" ? "(trống)" : b)}");
        }
        return string.Join("\n", lines).Cut(4000);
    }
    private static string Show(object? v) => v switch
    {
        null => "",
        string s => s.Length > 120 ? s[..120] + "…" : s,
        bool b => b ? "có" : "không",
        decimal d => d.ToString("#,0.###", CultureInfo.GetCultureInfo("vi-VN")),
        IEnumerable e => string.Join(", ", e.Cast<object?>()),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? "",
    };
    /// <summary>Bản sao nông để so sánh trước và sau khi sửa.</summary>
    public static T? Copy<T>(T? x) where T : class => x is null ? null : (T)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(x, null)!;

    /// <summary>Ghi đăng nhập ngoài Ops (chưa có phiên). Chi nhánh lấy chi nhánh đầu của người dùng hoặc chi nhánh đầu tiên.</summary>
    public static async Task Login(GaraDb db, User? u, string name, string action, string ip)
    {
        var branch = u?.BranchIds.FirstOrDefault() is > 0 and var b ? b : await db.Branches.IgnoreQueryFilters().OrderBy(x => x.Id).Select(x => x.Id).FirstOrDefaultAsync();
        if (branch == 0) return;
        db.Audit.Add(new AuditLog { BranchId = branch, UserId = u?.Id, At = Clock.UtcNow, Kind = "Login", Action = action, Ref = name.Cut(50), Detail = u is null ? $"Tên đăng nhập không tồn tại: {name.Cut(50)}" : $"{u.FullName} ({name})", Ip = ip });
        await db.SaveChangesAsync();
    }
}
