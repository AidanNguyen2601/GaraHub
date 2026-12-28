using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;

namespace Gara.Api.Data;

/// <summary>
/// Phần dữ liệu mẫu cho các tính năng ngoài luồng sửa xe chính: công thợ, công nợ, chăm sóc khách, kho,
/// lệnh hủy, phiếu cọc và phiếu hủy, phân quyền, dashboard, giao diện, nhật ký đăng nhập.
/// Đi qua đúng nghiệp vụ (Ops) khi có, để nhật ký thao tác và số liệu khớp nhau.
/// </summary>
public partial class Demo
{
    /// <summary>Làm thử, lỗi nghiệp vụ thì bỏ qua: dữ liệu mẫu không được làm hỏng lần khởi động.</summary>
    private async Task Try(string what, Func<Task> act)
    {
        try { await act(); }
        catch (AppError e) { db.ChangeTracker.Clear(); log.LogDebug("Bỏ phần mẫu {What}: {Message}", what, e.Message); }
    }
    /// <summary>Mốc giờ trong ngày làm việc gần nhất đã qua, không vượt hiện tại.</summary>
    private DateTimeOffset Ago(int days, int hour, int minute = 0)
    {
        var t = DateOnly.FromDateTime(_now.Local()).AddDays(-days).At(new TimeOnly(hour, 0).Add(TimeSpan.FromMinutes(minute)));
        return t > _now ? _now.AddMinutes(-5) : t;
    }

