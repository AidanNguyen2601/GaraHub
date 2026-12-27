using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public record OwnerLogin(string Phone, string Code);
public record FeedbackReq(int Score, string? Comment);
public record OwnerBooking(int BranchId, int VehicleId, DateTimeOffset At, string? Want);

/// <summary>Trang công khai: chi nhánh, bảng giá, đặt lịch, theo dõi xe bằng đường dẫn riêng.</summary>
public static class PublicApi
{
    private static async Task<Branch> Pick(GaraDb db, string code)
    {
        var b = await db.Branches.FirstOrDefaultAsync(x => x.Code == code.ToUpper() && x.IsActive) ?? throw AppError.NotFound("Chi nhánh");
        db.At = b.Id;
        return b;
    }
    /// <summary>Lệnh theo mã và khóa trong đường dẫn gửi cho khách.</summary>
    private static async Task<Job> Open(Ops ops, string code, string? key)
    {
        var j = await ops.Db.Jobs.IgnoreQueryFilters().AsNoTracking().Where(x => x.Code == code.ToUpper()).Select(x => new { x.Id, x.BranchId, x.Secret }).FirstOrDefaultAsync();
        if (j is null || j.Secret.ToString("N") != key) throw AppError.NotFound("Lệnh sửa chữa");
        ops.Db.At = j.BranchId;
        return await ops.Job(j.Id);
    }
    public static async Task Decide(Ops ops, Job j, DecideReq r, string name)
    {
        AppError.If(j.Lines.Any(l => (r.Yes ?? []).Contains(l.Id) && l.Payer != Payer.Customer), "Hạng mục này do gara xác nhận với bảo hiểm.");
        AppError.If(j.Lines.Any(l => (r.Yes ?? []).Concat(r.No ?? []).Contains(l.Id) && l.StateAt is null), "Gara chưa gửi báo giá.");
        await ops.Decide(j.Id, r.Yes ?? [], r.No ?? [], name);
    }
    public static async Task Rate(Ops ops, Job j, FeedbackReq r)
    {
        AppError.If(j.Status != JobStatus.Delivered, "Đánh giá sau khi nhận xe.");
        AppError.If(r.Score is < 1 or > 5, "Chọn từ 1 đến 5 sao.");
        AppError.If(await ops.Db.Feedbacks.AnyAsync(f => f.JobId == j.Id), "Bạn đã gửi đánh giá.");
        ops.Db.Feedbacks.Add(new Feedback { JobId = j.Id, Score = r.Score, Comment = r.Comment.Cut(1000), At = Clock.UtcNow });
    }
    /// <summary>Mã VietQR cho phần khách còn phải trả.</summary>
    public static async Task<object?> Qr(Ops ops, Job j)
    {
        var due = Ops.SumOf(j).Due;
        var b = await ops.Branch();
        return j.Status != JobStatus.Ready || due <= 0 || b.BankBin == "" || b.BankAccount == "" ? null : new { amount = due, b.BankAccount, b.BankHolder, content = VietQr.Ascii(j.Code), qr = VietQr.Payload(b.BankBin, b.BankAccount, due, j.Code) };
    }

    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/branches", async (GaraDb db) => await db.Branches.Where(b => b.IsActive).OrderBy(b => b.Id).Select(b => new { b.Id, b.Code, b.Name, b.City, b.Address, b.Phone, b.Cars, b.Motos, b.Open, b.Close, b.Intro }).ToListAsync());
        g.MapGet("/services", async (GaraDb db) => await db.Operations.Where(o => o.IsActive && o.IsPublic).OrderBy(o => o.Trade).ThenBy(o => o.Name).Select(o => new { o.Id, o.Name, o.Kind, o.Trade, o.Description, o.WarrantyMonths, Minutes = o.Steps.Sum(s => s.Minutes), Price = o.Price + o.Parts.Sum(p => p.Qty * p.Item!.Price), Steps = o.Steps.OrderBy(s => s.Seq).Select(s => new { s.Name, s.Minutes }).ToList() }).ToListAsync());
        g.MapGet("/branches/{code}/slots", async (string code, DateOnly date, GaraDb db) => { var b = await Pick(db, code); return (await People.Slots(db, b, date)).Select(s => new { at = s.At, left = s.Left }); });
        g.MapPost("/branches/{code}/appointments", async (string code, AppointmentReq r, GaraDb db, Ops ops) => { await Pick(db, code); return await ops.Run(async () => { var a = await People.Book(ops, r, true); return new { a.Code, a.At }; }); });
        g.MapGet("/jobs/{code}", async (string code, string? key, Ops ops, PayHubGate gate) => { var j = await Open(ops, code, key); return new { payhub = gate.On, job = await Jobs.View(ops, j, false), qr = await Qr(ops, j), files = (await Files.OfJob(ops.Db, j.Id)).Where(f => f.ContentType.StartsWith("image/")).Select(f => new { f.Id, f.Owner, f.At }) }; });
        g.MapPost("/jobs/{code}/payhub", async (string code, string? key, Ops ops, PayHubGate gate) => { var j = await Open(ops, code, key); return await PayHubLink.Start(gate, j, $"/theo-doi/{j.Code}?key={key}"); });
        g.MapPost("/jobs/{code}/decide", async (string code, string? key, DecideReq r, Ops ops) => { var j = await Open(ops, code, key); await ops.Run(() => Decide(ops, j, r, j.Customer!.Name)); });
        g.MapPost("/jobs/{code}/feedback", async (string code, string? key, FeedbackReq r, Ops ops) => { var j = await Open(ops, code, key); await ops.Run(() => Rate(ops, j, r)); });
        g.MapGet("/jobs/{code}/files/{id:guid}", async (string code, Guid id, string? key, Ops ops, IConfiguration cfg) => { var j = await Open(ops, code, key); return Files.Send(cfg, (await Files.OfJob(ops.Db, j.Id)).FirstOrDefault(f => f.Id == id) ?? throw AppError.NotFound("Ảnh")); });
        g.MapPost("/owner-login", async (OwnerLogin r, GaraDb db, IConfiguration cfg) =>
        {
            var phone = r.Phone.Phone();
            Attempts.Check("owner:" + phone);
            var code = (r.Code ?? "").Trim().ToUpperInvariant();
            var c = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Phone == phone);
            if (c is null || c.AccessCode != code) { Attempts.Fail("owner:" + phone); throw new AppError("Số điện thoại hoặc mã khách không đúng. Mã khách in trên phiếu tiếp nhận xe."); }
            Attempts.Clear("owner:" + phone);
            return new { token = Users.Token(cfg, TimeSpan.FromDays(90), new("cid", c.Id.ToString()), new("role", "Owner"), new("stamp", c.Stamp.ToString("N"))), c.Name };
        });
    }
}

