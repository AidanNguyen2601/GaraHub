using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Gara.Api.Core;
using Gara.Api.Data;
using Xunit;

namespace Gara.Tests;

/// <summary>Chi nhánh trong dữ liệu mẫu: 1 Thủ Đức (ô tô, xe máy), 2 Tân Bình (ô tô), 3 Biên Hòa (xe máy).</summary>
public class GaraTests(App app) : IClassFixture<App>
{
    private static int _n = 100;
    private static string Plate() => $"99A{++_n + 10000}";
    /// <summary>Một mốc giờ làm việc trong quá khứ gần, để cộng trừ phút không dính giờ nghỉ.</summary>
    private static DateTimeOffset Morning(int daysAgo = 0) => Clock.Today.AddDays(-daysAgo).At(new(8, 0));

    private async Task<int> Op(string code) { using var s = app.Services.CreateScope(); return await s.ServiceProvider.GetRequiredService<GaraDb>().Operations.Where(o => o.Code == code).Select(o => o.Id).FirstAsync(); }
    private async Task<int> UserId(string name) { using var s = app.Services.CreateScope(); return await s.ServiceProvider.GetRequiredService<GaraDb>().Users.Where(u => u.UserName == name).Select(u => u.Id).FirstAsync(); }
    private static object Body(string plate, string kind, params object[] lines) => new { customer = new { name = "Khách thử", phone = $"098{_n:0000000}" }, vehicle = new { plate, kind, make = "Honda", model = "Thử", km = 10000 }, promisedAt = DateTimeOffset.UtcNow.AddHours(6), symptoms = "Thử", fuel = 4, lines };
    private async Task<int> NewJob(string kind, params string[] ops)
    {
        var lines = new List<object>();
        foreach (var o in ops) lines.Add(new { operationId = await Op(o) });
        return (await (await app.As("covan")).Post("/jobs", Body(Plate(), kind, [.. lines]))).Id();
    }
    private static List<JsonElement> Arr(JsonElement e, string p) => [.. e.GetProperty(p).EnumerateArray()];
    private async Task<JsonElement> Job(int id) => await (await app.As("covan")).Get($"/jobs/{id}");
    private static List<JsonElement> Steps(JsonElement job) => [.. Arr(job, "lines").SelectMany(l => Arr(l, "steps"))];
    private async Task Approve(int id, params int[] not)
    {
        var c = await app.As("covan");
        await c.Post($"/jobs/{id}/quote");
        await c.Post($"/jobs/{id}/decide", new { yes = Arr(await Job(id), "lines").Where(l => l.Str("state") == "Proposed" && !not.Contains(l.Id())).Select(l => l.Id()), no = not });
    }
    private async Task IssueAll(int id)
    {
        var kho = await app.As("kho", 1);
        var lines = Arr(await Job(id), "lines").Where(l => l.Str("state") == "Approved").SelectMany(l => Arr(l, "parts")).Where(p => p.Num("issued") < p.Num("qty")).Select(p => new { itemId = p.Id(), qty = p.Num("qty") - p.Num("issued") }).ToList();
        if (lines.Count > 0) await kho.Post($"/jobs/{id}/issue", new { warehouseId = (await kho.Get("/warehouses"))[0].Id(), lines });
    }
    /// <summary>Một thợ làm hết các công đoạn, mỗi công đoạn đúng số phút định mức.</summary>
    private async Task WorkAll(int id, string tech, DateTimeOffset from)
    {
        var uid = await UserId(tech);
        foreach (var s in Steps(await Job(id)).Where(s => s.Str("status") != "Done"))
        {
            var (sid, m) = (s.Id(), s.GetProperty("minutes").GetInt32());
            await app.Do("quandoc", 1, async (o, _) => { if (Arr(s, "workers").Count == 0) await o.Assign(sid, [new(uid)], null, null); }, from);
            await app.Do(tech, 1, (o, _) => o.Start(sid), from);
            from = from.AddMinutes(m);
            await app.Do(tech, 1, (o, _) => o.Finish(sid, null), from);
            if (s.GetProperty("needsCheck").GetBoolean()) await app.Do("quandoc", 1, (o, _) => o.CheckStep(sid, true, null), from);
        }
    }

