using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public record CallReq(string Result, DateOnly? Again = null);
public record AppointmentReq(DateTimeOffset At, string Name, string Phone, string Plate, VehicleKind Kind, string? Vehicle = null, string? Want = null);
public record ReasonReq(string? Reason);

public static class People
{
    public static readonly Role[] Desk = [Role.Manager, Role.Advisor, Role.Foreman, Role.Cashier];
    public static string Like(string q) => "%" + q.Trim().Replace("%", "").Replace("_", "") + "%";
    /// <summary>Biển số người dùng gõ có gạch, chấm vẫn tìm được.</summary>
    public static string LikePlate(string q) => "%" + new string(q.Where(char.IsAsciiLetterOrDigit).ToArray()) + "%";

    /// <summary>Khung giờ khách đặt được trong một ngày và số chỗ còn lại.</summary>
    public static async Task<List<(DateTimeOffset At, int Left)>> Slots(GaraDb db, Branch b, DateOnly day)
    {
        var from = day.Start();
        var taken = await db.Appointments.IgnoreQueryFilters().Where(a => a.BranchId == b.Id && a.Status == AppointmentStatus.Booked && a.At >= from && a.At < from.AddDays(1)).Select(a => a.At).ToListAsync();
        var list = new List<(DateTimeOffset, int)>();
        for (var t = day.At(b.Open); t <= day.At(b.Close).AddMinutes(-60); t = t.AddMinutes(30))
        {
            if (t < Clock.UtcNow.AddMinutes(30) || t >= day.At(b.BreakFrom) && t < day.At(b.BreakTo)) continue;
            list.Add((t, b.SlotCars - taken.Count(x => x >= t && x < t.AddMinutes(30))));
        }
        return list;
    }
    /// <summary>Đặt lịch tại chi nhánh đang chọn. Khách tự đặt thì phải còn chỗ trong khung giờ.</summary>
    public static async Task<Appointment> Book(Ops ops, AppointmentReq r, bool online)
    {
        var b = await ops.Branch();
        AppError.If(r.Kind == VehicleKind.Car ? !b.Cars : !b.Motos, $"{b.Name} không nhận {(r.Kind == VehicleKind.Car ? "ô tô" : "xe máy")}.");
        AppError.If(r.At < Clock.UtcNow || r.At > Clock.UtcNow.AddDays(60), "Chọn giờ hẹn trong 60 ngày tới.");
        if (online) AppError.If((await Slots(ops.Db, b, DateOnly.FromDateTime(r.At.Local()))).All(s => s.At != r.At || s.Left <= 0), "Khung giờ này đã kín, chọn giờ khác.");
        var phone = r.Phone.Phone();
        var plate = r.Plate.Plate();
        AppError.If(await ops.Db.Appointments.AnyAsync(a => a.Plate == plate && a.Status == AppointmentStatus.Booked && a.At > Clock.UtcNow), "Xe đã có lịch hẹn. Hủy lịch cũ trước khi đặt lại.");
        var x = new Appointment { Code = Ops.Code(), At = r.At, Name = r.Name.Need("họ tên", 100), Phone = phone, Plate = plate, Kind = r.Kind, Vehicle = r.Vehicle.Cut(100), Want = r.Want.Cut(1000), Online = online, CustomerId = ops.Me.CustomerId };
        ops.Db.Appointments.Add(x);
        ops.Log("Đặt lịch", $"{x.At.Local():HH:mm dd/MM}: {plate}, {x.Name}");
        return x;
    }

