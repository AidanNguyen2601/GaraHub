using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public record AssignReq(List<WorkerReq>? Workers, int? BayId = null, DateTimeOffset? PlannedAt = null);
public record CheckReq(bool Pass, string? Note = null, List<int>? Steps = null);
public record AskReq(AskKind Kind, string? Text = null, int? ItemId = null, decimal Qty = 0);
public record AnswerReq(bool Accept, string? Reply = null);
public record FixLogReq(DateTimeOffset From, DateTimeOffset To, string? Reason);
public record FixAttendanceReq(int UserId, DateOnly Date, TimeOnly In, TimeOnly Out);

/// <summary>Xưởng: bảng công đoạn, phân việc, bấm giờ, chấm công, yêu cầu của thợ.</summary>
public static class Shop
{
    private static readonly Role[] Lead = [Role.Manager, Role.Foreman];
    public static int Real(Branch b, Step s) => s.Logs.Sum(l => l.EndedAt is null ? WorkTime.Logged(b, l.StartedAt, Clock.UtcNow) : l.Minutes);
    /// <summary>
    /// Giờ xong dự kiến nếu các công đoạn còn lại làm lần lượt, và mức trễ so với giờ hẹn:
    /// Late đã quá hẹn, Risk sẽ quá hẹn, Ok kịp.
    /// </summary>
    public static (DateTimeOffset? Eta, string Risk) Forecast(Branch b, Job j)
    {
        if (j.Status is JobStatus.Delivered or JobStatus.Cancelled or JobStatus.Ready) return (null, "Ok");
        var left = j.Lines.Where(l => l.State == LineState.Approved).SelectMany(l => l.Steps).Where(s => s.Status is not (StepStatus.Done or StepStatus.Check)).Sum(s => s.Redo > 0 ? s.Minutes / 2d : Math.Max(s.Minutes * 0.1, s.Minutes - Real(b, s)));
        var eta = WorkTime.Add(b, Clock.UtcNow, left);
        return (eta, j.PromisedAt < Clock.UtcNow ? "Late" : eta > j.PromisedAt ? "Risk" : "Ok");
    }
    public static object StepView(Step x, Dictionary<int, string> names, Dictionary<int, string> bays, Branch b, bool money) => new
    {
        x.Id, x.Seq, x.Name, x.Trade, x.Minutes, Real = Real(b, x), x.Status, x.Reason, x.Parallel, x.NeedsPhoto, x.NeedsCheck, x.BayId, Bay = bays.GetValueOrDefault(x.BayId ?? 0), x.PlannedAt, x.StartedAt, x.DoneAt, x.Note, x.Redo, x.RedoNote, x.CheckedBy, PieceRate = money ? x.PieceRate : 0,
        workers = x.Workers.Select(w => new { w.UserId, Name = names.GetValueOrDefault(w.UserId), w.Share, Running = x.Logs.Where(l => l.UserId == w.UserId && l.EndedAt == null).Select(l => (DateTimeOffset?)l.StartedAt).FirstOrDefault() }),
        logs = x.Logs.OrderBy(l => l.StartedAt).Select(l => new { l.Id, l.UserId, Name = names.GetValueOrDefault(l.UserId), l.StartedAt, l.EndedAt, l.Minutes, l.Reason, l.Rework, l.Auto })
    };
    private static async Task<List<Job>> Active(GaraDb db) => await db.Jobs.AsNoTracking().Where(j => j.Status != JobStatus.Delivered && j.Status != JobStatus.Cancelled).Include(j => j.Vehicle).Include(j => j.Customer).Include(j => j.Advisor).Include(j => j.Lines).ThenInclude(l => l.Parts).Include(j => j.Lines).ThenInclude(l => l.Steps).ThenInclude(s => s.Workers).Include(j => j.Lines).ThenInclude(l => l.Steps).ThenInclude(s => s.Logs).OrderBy(j => j.PromisedAt).ToListAsync();

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/board", async (GaraDb db, Ops ops) =>
        {
            var b = await ops.Branch();
            var jobs = await Active(db);
            var names = await db.Users.Where(u => u.BranchIds.Contains(db.At)).ToDictionaryAsync(u => u.Id, u => u.FullName);
            var bays = await db.Bays.OrderBy(x => x.SortOrder).ToDictionaryAsync(x => x.Id, x => x.Name);
            var asks = await db.Asks.Where(a => a.Status == AskStatus.Open).GroupBy(a => a.Step!.JobId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
            return new
            {
                now = Clock.UtcNow, branch = new { b.Name, b.Open, b.Close },
                jobs = jobs.Select(j =>
                {
                    var (eta, risk) = Forecast(b, j);
                    return new
                    {
                        j.Id, j.Code, j.Status, j.Vehicle!.Plate, j.Vehicle.Kind, Vehicle = j.Vehicle.Make + " " + j.Vehicle.Model, j.Vehicle.Color, Customer = j.Customer!.Name, Advisor = j.Advisor?.FullName, j.ReceivedAt, j.PromisedAt, Eta = eta, Risk = risk,
                        Pending = j.Lines.Count(l => l.State == LineState.Proposed), Asks = asks.GetValueOrDefault(j.Id), MissingParts = j.Lines.Where(l => l.State == LineState.Approved).SelectMany(l => l.Parts).Count(p => p.Issued < p.Qty),
                        lines = j.Lines.Where(l => l.State == LineState.Approved && l.Steps.Count > 0).OrderBy(l => l.Id).Select(l => new { l.Id, l.Name, l.Trade, steps = l.Steps.OrderBy(s => s.Seq).ThenBy(s => s.Id).Select(s => StepView(s, names, bays, b, false)) })
                    };
                })
            };
        });

