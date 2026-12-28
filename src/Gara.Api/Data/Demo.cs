using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;

namespace Gara.Api.Data;

/// <summary>Dữ liệu mẫu: ba chi nhánh với các xe sửa gần đây, tạo bằng đúng nghiệp vụ thật nên giờ công, kho, tiền khớp nhau.</summary>
public partial class Demo(GaraDb db, ILogger log)
{
    private readonly Random _r = new(20262);
    private readonly Me _me = new();
    private Ops _ops = null!;
    private Branch _b = null!;
    private DateTimeOffset _now;
    private readonly Dictionary<string, User> _u = [];
    private readonly Dictionary<int, DateTimeOffset> _free = [];
    private readonly List<(CustomerReq C, VehicleReq V)> _known = [];
    private List<Operation> _all = [];
    private Dictionary<string, StockItem> _items = [];
    private int _phone = 2000;

    private T One<T>(IReadOnlyList<T> l) => l[_r.Next(l.Count)];
    private bool Chance(double p) => _r.NextDouble() < p;
    /// <summary>Làm một việc bằng tài khoản và tại thời điểm cho trước.</summary>
    private async Task At(DateTimeOffset t, string user, Func<Task> act)
    {
        _me.User = _u[user]; _me.Perms = Me.Resolve(_me.User, Perms.Of(_me.User.Role));
        Clock.Freeze(t);
        await _ops.Run(act);
    }

    private static readonly string[] Ho = ["Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Vũ", "Đặng", "Bùi", "Đỗ", "Ngô", "Dương", "Lý"], Dem = ["Thị", "Văn", "Minh", "Thu", "Đức", "Ngọc", "Quang", "Hoài", "Thanh", "Khánh"], Ten = ["Hà", "An", "Bình", "Linh", "Nam", "Phương", "Tuấn", "Trang", "Hải", "Mai", "Long", "Yến", "Sơn", "Vy", "Khoa", "Thảo"], Mau = ["Trắng", "Đen", "Bạc", "Xám", "Đỏ", "Xanh"];
    private static readonly (string Make, string Model)[] Cars = [("Toyota", "Vios"), ("Toyota", "Innova"), ("Hyundai", "Accent"), ("Hyundai", "Grand i10"), ("Kia", "Morning"), ("Kia", "Seltos"), ("Mazda", "CX-5"), ("Mazda", "3"), ("Honda", "City"), ("Ford", "Ranger"), ("Mitsubishi", "Xpander")];
    private static readonly (string Make, string Model)[] Motos = [("Honda", "Wave Alpha"), ("Honda", "Vision"), ("Honda", "Air Blade"), ("Honda", "SH Mode"), ("Yamaha", "Exciter"), ("Yamaha", "Sirius"), ("Yamaha", "Grande"), ("Suzuki", "Raider")];

    private (CustomerReq, VehicleReq) Someone(VehicleKind kind)
    {
        if (_known.Where(k => k.V.Kind == kind).ToList() is { Count: > 8 } same && Chance(0.3)) return One(same);
        var (make, model) = One(kind == VehicleKind.Car ? Cars : Motos);
        var n = ++_phone;
        var x = (new CustomerReq($"{One(Ho)} {One(Dem)} {One(Ten)}", $"0900{n:000000}", Address: One(new[] { "Thủ Đức, TP. Hồ Chí Minh", "Tân Bình, TP. Hồ Chí Minh", "Biên Hòa, Đồng Nai", "Dĩ An, TP. Hồ Chí Minh" })),
            new VehicleReq((kind == VehicleKind.Car ? One(new[] { "51K", "51L", "60K", "61K" }) : One(new[] { "59X3", "59T2", "60B9", "61C1" })) + _r.Next(10000, 99999), kind, make, model, _r.Next(2015, 2026), One(Mau), InspectionDue: kind == VehicleKind.Car ? DateOnly.FromDateTime(_now.LocalDateTime).AddDays(_r.Next(5, 500)) : null));
        _known.Add(x);
        return x;
    }