    public static void Map(RouteGroupBuilder api)
    {
        var g = api.MapGroup("").Need("customers.view");
        g.MapGet("/customers", async (GaraDb db, string? q, int? page, int? size) =>
        {
            var query = db.Customers.AsQueryable();
            if (!string.IsNullOrWhiteSpace(q)) { var (like, plate) = (Like(q), LikePlate(q)); query = query.Where(c => EF.Functions.ILike(c.Name, like) || c.Phone.Contains(q.Trim()) || plate != "%%" && db.Vehicles.Any(v => v.CustomerId == c.Id && EF.Functions.ILike(v.Plate, plate))); }
            return await query.OrderBy(c => c.Name).ThenBy(c => c.Id).Select(c => new { c.Id, c.Name, c.Phone, c.Email, c.Address, c.TaxCode, c.PartnerId, Partner = c.Partner!.Name, c.AccessCode, c.Note, Vehicles = db.Vehicles.Where(v => v.CustomerId == c.Id).Select(v => new { v.Id, v.Plate, v.Kind, v.Make, v.Model }).ToList(), Spent = db.Invoices.IgnoreQueryFilters().Where(i => i.Job!.CustomerId == c.Id && i.Payer == Payer.Customer).Sum(i => i.Total), Last = db.Jobs.IgnoreQueryFilters().Where(j => j.CustomerId == c.Id).Max(j => (DateTimeOffset?)j.ReceivedAt) }).Paged(page ?? 1, size);
        });
        g.MapPut("/customers/{id:int}", (int id, CustomerReq r, Ops ops) => ops.Run(async () => { await ops.SaveCustomer(r, id); ops.Log("Sửa khách hàng", r.Name); })).Need("customers.edit");
        g.MapPost("/customers/{id:int}/code", (int id, Ops ops) => ops.Run(async () => { var c = await ops.Db.Customers.FindAsync(id) ?? throw AppError.NotFound("Khách hàng"); (c.AccessCode, c.Stamp) = (Ops.Code(), Guid.NewGuid()); ops.Log("Cấp lại mã khách", c.Name); return new { c.AccessCode }; })).Need("customers.edit");

        g.MapGet("/vehicles", async (GaraDb db, string? q, VehicleKind? kind, int? page, int? size) =>
        {
            var query = db.Vehicles.Where(v => kind == null || v.Kind == kind);
            if (!string.IsNullOrWhiteSpace(q)) { var (like, plate) = (Like(q), LikePlate(q)); query = query.Where(v => plate != "%%" && EF.Functions.ILike(v.Plate, plate) || EF.Functions.ILike(v.Customer!.Name, like) || v.Customer.Phone.Contains(q.Trim()) || EF.Functions.ILike(v.Make + " " + v.Model, like)); }
            return await query.OrderBy(v => v.Plate).Select(v => new { v.Id, v.Plate, v.Kind, v.Make, v.Model, v.Year, v.Color, v.Vin, v.EngineNo, v.Km, v.CustomerId, Customer = v.Customer!.Name, v.Customer.Phone, v.NextDate, v.NextKm, v.InspectionDue, v.Note, Visits = db.Jobs.IgnoreQueryFilters().Count(j => j.VehicleId == v.Id && j.Status == JobStatus.Delivered) }).Paged(page ?? 1, size);
        });
        // Tra biển số khi tiếp nhận: xe, chủ xe, lệnh đang mở.
        g.MapGet("/vehicles/by-plate/{plate}", async (string plate, GaraDb db) =>
        {
            var p = plate.Plate();
            var v = await db.Vehicles.Include(x => x.Customer).AsNoTracking().FirstOrDefaultAsync(x => x.Plate == p);
            return new { vehicle = v is null ? null : new { v.Id, v.Plate, v.Kind, v.Make, v.Model, v.Year, v.Color, v.Vin, v.EngineNo, v.Km, v.InspectionDue, v.Note }, customer = v?.Customer is { } c ? new { c.Id, c.Name, c.Phone, c.Email, c.Address, c.TaxCode, c.PartnerId, c.Note } : null, open = v is null ? null : await db.Jobs.IgnoreQueryFilters().Where(j => j.VehicleId == v.Id && j.Status != JobStatus.Delivered && j.Status != JobStatus.Cancelled).Select(j => new { j.Id, j.Code, Branch = j.Branch!.Name, Here = j.BranchId == db.At }).FirstOrDefaultAsync(), appointment = await db.Appointments.Where(a => a.Plate == p && a.Status == AppointmentStatus.Booked).OrderBy(a => a.At).Select(a => new { a.Id, a.At, a.Name, a.Phone, a.Vehicle, a.Want, a.Kind }).FirstOrDefaultAsync() };
        });
        g.MapGet("/vehicles/{id:int}", async (int id, GaraDb db) => await History(db, id));
        g.MapPut("/vehicles/{id:int}", (int id, VehicleReq r, Ops ops) => ops.Run(async () => { await ops.SaveVehicle(r, null, id); ops.Log("Sửa thông tin xe", r.Plate); })).Need("customers.edit");

        // Xe đến hạn bảo dưỡng, đăng kiểm trong khoảng tới, bỏ qua xe đã hẹn gọi lại sau.
        g.MapGet("/reminders", async (GaraDb db, int? days) =>
        {
            var (today, until) = (Clock.Today, Clock.Today.AddDays(days ?? 14));
            return await db.Vehicles.Where(v => (v.NextDate != null && v.NextDate <= until || v.InspectionDue != null && v.InspectionDue <= until && v.InspectionDue >= today.AddDays(-30)) && db.Jobs.IgnoreQueryFilters().Where(j => j.VehicleId == v.Id).OrderByDescending(j => j.Id).Select(j => j.BranchId).FirstOrDefault() == db.At && !db.Jobs.IgnoreQueryFilters().Any(j => j.VehicleId == v.Id && j.Status != JobStatus.Delivered && j.Status != JobStatus.Cancelled) && !db.Calls.Any(c => c.VehicleId == v.Id && c.Again > today) && !db.Appointments.Any(a => a.Plate == v.Plate && a.Status == AppointmentStatus.Booked))
                .OrderBy(v => v.NextDate ?? v.InspectionDue).Take(300).Select(v => new { v.Id, v.Plate, v.Kind, v.Make, v.Model, Customer = v.Customer!.Name, v.Customer.Phone, v.Km, v.NextDate, v.NextKm, v.InspectionDue, Last = db.Calls.Where(c => c.VehicleId == v.Id).OrderByDescending(c => c.Id).Select(c => new { c.At, c.Result, User = c.User!.FullName }).FirstOrDefault() }).ToListAsync();
        });
        g.MapPost("/vehicles/{id:int}/calls", (int id, CallReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(!await ops.Db.Vehicles.AnyAsync(v => v.Id == id), "Xe không tồn tại.");
            ops.Db.Calls.Add(new CareCall { VehicleId = id, At = Clock.UtcNow, UserId = ops.Me.Id, Result = r.Result.Need("kết quả gọi"), Again = r.Again });
            ops.Log("Ghi cuộc gọi nhắc", $"{await ops.Db.Vehicles.Where(v => v.Id == id).Select(v => v.Plate).FirstAsync()}: {r.Result}");
        })).Need("customers.edit");

