using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

/// <summary>Ảnh xe khi nhận, ảnh công đoạn, ảnh hư hỏng, chứng từ. Chủ xe xem được ảnh của lệnh mình.</summary>
public static class Files
{
    private static readonly Dictionary<string, string> Types = new() { [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp", [".pdf"] = "application/pdf" };
    private static string Folder(IConfiguration cfg) => cfg["Storage:Path"] is { Length: > 0 } p ? p : Path.Combine(AppContext.BaseDirectory, "files");
    private static string PathOf(IConfiguration cfg, Guid id) => Path.Combine(Folder(cfg), id.ToString("N"));

    /// <summary>Đối tượng gắn tệp phải thuộc chi nhánh đang làm việc.</summary>
    private static async Task Own(GaraDb db, string owner)
    {
        var parts = owner.Split(':');
        AppError.If(parts.Length != 2 || !int.TryParse(parts[1], out _), "Đối tượng đính kèm không hợp lệ.");
        var id = int.Parse(parts[1]);
        if (!(parts[0] switch { "job" => await db.Jobs.AnyAsync(x => x.Id == id), "step" => await db.Steps.AnyAsync(x => x.Id == id), "ask" => await db.Asks.AnyAsync(x => x.Id == id), "purchase" => await db.Purchases.AnyAsync(x => x.Id == id), _ => false })) throw AppError.NotFound("Đối tượng");
    }
    /// <summary>Mọi ảnh của một lệnh: lúc nhận xe, theo công đoạn, theo hư hỏng phát sinh.</summary>
    public static async Task<List<StoredFile>> OfJob(GaraDb db, int jobId)
    {
        var steps = await db.Steps.IgnoreQueryFilters().Where(s => s.JobId == jobId).Select(s => s.Id).ToListAsync();
        var asks = await db.Asks.IgnoreQueryFilters().Where(a => steps.Contains(a.StepId)).Select(a => a.Id).ToListAsync();
        var owners = steps.Select(s => "step:" + s).Concat(asks.Select(a => "ask:" + a)).Append("job:" + jobId).ToList();
        return await db.Files.AsNoTracking().Where(f => owners.Contains(f.Owner)).OrderBy(f => f.At).ToListAsync();
    }
    public static IResult Send(IConfiguration cfg, StoredFile f) => Results.File(PathOf(cfg, f.Id), f.ContentType, f.ContentType.StartsWith("image/") ? null : f.Name);

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/files", async (string owner, GaraDb db) => { await Own(db, owner); return await db.Files.Where(f => f.Owner == owner).OrderBy(f => f.At).Select(f => new { f.Id, f.Name, f.Size, f.ContentType, f.At }).ToListAsync(); });
        api.MapGet("/files/{id:guid}", async (Guid id, GaraDb db, IConfiguration cfg) =>
        {
            var f = await db.Files.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Tệp");
            await Own(db, f.Owner);
            return Send(cfg, f);
        });
        api.MapPost("/files", async (string owner, IFormFile file, GaraDb db, Me me, IConfiguration cfg) =>
        {
            await Own(db, owner);
            AppError.If(file.Length is 0 or > 10 * 1024 * 1024, "Tệp tối đa 10 MB.");
            if (!Types.TryGetValue(Path.GetExtension(file.FileName).ToLowerInvariant(), out var type)) throw new AppError("Chỉ nhận ảnh JPG, PNG, WebP hoặc PDF.");
            AppError.If(await db.Files.CountAsync(f => f.Owner == owner) >= 30, "Mỗi mục tối đa 30 tệp.");
            var f = new StoredFile { Id = Guid.NewGuid(), Owner = owner, Name = Path.GetFileName(file.FileName).Cut(200), ContentType = type, Size = file.Length, At = Clock.UtcNow, UserId = me.Id };
            Directory.CreateDirectory(Folder(cfg));
            await using (var s = File.Create(PathOf(cfg, f.Id))) await file.CopyToAsync(s);
            db.Files.Add(f);
            await db.SaveChangesAsync();
            return new { f.Id, f.Name, f.Size };
        }).DisableAntiforgery();
        // Người chụp tự xóa ảnh chụp nhầm trong ngày; sau đó cần quản đốc.
        api.MapDelete("/files/{id:guid}", async (Guid id, GaraDb db, Me me, IConfiguration cfg) =>
        {
            var f = await db.Files.FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Tệp");
            await Own(db, f.Owner);
            if (!me.Can("files.delete") && (f.UserId != me.Id || f.At < Clock.Today.Start())) throw AppError.Forbidden();
            db.Files.Remove(f);
            await db.SaveChangesAsync();
            File.Delete(PathOf(cfg, id));
        });
    }
}