    public async Task Run(string password, int days)
    {
        _now = Clock.UtcNow;
        var start = Clock.Today.AddDays(-days);
        Branch[] bs =
        [
            new() { Code = "TD", Name = "Gara Thủ Đức", City = "TP. Hồ Chí Minh", Address = "Đường Võ Nguyên Giáp, Thủ Đức", Phone = "028 3000 0001", Email = "thuduc@garahub.example", LegalName = "Công ty TNHH Gara mẫu", TaxCode = "0000000021", SlotCars = 4, Intro = "Sửa chữa, bảo dưỡng ô tô và xe máy. Sáu khoang nâng, phòng chờ nhìn thẳng xuống xưởng." },
            new() { Code = "TB", Name = "Gara Tân Bình", City = "TP. Hồ Chí Minh", Address = "Đường Cộng Hòa, Tân Bình", Phone = "028 3000 0002", Email = "tanbinh@garahub.example", LegalName = "Công ty TNHH Gara mẫu, chi nhánh Tân Bình", TaxCode = "0000000021-001", Motos = false, SlotCars = 3, Intro = "Chuyên đồng sơn và sửa xe bảo hiểm. Có buồng sơn sấy riêng." },
            new() { Code = "BH", Name = "Gara Biên Hòa", City = "Đồng Nai", Address = "Đường Đồng Khởi, Biên Hòa", Phone = "0251 3000 003", Email = "bienhoa@garahub.example", LegalName = "Công ty TNHH Gara mẫu, chi nhánh Biên Hòa", TaxCode = "0000000021-002", Cars = false, SlotCars = 6, Open = new(7, 0), Close = new(18, 0), Intro = "Sửa xe máy lấy ngay. Khách xem được từng công đoạn trên màn hình." }
        ];
        foreach (var b in bs) (b.BankBin, b.BankAccount, b.BankHolder, b.PurchaseLimit) = ("970436", "0000000000", "TAI KHOAN MAU", 30_000_000);
        db.Branches.AddRange(bs);
        var ins = new Partner { Kind = PartnerKind.Insurer, Code = "BHA", Name = "Bảo hiểm An Tâm (mẫu)", TaxCode = "0000000031", CreditLimit = 0 };
        var fleet = new Partner { Kind = PartnerKind.Company, Code = "VTSB", Name = "Vận tải Sao Bắc (mẫu)", TaxCode = "0000000032", CreditLimit = 80_000_000, Phone = "0900000032" };
        var supplier = new Partner { Kind = PartnerKind.Supplier, Code = "PTMN", Name = "Phụ tùng Miền Nam (mẫu)", Phone = "0900000033" };
        db.Partners.AddRange(ins, fleet, supplier, new Partner { Kind = PartnerKind.Insurer, Code = "BHB", Name = "Bảo hiểm Vững Chãi (mẫu)", TaxCode = "0000000034" }, new Partner { Kind = PartnerKind.Supplier, Code = "SONV", Name = "Sơn và vật tư Việt (mẫu)", Phone = "0900000035" });
        await db.SaveChangesAsync();
        List<int> all = [.. bs.Select(b => b.Id)];
        User U(string n, string f, Role r, params int[] at) => _u[n] = Seed.AddUser(db, n, f, r, password, at.Length == 0 ? all : [.. at.Select(i => bs[i].Id)]);
        U("quanly", "Trần Thu Hà", Role.Manager); U("ketoan", "Phạm Ngọc Mai", Role.Accountant); U("kho", "Vũ Đức Bình", Role.Storekeeper); U("thungan", "Đặng Khánh Vy", Role.Cashier);
        string[] leads = ["quandoc", "quandoc2", "quandoc3"], desks = ["covan", "covan2", "covan3"];
        U("quandoc", "Lê Quang Sơn", Role.Foreman, 0); U("quandoc2", "Hoàng Minh Đức", Role.Foreman, 1); U("quandoc3", "Bùi Văn Hải", Role.Foreman, 2);
        U("covan", "Ngô Hoài Trang", Role.Advisor, 0); U("covan2", "Đỗ Thị Yến", Role.Advisor, 1); U("covan3", "Lý Thanh Thảo", Role.Advisor, 2);
        // Hai tài khoản minh họa phân quyền: cố vấn thực tập chỉ thấy lệnh mình nhận, kiểm soát nội bộ chỉ xem.
        U("covantap", "Mai Gia Bảo", Role.Advisor, 0); U("kiemsoat", "Trịnh Hồng Nhung", Role.Accountant);
        void Tech(string n, string f, int at, PayScheme s, decimal salary, decimal hour, decimal pct, params Trade[] t) { var u = U(n, f, Role.Technician, at); (u.Scheme, u.BaseSalary, u.HourRate, u.Percent, u.Trades) = (s, salary, hour, pct, [.. t.Select(x => x.ToString())]); }
        Tech("tho1", "Nguyễn Văn Long", 0, PayScheme.Percent, 5_000_000, 0, 30, Trade.Mechanic, Trade.Electric); Tech("tho2", "Trần Quang Khoa", 0, PayScheme.Piece, 5_000_000, 0, 0, Trade.Mechanic, Trade.Tire);
        Tech("tho3", "Phạm Đức Nam", 0, PayScheme.Hours, 5_000_000, 90_000, 0, Trade.Electric, Trade.Mechanic); Tech("tho4", "Vũ Minh Tuấn", 0, PayScheme.Piece, 4_500_000, 0, 0, Trade.Tire, Trade.Care, Trade.Mechanic);
        Tech("tho5", "Dương Văn An", 0, PayScheme.Salary, 9_000_000, 0, 0, Trade.Care, Trade.Tire); Tech("tho6", "Lê Thanh Bình", 1, PayScheme.Percent, 5_500_000, 0, 32, Trade.Body);
        Tech("tho7", "Đặng Quang Hải", 1, PayScheme.Piece, 5_500_000, 0, 0, Trade.Paint, Trade.Care); Tech("tho8", "Bùi Đức Long", 1, PayScheme.Hours, 5_000_000, 85_000, 0, Trade.Mechanic, Trade.Electric, Trade.Tire, Trade.Care);
        Tech("tho9", "Hoàng Văn Nam", 2, PayScheme.Piece, 4_500_000, 0, 0, Trade.Mechanic, Trade.Electric, Trade.Tire); Tech("tho10", "Ngô Minh Tuấn", 2, PayScheme.Salary, 8_500_000, 0, 0, Trade.Mechanic, Trade.Tire, Trade.Care, Trade.Electric);
        _items = Items().ToDictionary(i => i.Code);
        db.StockItems.AddRange(_items.Values);
        await db.SaveChangesAsync();
        _all = Operations();
        db.Operations.AddRange(_all);
        await db.SaveChangesAsync();
        // Phần xe đang mở sẽ có đủ tình huống: chờ duyệt, chờ phụ tùng, đang sửa, chờ kiểm tra.
        for (var i = 0; i < bs.Length; i++)
        {
            db.ChangeTracker.Clear();
            db.At = bs[i].Id;
            _ops = new Ops(db, _me);
            _b = await db.Branches.FirstAsync(b => b.Id == bs[i].Id);
            _free.Clear();
            await Prepare(i, supplier.Id, start);
            await Live(i, leads[i], desks[i], start, days, ins.Id, fleet.Id);
            await Finish(start, days);
            await Extras(i, leads[i], desks[i], ins.Id, fleet.Id);
            log.LogInformation("Đã tạo dữ liệu mẫu cho {Name}", bs[i].Name);
        }
        Clock.Freeze(null);
        // Bật yêu cầu ảnh sau cùng, vì dữ liệu mẫu không có ảnh thật.
        await db.Set<OperationStep>().Where(s => s.Name == "Đánh bóng, nghiệm thu màu" || s.Name == "Chạy thử, đo lại độ dày").ExecuteUpdateAsync(s => s.SetProperty(x => x.NeedsPhoto, true));
        await Showcase(bs);
    }

