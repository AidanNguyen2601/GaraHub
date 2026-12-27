using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public record DecideReq(List<int>? Yes, List<int>? No, string? By = null);
public record IssueReq(int WarehouseId, List<QtyReq> Lines, bool Back = false);
public record PayReq(PayKind Kind, PayMethod Method, decimal Amount, int? PartnerId = null, string? Ref = null);
public record DeliverReq(DateOnly? NextDate = null, int? NextKm = null);

public static class Jobs
{
    private static readonly Role[] Desk = [Role.Manager, Role.Advisor, Role.Foreman];

    public static void Map(RouteGroupBuilder api)
    {
        var g = api.MapGroup("/jobs");
        g.MapGet("/", async (GaraDb db, string? tab, string? q, DateOnly? from, DateOnly? to, int? page, int? size) =>
        {
            var query = db.Jobs.AsNoTracking();
            query = tab switch
            {
                "open" => query.Where(j => j.Status != JobStatus.Delivered && j.Status != JobStatus.Cancelled),
                "quote" => query.Where(j => j.Status == JobStatus.Received || j.Status == JobStatus.Quoted || j.Status != JobStatus.Delivered && j.Status != JobStatus.Cancelled && j.Lines.Any(l => l.State == LineState.Proposed)),
                "working" => query.Where(j => j.Status == JobStatus.Working || j.Status == JobStatus.Checking), "ready" => query.Where(j => j.Status == JobStatus.Ready),
                "delivered" => query.Where(j => j.Status == JobStatus.Delivered), "cancelled" => query.Where(j => j.Status == JobStatus.Cancelled), _ => query
            };
            if (from is { } f) query = query.Where(j => j.ReceivedAt >= f.Start());
            if (to is { } t) query = query.Where(j => j.ReceivedAt < t.AddDays(1).Start());
            if (!string.IsNullOrWhiteSpace(q)) { var (like, plate) = (People.Like(q), People.LikePlate(q)); query = query.Where(j => EF.Functions.ILike(j.Code, like) || plate != "%%" && EF.Functions.ILike(j.Vehicle!.Plate, plate) || EF.Functions.ILike(j.Customer!.Name, like) || j.Customer.Phone.Contains(q.Trim())); }
            query = tab is "open" or "quote" or "working" or "ready" ? query.OrderBy(j => j.PromisedAt) : query.OrderByDescending(j => j.Id);
            var at = await query.At(page, size);
            var list = await query.Skip(at.Skip).Take(at.Size).Include(j => j.Vehicle).Include(j => j.Customer).Include(j => j.Advisor).Include(j => j.Payments).Include(j => j.Lines).ThenInclude(l => l.Parts).Include(j => j.Lines).ThenInclude(l => l.Steps).ToListAsync();
            return new Paged<object>(at.Total, at.Page, list.Select(j =>
            {
                var s = Ops.SumOf(j);
                var steps = j.Lines.Where(l => l.State == LineState.Approved).SelectMany(l => l.Steps).ToList();
                return (object)new { j.Id, j.Code, j.Status, j.Vehicle!.Plate, j.Vehicle.Kind, Vehicle = j.Vehicle.Make + " " + j.Vehicle.Model, Customer = j.Customer!.Name, j.Customer.Phone, Advisor = j.Advisor?.FullName, j.ReceivedAt, j.PromisedAt, j.DeliveredAt, Total = s.Customer + s.Insurer, s.Proposed, s.Due, Pending = j.Lines.Count(l => l.State == LineState.Proposed), Steps = steps.Count, Done = steps.Count(x => x.Status == StepStatus.Done) };
            }).ToList());
        }).Allow([.. Desk, Role.Cashier, Role.Accountant]);
        g.MapGet("/{id:int}", async (int id, Ops ops) => await View(ops, await ops.Job(id), true));
        g.MapPost("/", (JobReq r, Ops ops) => ops.Run(async () => { var j = await ops.Receive(r); return new { j.Id, j.Code }; })).Allow(Desk);
        g.MapPut("/{id:int}", (int id, JobPatch r, Ops ops) => ops.Run(() => ops.Edit(id, r))).Allow(Desk);
        g.MapPost("/{id:int}/lines", (int id, LineReq r, Ops ops) => ops.Run(async () => { var j = await ops.Job(id); var l = await ops.AddLine(j, r); await ops.Db.SaveChangesAsync(); return new { l.Id }; })).Allow(Desk);
        g.MapPut("/{id:int}/lines/{line:int}", (int id, int line, LineReq r, Ops ops) => ops.Run(() => ops.EditLine(id, line, r))).Allow(Desk);
        g.MapDelete("/{id:int}/lines/{line:int}", (int id, int line, Ops ops) => ops.Run(() => ops.RemoveLine(id, line))).Allow(Desk);
        g.MapPost("/{id:int}/quote", (int id, Ops ops) => ops.Run(() => ops.Quote(id))).Allow(Desk);
        g.MapPost("/{id:int}/decide", (int id, DecideReq r, Ops ops) => ops.Run(async () => { await ops.Decide(id, r.Yes ?? [], r.No ?? [], string.IsNullOrWhiteSpace(r.By) ? ops.Me.Name : r.By); })).Allow(Desk);
        g.MapPost("/{id:int}/cancel", (int id, ReasonReq r, Ops ops) => ops.Run(() => ops.Cancel(id, r.Reason))).Allow(Role.Manager, Role.Advisor);
        g.MapPost("/{id:int}/issue", (int id, IssueReq r, Ops ops) => ops.Run(() => ops.Issue(id, r.WarehouseId, r.Lines, r.Back))).Allow(Role.Manager, Role.Storekeeper);
        g.MapPost("/{id:int}/check", (int id, CheckReq r, Ops ops) => ops.Run(() => ops.CheckJob(id, r.Pass, r.Steps, r.Note))).Allow(Role.Manager, Role.Foreman);
        g.MapPost("/{id:int}/pay", (int id, PayReq r, Ops ops) => ops.Run(async () => { var p = await ops.Pay(id, r.Kind, r.Method, r.Amount, r.PartnerId, r.Ref); return new { p.Code }; })).Allow(Role.Manager, Role.Cashier, Role.Accountant);
        g.MapPost("/{id:int}/deliver", (int id, DeliverReq r, Ops ops) => ops.Run(() => ops.Deliver(id, r.NextDate, r.NextKm))).Allow(Role.Manager, Role.Advisor, Role.Cashier);
        g.MapGet("/{id:int}/files", async (int id, GaraDb db) => { AppError.If(!await db.Jobs.AnyAsync(j => j.Id == id), "Lệnh không tồn tại."); return (await Files.OfJob(db, id)).Select(f => new { f.Id, f.Owner, f.Name, f.ContentType, f.At }); });
        // Phụ tùng đã duyệt chờ kho xuất.
        api.MapGet("/to-issue", async (GaraDb db) => await db.JobParts.Where(p => p.Line!.State == LineState.Approved && p.Issued < p.Qty && p.Line.Job!.BranchId == db.At && p.Line.Job.Status != JobStatus.Delivered && p.Line.Job.Status != JobStatus.Cancelled).OrderBy(p => p.Line!.Job!.PromisedAt).Select(p => new { p.Id, p.Line!.JobId, p.Line.Job!.Code, p.Line.Job.Vehicle!.Plate, p.Line.Job.Vehicle.Kind, Line = p.Line.Name, p.ItemId, Item = p.Item!.Name, ItemCode = p.Item.Code, p.Item.Unit, Need = p.Qty - p.Issued, p.Line.Job.PromisedAt, Stock = db.Balances.Where(b => b.ItemId == p.ItemId && b.Warehouse!.BranchId == db.At).Sum(b => b.Qty) }).ToListAsync()).Allow(Role.Manager, Role.Storekeeper, Role.Advisor, Role.Foreman);
    }