    private async Task Extras(int i, string lead, string desk, int insurer, int fleet)
    {
        db.ChangeTracker.Clear();
        var today = DateOnly.FromDateTime(_now.Local());
        var month = new DateOnly(today.Year, today.Month, 1);
        var techs = _u.Values.Where(u => u.Role == Role.Technician && u.BranchIds[0] == _b.Id).ToList();
        var store = await db.Warehouses.Select(w => w.Id).FirstAsync();

        // Công thợ: thưởng, phạt trong tháng.
        await Try("thưởng phạt", () => At(Ago(1, 16, 30), "ketoan", () =>
        {
            db.Adjusts.Add(new PayAdjust { UserId = techs[0].Id, Month = month, Amount = 300_000, Note = "Khách khen làm kỹ, đúng hẹn", ById = _u["ketoan"].Id });
            _ops.Log("Thưởng, phạt thợ", $"{techs[0].FullName}: {300_000m.Vnd()}. Khách khen làm kỹ, đúng hẹn");
            if (techs.Count > 1)
            {
                db.Adjusts.Add(new PayAdjust { UserId = techs[1].Id, Month = month, Amount = -100_000, Note = "Quên tắt đồng hồ hai lần", ById = _u["ketoan"].Id });
                _ops.Log("Thưởng, phạt thợ", $"{techs[1].FullName}: {(-100_000m).Vnd()}. Quên tắt đồng hồ hai lần");
            }
            return Task.CompletedTask;
        }));

        // Công nợ: thu một phần nợ của công ty có xe và của bảo hiểm.
        foreach (var (partner, share) in new[] { (fleet, 0.5m), (insurer, 0.4m) })
            await Try("thu nợ", () => At(Ago(1, 10, 15), "ketoan", async () =>
            {
                await _ops.LockPartner(partner);
                var debt = await _ops.Debt(partner);
                if (debt <= 0) return;
                var amount = (debt * share).Thousand();
                db.PartnerReceipts.Add(new PartnerReceipt { PartnerId = partner, Date = Clock.Today, Amount = amount, Method = PayMethod.Transfer, Note = "Chuyển khoản theo bảng kê tháng", UserId = _me.Id, At = Clock.UtcNow });
                _ops.Log("Thu nợ đối tác", $"{(await db.Partners.FindAsync(partner))?.Name}: {amount.Vnd()}");
            }));

        // Chăm sóc khách: gọi nhắc xe đến hạn bảo dưỡng.
        var due = await db.Vehicles.Where(v => v.NextDate != null && v.NextDate <= today.AddDays(14)).OrderBy(v => v.NextDate).Take(3).ToListAsync();
        string[] said = ["Khách hẹn mang xe tới tuần sau", "Không nghe máy, gọi lại", "Khách đã bảo dưỡng ở nơi khác"];
        for (var n = 0; n < due.Count; n++)
        {
            var (v, result) = (due[n], said[n]);
            await Try("gọi nhắc", () => At(Ago(0, 9, 10 + n * 7), desk, async () =>
            {
                db.Calls.Add(new CareCall { VehicleId = v.Id, At = Clock.UtcNow, UserId = _me.Id, Result = result, Again = result.StartsWith("Không") ? today.AddDays(2) : null });
                _ops.Log("Ghi cuộc gọi nhắc", $"{v.Plate}: {result}");
                await Task.CompletedTask;
            }));
        }

        // Lịch hẹn đã qua: khách không đến, khách hủy.
        foreach (var (days, status) in new[] { (2, AppointmentStatus.NoShow), (1, AppointmentStatus.Cancelled) })
        {
            var (c, v) = Someone(_b.Cars ? VehicleKind.Car : VehicleKind.Moto);
            await Try("lịch hẹn cũ", () => At(Ago(days, 15), desk, async () =>
            {
                var a = new Appointment { Code = Ops.Code(), At = Ago(days, 10), Name = c.Name, Phone = c.Phone, Plate = v.Plate, Kind = v.Kind, Vehicle = $"{v.Make} {v.Model}", Want = "Bảo dưỡng định kỳ", Online = true, Status = status };
                db.Appointments.Add(a);
                _ops.Log(status == AppointmentStatus.NoShow ? "Lịch hẹn: khách không đến" : "Hủy lịch hẹn", $"{a.Code}: {a.Name}, {a.Plate}");
                await Task.CompletedTask;
            }));
        }

        // Đánh giá: trả lời phần lớn, chừa một đánh giá thấp chưa trả lời để trang Hôm nay có việc.
        var reviews = await db.Feedbacks.Where(f => f.Reply == "").OrderBy(f => f.Id).ToListAsync();
        var keep = reviews.FirstOrDefault(f => f.Score <= 3);
        foreach (var f in reviews.Where(f => f != keep).Take(6))
            await Try("trả lời đánh giá", () => At(f.At.AddHours(2) > _now ? _now : f.At.AddHours(2), desk, async () =>
            {
                var x = await db.Feedbacks.FirstAsync(y => y.Id == f.Id);
                x.Reply = x.Score >= 5 ? "Cảm ơn anh chị đã tin tưởng gara." : "Gara ghi nhận góp ý, lần sau sẽ báo trước nếu trễ hẹn.";
                _ops.Log("Trả lời đánh giá", $"{await db.Jobs.Where(j => j.Id == x.JobId).Select(j => j.Code).FirstAsync()}: {x.Score} sao. {x.Reply}");
            }));

        // Yêu cầu của thợ: thêm một yêu cầu xin phụ tùng; nhận một, từ chối một, chừa lại một chờ trả lời.
        var running = await db.Steps.Where(s => s.Status == StepStatus.Working || s.Status == StepStatus.Paused).Include(s => s.Workers).OrderBy(s => s.Id).FirstOrDefaultAsync();
        if (running?.Workers.FirstOrDefault() is { } w && _items.TryGetValue(_b.Motos && !_b.Cars ? "XMBG" : "BUGI", out var part))
        {
            db.Asks.Add(new Ask { Kind = AskKind.Part, StepId = running.Id, UserId = w.UserId, ItemId = part.Id, Qty = 1, Text = "Xin thêm một bugi, cái cũ nứt sứ", At = _now.AddMinutes(-20) });
            await db.SaveChangesAsync();
        }
        var asks = await db.Asks.Where(a => a.Status == AskStatus.Open).OrderBy(a => a.Id).ToListAsync();
        for (var n = 0; n < asks.Count - 1 && n < 2; n++)
        {
            var (a, yes) = (asks[n], n == 0);
            await Try("trả lời yêu cầu", () => At(a.At.AddMinutes(15) > _now ? _now : a.At.AddMinutes(15), lead, async () =>
            {
                var x = await db.Asks.FirstAsync(y => y.Id == a.Id);
                (x.Status, x.Reply, x.DoneBy) = (yes ? AskStatus.Done : AskStatus.Refused, yes ? "Đã báo cố vấn thêm vào báo giá" : "Chưa cần thay, theo dõi lần sau", _me.Name);
                _ops.Log(yes ? "Nhận yêu cầu của thợ" : "Từ chối yêu cầu của thợ", $"{await db.Steps.Where(s => s.Id == x.StepId).Select(s => s.Job!.Code).FirstAsync()}: {x.Text.Cut(120)}. {x.Reply}");
            }));
        }

        // Kho: xuất dùng cho xưởng, hủy hàng hỏng, kiểm kê lệch một mặt hàng.
        var stock = await db.Balances.Where(b => b.WarehouseId == store && b.Qty >= 4).Include(b => b.Item).OrderBy(b => b.Item!.Code).ToListAsync();
        if (stock.FirstOrDefault(b => b.Item!.Category == "Vật tư") is { } use)
            await Try("xuất dùng", () => At(Ago(2, 8, 20), "kho", () => _ops.Take(store, MoveKind.Issue, [new(use.ItemId, 1)], "Dùng chung cho xưởng trong tuần")));
        if (stock.FirstOrDefault(b => b.Item!.Category == "Dầu nhớt") is { } bad)
            await Try("hủy hàng", () => At(Ago(1, 8, 40), "kho", () => _ops.Take(store, MoveKind.Waste, [new(bad.ItemId, 1)], "Can bị móp, rò rỉ")));
        if (stock.Skip(2).FirstOrDefault() is { } counted)
            await Try("kiểm kê", () => At(Ago(0, 7, 50), "kho", async () => { await _ops.CountStock(store, [new(counted.ItemId, counted.Qty - 1)], "Kiểm kê đầu ngày"); }));

        // Mua hàng: một đơn lớn chờ quản lý duyệt.
        var supplier = await db.Partners.Where(p => p.Kind == PartnerKind.Supplier).Select(p => p.Id).FirstAsync();
        var buy = _items.Values.Where(x => i == 2 ? x.Category == "Xe máy" : x.Category is "Ô tô" or "Dầu nhớt").Take(4).ToList();
        await Try("đơn chờ duyệt", () => At(Ago(0, 8, 5), "kho", async () =>
        {
            var p = new Purchase { Code = await _ops.Number("DM"), SupplierId = supplier, WarehouseId = store, Date = Clock.Today, Status = PurchaseStatus.Pending, UserId = _me.Id, Note = "Nhập hàng cho tuần tới", Lines = buy.Select(x => new PurchaseLine { ItemId = x.Id, Qty = Math.Ceiling(x.MinQty * 4), Price = (x.Price / 1.08m * 0.68m).Thousand() }).ToList() };
            db.Purchases.Add(p);
            _ops.Log("Lập đơn mua", $"{p.Code}: {p.Lines.Sum(l => l.Qty * l.Price).Vnd()}, chờ duyệt");
        }));

        // Tiền và lệnh: đặt cọc, một phiếu ghi nhầm bị hủy, một lệnh khách không đồng ý báo giá.
        var open = await db.Jobs.Where(j => j.Status == JobStatus.Working || j.Status == JobStatus.Checking).OrderBy(j => j.Id).Select(j => j.Id).Take(2).ToListAsync();
        if (open.Count > 0)
            await Try("đặt cọc", () => At(_now.AddMinutes(-40), "thungan", () => _ops.Pay(open[0], PayKind.Deposit, PayMethod.Transfer, 500_000, null, "Khách chuyển khoản đặt cọc")));
        if (open.Count > 1)
            await Try("phiếu hủy", async () =>
            {
                Payment p = null!;
                await At(_now.AddMinutes(-30), "thungan", async () => p = await _ops.Pay(open[1], PayKind.Deposit, PayMethod.Cash, 200_000, null, null));
                await At(_now.AddMinutes(-25), "thungan", () => _ops.VoidPayment(p.Id, "Ghi nhầm lệnh, khách chưa trả"));
            });
        var waiting = await db.Jobs.Where(j => j.Status == JobStatus.Quoted || j.Status == JobStatus.Received).OrderByDescending(j => j.Id).Select(j => j.Id).FirstOrDefaultAsync();
        if (waiting != 0 && await db.Jobs.CountAsync(j => j.Status == JobStatus.Quoted || j.Status == JobStatus.Received) > 1)
            await Try("hủy lệnh", () => At(_now.AddMinutes(-15), desk, () => _ops.Cancel(waiting, "Khách không đồng ý báo giá, lấy xe về")));
        Clock.Freeze(null);
    }