        g.MapGet("/appointments", async (GaraDb db, DateOnly from, DateOnly to) => await db.Appointments.Where(a => a.At >= from.Start() && a.At < to.AddDays(1).Start()).OrderBy(a => a.At).ToListAsync());
        g.MapPost("/appointments", (AppointmentReq r, Ops ops) => ops.Run(async () => { var a = await Book(ops, r, false); await ops.Db.SaveChangesAsync(); return new { a.Id, a.Code }; })).Need("appointments.edit");
        g.MapPost("/appointments/{id:int}/{status}", (int id, AppointmentStatus status, Ops ops) => ops.Run(async () =>
        {
            var a = await ops.Db.Appointments.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Lịch hẹn");
            AppError.If(a.Status != AppointmentStatus.Booked || status is AppointmentStatus.Booked or AppointmentStatus.Arrived, "Lịch hẹn đã kết thúc.");
            a.Status = status;
            ops.Log(status == AppointmentStatus.NoShow ? "Lịch hẹn: khách không đến" : "Hủy lịch hẹn", $"{a.Code}: {a.Name}, {a.Plate}");
        })).Need("appointments.edit");

        g.MapGet("/feedbacks", async (GaraDb db, int? page, int? size) => await db.Feedbacks.OrderByDescending(f => f.Id).Select(f => new { f.Id, f.JobId, f.Job!.Code, f.Job.Vehicle!.Plate, Customer = f.Job.Customer!.Name, f.Score, f.Comment, f.Reply, f.At }).Paged(page ?? 1, size));
        g.MapPost("/feedbacks/{id:int}/reply", (int id, ReasonReq r, Ops ops) => ops.Run(async () => { var f = await ops.Db.Feedbacks.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Đánh giá"); f.Reply = r.Reason.Need("nội dung trả lời", 1000); ops.Log("Trả lời đánh giá", $"{await ops.Db.Jobs.Where(j => j.Id == f.JobId).Select(j => j.Code).FirstAsync()}: {f.Score} sao. {f.Reply}"); })).Need("feedbacks.reply");
    }

    /// <summary>Hồ sơ xe: mọi lần sửa ở mọi chi nhánh và các hạng mục còn bảo hành.</summary>
    public static async Task<object> History(GaraDb db, int id, int? owner = null)
    {
        var v = await db.Vehicles.AsNoTracking().Include(x => x.Customer).FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Xe");
        var jobs = await db.Jobs.IgnoreQueryFilters().AsNoTracking().Include(j => j.Branch).Include(j => j.Lines).ThenInclude(l => l.Parts).ThenInclude(p => p.Item).Include(j => j.Payments).Where(j => j.VehicleId == id && (owner == null || j.CustomerId == owner) && j.Status != JobStatus.Cancelled).OrderByDescending(j => j.ReceivedAt).ToListAsync();
        var lines = jobs.Where(j => j.Status == JobStatus.Delivered).SelectMany(j => j.Lines.Where(l => l.State == LineState.Approved && l.WarrantyMonths > 0).Select(l => new { l.Id, l.Name, Job = j.Code, Until = DateOnly.FromDateTime(j.DeliveredAt!.Value.Local()).AddMonths(l.WarrantyMonths), UntilKm = l.WarrantyKm > 0 ? j.Km + l.WarrantyKm : (int?)null }))
            .Where(x => x.Until >= Clock.Today && (x.UntilKm is null || x.UntilKm >= v.Km)).ToList();
        return new
        {
            v.Id, v.Plate, v.Kind, v.Make, v.Model, v.Year, v.Color, v.Vin, v.EngineNo, v.Km, v.NextDate, v.NextKm, v.InspectionDue, Note = owner is null ? v.Note : null, v.CustomerId, Customer = v.Customer!.Name, v.Customer.Phone, warranties = lines,
            jobs = jobs.Select(j => new { j.Id, j.Code, Branch = j.Branch!.Name, Here = j.BranchId == db.At, j.Status, j.Km, j.ReceivedAt, j.DeliveredAt, j.Symptoms, Total = Ops.SumOf(j) is var s ? s.Customer + s.Insurer : 0, Lines = j.Lines.Where(l => l.State == LineState.Approved).Select(l => new { l.Id, l.Name, Parts = l.Parts.Select(p => new { p.Item!.Name, p.Qty, p.Item.Unit }) }) })
        };
    }
}