    [Fact]
    public async Task Tron_mot_luot_sua_tu_nhan_xe_den_giao()
    {
        var id = await NewJob("Car", "BD20", "GDX");
        var c = await app.As("covan");
        var j = await Job(id);
        Assert.Equal("Received", j.Str("status"));
        Assert.Empty(Steps(j)); // chưa duyệt thì chưa có việc cho thợ
        var gdx = Arr(j, "lines")[1].Id();
        await Approve(id, gdx);
        j = await Job(id);
        Assert.Equal("Working", j.Str("status"));
        Assert.Equal(4, Steps(j).Count);
        // 650.000 công + 4 lít dầu 740.000 + lọc dầu 165.000 + lọc gió 320.000 + lọc điều hòa 280.000
        Assert.Equal(2_155_000, j.GetProperty("sums").Num("customer"));
        await (await app.As("quandoc")).Fail($"/jobs/{id}/check", new { pass = true }, HttpStatusCode.BadRequest, "chưa xong hết");
        await WorkAll(id, "tho1", Morning());
        Assert.Equal("Checking", (await Job(id)).Str("status"));
        await (await app.As("quandoc")).Fail($"/jobs/{id}/check", new { pass = true }, HttpStatusCode.BadRequest, "Chưa xuất đủ");
        await IssueAll(id);
        await (await app.As("quandoc")).Post($"/jobs/{id}/check", new { pass = true });
        await c.Fail($"/jobs/{id}/deliver", null, HttpStatusCode.BadRequest, "còn phải trả");
        var till = await app.As("thungan", 1);
        await till.Fail($"/jobs/{id}/pay", new { kind = "Payment", method = "Cash", amount = 2_155_001 }, HttpStatusCode.BadRequest, "chỉ còn phải trả");
        await till.Post($"/jobs/{id}/pay", new { kind = "Payment", method = "Cash", amount = 2_155_000 });
        await c.Post($"/jobs/{id}/deliver");
        j = await Job(id);
        Assert.Equal("Delivered", j.Str("status"));
        var inv = await till.Get($"/invoices/{Arr(j, "invoices").Single().Id()}");
        Assert.Equal((2_155_000m, 8m, 1_995_370m, 159_630m), (inv.Num("total"), inv.Num("taxPercent"), inv.Num("net"), inv.Num("tax")));
        Assert.Equal(inv.Num("total"), Arr(inv, "lines").Sum(l => l.Num("amount")));
        // Thợ 1 ăn 30% tiền công trước thuế: 650.000 / 1,08 × 30%, chia theo phút từng công đoạn.
        using var s = app.Services.CreateScope();
        var db = s.ServiceProvider.GetRequiredService<GaraDb>(); db.At = 1;
        var pay = await db.Earnings.Where(e => e.Step!.JobId == id).ToListAsync();
        Assert.Equal(4, pay.Count);
        Assert.InRange(pay.Sum(e => e.Amount), 180_554, 180_557);
        Assert.Equal(130, pay.Sum(e => e.StdMinutes));
        Assert.Equal(Clock.Today.AddMonths(12), (await db.Vehicles.FirstAsync(v => v.Id == j.GetProperty("vehicle").Id())).NextDate);
    }

    [Fact]
    public async Task Mot_tho_chi_chay_mot_dong_ho_ke_ca_bam_cung_luc()
    {
        var (a, b) = (await NewJob("Moto", "XMMP"), await NewJob("Moto", "XMNSD"));
        await Approve(a); await Approve(b);
        var (sa, sb) = (Steps(await Job(a))[0].Id(), Steps(await Job(b))[0].Id());
        var t = await app.As("tho2");
        var r = await Task.WhenAll(new[] { sa, sb, sa, sb }.Select(x => t.PostAsync($"/api/steps/{x}/start", null)));
        Assert.Equal(1, r.Count(x => x.IsSuccessStatusCode));
        using (var s = app.Services.CreateScope())
        {
            var db = s.ServiceProvider.GetRequiredService<GaraDb>(); db.At = 1; var uid = await UserId("tho2");
            Assert.Equal(1, await db.Logs.CountAsync(l => l.UserId == uid && l.EndedAt == null));
        }
        // Chuyển việc: dừng việc cũ, ghi lý do, chạy việc mới.
        var other = (await t.Get("/my/steps")).GetProperty("mine")[0].GetProperty("step").Id() == sa ? sb : sa;
        await t.Fail($"/steps/{other}/start", null, HttpStatusCode.BadRequest, "Dừng việc đó trước");
        await t.Post($"/steps/{other}/start?switching=true");
        var left = Steps(await Job(other == sa ? b : a))[0];
        Assert.Equal(("Paused", "Switch"), (left.Str("status"), left.Str("reason")));
        await t.Post("/my/out");
        Assert.Equal("Closing", Steps(await Job(other == sa ? a : b))[0].Str("reason"));
    }

