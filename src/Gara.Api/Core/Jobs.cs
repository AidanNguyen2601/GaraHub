using Microsoft.EntityFrameworkCore;
using Gara.Api.Data;

namespace Gara.Api.Core;

public record CustomerReq(string Name, string Phone, string? Email = null, string? Address = null, string? TaxCode = null, int? PartnerId = null, string? Note = null);
public record VehicleReq(string Plate, VehicleKind Kind, string Make, string Model, int? Year = null, string? Color = null, string? Vin = null, string? EngineNo = null, int Km = 0, DateOnly? InspectionDue = null, string? Note = null, int? CustomerId = null);
public record PartReq(int ItemId, decimal Qty, decimal? Price = null, decimal DiscountPercent = 0);
public record LineReq(int? OperationId = null, string? Name = null, Trade? Trade = null, decimal? Price = null, decimal DiscountPercent = 0, Payer Payer = Payer.Customer, int Minutes = 0, decimal PieceRate = 0, int? WarrantyMonths = null, int? WarrantyKm = null, int? WarrantyOfId = null, List<PartReq>? Parts = null);
public record JobReq(CustomerReq Customer, VehicleReq Vehicle, DateTimeOffset PromisedAt, string? Symptoms = null, int Fuel = 0, string? Belongings = null, string? Condition = null, string? Note = null, int? InsurerId = null, string? ClaimNo = null, decimal Deductible = 0, int? AppointmentId = null, List<LineReq>? Lines = null);
public record JobPatch(DateTimeOffset PromisedAt, string? Symptoms, int Km, int Fuel, string? Belongings, string? Condition, string? Note, int? InsurerId, string? ClaimNo, decimal Deductible, int? AdvisorId);

/// <summary>Các con số của một lệnh. Phần chưa duyệt không cộng vào tiền phải trả.</summary>
public record Sums(decimal Customer, decimal Insurer, decimal Warranty, decimal Labor, decimal Parts, decimal Proposed, decimal Paid) { public decimal Due => Customer - Paid; }

public partial class Ops
{
    public static decimal Amount(JobLine l) => (l.Price * (1 - l.DiscountPercent / 100)).Whole();
    public static decimal Amount(JobPart p) => (p.Qty * p.Price * (1 - p.DiscountPercent / 100)).Whole();
    public static decimal Whole(JobLine l) => Amount(l) + l.Parts.Sum(Amount);
    public static Sums SumOf(Job j)
    {
        decimal Of(Payer p) => j.Lines.Where(l => l.State == LineState.Approved && l.Payer == p).Sum(Whole);
        var (customer, insurer) = (Of(Payer.Customer), Of(Payer.Insurer));
        var own = Math.Min(j.Deductible, insurer); // miễn thường: khách tự trả
        var billed = j.Lines.Where(l => l.State == LineState.Approved && l.Payer != Payer.Warranty).ToList();
        return new(customer + own, insurer - own, Of(Payer.Warranty), billed.Sum(Amount), billed.Sum(l => l.Parts.Sum(Amount)), j.Lines.Where(l => l.State == LineState.Proposed).Sum(Whole), j.Payments.Where(p => p.VoidedAt == null && !p.ForInsurer).Sum(p => p.Amount));
    }

    public async Task<Job> Job(int id) => await db.Jobs.Include(j => j.Vehicle).Include(j => j.Customer).Include(j => j.Payments).Include(j => j.Lines).ThenInclude(l => l.Parts).ThenInclude(p => p.Item)
        .Include(j => j.Lines).ThenInclude(l => l.Steps).ThenInclude(s => s.Workers).Include(j => j.Lines).ThenInclude(l => l.Steps).ThenInclude(s => s.Logs).FirstOrDefaultAsync(j => j.Id == id) ?? throw AppError.NotFound("Lệnh sửa chữa");
    private static bool Editable(Job j) => j.Status is not (JobStatus.Delivered or JobStatus.Cancelled);