        // Thợ trong chi nhánh: đang làm gì, còn bao nhiêu việc, hôm nay bấm được bao nhiêu giờ.
        api.MapGet("/crew", async (GaraDb db, Ops ops) =>
        {
            var b = await ops.Branch();
            var start = Clock.Today.Start();
            var techs = await db.Users.Where(u => u.IsActive && u.Role == Role.Technician && u.BranchIds.Contains(db.At)).OrderBy(u => u.FullName).Select(u => new { u.Id, u.FullName, u.Phone, u.Trades }).ToListAsync();
            var logs = await db.Logs.AsNoTracking().Include(l => l.Step).ThenInclude(s => s!.Job).ThenInclude(j => j!.Vehicle).Where(l => l.EndedAt == null || l.StartedAt >= start).ToListAsync();
            var queue = await db.StepWorkers.Where(w => db.Steps.Any(s => s.Id == w.StepId && (s.Status == StepStatus.Waiting || s.Status == StepStatus.Paused) && s.Job!.Status == JobStatus.Working)).Select(w => new { w.UserId, Left = db.Steps.Where(s => s.Id == w.StepId).Select(s => s.Minutes).First() * w.Share / 100 }).ToListAsync();
            var here = await db.Attendances.Where(a => a.OutAt == null).Select(a => new { a.UserId, a.InAt }).ToListAsync();
            return techs.Select(t =>
            {
                var mine = logs.Where(l => l.UserId == t.Id).ToList();
                var run = mine.FirstOrDefault(l => l.EndedAt is null);
                return new { t.Id, t.FullName, t.Phone, t.Trades, InAt = here.FirstOrDefault(h => h.UserId == t.Id)?.InAt, Today = mine.Sum(l => l.EndedAt is null ? WorkTime.Logged(b, l.StartedAt, Clock.UtcNow) : l.Minutes), Queue = queue.Count(x => x.UserId == t.Id), QueueMinutes = (int)queue.Where(x => x.UserId == t.Id).Sum(x => x.Left), Now = run is null ? null : new { run.StepId, run.Step!.JobId, run.Step.Name, run.Step.Job!.Code, run.Step.Job.Vehicle!.Plate, run.Step.Job.Vehicle.Kind, run.StartedAt }, Logs = mine.OrderBy(l => l.StartedAt).Select(l => new { l.StepId, l.Step!.JobId, l.Step.Name, l.Step.Job!.Vehicle!.Plate, l.StartedAt, l.EndedAt, l.Rework }) };
            });
        }).Need("shop.crew");

