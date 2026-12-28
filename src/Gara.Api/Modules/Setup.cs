using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public static class Setup
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/branch", async (GaraDb db) => await db.Branches.FirstAsync(b => b.Id == db.At));
        api.MapGet("/branches", async (GaraDb db) => await db.Branches.OrderBy(b => b.Id).ToListAsync()).Need("branches.edit");
        api.Editable<Branch>("/branches", "Chi nhánh", (b, _) =>
        {
            b.Code = b.Code.Need("mã chi nhánh", 10).ToUpperInvariant();
            AppError.If(!b.Code.All(char.IsAsciiLetterOrDigit), "Mã chi nhánh chỉ gồm chữ và số.");
            b.Name.Need("tên chi nhánh");
            b.Email = b.Email.Mail();
            AppError.If(b.Close <= b.Open || b.BreakTo < b.BreakFrom, "Giờ mở cửa hoặc giờ nghỉ không hợp lệ.");
            AppError.If(!b.Cars && !b.Motos, "Chọn ít nhất một loại xe.");
            AppError.If(b.SlotCars is < 0 or > 100 || b.PurchaseLimit < 0 || b.DiscountLimit is < 0 or > 100, "Số nhập không hợp lệ.");
            AppError.If(b.BankBin != "" && (b.BankBin.Length != 6 || !b.BankBin.All(char.IsAsciiDigit)), "Mã ngân hàng gồm 6 chữ số.");
            return Task.CompletedTask;
        }, need: "branches.edit");
        api.MapPost("/branches/{id:int}/prepare", async (int id, GaraDb db) =>
        {
            AppError.If(!await db.Branches.AnyAsync(b => b.Id == id), "Chi nhánh không tồn tại.");
            db.At = id;
            await Seed.Basics(db);
            await db.SaveChangesAsync();
        }).Need("branches.edit");
        api.MapGet("/taxes", async (GaraDb db) => await db.TaxRates.OrderByDescending(t => t.From).ToListAsync());
        api.Editable<TaxRate>("/taxes", "Thuế suất", (t, _) => { AppError.If(t.Percent is < 0 or > 30, "Thuế suất từ 0 đến 30%."); return Task.CompletedTask; }, need: "taxes.edit");
        api.Remove<TaxRate>("/taxes", "Thuế suất", "taxes.edit");
        api.MapGet("/bays", async (GaraDb db) => await db.Bays.OrderBy(b => b.SortOrder).ThenBy(b => b.Name).ToListAsync());
        api.Editable<Bay>("/bays", "Khoang", (b, _) => { b.Name.Need("tên khoang", 50); return Task.CompletedTask; }, need: "bays.edit");

        api.MapGet("/operations", async (GaraDb db) => (await db.Operations.AsNoTracking().Include(o => o.Steps).Include(o => o.Parts).ThenInclude(p => p.Item).OrderBy(o => o.Trade).ThenBy(o => o.Name).ToListAsync()).Select(o => new
        {
            o.Id, o.Code, o.Name, o.Kind, o.Trade, o.Price, o.WarrantyMonths, o.WarrantyKm, o.IntervalMonths, o.IntervalKm, o.Description, o.IsPublic, o.IsActive, Minutes = o.Steps.Sum(s => s.Minutes),
            Steps = o.Steps.OrderBy(s => s.Seq).ThenBy(s => s.Id), Parts = o.Parts.Select(p => new { p.Id, p.ItemId, p.Item!.Name, p.Item.Unit, p.Item.Price, p.Qty })
        }));
        api.Editable<Operation>("/operations", "Công việc", async (o, ops) =>
        {
            o.Code = o.Code.Need("mã công việc", 20).ToUpperInvariant();
            o.Name.Need("tên công việc");
            AppError.If(o.Price < 0 || o.WarrantyMonths < 0 || o.WarrantyKm < 0 || o.IntervalMonths < 0 || o.IntervalKm < 0, "Số không được âm.");
            AppError.If(o.Steps.Count == 0, "Công việc cần ít nhất một công đoạn.");
            foreach (var s in o.Steps) { s.Name = s.Name.Need("tên công đoạn"); AppError.If(s.Minutes <= 0 || s.PieceRate < 0 || s.Seq < 1, $"{s.Name}: thời gian định mức phải lớn hơn 0."); }
            AppError.If(o.Parts.Any(p => p.Qty <= 0) || o.Parts.Select(p => p.ItemId).Distinct().Count() != o.Parts.Count, "Phụ tùng: mỗi loại một dòng, số lượng lớn hơn 0.");
            var ids = o.Parts.Select(p => p.ItemId).ToList();
            AppError.If(await ops.Db.StockItems.CountAsync(i => ids.Contains(i.Id)) != ids.Count, "Phụ tùng không tồn tại.");
        }, (dto, e) =>
        {
            e.Steps.Clear(); e.Parts.Clear();
            e.Steps.AddRange(dto.Steps.Select(s => new OperationStep { Seq = s.Seq, Name = s.Name, Trade = s.Trade, Minutes = s.Minutes, PieceRate = s.PieceRate, Parallel = s.Parallel, NeedsPhoto = s.NeedsPhoto, NeedsCheck = s.NeedsCheck }));
            e.Parts.AddRange(dto.Parts.Select(p => new OperationPart { ItemId = p.ItemId, Qty = p.Qty }));
        }, need: "operations.edit");
        // Nhật ký thao tác: lọc theo ngày, người, nhóm, chi nhánh (all: mọi chi nhánh được vào), từ khóa.
        api.MapGet("/audit", async (GaraDb db, Me me, DateOnly? from, DateOnly? to, int? userId, string? kind, string? q, string? branch, int? page, int? size) =>
        {
            var all = branch == "all";
            var allowed = all ? await db.Branches.Where(b => me.User.Role == Role.Admin || me.User.BranchIds.Contains(b.Id)).Select(b => b.Id).ToListAsync() : [db.At];
            var x = (all ? db.Audit.IgnoreQueryFilters() : db.Audit).Where(a => allowed.Contains(a.BranchId));
            if (from is { } f) x = x.Where(a => a.At >= f.Start());
            if (to is { } t) x = x.Where(a => a.At < t.AddDays(1).Start());
            if (userId is { } u) x = x.Where(a => a.UserId == u);
            if (!string.IsNullOrEmpty(kind)) x = x.Where(a => a.Kind == kind);
            if (!string.IsNullOrWhiteSpace(q)) { var like = "%" + q.Trim() + "%"; x = x.Where(a => EF.Functions.ILike(a.Detail, like) || EF.Functions.ILike(a.Action, like) || EF.Functions.ILike(a.Ref, like) || EF.Functions.ILike(a.Changes, like) || EF.Functions.ILike(a.Ip, like)); }
            return await x.OrderByDescending(a => a.Id).Select(a => new { a.Id, a.At, a.UserId, User = a.User!.FullName, UserName = a.User.UserName, Branch = a.Branch!.Name, a.Kind, a.Action, a.Ref, a.Detail, a.Changes, a.Ip }).Paged(page ?? 1, size);
        }).Need("audit.view");
        api.MapGet("/audit/kinds", () => Audits.Kinds.Select(k => new { k.Kind, k.Name })).Need("audit.view");
        api.MapGet("/audit/users", async (GaraDb db) => await db.Users.Where(u => db.Audit.Any(a => a.UserId == u.Id)).OrderBy(u => u.FullName).Select(u => new { u.Id, u.FullName, u.UserName }).ToListAsync()).Need("audit.view");
    }
}

/// <summary>Việc nền: dừng đồng hồ và ca làm quên tắt ở mọi chi nhánh.</summary>
public class Keeper(IServiceScopeFactory scopes, ILogger<Keeper> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try
            {
                using var outer = scopes.CreateScope();
                foreach (var id in await outer.ServiceProvider.GetRequiredService<GaraDb>().Branches.Where(b => b.IsActive).Select(b => b.Id).ToListAsync(stop))
                {
                    using var s = scopes.CreateScope();
                    s.ServiceProvider.GetRequiredService<GaraDb>().At = id;
                    var ops = s.ServiceProvider.GetRequiredService<Ops>();
                    var n = await ops.Run(ops.CloseForgotten);
                    if (n > 0) log.LogInformation("Đã dừng {N} đồng hồ quên tắt ở chi nhánh {Id}", n, id);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { log.LogError(ex, "Việc nền gặp lỗi, thử lại sau."); }
        } while (await timer.WaitForNextTickAsync(stop));
    }
}