    /// <summary>
    /// Lệnh đầy đủ. Chủ xe không thấy giá vốn, tiền công thợ, tên người bấm giờ.
    /// Thợ và thủ kho không thấy giá, tiền, số điện thoại, đường dẫn riêng của khách.
    /// </summary>
    public static async Task<object> View(Ops ops, Job j, bool staff)
    {
        var db = ops.Db;
        var s = Ops.SumOf(j);
        var b = await db.Branches.AsNoTracking().FirstAsync(x => x.Id == j.BranchId);
        var userIds = j.Lines.SelectMany(l => l.Steps).SelectMany(x => x.Workers.Select(w => w.UserId).Concat(x.Logs.Select(l => l.UserId))).Append(j.AdvisorId ?? 0).Distinct().ToList();
        var names = await db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
        var bays = await db.Bays.IgnoreQueryFilters().Where(x => x.BranchId == j.BranchId).ToDictionaryAsync(x => x.Id, x => x.Name);
        var insurer = j.InsurerId is { } i ? await db.Partners.Where(p => p.Id == i).Select(p => p.Name).FirstOrDefaultAsync() : null;
        var next = j.Status == JobStatus.Ready ? await ops.NextService(j) : default;
        var open = !staff || ops.Me.Is(Role.Manager, Role.Foreman, Role.Advisor, Role.Cashier, Role.Accountant);
        var money = staff && ops.Me.Is(Role.Manager, Role.Accountant, Role.Foreman);
        var (eta, risk) = Shop.Forecast(b, j);
        return new
        {
            j.Id, j.Code, j.Status, j.Km, j.Fuel, j.ReceivedAt, j.PromisedAt, j.QuotedAt, j.ReadyAt, j.DeliveredAt, j.Symptoms, j.Belongings, j.Condition, Note = staff ? j.Note : null, CheckNote = staff ? j.CheckNote : null, j.CheckedBy, j.CancelReason, j.InsurerId, Insurer = insurer, j.ClaimNo, j.Deductible, Eta = eta, Risk = risk,
            branch = new { b.Id, b.Name, b.Address, b.Phone, b.LegalName, b.TaxCode }, advisorId = j.AdvisorId, advisor = names.GetValueOrDefault(j.AdvisorId ?? 0),
            vehicle = new { j.Vehicle!.Id, j.Vehicle.Plate, j.Vehicle.Kind, j.Vehicle.Make, j.Vehicle.Model, j.Vehicle.Year, j.Vehicle.Color, j.Vehicle.Vin, j.Vehicle.InspectionDue },
            customer = new { j.Customer!.Id, j.Customer.Name, Phone = open ? j.Customer.Phone : "", Address = open ? j.Customer.Address : "", TaxCode = open ? j.Customer.TaxCode : "", j.Customer.PartnerId, AccessCode = staff && open ? j.Customer.AccessCode : null },
            key = staff && open ? j.Secret.ToString("N") : null,
            sums = open ? new { s.Customer, s.Insurer, s.Warranty, s.Labor, s.Parts, Proposed = staff ? s.Proposed : j.Lines.Where(l => l.State == LineState.Proposed && l.StateAt != null).Sum(Ops.Whole), s.Paid, s.Due } : null,
            nextDate = next.Date, nextKm = next.Km,
            lines = j.Lines.Where(l => staff || l.State != LineState.Proposed || l.StateAt != null).OrderBy(l => l.Id).Select(l => new
            {
                l.Id, l.OperationId, l.Name, l.Trade, Price = open ? l.Price : 0, DiscountPercent = open ? l.DiscountPercent : 0, l.Payer, l.State, l.StateAt, l.StateBy, l.Extra, l.WarrantyMonths, l.WarrantyKm, l.WarrantyOfId, Labor = open ? Ops.Amount(l) : 0, Total = open ? Ops.Whole(l) : 0, Minutes = staff ? l.Minutes : 0, PieceRate = money ? l.PieceRate : 0,
                parts = l.Parts.OrderBy(p => p.Id).Select(p => new { p.Id, p.ItemId, p.Item!.Name, p.Item.Code, p.Item.Unit, p.Qty, Price = open ? p.Price : 0, DiscountPercent = open ? p.DiscountPercent : 0, p.Issued, Amount = open ? Ops.Amount(p) : 0, Cost = money ? p.Cost : (decimal?)null }),
                steps = l.Steps.OrderBy(x => x.Seq).ThenBy(x => x.Id).Select(x => staff ? Shop.StepView(x, names, bays, b, money) : new { x.Id, x.Seq, x.Name, x.Status, x.Reason, x.StartedAt, x.DoneAt, x.Minutes })
            }),
            payments = j.Payments.Where(p => open && staff || !staff && p.VoidedAt == null && !p.ForInsurer).OrderBy(p => p.Id).Select(p => new { p.Id, p.Code, p.Kind, p.Method, p.Amount, p.ForInsurer, Ref = staff ? p.Ref : null, p.At, p.VoidedAt, p.VoidReason }),
            invoices = await db.Invoices.IgnoreQueryFilters().Where(x => x.JobId == j.Id && open && (staff || x.Payer == Payer.Customer)).Select(x => new { x.Id, x.Code, x.Payer, x.Total }).ToListAsync(),
            feedback = await db.Feedbacks.IgnoreQueryFilters().Where(x => x.JobId == j.Id).Select(x => new { x.Score, x.Comment, x.Reply }).FirstOrDefaultAsync()
        };
    }
}