    private async Task Prepare(int i, int supplier, DateOnly start)
    {
        await Seed.Basics(db);
        db.Bays.RemoveRange(db.Bays.Local);
        (string, Trade)[] bays = i switch
        {
            0 => [("Cầu nâng 1", Trade.Mechanic), ("Cầu nâng 2", Trade.Mechanic), ("Khoang điện lạnh", Trade.Electric), ("Khoang lốp, góc đặt", Trade.Tire), ("Bàn xe máy 1", Trade.Mechanic), ("Khoang rửa xe", Trade.Care)],
            1 => [("Khoang đồng 1", Trade.Body), ("Khoang đồng 2", Trade.Body), ("Buồng sơn sấy", Trade.Paint), ("Cầu nâng", Trade.Mechanic)],
            _ => [("Bàn nâng 1", Trade.Mechanic), ("Bàn nâng 2", Trade.Mechanic), ("Bàn nâng 3", Trade.Mechanic), ("Khu rửa xe", Trade.Care)]
        };
        for (var n = 0; n < bays.Length; n++) db.Bays.Add(new Bay { Name = bays[n].Item1, Trade = bays[n].Item2, SortOrder = n + 1 });
        await db.SaveChangesAsync();
        var store = await db.Warehouses.Select(w => w.Id).FirstAsync();
        var need = _items.Values.Where(x => i switch { 1 => x.Category is not ("Xe máy"), 2 => x.Category is "Xe máy" or "Dầu nhớt" or "Vật tư", _ => true }).ToList();
        foreach (var (at, share) in new[] { (start.AddDays(-1).At(new(9, 0)), 0.65m), (start.AddDays(11).At(new(9, 0)), 0.5m) })
        {
            if (at > _now) continue;
            Purchase p = null!;
            await At(at, "quanly", () =>
            {
                p = new Purchase { SupplierId = supplier, WarehouseId = store, Date = DateOnly.FromDateTime(at.Local()), Status = PurchaseStatus.Approved, ApprovedBy = _u["quanly"].FullName, UserId = _u["kho"].Id, Lines = need.Select(x => new PurchaseLine { ItemId = x.Id, Qty = Math.Ceiling(x.MinQty * (i == 1 ? 7 : 20) * share), Price = (x.Price / 1.08m * 0.68m).Thousand() }).ToList() };
                return Task.Run(async () => { p.Code = await _ops.Number("DM"); db.Purchases.Add(p); });
            });
            await At(at.AddHours(26) > _now ? _now : at.AddHours(26), "kho", () => _ops.Receive(p.Id, p.Lines.Select(l => new QtyReq(l.ItemId, l.Qty)).ToList()));
        }
    }

    private DateTimeOffset Open(DateTimeOffset t) => WorkTime.Add(_b, t, 1).AddMinutes(-1);

    private async Task Live(int i, string lead, string desk, DateOnly start, int days, int insurer, int fleet)
    {
        var techs = _u.Values.Where(u => u.Role == Role.Technician && u.BranchIds[0] == _b.Id).ToList();
        var trades = techs.SelectMany(t => t.Trades).ToHashSet();
        var ops = _all.Where(o => o.Steps.All(s => trades.Contains(s.Trade.ToString())) && (o.Kind == VehicleKind.Car ? _b.Cars : o.Kind == VehicleKind.Moto ? _b.Motos : true) && (i != 1 || o.Trade is not Trade.Tire)).ToList();
        var store = await db.Warehouses.Select(w => w.Id).FirstAsync();
        var today = DateOnly.FromDateTime(_now.Local());
        for (var day = start; day <= today; day = day.AddDays(1))
        {
            var last = day >= today.AddDays(-1);
            var n = (day.DayOfWeek == DayOfWeek.Sunday ? 3 : i == 2 ? 7 : i == 1 ? 1 : 7) + _r.Next(0, 3) + (last ? 1 : 0);
            foreach (var arrive in Enumerable.Range(0, n).Select(_ => day.At(_b.Open).AddMinutes(_r.Next(10, 460))).Order())
            {
                if (arrive > _now) break;
                db.ChangeTracker.Clear();
                try { await Visit(arrive, i, lead, i == 0 && Chance(0.2) ? "covantap" : desk, techs, ops, store, last, insurer, fleet); }
                catch (AppError e) { log.LogDebug("Bỏ một lượt mẫu: {Message}", e.Message); }
            }
        }
    }

