using Microsoft.EntityFrameworkCore;
using Gara.Api.Data;

namespace Gara.Api.Core;

public record WorkerReq(int UserId, decimal Share = 100);

public partial class Ops
{
    /// <summary>Công đoạn kèm lệnh đầy đủ, để biết thứ tự và chuyển trạng thái lệnh.</summary>
    private async Task<(Job Job, Step Step)> StepOf(int id)
    {
        var jobId = await db.Steps.Where(s => s.Id == id).Select(s => (int?)s.JobId).FirstOrDefaultAsync() ?? throw AppError.NotFound("Công đoạn");
        var j = await Job(jobId);
        return (j, j.Lines.SelectMany(l => l.Steps).First(s => s.Id == id));
    }
    private static void Alive(Job j) => AppError.If(j.Status is not (JobStatus.Working or JobStatus.Checking), j.Status is JobStatus.Received or JobStatus.Quoted ? "Lệnh chưa được khách duyệt." : "Lệnh không còn sửa chữa.");

    public async Task Assign(int stepId, List<WorkerReq> workers, int? bayId, DateTimeOffset? plannedAt)
    {
        var (j, s) = await StepOf(stepId);
        Alive(j);
        AppError.If(s.Status == StepStatus.Done, "Công đoạn đã xong.");
        AppError.If(workers.Select(w => w.UserId).Distinct().Count() != workers.Count, "Mỗi thợ chỉ chọn một lần.");
        AppError.If(workers.Count > 0 && (workers.Any(w => w.Share <= 0) || workers.Sum(w => w.Share) != 100), "Tỷ lệ tham gia phải cộng đủ 100%.");
        var ids = workers.Select(w => w.UserId).ToList();
        var ok = await db.Users.Where(u => ids.Contains(u.Id) && u.IsActive && u.Role == Role.Technician && u.BranchIds.Contains(db.At)).CountAsync();
        AppError.If(ok != ids.Count, "Thợ không thuộc chi nhánh này.");
        AppError.If(s.Logs.Any(l => !ids.Contains(l.UserId)), "Không bỏ được thợ đã bấm giờ ở công đoạn này.");
        if (bayId is { } b) AppError.If(!await db.Bays.AnyAsync(x => x.Id == b && x.IsActive), "Khoang không tồn tại.");
        foreach (var w in s.Workers.Where(w => !ids.Contains(w.UserId)).ToList()) s.Workers.Remove(w);
        foreach (var w in workers)
            if (s.Workers.FirstOrDefault(x => x.UserId == w.UserId) is { } old) old.Share = w.Share; else s.Workers.Add(new StepWorker { UserId = w.UserId, Share = w.Share });
        (s.BayId, s.PlannedAt) = (bayId, plannedAt);
        Log("Phân việc", $"{j.Code}: {s.Name}, {workers.Count} thợ");
    }
    /// <summary>Thợ tự nhận một công đoạn chưa ai làm, đúng tổ nghề.</summary>
    public async Task Claim(int stepId)
    {
        var (j, s) = await StepOf(stepId);
        Alive(j);
        AppError.If(s.Status == StepStatus.Done || s.Workers.Count > 0, "Công đoạn đã có người nhận.");
        AppError.If(!me.User.Trades.Contains(s.Trade.ToString()), "Công đoạn không thuộc tổ của bạn. Nhờ quản đốc phân việc.");
        s.Workers.Add(new StepWorker { UserId = me.User.Id, Share = 100 });
        Log("Nhận việc", $"{j.Code}: {s.Name}");
    }