    // ---------- Khách, xe ----------
    public async Task<Customer> SaveCustomer(CustomerReq r, int? id = null)
    {
        var (name, phone) = (r.Name.Need("tên khách", 100), r.Phone.Phone());
        var c = id is { } i ? await db.Customers.FindAsync(i) ?? throw AppError.NotFound("Khách hàng") : await db.Customers.FirstOrDefaultAsync(x => x.Phone == phone);
        if (id is not null) AppError.If(await db.Customers.AnyAsync(x => x.Phone == phone && x.Id != id), "Số điện thoại đã thuộc khách khác.");
        c ??= db.Customers.Add(new Customer { AccessCode = Code() }).Entity;
        (c.Name, c.Phone) = (name, phone);
        // Để trống khi tiếp nhận nhanh thì giữ thông tin cũ.
        if (r.Email is not null) c.Email = r.Email.Mail();
        if (r.Address is not null) c.Address = r.Address.Cut(300);
        if (r.TaxCode is not null) c.TaxCode = r.TaxCode.Cut(20);
        if (r.Note is not null) c.Note = r.Note.Cut(1000);
        if (r.PartnerId is not null || id is not null) c.PartnerId = r.PartnerId;
        return c;
    }
    public async Task<Vehicle> SaveVehicle(VehicleReq r, Customer? owner, int? id = null)
    {
        var plate = r.Plate.Plate();
        var v = id is { } i ? await db.Vehicles.FindAsync(i) ?? throw AppError.NotFound("Xe") : await db.Vehicles.FirstOrDefaultAsync(x => x.Plate == plate);
        AppError.If(r.Year is { } y && (y < 1950 || y > Clock.Today.Year + 1), "Năm sản xuất không hợp lệ.");
        AppError.If(r.Km < 0, "Số km không được âm.");
        AppError.If(v is not null && v.Id != 0 && id is null && r.Km > 0 && r.Km < v.Km, $"Số km nhỏ hơn lần trước ({v?.Km:#,0} km).");
        v ??= db.Vehicles.Add(new Vehicle { Plate = plate }).Entity;
        (v.Plate, v.Kind, v.Make, v.Model) = (plate, r.Kind, r.Make.Need("hãng xe", 50), r.Model.Need("dòng xe", 50));
        if (r.Year is not null) v.Year = r.Year;
        if (!string.IsNullOrWhiteSpace(r.Color)) v.Color = r.Color.Cut(30);
        if (!string.IsNullOrWhiteSpace(r.Vin)) v.Vin = r.Vin.Cut(30).ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(r.EngineNo)) v.EngineNo = r.EngineNo.Cut(30).ToUpperInvariant();
        if (r.InspectionDue is not null) v.InspectionDue = r.InspectionDue;
        if (r.Note is not null) v.Note = r.Note.Cut(1000);
        if (r.Km > 0) v.Km = r.Km;
        if (owner is not null) v.Customer = owner; else if (r.CustomerId is { } c) v.CustomerId = c;
        return v;
    }

    // ---------- Tiếp nhận, báo giá ----------
    public async Task<Job> Receive(JobReq r)
    {
        var b = await Branch();
        AppError.If(r.Vehicle.Kind == VehicleKind.Car ? !b.Cars : !b.Motos, $"{b.Name} không nhận {(r.Vehicle.Kind == VehicleKind.Car ? "ô tô" : "xe máy")}.");
        AppError.If(r.PromisedAt <= Clock.UtcNow, "Giờ hẹn giao phải sau bây giờ.");
        AppError.If(r.Fuel is < 0 or > 8, "Mức nhiên liệu từ 0 đến 8 phần tám.");
        AppError.If(r.Deductible < 0, "Mức miễn thường không được âm.");
        var customer = await SaveCustomer(r.Customer);
        var vehicle = await SaveVehicle(r.Vehicle, customer);
        await db.SaveChangesAsync();
        var open = await db.Jobs.IgnoreQueryFilters().Where(j => j.VehicleId == vehicle.Id && j.Status != JobStatus.Delivered && j.Status != JobStatus.Cancelled).Select(j => j.Code + " tại " + j.Branch!.Name).FirstOrDefaultAsync();
        AppError.If(open is not null, $"Xe đang có lệnh {open} chưa giao.");
        if (r.InsurerId is { } ins) AppError.If(!await db.Partners.AnyAsync(p => p.Id == ins && p.Kind == PartnerKind.Insurer && p.IsActive), "Chọn hãng bảo hiểm.");
        var j = new Job { Code = await Number("LS"), Vehicle = vehicle, Customer = customer, AdvisorId = me.Id, Km = vehicle.Km, Fuel = r.Fuel, ReceivedAt = Clock.UtcNow, PromisedAt = r.PromisedAt, Symptoms = r.Symptoms.Cut(2000), Belongings = r.Belongings.Cut(2000), Condition = r.Condition.Cut(2000), Note = r.Note.Cut(2000), InsurerId = r.InsurerId, ClaimNo = r.ClaimNo.Cut(50), Deductible = r.Deductible };
        db.Jobs.Add(j);
        foreach (var l in r.Lines ?? []) await AddLine(j, l);
        await db.SaveChangesAsync();
        if (r.AppointmentId is { } a && await db.Appointments.FirstOrDefaultAsync(x => x.Id == a) is { Status: AppointmentStatus.Booked } ap) (ap.Status, ap.JobId, ap.CustomerId) = (AppointmentStatus.Arrived, j.Id, customer.Id);
        Log("Tiếp nhận xe", $"{j.Code}: {vehicle.Plate}, {customer.Name}");
        return j;
    }
    public async Task Edit(int id, JobPatch r)
    {
        var j = await Job(id);
        AppError.If(!Editable(j), "Lệnh đã kết thúc.");
        AppError.If(r.Fuel is < 0 or > 8 || r.Km < 0 || r.Deductible < 0, "Số nhập không hợp lệ.");
        AppError.If(r.PromisedAt < j.ReceivedAt, "Giờ hẹn giao phải sau giờ nhận xe.");
        AppError.If(r.InsurerId is null && j.Lines.Any(l => l.Payer == Payer.Insurer && l.State != LineState.Declined), "Lệnh còn hạng mục bảo hiểm trả.");
        if (r.InsurerId is { } ins && ins != j.InsurerId) AppError.If(!await db.Partners.AnyAsync(p => p.Id == ins && p.Kind == PartnerKind.Insurer), "Chọn hãng bảo hiểm.");
        if (r.PromisedAt != j.PromisedAt) Log("Đổi giờ hẹn giao", $"{j.Code}: {j.PromisedAt.Local():HH:mm dd/MM} → {r.PromisedAt.Local():HH:mm dd/MM}");
        (j.PromisedAt, j.Symptoms, j.Km, j.Fuel, j.Belongings, j.Condition, j.Note, j.InsurerId, j.ClaimNo, j.Deductible) = (r.PromisedAt, r.Symptoms.Cut(2000), r.Km, r.Fuel, r.Belongings.Cut(2000), r.Condition.Cut(2000), r.Note.Cut(2000), r.InsurerId, r.ClaimNo.Cut(50), r.Deductible);
        if (r.AdvisorId is not null) j.AdvisorId = r.AdvisorId;
        if (r.Km > j.Vehicle!.Km) j.Vehicle.Km = r.Km;
    }

    private async Task CheckDiscount(IEnumerable<decimal> percents)
    {
        var top = percents.DefaultIfEmpty().Max();
        AppError.If(percents.Any(p => p is < 0 or > 100), "Giảm giá từ 0 đến 100%.");
        var limit = (await Branch()).DiscountLimit;
        AppError.If(top > limit && !me.Can("approve.price"), $"Giảm quá {limit:0.##}% cần quản lý thực hiện.");
    }
    public async Task<JobLine> AddLine(Job j, LineReq r)
    {
        AppError.If(!Editable(j), "Lệnh đã kết thúc.");
        var l = new JobLine { State = LineState.Proposed, Extra = j.Status is JobStatus.Working or JobStatus.Checking or JobStatus.Ready };
        await Fill(j, l, r);
        j.Lines.Add(l);
        return l;
    }
    public async Task EditLine(int jobId, int lineId, LineReq r)
    {
        var j = await Job(jobId);
        var l = j.Lines.FirstOrDefault(x => x.Id == lineId) ?? throw AppError.NotFound("Hạng mục");
        AppError.If(!Editable(j) || l.State == LineState.Approved, "Hạng mục đã duyệt không sửa được. Thêm hạng mục mới để khách duyệt.");
        db.JobParts.RemoveRange(l.Parts);
        l.Parts = [];
        await Fill(j, l, r with { OperationId = l.OperationId });
        (l.State, l.StateAt, l.StateBy) = (LineState.Proposed, null, "");
    }
    private async Task Fill(Job j, JobLine l, LineReq r)
    {
        var op = r.OperationId is { } o ? await db.Operations.AsNoTracking().Include(x => x.Parts).FirstOrDefaultAsync(x => x.Id == o && (x.IsActive || l.Id != 0)) ?? throw AppError.NotFound("Công việc") : null;
        var kind = j.Vehicle!.Kind;
        AppError.If(op?.Kind is { } k && k != kind, $"{op?.Name} không áp dụng cho {(kind == VehicleKind.Car ? "ô tô" : "xe máy")}.");
        var parts = r.Parts ?? op?.Parts.Select(p => new PartReq(p.ItemId, p.Qty)).ToList() ?? [];
        await CheckDiscount(parts.Select(p => p.DiscountPercent).Append(r.DiscountPercent));
        AppError.If(r.Price < 0 || r.Minutes < 0 || r.PieceRate < 0 || parts.Any(p => p.Qty <= 0 || p.Price < 0), "Số lượng phải lớn hơn 0, đơn giá không được âm.");
        AppError.If(parts.Select(p => p.ItemId).Distinct().Count() != parts.Count, "Mỗi phụ tùng chỉ ghi một dòng.");
        AppError.If(r.Payer == Payer.Insurer && j.InsurerId is null, "Chọn hãng bảo hiểm cho lệnh trước.");
        if (r.Payer == Payer.Warranty)
        {
            // Bảo hành dùng chung toàn chuỗi: sửa ở chi nhánh này, bảo hành ở chi nhánh khác.
            var old = await db.JobLines.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == r.WarrantyOfId && x.State == LineState.Approved && x.Job!.VehicleId == j.VehicleId && x.Job.Status == JobStatus.Delivered).Select(x => new { x.WarrantyMonths, x.WarrantyKm, x.Job!.Km, x.Job.DeliveredAt }).FirstOrDefaultAsync() ?? throw new AppError("Chọn hạng mục cũ được bảo hành.");
            var expired = DateOnly.FromDateTime(old.DeliveredAt!.Value.Local()).AddMonths(old.WarrantyMonths) < Clock.Today || old.WarrantyKm > 0 && j.Km > old.Km + old.WarrantyKm;
            AppError.If(expired && !me.Can("approve.warranty"), "Hạng mục đã hết bảo hành. Quản đốc hoặc quản lý mới được nhận bảo hành.");
        }
        l.OperationId = op?.Id;
        l.Name = (string.IsNullOrWhiteSpace(r.Name) ? op?.Name : r.Name).Need("tên hạng mục", 200);
        l.Trade = r.Trade ?? op?.Trade ?? Trade.Mechanic;
        (l.Price, l.DiscountPercent, l.Payer, l.Minutes, l.PieceRate) = ((r.Price ?? op?.Price ?? 0).Whole(), r.DiscountPercent, r.Payer, r.Minutes, r.PieceRate);
        (l.WarrantyMonths, l.WarrantyKm, l.WarrantyOfId) = (r.WarrantyMonths ?? op?.WarrantyMonths ?? 0, r.WarrantyKm ?? op?.WarrantyKm ?? 0, r.Payer == Payer.Warranty ? r.WarrantyOfId : null);
        var ids = parts.Select(p => p.ItemId).ToList();
        var items = await db.StockItems.Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
        foreach (var p in parts)
        {
            var i = items.GetValueOrDefault(p.ItemId) ?? throw AppError.NotFound("Phụ tùng");
            AppError.If(p.Price is { } x && x < i.Price && !me.Can("approve.price"), $"{i.Name}: bán thấp hơn giá niêm yết cần quản lý. Dùng ô giảm giá.");
            l.Parts.Add(new JobPart { ItemId = i.Id, Item = i, Qty = p.Qty, Price = (p.Price ?? i.Price).Whole(), DiscountPercent = p.DiscountPercent });
        }
    }
    public async Task RemoveLine(int jobId, int lineId)
    {
        var j = await Job(jobId);
        var l = j.Lines.FirstOrDefault(x => x.Id == lineId) ?? throw AppError.NotFound("Hạng mục");
        AppError.If(!Editable(j), "Lệnh đã kết thúc.");
        if (l.State != LineState.Approved) { db.JobLines.Remove(l); return; }
        AppError.If(!me.Can("approve.warranty"), "Bỏ hạng mục đã duyệt cần quản đốc hoặc quản lý.");
        AppError.If(l.Steps.Any(s => s.Logs.Count > 0), "Hạng mục đã có giờ công, không bỏ được.");
        AppError.If(l.Parts.Any(p => p.Issued > 0), "Trả phụ tùng về kho trước khi bỏ hạng mục.");
        db.Steps.RemoveRange(l.Steps);
        l.Steps.Clear();
        (l.State, l.StateAt, l.StateBy) = (LineState.Declined, Clock.UtcNow, me.Name);
        Log("Bỏ hạng mục đã duyệt", $"{j.Code}: {l.Name}");
        Advance(j);
    }
    public async Task Quote(int id)
    {
        var j = await Job(id);
        AppError.If(!Editable(j), "Lệnh đã kết thúc.");
        AppError.If(j.Lines.All(l => l.State != LineState.Proposed), "Không có hạng mục nào chờ báo giá.");
        if (j.Status == JobStatus.Received) j.Status = JobStatus.Quoted;
        j.QuotedAt = Clock.UtcNow;
        // Có giờ gửi thì khách mới thấy và duyệt được hạng mục đó.
        foreach (var l in j.Lines.Where(l => l.State == LineState.Proposed)) l.StateAt = Clock.UtcNow;
        Log("Gửi báo giá", $"{j.Code}: {SumOf(j).Proposed.Vnd()}");
    }
    /// <summary>Duyệt hoặc từ chối từng hạng mục. Hạng mục được duyệt thì sinh công đoạn.</summary>
    public async Task<Job> Decide(int id, List<int> yes, List<int> no, string by)
    {
        var j = await Job(id);
        AppError.If(!Editable(j), "Lệnh đã kết thúc.");
        AppError.If(yes.Count + no.Count == 0 || yes.Intersect(no).Any(), "Chọn hạng mục cần duyệt.");
        foreach (var lid in yes.Concat(no))
        {
            var l = j.Lines.FirstOrDefault(x => x.Id == lid) ?? throw AppError.NotFound("Hạng mục");
            AppError.If(l.State == LineState.Approved, $"{l.Name} đã được duyệt.");
            (l.State, l.StateAt, l.StateBy) = (yes.Contains(lid) ? LineState.Approved : LineState.Declined, Clock.UtcNow, by.Cut(100));
            if (l.State == LineState.Approved) await MakeSteps(j, l);
        }
        if (yes.Count > 0) { j.Status = JobStatus.Working; j.ReadyAt = null; }
        Log(by == me.Name ? "Duyệt báo giá" : "Khách duyệt báo giá", $"{j.Code}: đồng ý {yes.Count}, từ chối {no.Count}. {by}");
        Advance(j);
        return j;
    }
    private async Task MakeSteps(Job j, JobLine l)
    {
        var steps = l.OperationId is { } o ? await db.Set<OperationStep>().AsNoTracking().Where(s => s.OperationId == o).OrderBy(s => s.Seq).ToListAsync() : [];
        if (steps.Count == 0 && l.Minutes > 0) steps.Add(new OperationStep { Seq = 1, Name = l.Name, Trade = l.Trade, Minutes = l.Minutes, PieceRate = l.PieceRate });
        foreach (var s in steps) l.Steps.Add(new Step { BranchId = j.BranchId, JobId = j.Id, Seq = s.Seq, Name = s.Name, Trade = s.Trade, Minutes = s.Minutes, PieceRate = s.PieceRate, Parallel = s.Parallel, NeedsPhoto = s.NeedsPhoto, NeedsCheck = s.NeedsCheck });
    }
    /// <summary>Hết công đoạn thì lệnh chuyển sang chờ kiểm tra cuối.</summary>
    private static void Advance(Job j)
    {
        var on = j.Lines.Where(l => l.State == LineState.Approved).ToList();
        if (j.Status == JobStatus.Working && on.Count > 0 && on.SelectMany(l => l.Steps).All(s => s.Status == StepStatus.Done)) j.Status = JobStatus.Checking;
    }
    public async Task Cancel(int id, string? reason)
    {
        var j = await Job(id);
        AppError.If(!Editable(j), "Lệnh đã kết thúc.");
        AppError.If(j.Lines.Any(l => l.Steps.Any(s => s.Logs.Count > 0)), "Lệnh đã có giờ công, không hủy được. Giao xe với phần đã làm.");
        AppError.If(j.Lines.Any(l => l.Parts.Any(p => p.Issued > 0)), "Trả phụ tùng về kho trước khi hủy.");
        AppError.If(SumOf(j).Paid != 0, "Hoàn tiền cọc cho khách trước khi hủy.");
        (j.Status, j.CancelReason) = (JobStatus.Cancelled, reason.Need("lý do hủy"));
        Log("Hủy lệnh sửa chữa", $"{j.Code}: {j.CancelReason}");
    }

    // ---------- Phụ tùng ----------
    public async Task Issue(int jobId, int warehouseId, List<QtyReq> lines, bool back)
    {
        var j = await Job(jobId);
        AppError.If(!Editable(j), "Lệnh đã kết thúc.");
        lines = lines.Where(l => l.Qty > 0).ToList();
        AppError.If(lines.Count == 0, "Nhập số lượng.");
        AppError.If(!await db.Warehouses.AnyAsync(w => w.Id == warehouseId), "Kho không tồn tại.");
        var parts = j.Lines.Where(l => l.State == LineState.Approved).SelectMany(l => l.Parts).ToList();
        foreach (var r in lines)
        {
            var p = parts.FirstOrDefault(x => x.Id == r.ItemId) ?? throw new AppError("Phụ tùng chưa được khách duyệt.");
            if (back)
            {
                AppError.If(r.Qty > p.Issued, $"{p.Item!.Name}: chỉ đã xuất {p.Issued:#,0.###}.");
                var unit = p.Cost / p.Issued;
                await Move(warehouseId, p.ItemId, r.Qty, MoveKind.JobReturn, Math.Round(unit, 4), j.Code, m => m.JobPartId = p.Id);
                (p.Cost, p.Issued) = (p.Cost - unit * r.Qty, p.Issued - r.Qty);
            }
            else
            {
                AppError.If(p.Issued + r.Qty > p.Qty, $"{p.Item!.Name}: lệnh chỉ cần thêm {p.Qty - p.Issued:#,0.###}.");
                var m = await Move(warehouseId, p.ItemId, -r.Qty, MoveKind.Job, note: j.Code, link: m => m.JobPartId = p.Id);
                (p.Cost, p.Issued) = (p.Cost + m.UnitCost * r.Qty, p.Issued + r.Qty);
            }
        }
        Log(back ? "Trả phụ tùng về kho" : "Xuất phụ tùng", $"{j.Code}: {lines.Count} mặt hàng");
    }

    // ---------- Tiền, giao xe ----------
    public async Task<decimal> Debt(int partnerId) =>
        await db.Payments.IgnoreQueryFilters().Where(x => x.PartnerId == partnerId && x.Method == PayMethod.Account && x.VoidedAt == null).SumAsync(x => x.Amount) - await db.PartnerReceipts.IgnoreQueryFilters().Where(x => x.PartnerId == partnerId).SumAsync(x => x.Amount);
    /// <summary>Khóa sổ nợ của một đối tác trên toàn chuỗi, vì hạn mức tính chung các chi nhánh.</summary>
    public Task LockPartner(int id) => db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(92, {id})");

    public async Task<Payment> Pay(int jobId, PayKind kind, PayMethod method, decimal amount, int? partnerId, string? reference)
    {
        var j = await Job(jobId);
        AppError.If(!Editable(j), "Lệnh đã kết thúc.");
        amount = amount.Whole();
        AppError.If(amount <= 0, "Số tiền phải lớn hơn 0.");
        var s = SumOf(j);
        if (kind == PayKind.Refund)
        {
            AppError.If(method == PayMethod.Account, "Hoàn tiền bằng tiền mặt, chuyển khoản, thẻ hoặc ví.");
            var real = j.Payments.Where(p => p.VoidedAt == null && !p.ForInsurer && p.Method != PayMethod.Account).Sum(p => p.Amount);
            AppError.If(amount > real, $"Chỉ hoàn được số khách đã trả thật: {real.Vnd()}.");
            amount = -amount;
        }
        else if (kind == PayKind.Payment) AppError.If(amount > s.Due, s.Due <= 0 ? "Khách không còn nợ lệnh này." : $"Khách chỉ còn phải trả {s.Due.Vnd()}.");
        if (method == PayMethod.Account)
        {
            AppError.If(kind != PayKind.Payment, "Tiền cọc không ghi nợ được.");
            var p = await db.Partners.FirstOrDefaultAsync(x => x.Id == partnerId && x.Kind == PartnerKind.Company && x.IsActive) ?? throw new AppError("Chọn công ty được ghi nợ.");
            await LockPartner(p.Id);
            AppError.If(await Debt(p.Id) + amount > p.CreditLimit, $"{p.Name} vượt hạn mức nợ {p.CreditLimit.Vnd()}.");
        }
        var pay = new Payment { JobId = j.Id, Code = await Number(kind == PayKind.Refund ? "PC" : "PT"), Kind = kind, Method = method, Amount = amount, PartnerId = method == PayMethod.Account ? partnerId : null, Ref = reference.Cut(100), Date = Clock.Today, At = Clock.UtcNow, UserId = me.Id };
        db.Payments.Add(pay);
        Log(kind == PayKind.Refund ? "Hoàn tiền" : "Thu tiền", $"{j.Code}: {Math.Abs(amount).Vnd()}");
        return pay;
    }
    public async Task VoidPayment(int id, string? reason)
    {
        var p = await db.Payments.Include(x => x.Job).FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Phiếu thu");
        AppError.If(p.VoidedAt is not null, "Phiếu đã hủy.");
        AppError.If(!Editable(p.Job!), "Xe đã giao, không hủy phiếu được.");
        AppError.If(p.Date != Clock.Today && !me.Can("approve.void"), "Hủy phiếu của ngày trước cần quản lý.");
        var left = await db.Payments.Where(x => x.JobId == p.JobId && x.Id != p.Id && x.VoidedAt == null && !x.ForInsurer).SumAsync(x => x.Amount);
        AppError.If(left < 0, "Đã hoàn tiền từ phiếu này. Hủy phiếu hoàn trước.");
        (p.VoidedAt, p.VoidReason) = (Clock.UtcNow, reason.Need("lý do hủy"));
        Log("Hủy phiếu thu", $"{p.Code}: {p.Amount.Vnd()}. {p.VoidReason}");
    }

    /// <summary>Ngày và km bảo dưỡng lần sau, theo chu kỳ ngắn nhất trong các việc đã làm.</summary>
    public async Task<(DateOnly? Date, int? Km)> NextService(Job j)
    {
        var ids = j.Lines.Where(l => l.State == LineState.Approved && l.OperationId != null).Select(l => l.OperationId).ToList();
        var ops = await db.Operations.AsNoTracking().Where(o => ids.Contains(o.Id)).Select(o => new { o.IntervalMonths, o.IntervalKm }).ToListAsync();
        var (m, k) = (ops.Where(o => o.IntervalMonths > 0).Select(o => (int?)o.IntervalMonths).Min(), ops.Where(o => o.IntervalKm > 0).Select(o => (int?)o.IntervalKm).Min());
        return (m is { } x ? Clock.Today.AddMonths(x) : null, k is { } y ? j.Km + y : null);
    }
    /// <summary>Xuất hóa đơn, ghi nợ bảo hiểm và giao xe. Khách phải trả đủ hoặc đã ghi nợ công ty.</summary>
    public async Task Deliver(int id, DateOnly? nextDate, int? nextKm)
    {
        var j = await Job(id);
        AppError.If(j.Status != JobStatus.Ready, "Xe chưa qua kiểm tra cuối.");
        var s = SumOf(j);
        AppError.If(s.Due > 0, $"Khách còn phải trả {s.Due.Vnd()}.");
        AppError.If(s.Due < 0, $"Khách trả dư {(-s.Due).Vnd()}. Hoàn tiền trước khi giao xe.");
        var tax = await TaxPercent(Clock.Today);
        async Task Bill(Payer payer, decimal total, decimal shift, string name, string taxCode, string address, int? partner)
        {
            if (total <= 0) return;
            var lines = j.Lines.Where(l => l.State == LineState.Approved && l.Payer == payer).ToList();
            var i = new Invoice { Code = await Number("HD"), JobId = j.Id, Payer = payer, PartnerId = partner, Name = name, TaxCode = taxCode, Address = address, Date = Clock.Today, TaxPercent = tax, Labor = lines.Sum(Amount), Parts = lines.Sum(l => l.Parts.Sum(Amount)), Total = total, Net = (total / (1 + tax / 100)).Whole(), Cost = lines.Sum(l => l.Parts.Sum(p => p.Cost)) };
            i.Tax = i.Total - i.Net;
            foreach (var l in lines)
            {
                if (Amount(l) > 0 || l.Parts.Count == 0) i.Lines.Add(new InvoiceLine { Text = "Công " + char.ToLower(l.Name[0]) + l.Name[1..], Unit = "lần", Qty = 1, Price = l.Price, Amount = Amount(l) });
                foreach (var p in l.Parts) i.Lines.Add(new InvoiceLine { Text = p.Item!.Name, IsPart = true, Unit = p.Item.Unit, Qty = p.Qty, Price = p.Price, Amount = Amount(p) });
            }
            if (shift != 0) i.Lines.Add(new InvoiceLine { Text = shift > 0 ? "Mức miễn thường khách tự trả" : "Trừ mức miễn thường", Unit = "lần", Qty = 1, Price = shift, Amount = shift });
            db.Invoices.Add(i);
        }
        var own = j.InsurerId is null ? 0 : s.Customer - j.Lines.Where(l => l.State == LineState.Approved && l.Payer == Payer.Customer).Sum(Whole);
        var company = j.Customer!.PartnerId is { } cid ? await db.Partners.FindAsync(cid) : null;
        await Bill(Payer.Customer, s.Customer, own, company?.Name ?? j.Customer.Name, company?.TaxCode ?? j.Customer.TaxCode, company?.Address ?? j.Customer.Address, company?.Id);
        if (s.Insurer > 0)
        {
            var ins = await db.Partners.FindAsync(j.InsurerId) ?? throw AppError.NotFound("Hãng bảo hiểm");
            await Bill(Payer.Insurer, s.Insurer, -own, ins.Name, ins.TaxCode, ins.Address, ins.Id);
            db.Payments.Add(new Payment { JobId = j.Id, Code = await Number("PT"), Kind = PayKind.Payment, Method = PayMethod.Account, Amount = s.Insurer, ForInsurer = true, PartnerId = ins.Id, Ref = j.ClaimNo, Date = Clock.Today, At = Clock.UtcNow, UserId = me.Id });
        }
        (j.Status, j.DeliveredAt) = (JobStatus.Delivered, Clock.UtcNow);
        foreach (var l in j.Lines.Where(l => l.State == LineState.Proposed)) (l.State, l.StateAt, l.StateBy) = (LineState.Declined, Clock.UtcNow, "Giao xe");
        var next = await NextService(j);
        (j.Vehicle!.NextDate, j.Vehicle.NextKm) = (nextDate ?? next.Date ?? j.Vehicle.NextDate, nextKm ?? next.Km ?? j.Vehicle.NextKm);
        Log("Giao xe", $"{j.Code}: {j.Vehicle.Plate}");
    }
}