    /// <summary>Phân quyền, dashboard, giao diện và nhật ký đăng nhập mẫu cho toàn chuỗi.</summary>
    private async Task Showcase(Branch[] bs)
    {
        db.ChangeTracker.Clear();
        db.At = bs[0].Id;
        _ops = new Ops(db, _me);
        var sys = await db.PermGroups.Where(g => g.System != null).ToDictionaryAsync(g => g.System!.Value);
        var keys = Perms.Keys.Order().ToList();

        // Nhóm quyền mẫu.
        PermGroup G(string name, string note, IEnumerable<string> grants) => db.PermGroups.Add(new PermGroup { Name = name, Note = note, Grants = [.. grants.Distinct().Order()], Seen = keys }).Entity;
        var intern = G("Cố vấn thực tập", "Nhận xe, báo giá; chỉ thấy lệnh mình nhận, không hủy lệnh, không thấy doanh thu",
            sys[Role.Advisor].Grants.Except(["data.alljobs", "jobs.cancel", "appointments.edit"]));
        var audit = G("Kiểm soát nội bộ", "Chỉ xem: lệnh, tiền, kho, báo cáo và nhật ký; không sửa được gì",
            keys.Where(k => k.EndsWith(".view") || k is "reports.dynamic" or "shop.logs" or "partners.debt" or "data.alljobs" or "data.price" or "data.cost" or "data.revenue").Except(["users.edit"]));
        var lead = G("Trưởng xưởng", "Quản đốc kèm xem báo cáo chuẩn và sửa dashboard dùng chung",
            sys[Role.Foreman].Grants.Concat(["reports.view", "reports.dynamic", "dashboards.edit"]));
        await db.SaveChangesAsync();
        async Task Assign(string user, List<int> groups, List<string>? grants = null, List<string>? denies = null)
        {
            var u = await db.Users.FirstAsync(x => x.UserName == user);
            (u.GroupIds, u.Grants, u.Denies) = (groups, grants ?? [], denies ?? []);
        }
        await Assign("covantap", [intern.Id]);
        await Assign("kiemsoat", [audit.Id]);
        await Assign("quandoc", [lead.Id]);
        // Quyền riêng từng người: thợ cả được kiểm tra cuối; một cố vấn bị bỏ quyền hủy lệnh.
        await Assign("tho1", [sys[Role.Technician].Id], grants: ["shop.check"]);
        await Assign("covan2", [sys[Role.Advisor].Id], denies: ["jobs.cancel"]);
        await db.SaveChangesAsync();
        Clock.Freeze(_now.AddMinutes(-3));
        _me.User = await db.Users.FirstAsync(u => u.UserName == "admin"); _me.Perms = [.. keys];
        await _ops.Run(() =>
        {
            foreach (var g in new[] { intern, audit, lead }) _ops.Log("Thêm nhóm quyền", $"{g.Name}: {g.Grants.Count} quyền", "", g.Name);
            _ops.Log("Sửa tài khoản", "tho1: Nguyễn Văn Long", "Grants: (trống) → shop.check", "tho1");
            _ops.Log("Sửa tài khoản", "covan2: Đỗ Thị Yến", "Denies: (trống) → jobs.cancel", "covan2");
            return Task.CompletedTask;
        });

        // Dashboard mẫu: hai dashboard dùng chung, vài dashboard riêng.
        var ds = await db.Datasets.ToDictionaryAsync(d => d.Name, d => d.Id);
        int D(string name) => ds.GetValueOrDefault(name);
        object W(string id, string type, int w, int h, object? config = null, string? title = null) => new { id, type, w, h, config = config ?? new { }, title };
        async Task Board(string name, int? user, int order, params object[] widgets)
        {
            db.Dashboards.Add(new Dashboard { Name = name, UserId = user, SortOrder = order, UpdatedAt = _now, Widgets = JsonSerializer.Serialize(widgets, ReportDb.Json) });
            await db.SaveChangesAsync();
        }
        var who = await db.Users.ToDictionaryAsync(u => u.UserName, u => u.Id);
        await Board("Điều hành xưởng", null, 1,
            W("a", "flow", 4, 1), W("b", "stat", 1, 1, new { metric = "late" }), W("c", "stat", 1, 1, new { metric = "unassigned" }), W("d", "stat", 1, 1, new { metric = "checks" }), W("e", "stat", 1, 1, new { metric = "delivered" }),
            W("f", "due", 2, 3), W("g", "report", 2, 3, new { dataset = D("Xe đang trong xưởng theo trạng thái"), view = "chart" }),
            W("h", "note", 4, 1, new { text = "Mục tiêu tuần: không quá 2 xe trễ hẹn mỗi ngày. Xe trễ phải gọi báo khách trước giờ hẹn 1 tiếng." }, "Thông báo"));
        await Board("Doanh thu và tiền", null, 2,
            W("a", "stat", 1, 1, new { metric = "revenue" }), W("b", "stat", 1, 1, new { metric = "collected" }), W("c", "service", 2, 1, new { days = 30 }),
            W("d", "report", 4, 2, new { dataset = D("Doanh thu theo ngày"), view = "chart", defs = new { from = "-29d" } }),
            W("e", "report", 2, 3, new { dataset = D("Tiền thu theo hình thức"), view = "chart", defs = new { from = "month" } }), W("f", "report", 2, 3, new { dataset = D("Doanh thu theo cố vấn"), view = "chart" }));
        await Board("Kho của tôi", who["kho"], 1,
            W("a", "stat", 1, 1, new { metric = "issue" }), W("b", "stat", 1, 1, new { metric = "lowStock" }), W("c", "stat", 1, 1, new { metric = "purchases" }), W("d", "stat", 1, 1, new { metric = "asks" }),
            W("e", "report", 4, 3, new { dataset = D("Phụ tùng dưới mức tối thiểu"), view = "table" }));
        await Board("Của tôi", who["quanly"], 1,
            W("a", "stat", 1, 1, new { metric = "late" }), W("b", "stat", 1, 1, new { metric = "quotes" }), W("c", "stat", 1, 1, new { metric = "revenue" }), W("d", "stat", 1, 1, new { metric = "purchases" }),
            W("e", "report", 2, 3, new { dataset = D("Khách hàng mang lại doanh thu cao nhất"), view = "table" }), W("f", "appts", 2, 3));

        // Giao diện riêng của vài người, để thấy cài đặt lưu theo tài khoản.
        async Task Look(string user, object prefs) { var u = await db.Users.FirstAsync(x => x.UserName == user); u.Prefs = JsonSerializer.Serialize(prefs, ReportDb.Json); }
        await Look("ketoan", new { theme = new { mode = "dark", color = "#0F7C8C" }, pageSize = 100 });
        await Look("quandoc", new { theme = new { menu = "top", dense = true }, pageSize = 20 });
        await Look("covan", new { theme = new { color = "#1E8A5A", size = 16 } });
        await Look("kho", new { theme = new { menu = "bottom", size = 17 } });
        await Look("kiemsoat", new { theme = new { mode = "auto", font = "system" }, lang = "en" });
        await db.SaveChangesAsync();

        // Lịch sử đăng nhập vài ngày gần đây, kèm hai lần sai mật khẩu.
        var users = await db.Users.Where(u => u.UserName != "admin").ToListAsync();
        for (var d = 3; d >= 0; d--)
            foreach (var u in users.Where(_ => Chance(0.55)))
            {
                var at = Ago(d, 7, _r.Next(15, 75));
                db.Audit.Add(new AuditLog { BranchId = u.BranchIds.FirstOrDefault(bs[0].Id), UserId = u.Id, At = at, Kind = "Login", Action = "Đăng nhập", Ref = u.UserName, Detail = $"{u.FullName} ({u.UserName})", Ip = $"192.168.1.{_r.Next(20, 90)}" });
            }
        var tho = users.First(u => u.UserName == "tho3");
        foreach (var m in new[] { 2, 3 }) db.Audit.Add(new AuditLog { BranchId = tho.BranchIds[0], UserId = tho.Id, At = Ago(0, 7, m), Kind = "Login", Action = "Đăng nhập sai mật khẩu", Ref = tho.UserName, Detail = $"{tho.FullName} ({tho.UserName})", Ip = "192.168.1.57" });
        db.Audit.Add(new AuditLog { BranchId = bs[0].Id, At = Ago(1, 22, 14), Kind = "Login", Action = "Đăng nhập sai tên", Ref = "administrator", Detail = "Tên đăng nhập không tồn tại: administrator", Ip = "203.0.113.45" });
        await db.SaveChangesAsync();
        Clock.Freeze(null);
    }
}