    [Fact]
    public async Task Cong_doan_theo_thu_tu_song_song_va_dung_to()
    {
        var id = await NewJob("Car", "BD20");
        await Approve(id);
        var s = Steps(await Job(id));
        var t = await app.As("tho4");
        await t.Fail($"/steps/{s[1].Id()}/start", null, HttpStatusCode.BadRequest, "Chờ công đoạn trước");
        await t.Post($"/steps/{s[3].Id()}/start"); // đảo lốp làm song song được, tự nhận việc
        await (await app.As("tho2")).Fail($"/steps/{s[3].Id()}/start", null, HttpStatusCode.BadRequest, "giao cho thợ khác");
        await (await app.As("tho5")).Fail($"/steps/{s[0].Id()}/claim", null, HttpStatusCode.BadRequest, "không thuộc tổ");
        await t.Post($"/steps/{s[3].Id()}/pause?reason=Parts");
        await (await app.As("quandoc")).Fail($"/steps/{s[0].Id()}/assign", new { workers = new[] { new { userId = await UserId("tho1"), share = 60 }, new { userId = await UserId("tho2"), share = 30 } } }, HttpStatusCode.BadRequest, "đủ 100%");
        await (await app.As("quandoc")).Fail($"/steps/{s[0].Id()}/assign", new { workers = new[] { new { userId = await UserId("tho9"), share = 100 } } }, HttpStatusCode.BadRequest, "không thuộc chi nhánh");
        await t.Fail($"/steps/{s[0].Id()}/assign", new { }, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Gio_cong_tru_nghi_trua_va_dong_ho_quen_tat_tu_dung()
    {
        var id = await NewJob("Car", "CSK");
        await Approve(id);
        var s = Steps(await Job(id));
        var uid = await UserId("tho3");
        await app.Do("quandoc", 1, (o, _) => o.Assign(s[0].Id(), [new(uid)], null, null));
        var d = Clock.Today.AddDays(-40); // ngày không có dữ liệu mẫu
        await app.Do("tho3", 1, (o, _) => o.Start(s[0].Id()), d.At(new(11, 0)));
        await app.Do("tho3", 1, (o, _) => o.Pause(s[0].Id(), PauseReason.Customer), d.At(new(13, 30))); // 150 phút, nghỉ trưa 90
        Assert.Equal(60, Steps(await Job(id))[0].GetProperty("real").GetInt32());
        await app.Do("tho3", 1, (o, _) => o.Start(s[0].Id()), d.At(new(16, 0)));
        Assert.Equal(0, await app.Do("quandoc", 1, (o, _) => o.CloseForgotten(), d.At(new(17, 40)))); // còn trong 30 phút dọn dẹp
        Assert.True(await app.Do("quandoc", 1, (o, _) => o.CloseForgotten(), d.At(new(21, 0))) >= 1);
        var log = Arr(Steps(await Job(id))[0], "logs")[1];
        Assert.Equal((90, true, "Closing"), (log.GetProperty("minutes").GetInt32(), log.GetProperty("auto").GetBoolean(), log.Str("reason")));
        // Quản đốc sửa lại giờ, phải có lý do, không trùng lượt khác.
        var q = await app.As("quandoc");
        async Task<HttpResponseMessage> Fix(TimeOnly a, TimeOnly b, string why) => await q.PutAsync($"/api/logs/{log.Id()}", System.Net.Http.Json.JsonContent.Create(new { from = d.At(a), to = d.At(b), reason = why }));
        Assert.Equal(HttpStatusCode.BadRequest, (await Fix(new(16, 0), new(16, 45), "")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Fix(new(13, 0), new(16, 45), "Quên tắt")).StatusCode);
        Assert.True((await Fix(new(16, 0), new(16, 45), "Quên tắt")).IsSuccessStatusCode);
        Assert.Equal(105, Steps(await Job(id))[0].GetProperty("real").GetInt32());
    }

    [Fact]
    public async Task Lam_lai_tinh_gio_nhung_khong_them_cong()
    {
        var id = await NewJob("Moto", "XMMP"); // 20 + 5 phút, khoán 18.000 + 5.000
        await Approve(id); await IssueAll(id);
        await WorkAll(id, "tho2", Morning(41));
        var s = Steps(await Job(id));
        var q = await app.As("quandoc");
        await q.Fail($"/jobs/{id}/check", new { pass = false, note = "Còn kêu" }, HttpStatusCode.BadRequest, "Chọn công đoạn");
        await q.Post($"/jobs/{id}/check", new { pass = false, note = "Còn kêu", steps = new[] { s[0].Id() } });
        Assert.Equal("Working", (await Job(id)).Str("status"));
        var at = Morning(41).AddHours(2);
        await app.Do("tho2", 1, (o, _) => o.Start(s[0].Id()), at);
        await app.Do("tho2", 1, (o, _) => o.Finish(s[0].Id(), null), at.AddMinutes(10));
        await q.Post($"/jobs/{id}/check", new { pass = true });
        using var sc = app.Services.CreateScope();
        var db = sc.ServiceProvider.GetRequiredService<GaraDb>(); db.At = 1;
        var e = await db.Earnings.Where(x => x.Step!.JobId == id).OrderBy(x => x.StepId).ToListAsync();
        Assert.Equal([18_000, 5_000], e.Select(x => x.Amount));
        Assert.Equal([30, 5], e.Select(x => x.RealMinutes));
        Assert.True(await db.Logs.AnyAsync(l => l.StepId == s[0].Id() && l.Rework && l.Minutes == 10));
    }

    [Fact]
    public async Task Chia_cong_theo_ty_le_va_ba_cach_tinh()
    {
        var id = await NewJob("Car", "MPT"); // công 300.000: 45 phút khoán 60k, 20 phút 25k, 15 phút 20k
        await Approve(id); await IssueAll(id);
        var s = Steps(await Job(id));
        var (t1, t2, t3) = (await UserId("tho1"), await UserId("tho2"), await UserId("tho3"));
        var at = Morning(42);
        await app.Do("quandoc", 1, (o, _) => o.Assign(s[0].Id(), [new(t2, 60), new(t3, 40)], null, null), at);
        await app.Do("tho2", 1, (o, _) => o.Start(s[0].Id()), at); await app.Do("tho3", 1, (o, _) => o.Start(s[0].Id()), at);
        await app.Do("tho3", 1, (o, _) => o.Pause(s[0].Id(), PauseReason.Break), at.AddMinutes(20));
        Assert.Equal("Working", Steps(await Job(id))[0].Str("status")); // còn thợ kia đang làm
        await app.Do("tho2", 1, (o, _) => o.Finish(s[0].Id(), null), at.AddMinutes(30));
        await WorkAll(id, "tho1", at.AddHours(1));
        await (await app.As("quandoc")).Post($"/jobs/{id}/check", new { pass = true });
        using var sc = app.Services.CreateScope();
        var db = sc.ServiceProvider.GetRequiredService<GaraDb>(); db.At = 1;
        var e = await db.Earnings.Where(x => x.Step!.JobId == id).ToListAsync();
        Assert.Equal(36_000, e.Single(x => x.UserId == t2).Amount); // khoán 60.000 × 60%
        Assert.Equal(27_000, e.Single(x => x.UserId == t3).Amount); // 45 phút × 40% = 0,3 giờ × 90.000
        Assert.InRange(e.Where(x => x.UserId == t1).Sum(x => x.Amount), 36_456, 36_460); // 300.000/1,08 × 35/80 × 30%
    }

    [Fact]
    public async Task Phat_sinh_phai_duoc_khach_duyet_va_khach_chi_thay_khi_da_gui()
    {
        var id = await NewJob("Moto", "XMNH");
        await Approve(id);
        var c = await app.As("covan");
        var s = Steps(await Job(id))[0].Id();
        await (await app.As("tho4")).Post($"/steps/{s}/asks", new { kind = "Extra", text = "Má phanh mòn" });
        var ask = (await c.Get($"/asks?open=true&jobId={id}"))[0];
        await c.Fail($"/asks/{ask.Id()}", new { accept = false }, HttpStatusCode.BadRequest, "lý do");
        var line = (await c.Post($"/jobs/{id}/lines", new { operationId = await Op("XMMP") })).Id();
        await c.Post($"/asks/{ask.Id()}", new { accept = true });
        var j = await Job(id);
        Assert.Equal(2, Steps(j).Count); // chưa sinh công đoạn cho phần phát sinh
        var url = $"/public/jobs/{j.Str("code")}";
        var web = app.CreateClient();
        Assert.Single(Arr((await web.Get($"{url}?key={j.Str("key")}")).GetProperty("job"), "lines"));
        await web.Fail($"{url}/decide?key={j.Str("key")}", new { yes = new[] { line } }, HttpStatusCode.BadRequest, "chưa gửi");
        await web.Fail($"{url}/decide?key={Guid.NewGuid():N}", new { yes = new[] { line } }, HttpStatusCode.NotFound);
        await c.Post($"/jobs/{id}/quote");
        await web.Post($"{url}/decide?key={j.Str("key")}", new { yes = new[] { line } });
        j = await Job(id);
        Assert.Equal(4, Steps(j).Count);
        Assert.Equal("Khách thử", Arr(j, "lines")[1].Str("stateBy"));
        var seen = (await web.Get($"{url}?key={j.Str("key")}")).ToString();
        foreach (var hidden in new[] { "accessCode\":\"", "\"key\":\"", "workers", "\"cost\":1", "\"pieceRate\":1" }) Assert.DoesNotContain(hidden, seen);
    }

    [Fact]
    public async Task Bao_hiem_mien_thuong_tach_hai_hoa_don_va_cong_no()
    {
        var acc = await app.As("ketoan", 1);
        var ins = (await acc.Get("/partners?kind=Insurer"))[1].Id();
        var c = await app.As("covan");
        var id = (await c.Post("/jobs", new { customer = new { name = "Khách bảo hiểm", phone = "0987770001" }, vehicle = new { plate = Plate(), kind = "Car", make = "Kia", model = "Seltos", km = 5000 }, promisedAt = DateTimeOffset.UtcNow.AddDays(1), insurerId = ins, claimNo = "BT1", deductible = 500_000, lines = new object[] { new { operationId = await Op("CSK"), payer = "Insurer" }, new { operationId = await Op("RUAX") } } })).Id();
        await Approve(id); await IssueAll(id);
        var sums = (await Job(id)).GetProperty("sums"); // CSK 600.000 + 2×380.000 = 1.360.000; rửa 90.000 + 12.000
        Assert.Equal((602_000m, 860_000m), (sums.Num("customer"), sums.Num("insurer")));
        await WorkAll(id, "tho1", Morning(43));
        await (await app.As("quandoc")).Post($"/jobs/{id}/check", new { pass = true });
        await (await app.As("thungan", 1)).Post($"/jobs/{id}/pay", new { kind = "Payment", method = "Transfer", amount = 602_000 });
        var before = (await acc.Get("/partners?kind=Insurer")).EnumerateArray().First(p => p.Id() == ins).Num("debt");
        await c.Post($"/jobs/{id}/deliver");
        Assert.Equal([602_000m, 860_000m], Arr(await Job(id), "invoices").Select(i => i.Num("total")).Order());
        Assert.Equal(before + 860_000, (await acc.Get("/partners?kind=Insurer")).EnumerateArray().First(p => p.Id() == ins).Num("debt"));
        // Hai người cùng thu một khoản nợ: chỉ một lần được ghi.
        var debt = before + 860_000;
        var both = await Task.WhenAll(new[] { 1, 2 }.Select(async b => await (await app.As("ketoan", b)).PostAsync($"/api/partners/{ins}/receipts", System.Net.Http.Json.JsonContent.Create(new { amount = debt, method = "Transfer" }))));
        Assert.Equal(1, both.Count(r => r.IsSuccessStatusCode));
        Assert.Equal(0, (await acc.Get($"/partners/{ins}/ledger")).EnumerateArray().Last().Num("balance"));
    }

    [Fact]
    public async Task Bao_hanh_o_chi_nhanh_khac_khong_tinh_tien()
    {
        var plate = Plate();
        var c = await app.As("covan");
        var op = await Op("XMMP");
        var first = (await c.Post("/jobs", Body(plate, "Moto", new { operationId = op }))).Id();
        await Approve(first); await IssueAll(first); await WorkAll(first, "tho2", Morning(44));
        var line = Arr(await Job(first), "lines")[0].Id();
        await (await app.As("quandoc")).Post($"/jobs/{first}/check", new { pass = true });
        await (await app.As("thungan", 1)).Post($"/jobs/{first}/pay", new { kind = "Payment", method = "Cash", amount = 195_000 });
        await c.Fail("/jobs", Body(plate, "Moto"), HttpStatusCode.BadRequest, "chưa giao");
        await c.Post($"/jobs/{first}/deliver");
        var bh = await app.As("covan3");
        await bh.Fail("/jobs", Body(plate, "Moto", new { operationId = op, payer = "Warranty" }), HttpStatusCode.BadRequest, "hạng mục cũ");
        var again = (await bh.Post("/jobs", Body(plate, "Moto", new { operationId = op, payer = "Warranty", warrantyOfId = line }))).Id();
        await bh.Post($"/jobs/{again}/quote");
        var j = await bh.Get($"/jobs/{again}");
        await bh.Post($"/jobs/{again}/decide", new { yes = new[] { Arr(j, "lines")[0].Id() } });
        var s = (await bh.Get($"/jobs/{again}")).GetProperty("sums");
        Assert.Equal((0m, 195_000m), (s.Num("customer"), s.Num("warranty")));
        // Lệnh của chi nhánh khác thì không mở được.
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/jobs/{again}")).StatusCode);
        var v = await c.Get($"/vehicles/{j.GetProperty("vehicle").Id()}");
        Assert.Equal(2, Arr(v, "jobs").Count); // nhưng lịch sử xe thấy đủ toàn chuỗi
    }

    [Fact]
    public async Task Kho_khong_am_khi_xuat_cung_luc_va_tra_lai_dung_gia_von()
    {
        var kho = await app.As("kho", 1);
        var wh = (await kho.Get("/warehouses"))[0].Id();
        async Task<JsonElement> Bal() => (await kho.Get("/stock")).EnumerateArray().First(b => b.Str("code") == "AQ60");
        var item = (await Bal()).GetProperty("itemId").GetInt32();
        await kho.Post("/stock/count", new { warehouseId = wh, note = "Thử", lines = new[] { new { itemId = item, qty = 1 } } });
        var cost = (await Bal()).Num("value");
        var jobs = new List<(int Id, int Part)>();
        for (var i = 0; i < 3; i++) { var id = await NewJob("Car", "AQ"); await Approve(id); jobs.Add((id, Arr(Arr(await Job(id), "lines")[0], "parts")[0].Id())); }
        Task<HttpResponseMessage> Issue(int id, int part, bool back) => kho.PostAsync($"/api/jobs/{id}/issue", System.Net.Http.Json.JsonContent.Create(new { warehouseId = wh, back, lines = new[] { new { itemId = part, qty = 1 } } }));
        var r = await Task.WhenAll(jobs.Select(x => Issue(x.Id, x.Part, false)));
        Assert.Equal(1, r.Count(x => x.IsSuccessStatusCode));
        Assert.Equal(0, (await Bal()).Num("qty"));
        var won = jobs[Array.FindIndex(r, x => x.IsSuccessStatusCode)];
        await (await app.As("covan")).Fail($"/jobs/{won.Id}/cancel", new { reason = "Khách đổi ý" }, HttpStatusCode.BadRequest, "Trả phụ tùng");
        Assert.True((await Issue(won.Id, won.Part, true)).IsSuccessStatusCode);
        Assert.Equal((1m, cost), ((await Bal()).Num("qty"), (await Bal()).Num("value")));
        await (await app.As("covan")).Post($"/jobs/{won.Id}/cancel", new { reason = "Khách đổi ý" });
    }

    [Fact]
    public async Task Tien_coc_hoan_tien_huy_phieu_va_han_muc_cong_ty()
    {
        var id = await NewJob("Car", "LOP2"); // 200.000 + 2 × 1.450.000 = 3.100.000
        await Approve(id);
        var till = await app.As("thungan", 1);
        var firm = (await till.Get("/partners?kind=Company"))[0].Id();
        await till.Fail($"/jobs/{id}/pay", new { kind = "Deposit", method = "Account", amount = 100, partnerId = firm }, HttpStatusCode.BadRequest, "cọc");
        await till.Post($"/jobs/{id}/pay", new { kind = "Deposit", method = "Cash", amount = 1_000_000 });
        await till.Post($"/jobs/{id}/pay", new { kind = "Payment", method = "Account", amount = 2_100_000, partnerId = firm });
        await till.Fail($"/jobs/{id}/pay", new { kind = "Refund", method = "Cash", amount = 1_500_000 }, HttpStatusCode.BadRequest, "đã trả thật");
        await till.Post($"/jobs/{id}/pay", new { kind = "Refund", method = "Cash", amount = 1_000_000 });
        var pays = Arr(await till.Get($"/jobs/{id}"), "payments");
        await till.Post($"/payments/{pays[1].Id()}/void", new { reason = "Ghi nhầm" });
        await till.Fail($"/payments/{pays[0].Id()}/void", new { reason = "Ghi nhầm" }, HttpStatusCode.BadRequest, "Hủy phiếu hoàn trước");
        Assert.Equal(3_100_000, (await Job(id)).GetProperty("sums").Num("due"));
        var big = (await (await app.As("covan")).Post("/jobs", Body(Plate(), "Car", new { name = "Đại tu", price = 90_000_000, minutes = 600 }))).Id();
        await Approve(big);
        await till.Fail($"/jobs/{big}/pay", new { kind = "Payment", method = "Account", amount = 90_000_000, partnerId = firm }, HttpStatusCode.BadRequest, "vượt hạn mức");
    }

    [Fact]
    public async Task Phan_quyen_theo_vai_tro_va_chi_nhanh()
    {
        var id = await NewJob("Car", "MPT");
        await Approve(id);
        var tho = await app.As("tho1");
        var seen = await tho.Get($"/jobs/{id}");
        Assert.Equal("", seen.GetProperty("customer").Str("phone"));
        Assert.Equal(JsonValueKind.Null, seen.GetProperty("sums").ValueKind);
        Assert.Equal(JsonValueKind.Null, seen.GetProperty("key").ValueKind);
        Assert.Equal(0, Arr(seen, "lines")[0].Num("price"));
        foreach (var url in new[] { "/customers", "/jobs", "/payments?from=2026-01-01&to=2026-12-31", "/payroll?month=2026-12-01", "/reports/crew?from=2026-01-01&to=2026-12-31", "/dashboard", "/partners", "/users" })
            Assert.Equal(HttpStatusCode.Forbidden, (await tho.GetAsync("/api" + url)).StatusCode);
        var wrong = await app.As("covan", 2); // xin vào chi nhánh không được giao
        Assert.Equal("Gara Thủ Đức", (await wrong.Get("/board")).GetProperty("branch").Str("name"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await wrong.PostAsync($"/api/jobs/{id}/quote", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync("/api/board")).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await (await app.As("covan")).Get("/dashboard")).GetProperty("revenue").ValueKind);
        // Cố vấn giảm quá mức phải nhờ quản lý; quản lý không tự tạo quản trị.
        await (await app.As("covan")).Fail($"/jobs/{id}/lines", new { operationId = await Op("RUAX"), discountPercent = 15 }, HttpStatusCode.BadRequest, "cần quản lý");
        await (await app.As("quanly", 1)).Post($"/jobs/{id}/lines", new { operationId = await Op("RUAX"), discountPercent = 15 });
        await (await app.As("quanly", 1)).Fail("/users", new { userName = "len", fullName = "Leo Quyền", role = "Admin", branchIds = new[] { 1 } }, HttpStatusCode.Forbidden);
        await (await app.As("covan")).Fail("/jobs", Body(Plate(), "Moto", new { operationId = await Op("MPT") }), HttpStatusCode.BadRequest, "không áp dụng");
        await (await app.As("covan3")).Fail("/jobs", Body(Plate(), "Car"), HttpStatusCode.BadRequest, "không nhận ô tô");
    }

    [Fact]
    public async Task Chu_xe_dang_nhap_chi_thay_xe_minh_va_dat_lich()
    {
        var plate = Plate();
        var c = await app.As("covan");
        var id = (await c.Post("/jobs", new { customer = new { name = "Chủ Xe", phone = "0977 111 222" }, vehicle = new { plate, kind = "Moto", make = "Honda", model = "Vision", km = 9000 }, promisedAt = DateTimeOffset.UtcNow.AddHours(5), lines = new[] { new { operationId = await Op("XMNH") } } })).Id();
        await c.Post($"/jobs/{id}/quote");
        var code = (await Job(id)).GetProperty("customer").Str("accessCode");
        var web = app.CreateClient();
        await web.Fail("/public/owner-login", new { phone = "0977111222", code = "SAI123" }, HttpStatusCode.BadRequest, "không đúng");
        var token = (await web.Post("/public/owner-login", new { phone = "+84 977 111 222", code = code.ToLower() })).Str("token");
        var own = app.CreateClient(); own.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var me = await own.Get("/owner/me");
        Assert.Equal(1, me.GetProperty("jobs")[0].GetProperty("pending").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await own.GetAsync("/api/board")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await own.GetAsync("/api/owner/jobs/1")).StatusCode);
        await own.Post($"/owner/jobs/{id}/decide", new { yes = new[] { Arr(await Job(id), "lines")[0].Id() } });
        Assert.Equal("Working", (await Job(id)).Str("status"));
        // Khung giờ có hạn: SlotCars của Biên Hòa là 6, tám người đặt cùng lúc thì sáu người được.
        var day = Clock.Today.AddDays(20);
        var at = (await web.Get($"/public/branches/BH/slots?date={day:yyyy-MM-dd}"))[3].GetProperty("at").GetDateTimeOffset();
        var r = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => web.PostAsync("/api/public/branches/BH/appointments", System.Net.Http.Json.JsonContent.Create(new { at, name = "Khách " + i, phone = $"09661112{i:00}", plate = $"60B1{20000 + i}", kind = "Moto" }))));
        Assert.Equal(6, r.Count(x => x.IsSuccessStatusCode));
        await web.Fail("/public/branches/BH/appointments", new { at = at.AddMinutes(7), name = "A", phone = "0966111299", plate = "60B129999", kind = "Moto" }, HttpStatusCode.BadRequest, "kín");
        var v = me.GetProperty("vehicles")[0].Id();
        var later = (await web.Get($"/public/branches/TD/slots?date={day:yyyy-MM-dd}"))[0].GetProperty("at").GetDateTimeOffset();
        await own.Post("/owner/appointments", new { branchId = 1, vehicleId = v, at = later, want = "Thay nhớt" });
        var ap = Arr(await own.Get("/owner/me"), "appointments").Single();
        await own.Post($"/owner/appointments/{ap.Id()}/cancel");
        // Cấp lại mã thì phiên cũ hết hiệu lực.
        await c.Post($"/customers/{(await Job(id)).GetProperty("customer").Id()}/code");
        Assert.Equal(HttpStatusCode.Unauthorized, (await own.GetAsync("/api/owner/me")).StatusCode);
    }

    [Fact]
    public async Task Chot_bang_cong_thang_da_ket_thuc_va_khong_doi_nua()
    {
        var acc = await app.As("ketoan", 3);
        var month = new DateOnly(Clock.Today.Year, Clock.Today.Month, 1).AddMonths(-3);
        await acc.Fail($"/payroll/close?month={Clock.Today:yyyy-MM-dd}", null, HttpStatusCode.BadRequest, "đã kết thúc");
        var uid = await UserId("tho10");
        await acc.Post("/payroll/adjust", new { userId = uid, month, amount = 300_000, note = "Thưởng" });
        await acc.Post($"/payroll/close?month={month:yyyy-MM-dd}");
        await acc.Fail($"/payroll/close?month={month:yyyy-MM-dd}", null, HttpStatusCode.BadRequest, "đã chốt");
        await acc.Fail("/payroll/adjust", new { userId = uid, month, amount = 1, note = "Thêm" }, HttpStatusCode.BadRequest, "đã chốt");
        await app.Do("admin", 3, async (_, db) => (await db.Users.FirstAsync(u => u.Id == uid)).BaseSalary += 1_000_000);
        var line = Arr(await acc.Get($"/payroll?month={month:yyyy-MM-dd}"), "lines").First(l => l.GetProperty("userId").GetInt32() == uid);
        Assert.Equal(8_800_000, line.Num("total"));
    }

    [Fact]
    public async Task Thue_suat_doi_theo_ngay()
    {
        await app.Do("quanly", 1, async (o, _) =>
        {
            Assert.Equal(8, await o.TaxPercent(new(2026, 12, 31)));
            Assert.Equal(10, await o.TaxPercent(new(2027, 1, 1)));
        });
    }

    [Fact]
    public async Task Du_lieu_mau_khop_so()
    {
        using var s = app.Services.CreateScope();
        var db = s.ServiceProvider.GetRequiredService<GaraDb>();
        var conn = db.Database;
        async Task<int> Count(string sql) => await conn.SqlQueryRaw<int>(sql).SingleAsync();
        Assert.True(await db.Jobs.IgnoreQueryFilters().CountAsync(j => j.Status == JobStatus.Delivered) > 20);
        Assert.Equal(0, await Count("""SELECT count(*)::int AS "Value" FROM "Balances" b WHERE "Qty" <> (SELECT coalesce(sum("Qty"),0) FROM "Moves" m WHERE m."WarehouseId"=b."WarehouseId" AND m."ItemId"=b."ItemId")"""));
        Assert.Equal(0, await Count($"""SELECT count(*)::int AS "Value" FROM "Logs" a JOIN "Logs" b ON a."UserId"=b."UserId" AND b."Id"<={app.LastDemoLog} AND a."Id"<b."Id" AND a."StartedAt"<b."EndedAt" AND b."StartedAt"<a."EndedAt" """));
        Assert.Equal(0, await Count("""SELECT count(*)::int AS "Value" FROM "Jobs" j WHERE "Status"='Delivered' AND (SELECT coalesce(sum("Total"),0) FROM "Invoices" i WHERE i."JobId"=j."Id") <> (SELECT coalesce(sum("Amount"),0) FROM "Payments" p WHERE p."JobId"=j."Id" AND p."VoidedAt" IS NULL)"""));
        Assert.Equal(0, await Count("""SELECT count(*)::int AS "Value" FROM "Invoices" i WHERE "Total" <> (SELECT sum("Amount") FROM "InvoiceLine" l WHERE l."InvoiceId"=i."Id") OR "Net"+"Tax"<>"Total" """));
    }

    [Fact]
    public async Task Phan_quyen_theo_nhom_nguoi_dung_va_khong_cap_vuot_quyen()
    {
        var (admin, tho, quanly) = (await app.As("admin"), await app.As("tho4"), await app.As("quanly"));
        // Nhóm mặc định giữ đúng cách phân quyền cũ: thợ không xem báo cáo, không xem danh sách lệnh.
        Assert.Equal(HttpStatusCode.Forbidden, (await tho.GetAsync("/api/reports/service?from=2026-01-01&to=2026-01-31")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tho.GetAsync("/api/jobs?tab=open")).StatusCode);
        var me = await tho.Get("/auth/me");
        Assert.Contains("work.clock", me.GetProperty("perms").EnumerateArray().Select(x => x.GetString()));

        // Nhóm mới có quyền báo cáo, gán thêm cho thợ: có hiệu lực ngay, không cần đăng nhập lại.
        var g = (await admin.Post("/groups", new { name = "Xem báo cáo", grants = new[] { "reports.view" } })).Id();
        var uid = await UserId("tho4");
        var user = (await admin.Get("/users")).EnumerateArray().First(u => u.Id() == uid);
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(user.GetRawText())!;
        var groups = user.GetProperty("groupIds").EnumerateArray().Select(x => x.GetInt32()).Append(g).ToList();
        body["groupIds"] = groups;
        Assert.True((await admin.PutAsJsonAsync($"/api/users/{uid}", body)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tho.GetAsync("/api/reports/service?from=2026-01-01&to=2026-01-31")).StatusCode);

        // Bỏ riêng một quyền của nhóm: chặn lại.
        body["denies"] = new[] { "reports.view" };
        Assert.True((await admin.PutAsJsonAsync($"/api/users/{uid}", body)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tho.GetAsync("/api/reports/service?from=2026-01-01&to=2026-01-31")).StatusCode);

        // Quản lý không sửa được nhóm quyền và không cấp được quyền mình không có.
        await quanly.Fail("/groups", new { name = "Lậu", grants = new[] { "groups.edit" } }, HttpStatusCode.Forbidden);
        body["denies"] = Array.Empty<string>();
        body["grants"] = new[] { "groups.edit" };
        var r = await quanly.PutAsJsonAsync($"/api/users/{uid}", body);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("không cấp được", (await r.Content.ReadAsStringAsync()).ToLower());
    }

    [Fact]
    public async Task Thong_bao_loi_theo_ngon_ngu_va_nhat_ky_dang_nhap()
    {
        var web = app.CreateClient();
        async Task<string> Login(string? lang)
        {
            using var m = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login") { Content = JsonContent.Create(new { userName = "covan3", password = "sai-mat-khau" }) };
            if (lang is not null) m.Headers.AcceptLanguage.ParseAdd(lang);
            return (await (await web.SendAsync(m)).Json()).GetProperty("message").GetString()!;
        }
        Assert.Equal("Sai tên đăng nhập hoặc mật khẩu.", await Login(null));
        Assert.Equal("Wrong username or password.", await Login("en-US,en;q=0.9"));
        // Mẫu có chỗ điền: tên trường cũng được dịch.
        Assert.Equal("Please enter the group name.", I18n.En("Chưa nhập tên nhóm."));
        Assert.Equal("Only 3 of Bugi left in stock.", I18n.En("Bugi chỉ còn 3 trong kho."));
        Assert.Equal("Gara X does not take motorbikes.", I18n.En("Gara X không nhận xe máy."));
        Assert.Equal("Câu chưa có bản dịch.", I18n.En("Câu chưa có bản dịch."));
        // Đăng nhập sai được ghi vào nhật ký, kèm loại thao tác.
        using var s = app.Services.CreateScope();
        var db = s.ServiceProvider.GetRequiredService<GaraDb>();
        Assert.True(await db.Audit.IgnoreQueryFilters().AnyAsync(a => a.Kind == "Login" && a.Ref == "covan3" && a.Action == "Đăng nhập sai mật khẩu"));
    }
}