        // Việc của thợ: đang làm, được giao, có thể nhận.
        api.MapGet("/my/steps", async (GaraDb db, Ops ops) =>
        {
            var b = await ops.Branch();
            var (uid, trades) = (ops.Me.User.Id, ops.Me.User.Trades);
            var jobs = (await Active(db)).Where(j => j.Status is JobStatus.Working or JobStatus.Checking).ToList();
            var names = await db.Users.Where(u => u.BranchIds.Contains(db.At)).ToDictionaryAsync(u => u.Id, u => u.FullName);
            var bays = await db.Bays.ToDictionaryAsync(x => x.Id, x => x.Name);
            object One(Job j, JobLine l, Step s)
            {
                var before = s.Parallel ? null : l.Steps.Where(x => x.Seq < s.Seq && x.Status != StepStatus.Done).OrderBy(x => x.Seq).FirstOrDefault();
                return new { step = StepView(s, names, bays, b, false), jobId = j.Id, j.Code, j.Vehicle!.Plate, j.Vehicle.Kind, Vehicle = j.Vehicle.Make + " " + j.Vehicle.Model, j.PromisedAt, Line = l.Name, j.Symptoms, WaitFor = before?.Name, MissingParts = l.Parts.Count(p => p.Issued < p.Qty) };
            }
            var all = jobs.SelectMany(j => j.Lines.Where(l => l.State == LineState.Approved).SelectMany(l => l.Steps.Where(s => s.Status is not StepStatus.Done).Select(s => (j, l, s)))).ToList();
            var mine = all.Where(x => x.s.Workers.Any(w => w.UserId == uid)).OrderBy(x => x.s.Logs.Any(l => l.UserId == uid && l.EndedAt == null) ? 0 : x.s.Status == StepStatus.Paused ? 1 : x.s.Status == StepStatus.Check ? 3 : 2).ThenBy(x => x.s.PlannedAt ?? x.j.PromisedAt).Select(x => One(x.j, x.l, x.s)).ToList();
            var open = all.Where(x => x.s.Workers.Count == 0 && trades.Contains(x.s.Trade.ToString())).Select(x => One(x.j, x.l, x.s)).ToList();
            var here = await db.Attendances.Where(a => a.UserId == uid && a.OutAt == null).Select(a => (DateTimeOffset?)a.InAt).FirstOrDefaultAsync();
            return new { now = Clock.UtcNow, inAt = here, mine, open };
        });
        var st = api.MapGroup("/steps/{id:int}");
        st.MapPost("/assign", (int id, AssignReq r, Ops ops) => ops.Run(() => ops.Assign(id, r.Workers ?? [], r.BayId, r.PlannedAt))).Need("shop.assign");
        st.MapPost("/claim", (int id, Ops ops) => ops.Run(() => ops.Claim(id))).Need("work.clock");
        st.MapPost("/start", (int id, bool? switching, Ops ops) => ops.Run(() => ops.Start(id, switching == true))).Need("work.clock");
        st.MapPost("/pause", (int id, PauseReason reason, Ops ops) => ops.Run(() => ops.Pause(id, reason))).Need("work.clock");
        st.MapPost("/finish", (int id, ReasonReq? r, Ops ops) => ops.Run(() => ops.Finish(id, r?.Reason))).Need("work.finish");
        st.MapPost("/check", (int id, CheckReq r, Ops ops) => ops.Run(() => ops.CheckStep(id, r.Pass, r.Note))).Need("shop.check");
        st.MapPost("/asks", (int id, AskReq r, Ops ops) => ops.Run(async () =>
        {
            AppError.If(!await ops.Db.Steps.AnyAsync(s => s.Id == id && (s.Job!.Status == JobStatus.Working || s.Job.Status == JobStatus.Checking)), "Công đoạn không còn sửa chữa.");
            if (r.Kind == AskKind.Part) { AppError.If(r.ItemId is null && string.IsNullOrWhiteSpace(r.Text), "Chọn phụ tùng hoặc ghi tên phụ tùng."); AppError.If(r.Qty <= 0, "Nhập số lượng."); }
            else r.Text.Need("hư hỏng phát sinh", 1000);
            if (r.ItemId is { } i) AppError.If(!await ops.Db.StockItems.AnyAsync(x => x.Id == i), "Phụ tùng không tồn tại.");
            var a = new Ask { Kind = r.Kind, StepId = id, UserId = ops.Me.Id, ItemId = r.Kind == AskKind.Part ? r.ItemId : null, Qty = r.Kind == AskKind.Part ? r.Qty : 0, Text = r.Text.Cut(1000), At = Clock.UtcNow };
            ops.Db.Asks.Add(a);
            await ops.Db.SaveChangesAsync();
            return new { a.Id };
        }));
        api.MapGet("/asks", async (GaraDb db, bool? open, int? jobId) => await db.Asks.Where(a => (open != true || a.Status == AskStatus.Open) && (jobId == null || a.Step!.JobId == jobId)).OrderByDescending(a => a.Id).Take(200).Select(a => new { a.Id, a.Kind, a.StepId, Step = a.Step!.Name, a.Step.JobId, a.Step.Job!.Code, a.Step.Job.Vehicle!.Plate, VehicleKind = a.Step.Job.Vehicle.Kind, VehicleName = a.Step.Job.Vehicle.Make + " " + a.Step.Job.Vehicle.Model, User = a.User!.FullName, a.ItemId, Item = a.Item!.Name, a.Item.Unit, a.Qty, a.Text, a.At, a.Status, a.Reply, a.DoneBy, Photos = db.Files.Count(f => f.Owner == "ask:" + a.Id) }).ToListAsync());
        api.MapPost("/asks/{id:int}", (int id, AnswerReq r, Ops ops) => ops.Run(async () =>
        {
            var a = await ops.Db.Asks.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Yêu cầu");
            AppError.If(a.Status != AskStatus.Open, "Yêu cầu đã xử lý.");
            if (!r.Accept) r.Reply.Need("lý do từ chối");
            (a.Status, a.Reply, a.DoneBy) = (r.Accept ? AskStatus.Done : AskStatus.Refused, r.Reply.Cut(1000), ops.Me.Name);
            ops.Log(r.Accept ? "Nhận yêu cầu của thợ" : "Từ chối yêu cầu của thợ", $"{await ops.Db.Steps.Where(s => s.Id == a.StepId).Select(s => s.Job!.Code).FirstAsync()}: {a.Text.Cut(120)}{(r.Reply is { Length: > 0 } x ? $". {x}" : "")}");
        })).Need("asks.reply");
        api.MapPut("/logs/{id:int}", (int id, FixLogReq r, Ops ops) => ops.Run(() => ops.FixLog(id, r.From, r.To, r.Reason))).Need("shop.time");
        api.MapGet("/logs", async (GaraDb db, DateOnly from, DateOnly to, int? userId, bool? auto, int? page, int? size) => await db.Logs.Where(l => l.StartedAt >= from.Start() && l.StartedAt < to.AddDays(1).Start() && (userId == null || l.UserId == userId) && (auto != true || l.Auto)).OrderByDescending(l => l.StartedAt).Select(l => new { l.Id, User = l.User!.FullName, l.Step!.JobId, l.Step.Job!.Code, l.Step.Job.Vehicle!.Plate, l.Step.Job.Vehicle.Kind, Step = l.Step.Name, l.Step.Minutes, l.StartedAt, l.EndedAt, Real = l.Minutes, l.Reason, l.Rework, l.Auto }).Paged(page ?? 1, size)).Need("shop.logs");