    private async Task Visit(DateTimeOffset t, int i, string lead, string desk, List<User> techs, List<Operation> ops, int store, bool last, int insurer, int fleet)
    {
        var kind = _b.Cars && (!_b.Motos || Chance(0.65)) ? VehicleKind.Car : VehicleKind.Moto;
        var (c, v) = Someone(kind);
        var fits = ops.Where(o => o.Kind is null || o.Kind == kind).ToList();
        var body = fits.Where(o => o.Trade is Trade.Body or Trade.Paint).ToList();
        var insured = i == 1 && body.Count > 0 && Chance(0.6);
        var big = last && Chance(0.6) ? fits.OrderByDescending(o => o.Steps.Sum(s => s.Minutes)).Take(5).ToList() : fits;
        var picks = new List<Operation> { insured ? One(body) : One(big) };
        if (Chance(0.45)) { var more = One(fits); if (picks.All(p => p.Id != more.Id) && !(more.Code.StartsWith("BD") && picks[0].Code.StartsWith("BD"))) picks.Add(more); }
        var minutes = picks.Sum(p => p.Steps.Sum(s => s.Minutes));
        var km = await db.Vehicles.Where(x => x.Plate == v.Plate).Select(x => x.Km).FirstOrDefaultAsync();
        v = v with { Km = km > 0 ? km + _r.Next(300, 1500) : kind == VehicleKind.Car ? _r.Next(12, 120) * 1000 : _r.Next(3, 45) * 1000 };
        var company = kind == VehicleKind.Car && !insured && Chance(0.12);
        if (company) c = c with { PartnerId = fleet };
        var promised = WorkTime.Add(_b, t, i == 1 ? minutes * 2.2 + 960 : minutes * 2 + 210);
        promised = promised.AddTicks(-(promised.Ticks % TimeSpan.FromMinutes(15).Ticks));
        int id = 0;
        await At(t, desk, async () => id = (await _ops.Receive(new(c, v, promised, One(kind == VehicleKind.Car ? new[] { "Đến hạn bảo dưỡng", "Phanh kêu khi đi chậm", "Điều hòa không mát", "Xe rung ở 80 km/h", "Vô lăng lệch phải", "Đèn báo lỗi động cơ sáng" } : ["Đến hạn thay nhớt", "Phanh trước ăn yếu", "Xe khó nổ buổi sáng", "Kêu lạch cạch ở nhông sên", "Tăng tốc bị giật"]), _r.Next(1, 8), One(new[] { "", "", "Sạc điện thoại, kính mát", "Giấy tờ xe trong hộc" }), One(new[] { "", "Xước nhẹ cản sau", "Mâm trước phải trầy", "Móp nhỏ cửa sau trái" }), InsurerId: insured ? insurer : null, ClaimNo: insured ? $"BT{_r.Next(10000, 99999)}" : null, Deductible: insured ? 500_000 : 0,
            Lines: [.. picks.Select((o, n) => new LineReq(o.Id, Payer: insured && n == 0 ? Payer.Insurer : Payer.Customer, DiscountPercent: Chance(0.12) ? 5 : 0))]))).Id);
        t = t.AddMinutes(_r.Next(8, 25));
        if (t > _now || last && Chance(0.08)) return;
        await At(t, desk, () => _ops.Quote(id));
        t = t.AddMinutes(_r.Next(3, 50));
        if (t > _now || last && Chance(0.15)) return;
        List<int> lines = await db.JobLines.Where(l => l.JobId == id).OrderBy(l => l.Id).Select(l => l.Id).ToListAsync();
        var no = lines.Count > 1 && Chance(0.12) ? lines.TakeLast(1).ToList() : [];
        await At(t, desk, () => _ops.Decide(id, lines.Except(no).ToList(), no, c.Name));

        var bays = await db.Bays.AsNoTracking().OrderBy(b => b.SortOrder).ToListAsync();
        var extra = Chance(0.12);
        if (!await Work(id, t, lead, techs, bays, store, last)) return;
        t = _end;
        if (extra)
        {
            var more = One(fits.Where(o => o.Trade is Trade.Mechanic or Trade.Electric or Trade.Care && picks.All(p => p.Id != o.Id)).ToList());
            await At(t.AddMinutes(2), desk, async () => { await _ops.AddLine(await _ops.Job(id), new LineReq(more.Id)); });
            await At(t.AddMinutes(4), desk, () => _ops.Quote(id));
            if (last && Chance(0.5)) return;
            var lid = await db.JobLines.Where(l => l.JobId == id && l.State == LineState.Proposed).Select(l => l.Id).FirstAsync();
            t = t.AddMinutes(_r.Next(10, 60));
            if (t > _now) return;
            await At(t, desk, () => _ops.Decide(id, [lid], [], c.Name));
            if (!await Work(id, t, lead, techs, bays, store, last)) return;
            t = _end;
        }
        t = Open(t.AddMinutes(_r.Next(5, 25)));
        if (t > _now) return;
        if (Chance(0.05))
        {
            var bad = await db.Steps.Where(s => s.JobId == id).OrderByDescending(s => s.Id).Select(s => s.Id).FirstAsync();
            await At(t, lead, () => _ops.CheckJob(id, false, [bad], One(new[] { "Còn tiếng kêu khi chạy thử", "Mép sơn chưa đều màu", "Chưa siết đủ lực", "Còn rò nhẹ" })));
            if (!await Work(id, t, lead, techs, bays, store, last)) return;
            t = Open(_end.AddMinutes(10));
            if (t > _now) return;
        }
        await At(t, lead, () => _ops.CheckJob(id, true, null, ""));
        t = Open(t.AddMinutes(_r.Next(10, 150)));
        if (t > _now) return;
        var due = Ops.SumOf(await _ops.Job(id)).Due;
        if (due > 0) await At(t, "thungan", () => _ops.Pay(id, PayKind.Payment, company ? PayMethod.Account : One(new[] { PayMethod.Cash, PayMethod.Transfer, PayMethod.Transfer, PayMethod.Card }), due, company ? fleet : null, null));
        await At(t.AddMinutes(4), desk, () => _ops.Deliver(id, null, null));
        if (Chance(0.35))
        {
            var score = Chance(0.1) ? 3 : Chance(0.3) ? 4 : 5;
            db.Feedbacks.Add(new Feedback { JobId = id, Score = score, At = t.AddHours(3) > _now ? _now : t.AddHours(3), Comment = score == 3 ? "Chờ lâu hơn giờ hẹn, thợ làm ổn." : One(new[] { "Xem được từng công đoạn nên yên tâm.", "Báo giá rõ ràng, làm đúng hẹn.", "Xe chạy êm, không còn tiếng kêu.", "" }) });
            await db.SaveChangesAsync();
        }
    }

