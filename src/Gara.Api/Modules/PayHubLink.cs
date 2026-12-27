using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

/// <summary>Chủ xe trả tiền sửa bằng ví PayHub: ghi thành một phiếu thu loại ví điện tử trên lệnh sửa chữa.</summary>
public static class PayHubLink
{
    public static async Task<object> Start(PayHubGate gate, Job j, string back)
    {
        var due = Ops.SumOf(j).Due;
        AppError.If(j.Status != JobStatus.Ready || due <= 0, "Lệnh này chưa tới lúc trả tiền hoặc đã trả đủ.");
        return new { url = await gate.Start(j.Code, due, $"Sửa xe {j.Vehicle!.Plate}, lệnh {j.Code}", $"/payhub/xong?ve={Uri.EscapeDataString(back)}", 60) };
    }
    /// <summary>Ghi nhận một khoản đã trả. Gọi nhiều lần chỉ lập một phiếu; không ghi được thì hoàn lại khách qua PayHub.</summary>
    public static async Task Take(IServiceScopeFactory scopes, PayHubGate gate, PayHubFact f)
    {
        if (!f.Paid || f.Refunded > 0) return;
        using var s = scopes.CreateScope();
        var ops = s.ServiceProvider.GetRequiredService<Ops>();
        var (mark, code) = ("PayHub " + f.Code, PayHubGate.Base(f.OrderRef));
        var j = await ops.Db.Jobs.IgnoreQueryFilters().AsNoTracking().Where(x => x.Code == code).Select(x => new { x.Id, x.BranchId }).FirstOrDefaultAsync();
        if (j is null) { await gate.GiveBack(f, "Không khớp lệnh sửa chữa nào của GaraHub"); return; }
        ops.Db.At = j.BranchId;
        try { await ops.Run(async () => { if (!await ops.Db.Payments.AnyAsync(p => p.JobId == j.Id && p.Ref == mark)) await ops.Pay(j.Id, PayKind.Payment, PayMethod.Wallet, f.Amount, null, mark); }); }
        catch (AppError e) { await gate.GiveBack(f, e.Message); }
    }
    public static void Map(WebApplication app)
    {
        // Tin PayHub gửi tới. Trả lỗi thì PayHub tự gửi lại.
        app.MapPost("/payhub/ipn", async (HttpContext c, PayHubGate gate, IServiceScopeFactory scopes) =>
        {
            if (await gate.Hear(c.Request) is not { } x) return Results.Json(new { message = "Chữ ký không đúng." }, statusCode: 401);
            if (x.Event == "paid") await Take(scopes, gate, x.Fact);
            return Results.Ok(new { ok = true });
        }).AllowAnonymous();
        // Khách quay về từ PayHub: hỏi lại PayHub rồi đưa về trang cần xem.
        app.MapGet("/payhub/xong", async (string? ve, string? orderRef, PayHubGate gate, IServiceScopeFactory scopes) =>
        {
            var note = "Chưa nhận được thanh toán. Nếu bạn đã trả, tiền sẽ được ghi nhận trong ít phút.";
            try { if (gate.On && orderRef is { Length: > 3 and < 80 } && await gate.Ask(orderRef) is { Paid: true } f) { await Take(scopes, gate, f); note = "Đã ghi nhận thanh toán. Bạn có thể đóng trang này và quay lại ứng dụng."; } }
            catch (AppError) { /* tin có chữ ký sẽ tới sau */ }
            if (ve is ['/', not ('/' or '\\'), ..] or "/") return Results.Redirect(ve);
            return Results.Content($"<!doctype html><html lang=\"vi\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>PayHub</title><p style=\"font:18px/1.6 sans-serif;max-width:30em;margin:18vh auto;padding:0 20px\">{note}</p></html>", "text/html; charset=utf-8");
        }).AllowAnonymous().RequireRateLimiting("public");
    }
}
