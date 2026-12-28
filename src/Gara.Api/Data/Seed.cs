using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;

namespace Gara.Api.Data;

public static class Seed
{
    public static async Task RunAsync(IServiceProvider sp, IConfiguration cfg, ILogger log)
    {
        var db = sp.GetRequiredService<GaraDb>();
        await db.Database.MigrateAsync();
        await Groups(db);
        await ReportDb.Prepare(db, log);
        await Samples.Run(db);
        // Nhật ký từ bản cũ chưa có nhóm thao tác: suy từ tên thao tác.
        foreach (var a in await db.Audit.IgnoreQueryFilters().Where(x => x.Kind == "").Select(x => x.Action).Distinct().ToListAsync())
        {
            var k = Audits.KindOf(a);
            await db.Audit.IgnoreQueryFilters().Where(x => x.Kind == "" && x.Action == a).ExecuteUpdateAsync(s => s.SetProperty(x => x.Kind, k));
        }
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
        await Groups(db, assign: true);
        db.ChangeTracker.Clear();
        db.At = 0;
    }

    public static readonly Dictionary<Role, string> RoleNames = new() { [Role.Admin] = "Quản trị chuỗi", [Role.Manager] = "Quản lý", [Role.Foreman] = "Quản đốc", [Role.Advisor] = "Cố vấn dịch vụ", [Role.Technician] = "Thợ sửa chữa", [Role.Storekeeper] = "Thủ kho", [Role.Cashier] = "Thu ngân", [Role.Accountant] = "Kế toán" };

    /// <summary>
    /// Nhóm quyền hệ thống, mỗi vai trò một nhóm, quyền mặc định giống hệt cách phân quyền theo vai trò trước đây.
    /// Quyền mới thêm ở bản sau được cộng vào nhóm hệ thống một lần (theo danh sách đã thấy), không ghi đè chỉnh sửa của người dùng.
    /// Người dùng chưa có nhóm nào khi nhóm được tạo lần đầu thì nhận nhóm theo vai trò của mình.
    /// </summary>
    public static async Task Groups(GaraDb db, bool assign = false)
    {
        var groups = await db.PermGroups.ToListAsync();
        var first = groups.Count == 0;
        foreach (var r in Enum.GetValues<Role>())
        {
            var g = groups.FirstOrDefault(x => x.System == r);
            if (g is null) groups.Add(g = db.PermGroups.Add(new PermGroup { Name = RoleNames[r], System = r, Note = "Nhóm tạo sẵn theo vai trò" }).Entity);
            g.Grants = [.. g.Grants.Union(Perms.Of(r).Except(g.Seen)).Where(Perms.Keys.Contains).Order()];
        }
        foreach (var g in groups) if (!Perms.Keys.SetEquals(g.Seen)) g.Seen = [.. Perms.Keys.Order()];
        await db.SaveChangesAsync();
        var mark = await db.Sequences.FirstOrDefaultAsync(s => s.Key == "groups.assigned");
        if (mark is null || first || assign)
        {
            var byRole = groups.Where(g => g.System is not null).ToDictionary(g => g.System!.Value, g => g.Id);
            foreach (var u in await db.Users.Where(u => u.GroupIds.Count == 0).ToListAsync()) u.GroupIds = [byRole[u.Role]];
            if (mark is null) db.Sequences.Add(new Sequence { Key = "groups.assigned", Value = 1 });
            await db.SaveChangesAsync();
        }
    }
    /// <summary>Nhóm hệ thống của một vai trò, để gán khi tạo tài khoản mới.</summary>
    public static async Task<List<int>> GroupOf(GaraDb db, Role r) => await db.PermGroups.Where(g => g.System == r).Select(g => g.Id).ToListAsync();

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