    private DateTimeOffset _end;
    /// <summary>Cho xe đi qua các công đoạn chưa xong. Trả false khi thời gian đã tới hiện tại, để lại việc đang dở.</summary>
    private async Task<bool> Work(int id, DateTimeOffset t, string lead, List<User> techs, List<Bay> bays, int store, bool last)
    {
        _end = t;
        var steps = await db.Steps.AsNoTracking().Include(s => s.Workers).Where(s => s.JobId == id && s.Status != StepStatus.Done).OrderBy(s => s.LineId).ThenBy(s => s.Seq).ToListAsync();
        foreach (var s in steps)
        {
            if (s.Workers.Count > 0) continue;
            var able = techs.Where(u => u.Trades.Contains(s.Trade.ToString())).OrderBy(u => _free.GetValueOrDefault(u.Id)).ToList();
            List<WorkerReq> who = [new(able[0].Id)];
            if (able.Count > 1 && s.Minutes >= 90 && Chance(0.35)) who = [new(able[0].Id, 60), new(able[1].Id, 40)];
            if (last && Chance(0.12)) break; // chừa việc chưa phân cho quản đốc
            await At(t, lead, () => _ops.Assign(s.Id, who, bays.Where(b => b.Trade == s.Trade).Select(b => (int?)b.Id).OrderBy(_ => _r.Next()).FirstOrDefault(), null));
        }
        var parts = await db.JobParts.AsNoTracking().Where(p => p.Line!.JobId == id && p.Line.State == LineState.Approved && p.Issued < p.Qty).Select(p => new QtyReq(p.Id, p.Qty - p.Issued)).ToListAsync();
        if (parts.Count > 0 && !(last && Chance(0.2)))
        {
            try { await At(t.AddMinutes(5) > _now ? _now : t.AddMinutes(5), "kho", () => _ops.Issue(id, store, parts, false)); }
            catch (AppError) { db.ChangeTracker.Clear(); }
        }
        foreach (var s0 in steps)
        {
            var s = await db.Steps.AsNoTracking().Include(x => x.Workers).FirstAsync(x => x.Id == s0.Id);
            if (s.Workers.Count == 0) return false;
            if (last && Chance(0.05))
            {
                var w0 = techs.First(u => u.Id == s.Workers[0].UserId);
                db.Asks.Add(new Ask { Kind = AskKind.Extra, StepId = s.Id, UserId = w0.Id, Text = One(new[] { "Cao su chụp bụi rách, nên thay cùng lần này.", "Rò dầu ở nắp quy lát.", "Má phanh sau còn dưới 3 mm." }), At = _end > _now ? _now : _end });
                await db.SaveChangesAsync();
            }
            var stops = new List<DateTimeOffset>();
            foreach (var w in s.Workers)
            {
                var u = techs.First(x => x.Id == w.UserId);
                var from = _free.GetValueOrDefault(u.Id) is var f && f > _end ? f : _end;
                var left = Math.Max(4, (int)(s.Minutes * (double)w.Share / 100 * (0.72 + _r.NextDouble() * 0.62) * (s.Redo > 0 ? 0.4 : 1)));
                var pause = Chance(0.09) ? left / 2 : 0;
                while (left > 0)
                {
                    from = Open(from.AddMinutes(1));
                    if (from > _now) return false;
                    var day = DateOnly.FromDateTime(from.Local());
                    var room = (int)(day.At(_b.Close) - from).TotalMinutes;
                    var chunk = pause > 0 ? pause : left;
                    var to = WorkTime.Add(_b, from, chunk);
                    if (DateOnly.FromDateTime(to.Local()) != day) { to = day.At(_b.Close); chunk = Math.Max(1, WorkTime.Between(_b, from, to)); }
                    await At(from, u.UserName, () => _ops.Start(s.Id));
                    if (to > _now) { _free[u.Id] = _now.AddDays(3); return false; } // đồng hồ đang chạy
                    left -= chunk;
                    _free[u.Id] = from = to;
                    if (left <= 0) { stops.Add(to); await At(to, u.UserName, () => s.Workers.Count > 1 ? _ops.Pause(s.Id, PauseReason.Switch) : Task.CompletedTask); break; }
                    var reason = pause > 0 ? One(new[] { PauseReason.Parts, PauseReason.Parts, PauseReason.Customer, PauseReason.Bay }) : PauseReason.Break;
                    await At(to, u.UserName, () => _ops.Pause(s.Id, reason));
                    if (pause > 0) { from = to.AddMinutes(_r.Next(20, 160)); pause = 0; }
                }
            }
            _end = stops.Max();
            await At(_end, techs.First(x => x.Id == s.Workers[^1].UserId).UserName, () => _ops.Finish(s.Id, null));
            if (s.NeedsCheck)
            {
                var at = Open(_end.AddMinutes(_r.Next(4, 20)));
                if (at > _now) return false;
                await At(at, lead, () => _ops.CheckStep(s.Id, true, null));
                _end = at;
            }
        }
        return true;
    }