        // ---------- Chấm công ----------
        api.MapPost("/my/in", (Ops ops) => ops.Run(async () => { await ops.Present(); })).Need("work.clock");
        api.MapPost("/my/out", (Ops ops) => ops.Run(ops.Leave)).Need("work.clock");
        api.MapGet("/attendance", async (GaraDb db, DateOnly from, DateOnly to) => await db.Attendances.Where(a => a.Date >= from && a.Date <= to).OrderByDescending(a => a.Date).ThenBy(a => a.User!.FullName).Select(a => new { a.Id, a.UserId, User = a.User!.FullName, a.Date, a.InAt, a.OutAt, a.Minutes, a.Auto }).ToListAsync()).Need("shop.logs");
        api.MapPost("/attendance", (FixAttendanceReq r, Ops ops) => ops.Run(async () =>
        {
            var month = new DateOnly(r.Date.Year, r.Date.Month, 1);
            AppError.If(r.Date > Clock.Today || r.Out <= r.In, "Giờ vào, giờ ra không hợp lệ.");
            AppError.If(await ops.Db.Payrolls.AnyAsync(p => p.Month == month), "Tháng này đã chốt bảng công.");
            AppError.If(!await ops.Db.Users.AnyAsync(u => u.Id == r.UserId && u.Role == Role.Technician && u.BranchIds.Contains(ops.Db.At)), "Thợ không thuộc chi nhánh này.");
            foreach (var old in await ops.Db.Attendances.Where(a => a.UserId == r.UserId && a.Date == r.Date).ToListAsync()) ops.Db.Remove(old);
            var (i, o) = (r.Date.At(r.In), r.Date.At(r.Out));
            ops.Db.Attendances.Add(new Attendance { UserId = r.UserId, Date = r.Date, InAt = i, OutAt = o, Minutes = WorkTime.Logged(await ops.Branch(), i, o) });
            ops.Log("Sửa chấm công", $"{(await ops.Db.Users.FindAsync(r.UserId))?.FullName}, {r.Date:dd/MM}: {r.In:HH\\:mm} đến {r.Out:HH\\:mm}");
        })).Need("shop.time");

