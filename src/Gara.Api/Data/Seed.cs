using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;

namespace Gara.Api.Data;

public static class Seed
{
    public static async Task RunAsync(IServiceProvider sp, IConfiguration cfg, ILogger log)
    {
        var db = sp.GetRequiredService<GaraDb>();
        await db.Database.MigrateAsync();
        if (await db.Users.AnyAsync()) return;
        var password = cfg["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(password)) { password = Passwords.Generate(); log.LogWarning("Mật khẩu admin được sinh tự động: {Password}", password); }
        AddUser(db, "admin", "Quản trị chuỗi", Role.Admin, password, []);
        db.TaxRates.AddRange(
            new TaxRate { From = new(2025, 7, 1), Percent = 8, Note = "Nghị quyết 204/2025/QH15, đến hết 31/12/2026" },
            new TaxRate { From = new(2027, 1, 1), Percent = 10, Note = "Hết thời gian giảm thuế. Sửa nếu có văn bản gia hạn" });
        await db.SaveChangesAsync();
        if (cfg["Seed:DemoPassword"] is { Length: >= 8 } demo)
        {
            try { await new Demo(db, log).Run(demo, int.TryParse(cfg["Seed:DemoDays"], out var n) ? n : 21); }
            catch (Exception ex) { log.LogError(ex, "Chưa tạo đủ dữ liệu mẫu; hệ thống vẫn chạy bình thường."); }
            finally { Clock.Freeze(null); }
        }
        if (!await db.Branches.AnyAsync())
        {
            var b = db.Branches.Add(new Branch { Code = "CN1", Name = "Chi nhánh của bạn" }).Entity;
            await db.SaveChangesAsync();
            db.At = b.Id;
            await Basics(db);
            await db.SaveChangesAsync();
        }
        db.ChangeTracker.Clear();
        db.At = 0;
    }

    /// <summary>Những thứ một chi nhánh cần có để nhận chiếc xe đầu tiên. Chạy lại không tạo trùng.</summary>
    public static async Task Basics(GaraDb db)
    {
        if (!await db.Warehouses.AnyAsync()) db.Warehouses.Add(new Warehouse { Code = "CHINH", Name = "Kho phụ tùng" });
        if (!await db.Bays.AnyAsync()) db.Bays.AddRange(new Bay { Name = "Khoang 1", Trade = Trade.Mechanic, SortOrder = 1 }, new Bay { Name = "Khoang 2", Trade = Trade.Mechanic, SortOrder = 2 });
    }

    public static User AddUser(GaraDb db, string name, string full, Role role, string password, List<int> branches)
    {
        var u = new User { UserName = name, FullName = full, Role = role, BranchIds = branches };
        Passwords.Set(u, password);
        return db.Users.Add(u).Entity;
    }
}