    /// <summary>Chấm công từng ngày, lịch hẹn mấy ngày tới, xe đến hạn nhắc.</summary>
    private async Task Finish(DateOnly start, int days)
    {
        db.ChangeTracker.Clear();
        Clock.Freeze(null);
        await db.Attendances.ExecuteDeleteAsync();
        var today = DateOnly.FromDateTime(_now.Local());
        foreach (var u in _u.Values.Where(u => u.Role == Role.Technician && u.BranchIds[0] == _b.Id))
            for (var d = start; d <= today; d = d.AddDays(1))
            {
                if (d < today && d.DayOfWeek == DayOfWeek.Sunday && Chance(0.3) && !await db.Logs.AnyAsync(l => l.UserId == u.Id && l.StartedAt >= d.Start() && l.StartedAt < d.AddDays(1).Start())) continue;
                var (from, to) = (d.At(_b.Open).AddMinutes(_r.Next(-8, 9)), d.At(_b.Close).AddMinutes(_r.Next(0, 20)));
                if (from > _now) continue;
                db.Attendances.Add(new Attendance { UserId = u.Id, Date = d, InAt = from, OutAt = to > _now ? null : to, Minutes = to > _now ? 0 : WorkTime.Logged(_b, from, to) });
            }
        for (var n = 0; n < 7; n++)
        {
            var kind = _b.Cars && (!_b.Motos || Chance(0.6)) ? VehicleKind.Car : VehicleKind.Moto;
            var (c, v) = Someone(kind);
            var d = today.AddDays(_r.Next(0, 4));
            var at = d.At(_b.Open).AddMinutes(30 * _r.Next(1, 8));
            if (at < _now || await db.Appointments.AnyAsync(a => a.Plate == v.Plate)) continue;
            db.Appointments.Add(new Appointment { Code = Ops.Code(), At = at, Name = c.Name, Phone = c.Phone, Plate = v.Plate, Kind = kind, Vehicle = $"{v.Make} {v.Model}", Want = One(new[] { "Bảo dưỡng định kỳ", "Kiểm tra phanh", "Thay nhớt", "Kiểm tra điều hòa" }), Online = Chance(0.6) });
            await db.SaveChangesAsync();
        }
        var old = await db.Vehicles.Where(v => v.NextDate != null).OrderBy(v => v.Id).Take(6 * (_b.Id + 1)).ToListAsync();
        foreach (var v in old.Where(_ => Chance(0.3))) v.NextDate = today.AddDays(_r.Next(-5, 14));
        await db.SaveChangesAsync();
    }

    private static List<StockItem> Items()
    {
        StockItem I(string code, string name, string cat, string unit, decimal price, decimal min, string fits = "") => new() { Code = code, Name = name, Category = cat, Unit = unit, Price = price, MinQty = min, Fits = fits };
        return
        [
            I("DM5W30", "Dầu máy 5W-30", "Dầu nhớt", "lít", 185_000, 40), I("DM10W40", "Nhớt xe máy 10W-40", "Dầu nhớt", "lít", 135_000, 25), I("DHS", "Dầu hộp số tự động", "Dầu nhớt", "lít", 260_000, 8), I("DP", "Dầu phanh DOT 4", "Dầu nhớt", "chai", 120_000, 6), I("NLM", "Nước làm mát", "Dầu nhớt", "lít", 95_000, 10),
            I("LDM", "Lọc dầu máy ô tô", "Ô tô", "cái", 165_000, 10, "Vios, City, Accent"), I("LGDC", "Lọc gió động cơ", "Ô tô", "cái", 320_000, 6), I("LGDH", "Lọc gió điều hòa", "Ô tô", "cái", 280_000, 6), I("BUGI", "Bugi ô tô", "Ô tô", "cái", 210_000, 12), I("MPT", "Má phanh trước ô tô", "Ô tô", "bộ", 950_000, 4), I("AQ60", "Ắc quy 12V 60Ah", "Ô tô", "bình", 1_850_000, 2), I("LOP", "Lốp 185/60R15", "Ô tô", "cái", 1_450_000, 6), I("GAS", "Ga lạnh R134a", "Ô tô", "kg", 420_000, 5), I("CSK", "Cao su càng A", "Ô tô", "cái", 380_000, 4),
            I("SONB", "Sơn màu pha theo mã xe", "Vật tư", "lít", 850_000, 5), I("SONL", "Sơn lót và bả", "Vật tư", "bộ", 320_000, 5), I("BONG", "Sơn bóng hai thành phần", "Vật tư", "lít", 620_000, 4), I("GIAY", "Giấy nhám, băng che", "Vật tư", "bộ", 85_000, 8), I("RUA", "Dung dịch rửa, dưỡng xe", "Vật tư", "lít", 60_000, 12),
            I("XMMP", "Má phanh đĩa xe máy", "Xe máy", "bộ", 145_000, 6), I("XMNSD", "Bộ nhông sên dĩa", "Xe máy", "bộ", 480_000, 4), I("XMLOP", "Vỏ xe máy", "Xe máy", "cái", 390_000, 6), I("XMAQ", "Ắc quy xe máy", "Xe máy", "bình", 420_000, 3), I("XMBG", "Bugi xe máy", "Xe máy", "cái", 75_000, 10), I("XMLG", "Lọc gió xe tay ga", "Xe máy", "cái", 130_000, 6), I("XMDC", "Dây curoa xe tay ga", "Xe máy", "sợi", 460_000, 3), I("XMRUA", "Dung dịch súc kim phun", "Xe máy", "chai", 95_000, 6)
        ];
    }

