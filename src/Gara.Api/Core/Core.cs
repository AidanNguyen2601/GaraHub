using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Gara.Api.Data;

namespace Gara.Api.Core;

/// <summary>Lỗi nghiệp vụ, trả thẳng thông báo cho người dùng.</summary>
public class AppError(string message, int status = 400) : Exception(message)
{
    public int Status => status;
    public static AppError NotFound(string what = "Dữ liệu") => new($"{what} không tồn tại.", 404);
    public static AppError Forbidden() => new("Bạn không có quyền thực hiện thao tác này.", 403);
    public static void If(bool bad, string message) { if (bad) throw new AppError(message); }
}

public static class Clock
{
    private static readonly AsyncLocal<DateTimeOffset?> Frozen = new();
    /// <summary>Đặt giờ cho luồng hiện tại; chỉ dùng khi tạo dữ liệu mẫu và khi kiểm thử.</summary>
    public static void Freeze(DateTimeOffset? at) => Frozen.Value = at?.ToUniversalTime();
    public static DateTimeOffset UtcNow => Frozen.Value ?? DateTimeOffset.UtcNow;
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);
    public static DateTime Now => UtcNow.ToOffset(Offset).DateTime;
    public static DateOnly Today => DateOnly.FromDateTime(Now);
    public static DateTime Local(this DateTimeOffset t) => t.ToOffset(Offset).DateTime;
    public static DateTimeOffset At(this DateOnly d, TimeOnly t) => new(d.ToDateTime(t), Offset);
    public static DateTimeOffset Start(this DateOnly d) => d.At(TimeOnly.MinValue);
}

public static class Passwords
{
    private static readonly PasswordHasher<User> Hasher = new();
    public static string Generate() => RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyzABCDEFGHJKMNPQRSTUVWXYZ23456789", 10);
    public static void Set(User u, string password)
    {
        AppError.If(password.Length < 8, "Mật khẩu cần ít nhất 8 ký tự.");
        u.PasswordHash = Hasher.HashPassword(u, password);
        (u.Stamp, u.FailedLogins, u.LockedUntil) = (Guid.NewGuid(), 0, null);
    }
    public static bool Check(User u, string password) => Hasher.VerifyHashedPassword(u, u.PasswordHash, password) != PasswordVerificationResult.Failed;
    public static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}

/// <summary>Người đang gọi: nhân viên, hoặc chủ xe đã đăng nhập.</summary>
public class Me
{
    public User User { get; set; } = new() { IsActive = false };
    public int? CustomerId { get; set; }
    public int? Id => User.Id == 0 ? null : User.Id;
    public string Name => User.Id == 0 ? (CustomerId is null ? "Hệ thống" : "Chủ xe") : User.FullName;
    public bool Is(params Role[] roles) => User.Id != 0 && (User.Role == Role.Admin || roles.Contains(User.Role));
    /// <summary>Quyền đã tính từ nhóm quyền, quyền thêm và quyền bỏ; nạp ở mỗi yêu cầu.</summary>
    public HashSet<string> Perms { get; set; } = [];
    /// <summary>Địa chỉ máy gọi, ghi vào nhật ký.</summary>
    public string Ip { get; set; } = "";
    public bool Can(string perm) => User.Id != 0 && User.IsActive && (User.Role == Role.Admin || Perms.Contains(perm));
    /// <summary>Tính quyền của một người: nhóm, cộng quyền thêm, trừ quyền bỏ.</summary>
    public static HashSet<string> Resolve(User u, IEnumerable<string> fromGroups) => u.Role == Role.Admin ? [.. Core.Perms.Keys] : [.. fromGroups.Concat(u.Grants).Except(u.Denies).Where(Core.Perms.Keys.Contains)];
}

/// <summary>Đếm số lần nhập sai theo khóa, giữ trong bộ nhớ.</summary>
public static class Attempts
{
    private static readonly ConcurrentDictionary<string, (int N, DateTimeOffset Until)> Map = new();
    public static void Check(string key) => AppError.If(Map.TryGetValue(key, out var v) && v.N >= 8 && v.Until > DateTimeOffset.UtcNow, "Nhập sai nhiều lần. Thử lại sau 15 phút.");
    public static void Fail(string key)
    {
        if (Map.Count > 10_000) foreach (var k in Map.Where(x => x.Value.Until < DateTimeOffset.UtcNow).Select(x => x.Key)) Map.TryRemove(k, out _);
        Map.AddOrUpdate(key, (1, DateTimeOffset.UtcNow.AddMinutes(15)), (_, v) => (v.Until < DateTimeOffset.UtcNow ? 1 : v.N + 1, DateTimeOffset.UtcNow.AddMinutes(15)));
    }
    public static void Clear(string key) => Map.TryRemove(key, out _);
}

