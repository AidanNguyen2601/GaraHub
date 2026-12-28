using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Gara.Api.Data;

namespace Gara.Api.Core;

/// <summary>
/// Cửa duy nhất ghi nghiệp vụ. Mọi thao tác của một chi nhánh chạy lần lượt dưới một khóa, trong một giao dịch:
/// lỗi giữa chừng thì không ghi gì.
/// </summary>
public partial class Ops(GaraDb db, Me me)
{
    public GaraDb Db => db;
    public Me Me => me;
    private Branch? _branch;
    private List<TaxRate>? _tax;

    public async Task<T> Run<T>(Func<Task<T>> action)
    {
        if (db.Database.CurrentTransaction is not null) { var inner = await action(); await db.SaveChangesAsync(); return inner; }
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(91, {db.At})");
        _branch = null; // đọc lại sau khi giữ khóa
        var result = await action();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return result;
    }
    public Task Run(Func<Task> action) => Run(async () => { await action(); return 0; });

    public async Task<Branch> Branch()
    {
        if (_branch is not null) return _branch;
        _branch = await db.Branches.FirstOrDefaultAsync(p => p.Id == db.At) ?? throw AppError.NotFound("Chi nhánh");
        await db.Entry(_branch).ReloadAsync();
        return _branch;
    }

    /// <summary>Ghi nhật ký: loại tự suy từ tên thao tác, mã đối tượng lấy từ đầu chi tiết; changes là các dòng "Trường: cũ → mới".</summary>
    public void Log(string action, string detail, string changes = "", string? reference = null) => db.Audit.Add(new AuditLog { UserId = me.Id, At = Clock.UtcNow, Kind = Audits.KindOf(action), Action = action.Cut(100), Ref = (reference ?? Audits.RefOf(detail)).Cut(50), Detail = detail.Cut(500), Changes = changes.Cut(4000), Ip = me.Ip });

    /// <summary>Số liền mạch theo chi nhánh và năm. Chỉ gọi bên trong Run.</summary>
    public async Task<string> Number(string prefix)
    {
        var key = $"{prefix}-{(await Branch()).Code}{Clock.Today:yy}";
        var s = db.Sequences.Local.FirstOrDefault(x => x.Key == key) ?? await db.Sequences.FindAsync(key) ?? db.Sequences.Add(new Sequence { Key = key }).Entity;
        return $"{key}-{++s.Value:00000}";
    }
    /// <summary>Mã đọc được qua điện thoại, không có ký tự dễ nhầm.</summary>
    public static string Code(int length = 6) => RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", length);

    public async Task<decimal> TaxPercent(DateOnly on)
    {
        _tax ??= await db.TaxRates.AsNoTracking().ToListAsync();
        return _tax.Where(t => t.From <= on).OrderByDescending(t => t.From).FirstOrDefault()?.Percent ?? 10;
    }
}