    private async Task Stop(WorkLog l, PauseReason reason, DateTimeOffset? at = null)
    {
        l.EndedAt = at ?? Clock.UtcNow;
        l.Minutes = WorkTime.Logged(await Branch(), l.StartedAt, l.EndedAt.Value);
        l.Reason = reason;
    }
    public async Task Start(int stepId, bool switching = false)
    {
        var (j, s) = await StepOf(stepId);
        Alive(j);
        AppError.If(s.Status is StepStatus.Done or StepStatus.Check, "Công đoạn đã xong.");
        if (s.Workers.Count == 0) { await Claim(stepId); }
        AppError.If(s.Workers.All(w => w.UserId != me.User.Id), "Công đoạn được giao cho thợ khác.");
        var before = s.Parallel ? null : j.Lines.First(l => l.Id == s.LineId).Steps.Where(x => x.Seq < s.Seq && x.Status != StepStatus.Done).OrderBy(x => x.Seq).FirstOrDefault();
        AppError.If(before is not null, $"Chờ công đoạn trước: {before?.Name}.");
        // Tìm trên toàn chuỗi vì thợ có thể đi hỗ trợ chi nhánh khác.
        var running = await db.Logs.IgnoreQueryFilters().Include(l => l.Step).ThenInclude(x => x!.Job).FirstOrDefaultAsync(l => l.UserId == me.User.Id && l.EndedAt == null);
        if (running is not null)
        {
            AppError.If(running.StepId == s.Id, "Đồng hồ đang chạy.");
            AppError.If(!switching || running.BranchId != db.At, $"Bạn đang làm {running.Step!.Name}, lệnh {running.Step.Job!.Code}. Dừng việc đó trước.");
            await Stop(running, PauseReason.Switch);
            await Rest(running.StepId, PauseReason.Switch, running.Id);
        }
        await Present();
        await db.SaveChangesAsync(); // nhả đồng hồ cũ trước khi chạy đồng hồ mới
        db.Logs.Add(new WorkLog { StepId = s.Id, UserId = me.User.Id, StartedAt = Clock.UtcNow, Rework = s.Redo > 0 });
        (s.Status, s.Reason) = (StepStatus.Working, null);
        s.StartedAt ??= Clock.UtcNow;
        if (j.Status == JobStatus.Checking) j.Status = JobStatus.Working;
    }
    /// <summary>Không còn ai bấm giờ thì công đoạn chuyển sang tạm dừng.</summary>
    private async Task Rest(int stepId, PauseReason reason, int except)
    {
        var s = await db.Steps.IgnoreQueryFilters().FirstAsync(x => x.Id == stepId);
        if (s.Status == StepStatus.Working && !await db.Logs.IgnoreQueryFilters().AnyAsync(l => l.StepId == stepId && l.EndedAt == null && l.Id != except)) (s.Status, s.Reason) = (StepStatus.Paused, reason);
    }
    public async Task Pause(int stepId, PauseReason reason)
    {
        AppError.If(reason is PauseReason.Done or PauseReason.Closing, "Chọn lý do tạm dừng.");
        var l = await db.Logs.FirstOrDefaultAsync(x => x.StepId == stepId && x.UserId == me.User.Id && x.EndedAt == null) ?? throw new AppError("Đồng hồ của bạn không chạy ở công đoạn này.");
        await Stop(l, reason);
        await Rest(stepId, reason, l.Id);
    }
    public async Task Finish(int stepId, string? note)
    {
        var (j, s) = await StepOf(stepId);
        Alive(j);
        AppError.If(s.Status is not (StepStatus.Working or StepStatus.Paused), s.Status == StepStatus.Waiting ? "Bấm bắt đầu trước khi báo xong." : "Công đoạn đã báo xong.");
        AppError.If(!me.Can("shop.anystep") && s.Workers.All(w => w.UserId != me.User.Id), "Công đoạn được giao cho thợ khác.");
        AppError.If(s.NeedsPhoto && !await db.Files.AnyAsync(f => f.Owner == "step:" + s.Id), "Công đoạn này cần ảnh trước khi báo xong.");
        foreach (var l in s.Logs.Where(l => l.EndedAt is null)) await Stop(l, PauseReason.Done);
        (s.Status, s.Reason, s.DoneAt) = (s.NeedsCheck ? StepStatus.Check : StepStatus.Done, null, Clock.UtcNow);
        if (!string.IsNullOrWhiteSpace(note)) s.Note = note.Cut(1000);
        Advance(j);
    }
    private static void Redo(Step s, string note) { (s.Status, s.Reason, s.DoneAt, s.RedoNote) = (StepStatus.Paused, null, null, note.Cut(1000)); s.Redo++; }
    public async Task CheckStep(int stepId, bool pass, string? note)
    {
        var (j, s) = await StepOf(stepId);
        AppError.If(s.Status != StepStatus.Check, "Công đoạn không chờ kiểm tra.");
        if (pass) (s.Status, s.CheckedBy) = (StepStatus.Done, me.Name); else Redo(s, note.Need("chỗ cần làm lại", 1000));
        Log(pass ? "Công đoạn đạt" : "Trả lại làm lại", $"{j.Code}: {s.Name}. {note}");
        Advance(j);
    }
    /// <summary>Kiểm tra cuối. Đạt thì ghi công thợ và xe chờ giao; chưa đạt thì các công đoạn được chọn quay lại xưởng.</summary>
    public async Task CheckJob(int id, bool pass, List<int>? redo, string? note)
    {
        var j = await Job(id);
        AppError.If(j.Status != JobStatus.Checking, "Xe chưa xong hết công đoạn.");
        var steps = j.Lines.Where(l => l.State == LineState.Approved).SelectMany(l => l.Steps).ToList();
        if (!pass)
        {
            AppError.If(redo is not { Count: > 0 }, "Chọn công đoạn cần làm lại.");
            note = note.Need("chỗ cần làm lại", 1000);
            foreach (var x in redo!) Redo(steps.FirstOrDefault(s => s.Id == x) ?? throw AppError.NotFound("Công đoạn"), note);
            (j.Status, j.CheckNote) = (JobStatus.Working, note);
            Log("Kiểm tra cuối chưa đạt", $"{j.Code}: {note}");
            return;
        }
        var missing = j.Lines.Where(l => l.State == LineState.Approved).SelectMany(l => l.Parts).FirstOrDefault(p => p.Issued < p.Qty);
        AppError.If(missing is not null, $"Chưa xuất đủ {missing?.Item?.Name} cho lệnh.");
        AppError.If(j.Lines.Any(l => l.State == LineState.Proposed), "Còn hạng mục chờ khách duyệt. Khách từ chối thì ghi từ chối trước.");
        (j.Status, j.ReadyAt, j.CheckNote, j.CheckedBy) = (JobStatus.Ready, Clock.UtcNow, note.Cut(2000), me.Name);
        await Earn(j);
        Log("Kiểm tra cuối đạt", j.Code);
    }
    private async Task Earn(Job j)
    {
        var tax = await TaxPercent(Clock.Today);
        var had = await db.Earnings.Where(e => e.Step!.JobId == j.Id).Select(e => new { e.StepId, e.UserId }).ToListAsync();
        var ids = j.Lines.SelectMany(l => l.Steps).SelectMany(s => s.Workers).Select(w => w.UserId).Distinct().ToList();
        var users = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id);
        foreach (var l in j.Lines.Where(l => l.State == LineState.Approved))
        {
            var all = l.Steps.Sum(s => s.Minutes);
            foreach (var s in l.Steps)
                foreach (var w in s.Workers.Where(w => had.All(h => h.StepId != s.Id || h.UserId != w.UserId)))
                {
                    var (u, share) = (users[w.UserId], w.Share / 100);
                    var labor = all == 0 ? 0 : Amount(l) / (1 + tax / 100) * s.Minutes / all;
                    var amount = u.Scheme switch { PayScheme.Piece => s.PieceRate * share, PayScheme.Hours => s.Minutes * share / 60 * u.HourRate, PayScheme.Percent => labor * share * u.Percent / 100, _ => 0 };
                    db.Earnings.Add(new Earning { UserId = u.Id, StepId = s.Id, Date = Clock.Today, Scheme = u.Scheme, Share = w.Share, StdMinutes = s.Minutes * share, RealMinutes = s.Logs.Where(x => x.UserId == u.Id).Sum(x => x.Minutes), Amount = amount.Whole() });
                }
        }
    }
    /// <summary>Quản đốc sửa một lượt bấm giờ sai.</summary>
    public async Task FixLog(int id, DateTimeOffset from, DateTimeOffset to, string? reason)
    {
        var l = await db.Logs.Include(x => x.Step).ThenInclude(s => s!.Job).Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Lượt bấm giờ");
        AppError.If(l.EndedAt is null, "Đồng hồ đang chạy, dừng trước khi sửa.");
        AppError.If(await db.Earnings.AnyAsync(e => e.StepId == l.StepId && e.UserId == l.UserId), "Công đã được ghi nhận, không sửa giờ được.");
        AppError.If(to <= from || to > Clock.UtcNow || to - from > TimeSpan.FromHours(16), "Khoảng giờ không hợp lệ.");
        AppError.If(await db.Logs.IgnoreQueryFilters().AnyAsync(x => x.UserId == l.UserId && x.Id != id && x.StartedAt < to && (x.EndedAt == null || x.EndedAt > from)), "Khoảng giờ trùng với lượt khác của thợ.");
        Log("Sửa giờ công", $"{l.Step!.Job!.Code}, {l.User!.FullName}: {l.Minutes} phút. {reason.Need("lý do sửa")}");
        (l.StartedAt, l.EndedAt, l.Minutes, l.Auto) = (from, to, WorkTime.Logged(await Branch(), from, to), false);
    }

    // ---------- Chấm công ----------
    /// <summary>Có mặt hôm nay; bấm giờ đầu ngày cũng tính là vào ca.</summary>
    public async Task<Attendance> Present()
    {
        var a = await db.Attendances.FirstOrDefaultAsync(x => x.UserId == me.User.Id && x.OutAt == null);
        return a ?? db.Attendances.Add(new Attendance { UserId = me.User.Id, Date = Clock.Today, InAt = Clock.UtcNow }).Entity;
    }
    public async Task Leave()
    {
        var a = await db.Attendances.FirstOrDefaultAsync(x => x.UserId == me.User.Id && x.OutAt == null) ?? throw new AppError("Bạn chưa vào ca.");
        if (await db.Logs.FirstOrDefaultAsync(l => l.UserId == me.User.Id && l.EndedAt == null) is { } l) { await Stop(l, PauseReason.Closing); await Rest(l.StepId, PauseReason.Closing, l.Id); }
        a.OutAt = Clock.UtcNow;
        a.Minutes = WorkTime.Logged(await Branch(), a.InAt, a.OutAt.Value);
    }
    /// <summary>Dừng các đồng hồ và ca làm quên tắt. Việc bắt đầu trong giờ dừng ở giờ đóng cửa, việc ngoài giờ dừng cuối ngày.</summary>
    public async Task<int> CloseForgotten()
    {
        var b = await Branch();
        DateTimeOffset? End(DateTimeOffset start)
        {
            var d = DateOnly.FromDateTime(start.Local());
            var close = d.At(b.Close);
            if (start < close) return Clock.UtcNow >= close.AddMinutes(30) ? close : null;
            return Clock.UtcNow >= d.AddDays(1).Start() ? d.AddDays(1).Start().AddMinutes(-1) : null;
        }
        var n = 0;
        foreach (var l in await db.Logs.Where(x => x.EndedAt == null).ToListAsync())
            if (End(l.StartedAt) is { } at) { await Stop(l, PauseReason.Closing, at); l.Auto = true; await Rest(l.StepId, PauseReason.Closing, l.Id); n++; }
        foreach (var a in await db.Attendances.Where(x => x.OutAt == null).ToListAsync())
            if (End(a.InAt) is { } at && !await db.Logs.AnyAsync(l => l.UserId == a.UserId && l.EndedAt == null)) { (a.OutAt, a.Auto) = (at, true); a.Minutes = WorkTime.Logged(b, a.InAt, at); }
        return n;
    }

    // ---------- Bảng công tháng ----------
    public async Task<List<PayrollLine>> PayLines(DateOnly month)
    {
        month = new(month.Year, month.Month, 1);
        var end = month.AddMonths(1);
        var earned = await db.Earnings.Where(e => e.Date >= month && e.Date < end).GroupBy(e => e.UserId).Select(g => new { g.Key, Amount = g.Sum(e => e.Amount), Std = g.Sum(e => e.StdMinutes), Real = g.Sum(e => e.RealMinutes), N = g.Count() }).ToDictionaryAsync(x => x.Key);
        var present = await db.Attendances.Where(a => a.Date >= month && a.Date < end && a.OutAt != null).GroupBy(a => a.UserId).Select(g => new { g.Key, Minutes = g.Sum(a => a.Minutes), Days = g.Select(a => a.Date).Distinct().Count() }).ToDictionaryAsync(x => x.Key);
        var adjust = await db.Adjusts.Where(a => a.Month == month).GroupBy(a => a.UserId).Select(g => new { g.Key, Amount = g.Sum(a => a.Amount) }).ToDictionaryAsync(x => x.Key, x => x.Amount);
        var users = await db.Users.Where(u => u.Role == Role.Technician && u.BranchIds.Contains(db.At)).OrderBy(u => u.FullName).ToListAsync();
        return users.Where(u => u.IsActive || earned.ContainsKey(u.Id)).Select(u =>
        {
            var (e, p) = (earned.GetValueOrDefault(u.Id), present.GetValueOrDefault(u.Id));
            return new PayrollLine { UserId = u.Id, User = u, Scheme = u.Scheme, Base = u.IsActive && u.BranchIds.FirstOrDefault() == db.At ? u.BaseSalary : 0, Variable = e?.Amount ?? 0, Adjust = adjust.GetValueOrDefault(u.Id), StdMinutes = e?.Std ?? 0, RealMinutes = e?.Real ?? 0, Steps = e?.N ?? 0, PresentMinutes = p?.Minutes ?? 0, Days = p?.Days ?? 0 };
        }).ToList();
    }
    public async Task ClosePayroll(DateOnly month)
    {
        month = new(month.Year, month.Month, 1);
        AppError.If(month.AddMonths(1) > Clock.Today, "Chỉ chốt được tháng đã kết thúc.");
        AppError.If(await db.Payrolls.AnyAsync(p => p.Month == month), "Tháng này đã chốt.");
        var lines = await PayLines(month);
        foreach (var l in lines) l.User = null;
        db.Payrolls.Add(new Payroll { Month = month, ClosedAt = Clock.UtcNow, ClosedBy = me.Name, Lines = lines });
        Log("Chốt bảng công", $"{month:MM/yyyy}: {lines.Sum(l => l.Base + l.Variable + l.Adjust).Vnd()}");
    }
}
