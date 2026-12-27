using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Gara.Api.Data;

namespace Gara.Api.Core;

public record DsParam(string Name, string? Label, string? Type, string? Def);
public record DsColumn(string Key, string Type);
public record DsResult(List<DsColumn> Columns, List<object?[]> Rows, bool Cut, long Ms);

/// <summary>
/// Chạy câu truy vấn của báo cáo động một cách an toàn: một câu SELECT, giao dịch chỉ đọc, tối đa 15 giây,
/// dưới vai trò gara_report chỉ có quyền đọc và không thấy cột bí mật (mật khẩu, mã khách, đường dẫn bí mật của lệnh).
/// Tham số dựng sẵn: @branch (chi nhánh đang làm), @branches (các chi nhánh được vào), @me (người đang xem).
/// </summary>
public static partial class ReportDb
{
    public const string Role = "gara_report";
    public const int MaxRows = 5000;
    public static bool Ready { get; private set; }

    /// <summary>Tạo vai trò chỉ đọc và cấp quyền; chạy mỗi lần khởi động, không lỗi nếu CSDL không cho tạo vai trò.</summary>
    public static async Task Prepare(GaraDb db, ILogger log)
    {
        try { await db.Database.ExecuteSqlRawAsync(Setup); Ready = true; }
        catch (Exception ex) { Ready = false; log.LogWarning(ex, "Chưa tạo được vai trò {Role}; báo cáo động sẽ tắt. Cần quyền CREATEROLE cho tài khoản CSDL.", Role); }
    }
    private const string Setup = """
        DO $$
        DECLARE t text; c text;
        BEGIN
          IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'gara_report') THEN CREATE ROLE gara_report NOLOGIN; END IF;
          IF NOT pg_has_role(current_user, 'gara_report', 'MEMBER') THEN EXECUTE format('GRANT gara_report TO %I', current_user); END IF;
          GRANT USAGE ON SCHEMA public TO gara_report;
          GRANT SELECT ON ALL TABLES IN SCHEMA public TO gara_report;
          REVOKE SELECT ON "Users", "Customers", "Jobs", "Datasets", "Dashboards", "PermGroups", "__EFMigrationsHistory" FROM gara_report;
          FOR t, c IN SELECT table_name, column_name FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name IN ('Users', 'Customers', 'Jobs')
              AND (table_name, column_name) NOT IN (('Users','PasswordHash'), ('Users','Stamp'), ('Users','Prefs'), ('Users','FailedLogins'), ('Users','LockedUntil'), ('Customers','AccessCode'), ('Customers','Stamp'), ('Jobs','Secret'))
          LOOP EXECUTE format('GRANT SELECT (%I) ON %I TO gara_report', c, t); END LOOP;
        END $$;
        """;

    [GeneratedRegex(@"--[^\n]*|/\*.*?\*/", RegexOptions.Singleline)] private static partial Regex Comments();
    [GeneratedRegex(@"'(?:[^']|'')*'")] private static partial Regex Strings();

    /// <summary>Chỉ nhận một câu SELECT hoặc WITH ... SELECT.</summary>
    public static string Check(string? sql)
    {
        sql = (sql ?? "").Trim().TrimEnd(';').Trim();
        AppError.If(sql.Length == 0, "Chưa nhập câu truy vấn.");
        AppError.If(sql.Length > 20_000, "Câu truy vấn quá dài.");
        var bare = Strings().Replace(Comments().Replace(sql, " "), "''").Trim();
        AppError.If(bare.Contains(';'), "Chỉ được một câu truy vấn, không dùng dấu chấm phẩy giữa các câu.");
        AppError.If(!Regex.IsMatch(bare, @"^(select|with)\b", RegexOptions.IgnoreCase), "Câu truy vấn phải bắt đầu bằng SELECT hoặc WITH.");
        return sql;
    }

    /// <summary>Giá trị mặc định của tham số ngày: today, -7d, month (đầu tháng), year (đầu năm), prevmonth (đầu tháng trước).</summary>
    public static object? Default(DsParam p)
    {
        var d = p.Def?.Trim().ToLowerInvariant() ?? "";
        if (p.Type == "date")
        {
            var t = Clock.Today;
            if (d is "" or "today") return t;
            if (d == "month") return new DateOnly(t.Year, t.Month, 1);
            if (d == "prevmonth") return new DateOnly(t.Year, t.Month, 1).AddMonths(-1);
            if (d == "year") return new DateOnly(t.Year, 1, 1);
            if (Regex.Match(d, @"^([+-]?\d+)d$") is { Success: true } m) return t.AddDays(int.Parse(m.Groups[1].Value));
            return DateOnly.TryParse(d, out var x) ? x : t;
        }
        if (p.Type == "number") return decimal.TryParse(d, out var n) ? n : 0m;
        return p.Def ?? "";
    }
    private static object? Value(DsParam p, JsonElement? v)
    {
        if (v is not { } e || e.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined || e.ValueKind == JsonValueKind.String && e.GetString() == "") return Default(p);
        return p.Type switch
        {
            "date" => DateOnly.TryParse(e.ToString(), out var d) ? d : throw new AppError($"Tham số {p.Label ?? p.Name} không phải ngày."),
            "number" => e.ValueKind == JsonValueKind.Number ? e.GetDecimal() : decimal.TryParse(e.ToString(), out var n) ? n : throw new AppError($"Tham số {p.Label ?? p.Name} không phải số."),
            _ => e.ToString().Cut(500),
        };
    }
    public static List<DsParam> Params(string json) { try { return JsonSerializer.Deserialize<List<DsParam>>(json, Json) ?? []; } catch { return []; } }
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> Builtin = ["branch", "branches", "me"];