/// <summary>Phần của chủ xe trong app.</summary>
public static class OwnerApi
{
    private static async Task<Job> Mine(Ops ops, int id)
    {
        var at = await ops.Db.Jobs.IgnoreQueryFilters().Where(j => j.Id == id && j.CustomerId == ops.Me.CustomerId).Select(j => (int?)j.BranchId).FirstOrDefaultAsync() ?? throw AppError.NotFound("Lệnh sửa chữa");
        ops.Db.At = at;
        return await ops.Job(id);
    }
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/me", async (GaraDb db, Me me) =>
        {
            var c = await db.Customers.AsNoTracking().FirstAsync(x => x.Id == me.CustomerId);
            var open = await db.Jobs.IgnoreQueryFilters().AsNoTracking().Include(j => j.Vehicle).Include(j => j.Branch).Include(j => j.Lines).ThenInclude(l => l.Parts).Include(j => j.Lines).ThenInclude(l => l.Steps).Include(j => j.Payments).Where(j => j.CustomerId == c.Id && j.Status != JobStatus.Delivered && j.Status != JobStatus.Cancelled).OrderBy(j => j.PromisedAt).ToListAsync();
            return new
            {
                c.Name, c.Phone,
                vehicles = await db.Vehicles.Where(v => v.CustomerId == c.Id).OrderBy(v => v.Plate).Select(v => new { v.Id, v.Plate, v.Kind, v.Make, v.Model, v.Year, v.Km, v.NextDate, v.NextKm, v.InspectionDue }).ToListAsync(),
                jobs = open.Select(j => { var steps = j.Lines.Where(l => l.State == LineState.Approved).SelectMany(l => l.Steps).ToList(); var s = Ops.SumOf(j); return new { j.Id, j.Code, j.Status, j.Vehicle!.Plate, j.Vehicle.Kind, Vehicle = j.Vehicle.Make + " " + j.Vehicle.Model, Branch = j.Branch!.Name, j.PromisedAt, Pending = j.Lines.Count(l => l.State == LineState.Proposed && l.StateAt != null && l.Payer == Payer.Customer), Steps = steps.Count, Done = steps.Count(x => x.Status == StepStatus.Done), Now = steps.Where(x => x.Status == StepStatus.Working).Select(x => x.Name).FirstOrDefault(), s.Due }; }),
                appointments = await db.Appointments.IgnoreQueryFilters().Where(a => a.CustomerId == c.Id && a.Status == AppointmentStatus.Booked && a.At > Clock.UtcNow).OrderBy(a => a.At).Select(a => new { a.Id, a.Code, a.At, a.Plate, a.Kind, a.Want, Branch = a.Branch!.Name }).ToListAsync()
            };
        });
        g.MapGet("/jobs/{id:int}", async (int id, Ops ops, PayHubGate gate) => { var j = await Mine(ops, id); return new { payhub = gate.On, job = await Jobs.View(ops, j, false), qr = await PublicApi.Qr(ops, j), files = (await Files.OfJob(ops.Db, id)).Where(f => f.ContentType.StartsWith("image/")).Select(f => new { f.Id, f.Name, f.Owner, f.At }) }; });
        g.MapGet("/jobs/{id:int}/files/{file:guid}", async (int id, Guid file, Ops ops, IConfiguration cfg) => { await Mine(ops, id); return Files.Send(cfg, (await Files.OfJob(ops.Db, id)).FirstOrDefault(f => f.Id == file) ?? throw AppError.NotFound("Ảnh")); });
        g.MapPost("/jobs/{id:int}/payhub", async (int id, Ops ops, PayHubGate gate) => await PayHubLink.Start(gate, await Mine(ops, id), $"/xe-cua-toi/{id}"));
        g.MapPost("/jobs/{id:int}/decide", async (int id, DecideReq r, Ops ops) => { var j = await Mine(ops, id); await ops.Run(() => PublicApi.Decide(ops, j, r, j.Customer!.Name)); });
        g.MapPost("/jobs/{id:int}/feedback", async (int id, FeedbackReq r, Ops ops) => { var j = await Mine(ops, id); await ops.Run(() => PublicApi.Rate(ops, j, r)); });
        g.MapGet("/vehicles/{id:int}", async (int id, GaraDb db, Me me) => { AppError.If(!await db.Vehicles.AnyAsync(v => v.Id == id && v.CustomerId == me.CustomerId), "Xe không tồn tại."); return await People.History(db, id, me.CustomerId); });
        g.MapPost("/appointments", async (OwnerBooking r, Ops ops) =>
        {
            var v = await ops.Db.Vehicles.AsNoTracking().Include(x => x.Customer).FirstOrDefaultAsync(x => x.Id == r.VehicleId && x.CustomerId == ops.Me.CustomerId) ?? throw AppError.NotFound("Xe");
            AppError.If(!await ops.Db.Branches.AnyAsync(b => b.Id == r.BranchId && b.IsActive), "Chi nhánh không tồn tại.");
            ops.Db.At = r.BranchId;
            return await ops.Run(async () => { var a = await People.Book(ops, new(r.At, v.Customer!.Name, v.Customer.Phone, v.Plate, v.Kind, $"{v.Make} {v.Model}", r.Want), true); return new { a.Code, a.At }; });
        });
        g.MapPost("/appointments/{id:int}/cancel", async (int id, Ops ops) =>
        {
            var at = await ops.Db.Appointments.IgnoreQueryFilters().Where(a => a.Id == id && a.CustomerId == ops.Me.CustomerId).Select(a => (int?)a.BranchId).FirstOrDefaultAsync() ?? throw AppError.NotFound("Lịch hẹn");
            ops.Db.At = at;
            await ops.Run(async () => { var a = await ops.Db.Appointments.FirstAsync(x => x.Id == id); AppError.If(a.Status != AppointmentStatus.Booked, "Lịch hẹn đã kết thúc."); a.Status = AppointmentStatus.Cancelled; });
        });
    }
}