        api.MapGet("/dashboard", async (GaraDb db, Ops ops) =>
        {
            var b = await ops.Branch();
            var jobs = await Active(db);
            var money = ops.Me.Can("data.revenue");
            var risk = jobs.Select(j => (Job: j, Forecast(b, j).Risk)).ToList();
            var start = Clock.Today.Start();
            var steps = jobs.SelectMany(j => j.Lines.Where(l => l.State == LineState.Approved).SelectMany(l => l.Steps)).ToList();
            return new
            {
                date = Clock.Today, count = Enum.GetValues<JobStatus>().ToDictionary(s => s.ToString(), s => jobs.Count(j => j.Status == s)),
                late = risk.Count(x => x.Risk == "Late"), risk = risk.Count(x => x.Risk == "Risk"), running = steps.Count(s => s.Status == StepStatus.Working), unassigned = steps.Count(s => s.Status == StepStatus.Waiting && s.Workers.Count == 0),
                paused = steps.Where(s => s.Status == StepStatus.Paused && s.Reason != null).GroupBy(s => s.Reason!.Value).ToDictionary(g => g.Key.ToString(), g => g.Count()),
                received = await db.Jobs.CountAsync(j => j.ReceivedAt >= start), delivered = await db.Jobs.CountAsync(j => j.DeliveredAt >= start),
                revenue = !money ? (decimal?)null : await db.Invoices.Where(i => i.Date == Clock.Today).SumAsync(i => i.Total), collected = !money ? (decimal?)null : await db.Payments.Where(p => p.Date == Clock.Today && p.VoidedAt == null && p.Method != PayMethod.Account).SumAsync(p => p.Amount),
                due = risk.Where(x => x.Job.PromisedAt < start.AddDays(1) || x.Risk == "Late").Select(x => new { x.Job.Id, x.Job.Code, x.Job.Vehicle!.Plate, x.Job.Vehicle.Kind, Vehicle = x.Job.Vehicle.Make + " " + x.Job.Vehicle.Model, Customer = x.Job.Customer!.Name, x.Job.Customer.Phone, x.Job.Status, x.Job.PromisedAt, x.Risk }),
                appointments = await db.Appointments.Where(a => a.At >= start && a.At < start.AddDays(1) && a.Status == AppointmentStatus.Booked).OrderBy(a => a.At).Select(a => new { a.Id, a.At, a.Name, a.Phone, a.Plate, a.Kind, a.Vehicle, a.Want }).ToListAsync(),
                waiting = new
                {
                    quotes = jobs.Count(j => j.Lines.Any(l => l.State == LineState.Proposed)), checks = jobs.Count(j => j.Status == JobStatus.Checking) + steps.Count(s => s.Status == StepStatus.Check), asks = await db.Asks.CountAsync(a => a.Status == AskStatus.Open),
                    issue = jobs.SelectMany(j => j.Lines.Where(l => l.State == LineState.Approved).SelectMany(l => l.Parts)).Count(p => p.Issued < p.Qty), purchases = await db.Purchases.CountAsync(p => p.Status == PurchaseStatus.Pending),
                    lowStock = await db.Balances.CountAsync(x => x.Warehouse!.BranchId == db.At && x.Item!.IsActive && x.Qty < x.Item.MinQty), feedbacks = await db.Feedbacks.CountAsync(f => f.Reply == "" && f.Score <= 3)
                }
            };
        }).Need("dashboard.view");
    }
}