    private List<Operation> Operations()
    {
        OperationStep S(int seq, string name, Trade t, int minutes, decimal piece, bool check = false, bool parallel = false) => new() { Seq = seq, Name = name, Trade = t, Minutes = minutes, PieceRate = piece * 1000, NeedsCheck = check, Parallel = parallel };
        Operation O(string code, string name, VehicleKind? k, Trade t, decimal price, int wm, int im, int ik, string about, OperationStep[] steps, params (string, decimal)[] parts) => new() { Code = code, Name = name, Kind = k, Trade = t, Price = price * 1000, WarrantyMonths = wm, WarrantyKm = wm * (k == VehicleKind.Moto ? 1000 : 2000), IntervalMonths = im, IntervalKm = ik, Description = about, IsPublic = about != "", Steps = [.. steps], Parts = [.. parts.Select(p => new OperationPart { ItemId = _items[p.Item1].Id, Qty = p.Item2 })] };
        const VehicleKind C = VehicleKind.Car, M = VehicleKind.Moto;
        const Trade Me = Trade.Mechanic, El = Trade.Electric, Ti = Trade.Tire, Bo = Trade.Body, Pa = Trade.Paint, Ca = Trade.Care;
        return
        [
            O("BD05", "Bảo dưỡng 5.000 km", C, Me, 250, 1, 6, 5000, "Thay dầu máy, lọc dầu, kiểm tra 20 điểm.", [S(1, "Xả dầu, thay lọc dầu", Me, 25, 30), S(2, "Kiểm tra 20 điểm", Me, 20, 25)], ("DM5W30", 4), ("LDM", 1)),
            O("BD20", "Bảo dưỡng 20.000 km", C, Me, 650, 3, 12, 20000, "Như gói 5.000 km, thêm lọc gió, vệ sinh phanh bốn bánh, đảo lốp.", [S(1, "Xả dầu, thay lọc dầu", Me, 25, 30), S(2, "Thay lọc gió, lọc điều hòa", Me, 20, 25), S(3, "Vệ sinh phanh bốn bánh", Me, 60, 80), S(4, "Đảo lốp, cân áp suất", Ti, 25, 30, parallel: true)], ("DM5W30", 4), ("LDM", 1), ("LGDC", 1), ("LGDH", 1)),
            O("BD40", "Bảo dưỡng 40.000 km", C, Me, 1500, 3, 12, 40000, "Gói lớn: dầu hộp số, dầu phanh, nước làm mát, bugi, phanh, gầm.", [S(1, "Xả và thay các loại dầu", Me, 60, 80), S(2, "Thay bugi, lọc gió", Me, 35, 45), S(3, "Vệ sinh, cân phanh", Me, 70, 90), S(4, "Kiểm tra gầm, siết lực", Me, 40, 50, check: true), S(5, "Kiểm tra điện, xóa nhắc bảo dưỡng", El, 25, 30, parallel: true)], ("DM5W30", 4), ("LDM", 1), ("DHS", 4), ("DP", 1), ("NLM", 4), ("BUGI", 4), ("LGDC", 1)),
            O("MPT", "Thay má phanh trước ô tô", C, Me, 300, 6, 0, 0, "Thay má phanh, vệ sinh cùm phanh, xả gió.", [S(1, "Tháo bánh, thay má phanh", Me, 45, 60), S(2, "Vệ sinh cùm, tra mỡ", Me, 20, 25), S(3, "Chạy thử phanh", Me, 15, 20, check: true)], ("MPT", 1), ("DP", 1)),
            O("CSK", "Thay cao su càng A", C, Me, 600, 6, 0, 0, "", [S(1, "Hạ càng, ép cao su", Me, 110, 140), S(2, "Lắp lại, siết lực", Me, 40, 50, check: true)], ("CSK", 2)),
            O("GDX", "Cân chỉnh góc đặt bánh xe", C, Ti, 450, 1, 0, 0, "Đo và chỉnh góc đặt bốn bánh khi xe lệch lái, mòn lốp không đều.", [S(1, "Đo góc đặt", Ti, 20, 30), S(2, "Chỉnh thước lái", Ti, 30, 50)]),
            O("LOP2", "Thay cặp lốp ô tô", C, Ti, 200, 12, 0, 0, "Thay hai lốp, cân bằng động.", [S(1, "Tháo lắp lốp", Ti, 30, 40), S(2, "Cân bằng động", Ti, 20, 30)], ("LOP", 2)),
            O("AQ", "Thay ắc quy ô tô", C, El, 120, 12, 0, 0, "Đo bình cũ, thay bình, kiểm tra dòng sạc.", [S(1, "Thay bình, đo dòng sạc", El, 25, 35)], ("AQ60", 1)),
            O("GAS", "Vệ sinh, nạp ga điều hòa", C, El, 450, 3, 12, 0, "Vệ sinh giàn lạnh nội soi, hút chân không, nạp ga.", [S(1, "Vệ sinh giàn lạnh", El, 50, 70), S(2, "Hút chân không, thử kín", El, 40, 45), S(3, "Nạp ga, đo nhiệt cửa gió", El, 20, 30)], ("GAS", 1), ("LGDH", 1)),
            O("LOI", "Đọc lỗi, chẩn đoán điện", C, El, 250, 0, 0, 0, "Đọc lỗi bằng máy, chạy thử, báo nguyên nhân.", [S(1, "Đọc lỗi, chạy thử", El, 40, 60)]),
            O("GOCUA", "Gò phục hồi cánh cửa", C, Bo, 900, 12, 0, 0, "", [S(1, "Tháo tapi, tay cửa", Bo, 40, 50), S(2, "Gò nắn, kéo tôn", Bo, 150, 220), S(3, "Chạy thử, đo lại độ dày", Bo, 25, 30, check: true)], ("GIAY", 1)),
            O("SON1", "Sơn một tấm", C, Pa, 1200, 12, 0, 0, "Sơn một tấm thân xe theo mã màu, sấy trong buồng kín.", [S(1, "Chà nhám, bả matit", Pa, 90, 120), S(2, "Phun lót, sấy", Pa, 60, 80), S(3, "Phun màu và bóng", Pa, 75, 130), S(4, "Sấy buồng sơn", Pa, 60, 30), S(5, "Đánh bóng, nghiệm thu màu", Pa, 50, 70, check: true)], ("SONB", 0.5m), ("SONL", 1), ("BONG", 0.5m), ("GIAY", 1)),
            O("CAN", "Phục hồi và sơn cản trước", C, Bo, 1600, 12, 0, 0, "Hàn nhựa, tạo hình và sơn lại cản trước.", [S(1, "Tháo cản", Bo, 35, 45), S(2, "Hàn nhựa, tạo hình", Bo, 100, 150), S(3, "Phun lót, màu, bóng", Pa, 120, 180), S(4, "Lắp cản, canh khe", Bo, 40, 55, check: true)], ("SONB", 0.6m), ("SONL", 1), ("BONG", 0.6m), ("GIAY", 1)),
            O("NTH", "Vệ sinh nội thất ô tô", C, Ca, 900, 0, 0, 0, "Giặt ghế, trần, thảm, khử mùi.", [S(1, "Hút bụi, tháo ghế", Ca, 45, 50), S(2, "Giặt ghế, trần, thảm", Ca, 100, 110), S(3, "Sấy khô, khử mùi", Ca, 50, 40)], ("RUA", 2)),
            O("RUAX", "Rửa xe, hút bụi", C, Ca, 90, 0, 0, 0, "", [S(1, "Rửa thân xe, hút bụi", Ca, 30, 25)], ("RUA", 0.2m)),
            O("XMNH", "Thay nhớt xe máy", M, Me, 20, 0, 2, 1500, "Thay nhớt, kiểm tra phanh, lốp, đèn.", [S(1, "Xả và thay nhớt", Me, 10, 8), S(2, "Kiểm tra nhanh", Me, 5, 4)], ("DM10W40", 0.8m)),
            O("XMBD", "Bảo dưỡng toàn bộ xe máy", M, Me, 250, 1, 6, 5000, "Vệ sinh phanh, lọc gió, bugi, tăng sên, siết ốc toàn xe.", [S(1, "Vệ sinh phanh, lọc gió", Me, 30, 30), S(2, "Kiểm tra bugi, điện", El, 20, 20), S(3, "Tăng sên, siết ốc", Me, 20, 20), S(4, "Rửa xe", Ca, 15, 10)], ("DM10W40", 0.8m), ("XMBG", 1)),
            O("XMMP", "Thay má phanh xe máy", M, Me, 50, 3, 0, 0, "Thay má phanh đĩa, vệ sinh heo dầu.", [S(1, "Thay má phanh", Me, 20, 18), S(2, "Chạy thử phanh", Me, 5, 5)], ("XMMP", 1)),
            O("XMNSD", "Thay nhông sên dĩa", M, Me, 80, 6, 0, 0, "Thay trọn bộ, canh thẳng bánh.", [S(1, "Thay nhông sên dĩa", Me, 40, 35), S(2, "Canh bánh, tăng sên", Me, 15, 12)], ("XMNSD", 1)),
            O("XMLOP", "Thay vỏ xe máy", M, Ti, 40, 6, 0, 0, "Thay vỏ, kiểm tra ruột và vành.", [S(1, "Thay vỏ, bơm", Ti, 20, 18)], ("XMLOP", 1)),
            O("XMKP", "Vệ sinh kim phun, họng ga", M, Me, 180, 1, 0, 0, "Súc kim phun, vệ sinh họng ga, chỉnh lại ga nền.", [S(1, "Tháo và súc kim phun", Me, 40, 45), S(2, "Lắp, chỉnh ga nền", Me, 20, 22, check: true)], ("XMRUA", 1)),
            O("XMNOI", "Vệ sinh nồi xe tay ga", M, Me, 150, 1, 0, 0, "Vệ sinh nồi trước, nồi sau, thay dây curoa khi mòn.", [S(1, "Tháo, vệ sinh nồi", Me, 45, 45), S(2, "Lắp lại, chạy thử", Me, 20, 20)], ("XMDC", 1), ("XMLG", 1)),
            O("XMAQ", "Thay ắc quy xe máy", M, El, 30, 6, 0, 0, "Đo bình, thay bình, kiểm tra sạc.", [S(1, "Thay bình, đo sạc", El, 12, 12)], ("XMAQ", 1))
        ];
    }
}
