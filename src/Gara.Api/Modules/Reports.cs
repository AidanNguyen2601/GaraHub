using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public static class Reports
{
    private static decimal Pct(decimal a, decimal b) => b == 0 ? 0 : Math.Round(100 * a / b, 1);

    public static void Map(RouteGroupBuilder api)
    {
        var g = api.MapGroup("/reports").Allow(Role.Manager, Role.Accountant);
        // Doanh thu trước thuế, giá vốn phụ tùng, công thợ biến đổi của các xe đã giao trong kỳ.
        g.MapGet("/revenue", async (DateOnly from, DateOnly to, GaraDb db) =>
        {
            var inv = await db.Invoices.AsNoTracking().Where(i => i.Date >= from && i.Date <= to).Select(i => new { i.Date, i.JobId, i.Payer, i.TaxPercent, i.Labor, i.Parts, i.Net, i.Tax, i.Total, i.Job!.Vehicle!.Kind }).ToListAsync();
            var (a, z) = (from.Start(), to.AddDays(1).Start());
            var jobs = db.Jobs.Where(j => j.DeliveredAt >= a && j.DeliveredAt < z);
            var cost = await db.JobParts.Where(p => p.Line!.State == LineState.Approved && jobs.Any(j => j.Id == p.Line.JobId)).GroupBy(p => p.Line!.Payer == Payer.Warranty).Select(x => new { Warranty = x.Key, Cost = x.Sum(p => p.Cost) }).ToListAsync();
            var wages = await db.Earnings.Where(e => jobs.Any(j => j.Id == e.Step!.JobId)).SumAsync(e => e.Amount);
            var trades = await db.JobLines.Where(l => l.State == LineState.Approved && l.Payer != Payer.Warranty && jobs.Any(j => j.Id == l.JobId)).GroupBy(l => l.Trade).Select(x => new { Trade = x.Key, Count = x.Count(), Labor = x.Sum(l => l.Price * (1 - l.DiscountPercent / 100)), Parts = x.SelectMany(l => l.Parts).Sum(p => p.Qty * p.Price * (1 - p.DiscountPercent / 100)) }).ToListAsync();
            decimal Net(decimal v, decimal t) => v / (1 + t / 100);
            var (net, labor, parts) = (inv.Sum(i => i.Net), inv.Sum(i => Net(i.Labor, i.TaxPercent)).Whole(), inv.Sum(i => Net(i.Parts, i.TaxPercent)).Whole());
            var goods = cost.Sum(c => c.Cost).Whole();
            return new
            {
                total = new { Jobs = inv.Select(i => i.JobId).Distinct().Count(), Gross = inv.Sum(i => i.Total), Tax = inv.Sum(i => i.Tax), Net = net, Labor = labor, Parts = parts, Goods = goods, WarrantyGoods = cost.Where(c => c.Warranty).Sum(c => c.Cost).Whole(), Wages = wages, Margin = net - goods - wages, MarginPercent = Pct(net - goods - wages, net) },
                days = inv.GroupBy(i => i.Date).OrderBy(x => x.Key).Select(x => new { Date = x.Key, Jobs = x.Select(i => i.JobId).Distinct().Count(), Labor = x.Sum(i => Net(i.Labor, i.TaxPercent)).Whole(), Parts = x.Sum(i => Net(i.Parts, i.TaxPercent)).Whole(), Net = x.Sum(i => i.Net) }),
                kinds = inv.GroupBy(i => i.Kind).Select(x => new { Kind = x.Key, Jobs = x.Select(i => i.JobId).Distinct().Count(), Net = x.Sum(i => i.Net) }), payers = inv.GroupBy(i => i.Payer).Select(x => new { Payer = x.Key, Total = x.Sum(i => i.Total) }), trades
            };
        });
        // Năng suất = giờ định mức hoàn thành trên giờ bấm máy. Tỷ lệ có việc = giờ bấm máy trên giờ có mặt.
        g.MapGet("/crew", async (DateOnly from, DateOnly to, GaraDb db) =>
        {
            var (a, z) = (from.Start(), to.AddDays(1).Start());
            var earned = await db.Earnings.Where(e => e.Date >= from && e.Date <= to).GroupBy(e => e.UserId).Select(x => new { x.Key, Std = x.Sum(e => e.StdMinutes), Real = x.Sum(e => e.RealMinutes), Amount = x.Sum(e => e.Amount), Steps = x.Count(), Redo = x.Count(e => e.Step!.Redo > 0) }).ToDictionaryAsync(x => x.Key);
            var logged = await db.Logs.Where(l => l.StartedAt >= a && l.StartedAt < z && l.EndedAt != null).GroupBy(l => l.UserId).Select(x => new { x.Key, Minutes = x.Sum(l => l.Minutes), Rework = x.Where(l => l.Rework).Sum(l => l.Minutes) }).ToDictionaryAsync(x => x.Key);
            var present = await db.Attendances.Where(x => x.Date >= from && x.Date <= to && x.OutAt != null).GroupBy(x => x.UserId).Select(x => new { x.Key, Minutes = x.Sum(v => v.Minutes), Days = x.Select(v => v.Date).Distinct().Count() }).ToDictionaryAsync(x => x.Key);
            return (await db.Users.Where(u => u.Role == Role.Technician && u.BranchIds.Contains(db.At)).OrderBy(u => u.FullName).ToListAsync()).Select(u =>
            {
                var (e, l, p) = (earned.GetValueOrDefault(u.Id), logged.GetValueOrDefault(u.Id), present.GetValueOrDefault(u.Id));
                return new { u.Id, Name = u.FullName, u.Trades, u.Scheme, Steps = e?.Steps ?? 0, Std = e?.Std ?? 0, Real = e?.Real ?? 0, Logged = l?.Minutes ?? 0, Rework = l?.Rework ?? 0, Present = p?.Minutes ?? 0, Days = p?.Days ?? 0, Redo = e?.Redo ?? 0, Amount = e?.Amount ?? 0, Efficiency = Pct(e?.Std ?? 0, e?.Real ?? 0), Utilization = Pct(l?.Minutes ?? 0, p?.Minutes ?? 0) };
            });
        });
        // Xe nằm chờ vì đâu: phút trong giờ mở cửa giữa lúc tạm dừng và lượt bấm giờ kế tiếp của cùng công đoạn.
        g.MapGet("/waiting", async (DateOnly from, DateOnly to, GaraDb db, Ops ops) =>
        {
            var b = await ops.Branch();
            var (a, z) = (from.Start(), to.AddDays(1).Start());
            var steps = await db.Steps.AsNoTracking().Include(s => s.Logs).Include(s => s.Job).ThenInclude(j => j!.Vehicle).Where(s => s.Logs.Any(l => l.EndedAt >= a && l.EndedAt < z)).ToListAsync();
            var list = new List<(PauseReason Reason, int Minutes, Step Step)>();
            foreach (var s in steps)
            {
                var logs = s.Logs.OrderBy(l => l.StartedAt).ToList();
                foreach (var l in logs.Where(l => l.EndedAt >= a && l.EndedAt < z && l.Reason is PauseReason.Parts or PauseReason.Customer or PauseReason.Bay or PauseReason.Switch))
                {
                    if (logs.Any(o => o != l && o.StartedAt < l.EndedAt && (o.EndedAt ?? Clock.UtcNow) > l.EndedAt)) continue; // còn thợ khác đang làm
                    var next = logs.Where(o => o.StartedAt >= l.EndedAt).Select(o => (DateTimeOffset?)o.StartedAt).FirstOrDefault() ?? (s.DoneAt >= l.EndedAt ? s.DoneAt : Clock.UtcNow);
                    list.Add((l.Reason!.Value, WorkTime.Between(b, l.EndedAt!.Value, next!.Value), s));
                }
            }
            return new { reasons = list.GroupBy(x => x.Reason).Select(x => new { Reason = x.Key, Minutes = x.Sum(v => v.Minutes), Count = x.Count() }).OrderByDescending(x => x.Minutes), top = list.OrderByDescending(x => x.Minutes).Take(20).Select(x => new { x.Step.JobId, x.Step.Job!.Code, x.Step.Job.Vehicle!.Plate, x.Step.Job.Vehicle.Kind, Step = x.Step.Name, x.Reason, x.Minutes }) };
        });
        // So định mức với thực tế từng công việc, để chỉnh lại định mức.
        g.MapGet("/operations", async (DateOnly from, DateOnly to, GaraDb db) =>
        {
            var (a, z) = (from.Start(), to.AddDays(1).Start());
            var lines = await db.JobLines.AsNoTracking().Include(l => l.Steps).ThenInclude(s => s.Logs).Include(l => l.Parts).Where(l => l.State == LineState.Approved && l.Job!.BranchId == db.At && l.Job.DeliveredAt >= a && l.Job.DeliveredAt < z).ToListAsync();
            return lines.GroupBy(l => l.OperationId is { } o ? "o" + o : l.Name).Select(x => { var (std, real) = (x.Sum(l => l.Steps.Sum(s => s.Minutes)), x.Sum(l => l.Steps.Sum(s => s.Logs.Sum(v => v.Minutes)))); return new { Id = x.Key, x.First().Name, x.First().Trade, Count = x.Count(), Labor = x.Sum(Ops.Amount), Parts = x.Sum(l => l.Parts.Sum(Ops.Amount)), Std = std / x.Count(), Real = real / x.Count(), Ratio = Pct(real, std), Redo = x.Count(l => l.Steps.Any(s => s.Redo > 0)), Warranty = x.Count(l => l.Payer == Payer.Warranty) }; }).OrderByDescending(x => x.Labor + x.Parts);
        });
        g.MapGet("/service", async (DateOnly from, DateOnly to, GaraDb db, Ops ops) => await Service(db, await ops.Branch(), from, to));
        g.MapGet("/chain", async (DateOnly from, DateOnly to, GaraDb db, Me me) =>
        {
            var (a, z) = (from.Start(), to.AddDays(1).Start());
            var list = new List<object>();
            foreach (var b in await db.Branches.Where(b => b.IsActive && (me.User.Role == Role.Admin || me.User.BranchIds.Contains(b.Id))).OrderBy(b => b.Id).ToListAsync())
            {
                db.At = b.Id;
                var inv = await db.Invoices.Where(i => i.Date >= from && i.Date <= to).GroupBy(i => 1).Select(x => new { Net = x.Sum(i => i.Net), Jobs = x.Select(i => i.JobId).Distinct().Count() }).FirstOrDefaultAsync();
                var goods = await db.JobParts.Where(p => p.Line!.State == LineState.Approved && p.Line.Job!.BranchId == b.Id && p.Line.Job.DeliveredAt >= a && p.Line.Job.DeliveredAt < z).SumAsync(p => p.Cost);
                var e = await db.Earnings.Where(x => x.Date >= from && x.Date <= to).GroupBy(x => 1).Select(x => new { Amount = x.Sum(v => v.Amount), Std = x.Sum(v => v.StdMinutes), Real = x.Sum(v => v.RealMinutes) }).FirstOrDefaultAsync();
                var (logged, present) = (await db.Logs.Where(l => l.StartedAt >= a && l.StartedAt < z).SumAsync(l => l.Minutes), await db.Attendances.Where(x => x.Date >= from && x.Date <= to).SumAsync(x => x.Minutes));
                var net = inv?.Net ?? 0;
                list.Add(new { b.Id, b.Name, b.City, Jobs = inv?.Jobs ?? 0, Net = net, Margin = (net - goods - (e?.Amount ?? 0)).Whole(), Efficiency = Pct(e?.Std ?? 0, e?.Real ?? 0), Utilization = Pct(logged, present), service = await Service(db, b, from, to) });
            }
            return list;
        });
    }
    public record ServiceStat(int Delivered, int OnTime, decimal OnTimePercent, decimal Hours, decimal Score, int Reviews, int Redo);
    private static async Task<ServiceStat> Service(GaraDb db, Branch b, DateOnly from, DateOnly to)
    {
        var (a, z) = (from.Start(), to.AddDays(1).Start());
        var jobs = await db.Jobs.Where(j => j.DeliveredAt >= a && j.DeliveredAt < z).Select(j => new { j.ReceivedAt, j.PromisedAt, j.ReadyAt, Redo = db.Steps.Any(s => s.JobId == j.Id && s.Redo > 0) }).ToListAsync();
        var f = await db.Feedbacks.Where(x => x.At >= a && x.At < z).Select(x => x.Score).ToListAsync();
        var ok = jobs.Count(j => j.ReadyAt <= j.PromisedAt);
        return new(jobs.Count, ok, Pct(ok, jobs.Count), jobs.Count == 0 ? 0 : Math.Round((decimal)jobs.Average(j => WorkTime.Between(b, j.ReceivedAt, j.ReadyAt ?? j.ReceivedAt)) / 60, 1), f.Count == 0 ? 0 : Math.Round((decimal)f.Average(), 1), f.Count, jobs.Count(j => j.Redo));
    }
}