public static class Errors
{
    public static async Task Handle(HttpContext http, RequestDelegate next)
    {
        try { await next(http); }
        catch (Exception ex) when (!http.Response.HasStarted && Map(ex) is { } e)
        {
            http.Response.StatusCode = e.Status;
            await http.Response.WriteAsJsonAsync(new { message = I18n.WantsEnglish(http) ? I18n.En(e.Message) : e.Message });
        }
    }
    private static (int Status, string Message)? Map(Exception ex)
    {
        if (ex is AppError a) return (a.Status, a.Message);
        if (ex is BadHttpRequestException b) return (b.StatusCode, b.StatusCode == 413 ? "Tệp quá lớn." : "Dữ liệu gửi lên không hợp lệ.");
        for (Exception? e = ex; e is not null; e = e.InnerException)
            if (e is PostgresException pg)
                switch (pg.SqlState)
                {
                    case PostgresErrorCodes.UniqueViolation: return (409, pg.ConstraintName switch { "UX_Log_Running" => "Thợ đang chạy một đồng hồ khác.", "UX_Job_Open" => "Xe đang có một lệnh sửa chữa chưa giao.", _ => "Dữ liệu bị trùng với bản ghi đã có." });
                    case PostgresErrorCodes.CheckViolation when pg.ConstraintName == "CK_Balance_NotNegative": return (409, "Kho không đủ hàng.");
                    case PostgresErrorCodes.ForeignKeyViolation: return (409, "Dữ liệu liên quan không tồn tại hoặc đang được sử dụng.");
                    case PostgresErrorCodes.StringDataRightTruncation: return (400, "Nội dung nhập quá dài.");
                    case PostgresErrorCodes.NumericValueOutOfRange: return (400, "Số nhập quá lớn.");
                    case PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected: return (409, "Có người vừa thao tác cùng lúc, vui lòng thử lại.");
                }
        return null;
    }
}

public static class Ext
{
    /// <summary>Giới hạn vai trò; Admin luôn được phép.</summary>
    /// <summary>Cần ít nhất một trong các quyền; Quản trị chuỗi luôn được.</summary>
    public static TBuilder Need<TBuilder>(this TBuilder b, params string[] perms) where TBuilder : IEndpointConventionBuilder =>
        b.RequireAuthorization(p => p.AddRequirements(new PermReq(perms)));
    public static TBuilder Allow<TBuilder>(this TBuilder b, params Role[] roles) where TBuilder : IEndpointConventionBuilder =>
        b.RequireAuthorization(p => p.RequireRole(roles.Append(Role.Admin).Select(r => r.ToString()).ToArray()));
    public static string Cut(this string? s, int max) => (s ??= "").Trim() is var t && t.Length > max ? t[..max] : t;
    public static string Need(this string? s, string field, int max = 200)
    {
        s = s?.Trim() ?? "";
        AppError.If(s.Length == 0, $"Chưa nhập {field}.");
        AppError.If(s.Length > max, $"{field} quá dài (tối đa {max} ký tự).");
        return s;
    }
    public static string Phone(this string? s, bool required = true)
    {
        var d = new string((s ?? "").Where(char.IsAsciiDigit).ToArray());
        if (d.StartsWith("84") && d.Length is 11) d = "0" + d[2..];
        AppError.If(required ? d.Length is < 8 or > 15 : d.Length is > 0 and (< 8 or > 15), "Số điện thoại không hợp lệ.");
        return d;
    }
    public static string Mail(this string? s) { s = s.Cut(200); AppError.If(s != "" && !System.Net.Mail.MailAddress.TryCreate(s, out _), "Email không hợp lệ."); return s; }
    public static string Vnd(this decimal v) => v.ToString("#,0") + " đ";
    public static decimal Whole(this decimal v) => Math.Round(v, 0, MidpointRounding.AwayFromZero);
    public static decimal Thousand(this decimal v) => Math.Round(v / 1000, 0, MidpointRounding.AwayFromZero) * 1000;
    /// <summary>Biển số viết liền, chữ hoa, bỏ dấu gạch và chấm.</summary>
    public static string Plate(this string? s)
    {
        var p = new string((s ?? "").Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();
        AppError.If(p.Length is < 4 or > 12, "Biển số không hợp lệ.");
        return p;
    }
    public static IEnumerable<DateOnly> To(this DateOnly from, DateOnly until) { for (var d = from; d < until; d = d.AddDays(1)) yield return d; }
}
