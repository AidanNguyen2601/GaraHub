using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public record ReceiptReq(DateOnly? Date, decimal Amount, PayMethod Method, string? Note);

public static class Billing
{
    private static readonly Role[] Till = [Role.Manager, Role.Cashier, Role.Accountant];
    public static void Map(RouteGroupBuilder api)
    {
        api.MapPost("/payments/{id:int}/void", (int id, ReasonReq r, Ops ops) => ops.Run(() => ops.VoidPayment(id, r.Reason))).Allow(Till);
        api.MapGet("/payments", async (GaraDb db, DateOnly from, DateOnly to, PayMethod? method, int? page, int? size) => await db.Payments.Where(p => p.Date >= from && p.Date <= to && (method == null || p.Method == method)).OrderByDescending(p => p.Id).Select(p => new { p.Id, p.Code, p.At, p.Kind, p.Method, p.Amount, p.ForInsurer, Partner = p.Partner!.Name, p.Ref, p.JobId, Job = p.Job!.Code, p.Job.Vehicle!.Plate, VehicleKind = p.Job.Vehicle.Kind, Customer = p.Job.Customer!.Name, User = p.User!.FullName, p.VoidedAt, p.VoidReason }).Paged(page ?? 1, size)).Allow(Till);
        // Sổ quỹ: tổng theo hình thức và người thu.
        api.MapGet("/cashbook", async (GaraDb db, DateOnly from, DateOnly to) =>
        {
            var q = db.Payments.Where(p => p.Date >= from && p.Date <= to && p.VoidedAt == null);
            return new { methods = await q.GroupBy(p => p.Method).Select(g => new { Method = g.Key, In = g.Where(p => p.Amount > 0).Sum(p => p.Amount), Out = -g.Where(p => p.Amount < 0).Sum(p => p.Amount), Count = g.Count() }).ToListAsync(), users = await q.Where(p => p.Method != PayMethod.Account).GroupBy(p => new { p.User!.FullName, p.Method }).Select(g => new { g.Key.FullName, g.Key.Method, Amount = g.Sum(p => p.Amount) }).ToListAsync() };
        }).Allow(Till);
        api.MapGet("/invoices", async (GaraDb db, DateOnly? from, DateOnly? to, string? q, int? page, int? size) => { var like = People.Like(q ?? ""); var plate = People.LikePlate(q ?? ""); return await db.Invoices.Where(i => (from == null || i.Date >= from) && (to == null || i.Date <= to) && (q == null || q == "" || EF.Functions.ILike(i.Code, like) || EF.Functions.ILike(i.Name, like) || plate != "%%" && EF.Functions.ILike(i.Job!.Vehicle!.Plate, plate))).OrderByDescending(i => i.Id).Select(i => new { i.Id, i.Code, i.Date, i.Payer, i.Name, i.TaxCode, i.JobId, Job = i.Job!.Code, i.Job.Vehicle!.Plate, i.Job.Vehicle.Kind, i.Labor, i.Parts, i.Net, i.Tax, i.Total }).Paged(page ?? 1, size); }).Allow([.. Till, Role.Advisor]);
        api.MapGet("/invoices/{id:int}", async (int id, GaraDb db) => await db.Invoices.Where(i => i.Id == id).Select(i => new { i.Id, i.Code, i.Date, i.Payer, i.Name, i.TaxCode, i.Address, i.JobId, Job = i.Job!.Code, i.Job.Vehicle!.Plate, i.Job.Vehicle.Kind, Vehicle = i.Job.Vehicle.Make + " " + i.Job.Vehicle.Model, i.Job.Km, i.TaxPercent, i.Labor, i.Parts, i.Net, i.Tax, i.Total, Lines = i.Lines.OrderBy(l => l.Id).ToList() }).FirstOrDefaultAsync() ?? throw AppError.NotFound("Hóa đơn")).Allow([.. Till, Role.Advisor]);

        api.MapGet("/partners", async (GaraDb db, PartnerKind? kind) => await db.Partners.Where(p => kind == null || p.Kind == kind).OrderBy(p => p.Kind).ThenBy(p => p.Name).Select(p => new
        {
            p.Id, p.Kind, p.Code, p.Name, p.TaxCode, p.Address, p.Phone, p.Email, p.CreditLimit, p.TermDays, p.IsActive,
            Debt = db.Payments.IgnoreQueryFilters().Where(x => x.PartnerId == p.Id && x.Method == PayMethod.Account && x.VoidedAt == null).Sum(x => x.Amount) - db.PartnerReceipts.IgnoreQueryFilters().Where(x => x.PartnerId == p.Id).Sum(x => x.Amount)
        }).ToListAsync()).Allow(Role.Manager, Role.Accountant, Role.Cashier, Role.Advisor, Role.Foreman, Role.Storekeeper);
        api.Editable<Partner>("/partners", "Đối tác", (p, _) => { p.Code = p.Code.Need("mã đối tác", 20).ToUpperInvariant(); p.Name.Need("tên đối tác"); AppError.If(p.CreditLimit < 0 || p.TermDays < 0, "Hạn mức và hạn trả không được âm."); return Task.CompletedTask; }, roles: [Role.Manager, Role.Accountant, Role.Storekeeper]);
        api.MapGet("/partners/{id:int}/ledger", async (int id, GaraDb db) =>
        {
            var bills = await db.Payments.IgnoreQueryFilters().Where(x => x.PartnerId == id && x.Method == PayMethod.Account && x.VoidedAt == null).Select(x => new { x.Id, x.Date, Text = x.Job!.Code + ", " + x.Job.Vehicle!.Plate, Branch = x.Branch!.Name, Debit = x.Amount, Credit = 0m }).ToListAsync();
            var paid = await db.PartnerReceipts.IgnoreQueryFilters().Where(x => x.PartnerId == id).Select(x => new { x.Id, x.Date, Text = "Thu nợ. " + x.Note, Branch = x.Branch!.Name, Debit = 0m, Credit = x.Amount }).ToListAsync();
            decimal left = 0;
            return bills.Concat(paid).OrderBy(x => x.Date).ThenByDescending(x => x.Debit).Select(x => new { x.Id, x.Date, x.Text, x.Branch, x.Debit, x.Credit, Balance = left += x.Debit - x.Credit }).ToList();
        }).Allow(Role.Manager, Role.Accountant);
        api.MapPost("/partners/{id:int}/receipts", (int id, ReceiptReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(r.Amount <= 0, "Số tiền phải lớn hơn 0.");
            AppError.If(r.Method is PayMethod.Account, "Chọn hình thức nhận tiền.");
            AppError.If(r.Date > Clock.Today, "Ngày thu không được sau hôm nay.");
            await ops.LockPartner(id);
            var debt = await ops.Debt(id);
            AppError.If(r.Amount > debt, $"Đối tác chỉ còn nợ {debt.Vnd()}.");
            ops.Db.PartnerReceipts.Add(new PartnerReceipt { PartnerId = id, Date = r.Date ?? Clock.Today, Amount = r.Amount.Whole(), Method = r.Method, Note = r.Note.Cut(300), UserId = ops.Me.Id, At = Clock.UtcNow });
            ops.Log("Thu nợ đối tác", $"{(await ops.Db.Partners.FindAsync(id))?.Name}: {r.Amount.Vnd()}");
        })).Allow(Role.Manager, Role.Accountant);
    }
}
