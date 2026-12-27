using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public record AdjustReq(int UserId, DateOnly Month, decimal Amount, string? Note);

/// <summary>Công thợ và bảng công tháng.</summary>
public static class Pay
{
    private static readonly Role[] See = [Role.Manager, Role.Accountant];
    private static DateOnly First(DateOnly d) => new(d.Year, d.Month, 1);
    private static object Row(PayrollLine l) => new { l.UserId, Name = l.User!.FullName, l.User.Trades, l.Scheme, l.Base, l.Variable, l.Adjust, Total = l.Base + l.Variable + l.Adjust, l.StdMinutes, l.RealMinutes, l.PresentMinutes, l.Days, l.Steps };
    private static async Task<object> Earnings(GaraDb db, int userId, DateOnly month) => await db.Earnings.Where(e => e.UserId == userId && e.Date >= month && e.Date < month.AddMonths(1)).OrderByDescending(e => e.Id).Select(e => new { e.Id, e.Date, Step = e.Step!.Name, Line = e.Step.Line!.Name, e.Step.Job!.Code, e.Step.Job.Vehicle!.Plate, e.Step.Job.Vehicle.Kind, e.Share, e.StdMinutes, e.RealMinutes, e.Amount, e.Scheme, e.Step.Redo }).ToListAsync();

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/payroll", async (DateOnly month, GaraDb db, Ops ops) =>
        {
            month = First(month);
            var closed = await db.Payrolls.AsNoTracking().Include(p => p.Lines).ThenInclude(l => l.User).FirstOrDefaultAsync(p => p.Month == month);
            var lines = closed?.Lines ?? await ops.PayLines(month);
            return new { month, closed = closed is null ? null : new { closed.ClosedAt, closed.ClosedBy }, canClose = closed is null && month.AddMonths(1) <= Clock.Today, lines = lines.OrderBy(l => l.User!.FullName).Select(Row) };
        }).Need("payroll.view");
        api.MapGet("/payroll/{userId:int}", async (int userId, DateOnly month, GaraDb db) => { month = First(month); return new { earnings = await Earnings(db, userId, month), adjusts = await db.Adjusts.Where(a => a.UserId == userId && a.Month == month).OrderBy(a => a.Id).Select(a => new { a.Id, a.Amount, a.Note }).ToListAsync() }; }).Need("payroll.view");
        api.MapPost("/payroll/close", (DateOnly month, Ops ops) => ops.Run(() => ops.ClosePayroll(month))).Need("payroll.edit");
        api.MapPost("/payroll/adjust", (AdjustReq r, Ops ops) => ops.Run(async () =>
        {
            var month = First(r.Month);
            AppError.If(r.Amount == 0, "Nhập số tiền thưởng (dương) hoặc phạt (âm).");
            AppError.If(await ops.Db.Payrolls.AnyAsync(p => p.Month == month), "Tháng này đã chốt bảng công.");
            AppError.If(!await ops.Db.Users.AnyAsync(u => u.Id == r.UserId && u.Role == Role.Technician && u.BranchIds.Contains(ops.Db.At)), "Thợ không thuộc chi nhánh này.");
            ops.Db.Adjusts.Add(new PayAdjust { UserId = r.UserId, Month = month, Amount = r.Amount.Whole(), Note = r.Note.Need("lý do"), ById = ops.Me.Id });
            ops.Log("Thưởng, phạt thợ", $"{(await ops.Db.Users.FindAsync(r.UserId))?.FullName}: {r.Amount.Vnd()}. {r.Note}");
        })).Need("payroll.edit");
        api.MapDelete("/payroll/adjust/{id:int}", (int id, Ops ops) => ops.Run(async () => { var a = await ops.Db.Adjusts.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Khoản thưởng, phạt"); AppError.If(await ops.Db.Payrolls.AnyAsync(p => p.Month == a.Month), "Tháng này đã chốt bảng công."); ops.Db.Remove(a); ops.Log("Xóa thưởng, phạt", a.Note); })).Need("payroll.edit");
        // Thợ xem công của chính mình; phần chưa qua kiểm tra cuối là tạm tính.
        api.MapGet("/my/pay", async (DateOnly? month, GaraDb db, Ops ops) =>
        {
            var m = First(month ?? Clock.Today);
            var me = ops.Me.User;
            var closed = await db.Payrolls.AsNoTracking().Where(p => p.Month == m).SelectMany(p => p.Lines).Include(l => l.User).FirstOrDefaultAsync(l => l.UserId == me.Id);
            var line = closed ?? (await ops.PayLines(m)).FirstOrDefault(l => l.UserId == me.Id);
            var b = await ops.Branch();
            var logs = await db.Logs.Where(l => l.UserId == me.Id && l.StartedAt >= Clock.Today.Start()).ToListAsync();
            return new { month = m, closed = closed is not null, total = line is null ? null : Row(line), earnings = await Earnings(db, me.Id, m), today = logs.Sum(l => l.EndedAt is null ? WorkTime.Logged(b, l.StartedAt, Clock.UtcNow) : l.Minutes), pending = await db.StepWorkers.CountAsync(w => w.UserId == me.Id && db.Steps.Any(s => s.Id == w.StepId && s.Status == StepStatus.Done && !db.Earnings.Any(e => e.StepId == s.Id && e.UserId == me.Id))) };
        }).Need("work.clock");
    }
}