    public static async Task<DsResult> Run(GaraDb db, Me me, string sql, List<DsParam> defs, Dictionary<string, JsonElement>? values, CancellationToken ct)
    {
        AppError.If(!Ready, "Báo cáo động chưa bật: tài khoản CSDL chưa tạo được vai trò chỉ đọc gara_report.");
        sql = Check(sql);
        var allowed = await db.Branches.Where(x => me.User.Role == Data.Role.Admin || me.User.BranchIds.Contains(x.Id)).Select(x => x.Id).ToArrayAsync(ct);
        var watch = Stopwatch.StartNew();
        var conn = (NpgsqlConnection)db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var tx = await conn.BeginTransactionAsync(ct);
            await using (var set = new NpgsqlCommand($"SET TRANSACTION READ ONLY; SET LOCAL statement_timeout = '15s'; SET LOCAL ROLE {Role};", conn, tx)) await set.ExecuteNonQueryAsync(ct);
            await using var cmd = new NpgsqlCommand($"SELECT * FROM (\n{sql}\n) AS q LIMIT {MaxRows + 1}", conn, tx);
            cmd.Parameters.AddWithValue("branch", db.At);
            cmd.Parameters.AddWithValue("branches", allowed);
            cmd.Parameters.AddWithValue("me", me.User.Id);
            foreach (var p in defs.Where(p => !string.IsNullOrWhiteSpace(p.Name) && !Builtin.Contains(p.Name.ToLowerInvariant())).DistinctBy(p => p.Name.ToLowerInvariant()))
                cmd.Parameters.AddWithValue(p.Name, Value(p, values is not null && values.TryGetValue(p.Name, out var v) ? v : null) ?? DBNull.Value);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            var cols = Enumerable.Range(0, r.FieldCount).Select(i => new DsColumn(r.GetName(i), Kind(r.GetDataTypeName(i)))).ToList();
            var rows = new List<object?[]>();
            while (await r.ReadAsync(ct))
            {
                if (rows.Count == MaxRows) return new(cols, rows, true, watch.ElapsedMilliseconds);
                var row = new object?[r.FieldCount];
                for (var i = 0; i < r.FieldCount; i++) row[i] = r.IsDBNull(i) ? null : Plain(r.GetValue(i));
                rows.Add(row);
            }
            return new(cols, rows, false, watch.ElapsedMilliseconds);
        }
        catch (PostgresException pg) when (pg.SqlState == PostgresErrorCodes.QueryCanceled) { throw new AppError("Truy vấn chạy quá 15 giây. Thu hẹp khoảng ngày hoặc thêm điều kiện lọc."); }
        catch (PostgresException pg) when (pg.SqlState == PostgresErrorCodes.InsufficientPrivilege) { throw new AppError($"Báo cáo không được đọc dữ liệu này: {pg.MessageText}"); }
        catch (PostgresException pg) { throw new AppError($"Câu truy vấn lỗi: {pg.MessageText}{(pg.Position > 16 ? $" (gần ký tự {pg.Position - 16})" : "")}"); }
        finally { await db.Database.CloseConnectionAsync(); }
    }
    private static string Kind(string pg) => pg switch
    {
        "integer" or "bigint" or "smallint" or "numeric" or "real" or "double precision" => "number",
        "date" => "date",
        var x when x.StartsWith("timestamp") => "datetime",
        "boolean" => "bool",
        _ => "text",
    };
    private static object? Plain(object v) => v switch
    {
        DateTime d => d.Kind == DateTimeKind.Utc ? new DateTimeOffset(d).ToOffset(Clock.Offset) : d,
        DateOnly or DateTimeOffset or decimal or int or long or short or double or float or bool or string => v,
        Array a => string.Join(", ", a.Cast<object?>()),
        _ => v.ToString(),
    };

    /// <summary>Các bảng, cột báo cáo được đọc, để gợi ý khi viết câu truy vấn.</summary>
    public static async Task<object> Schema(GaraDb db, CancellationToken ct)
    {
        var conn = (NpgsqlConnection)db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd = new NpgsqlCommand("""
                SELECT c.table_name, c.column_name, c.data_type FROM information_schema.columns c
                WHERE c.table_schema = 'public' AND has_column_privilege('gara_report', format('%I.%I', c.table_schema, c.table_name), c.column_name, 'SELECT')
                ORDER BY c.table_name, c.ordinal_position
                """, conn);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            var list = new List<(string T, string C, string Type)>();
            while (await r.ReadAsync(ct)) list.Add((r.GetString(0), r.GetString(1), r.GetString(2)));
            return list.GroupBy(x => x.T).Select(g => new { table = g.Key, columns = g.Select(x => new { name = x.C, type = x.Type }) });
        }
        catch (PostgresException) { return Array.Empty<object>(); }
        finally { await db.Database.CloseConnectionAsync(); }
    }
}
