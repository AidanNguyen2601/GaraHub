using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public record LoginReq(string UserName, string Password);
public record ChangePasswordReq(string Current, string New);
public record UserReq(string UserName, string FullName, Role Role, List<int>? BranchIds, string? Phone = null, bool IsActive = true, List<Trade>? Trades = null, PayScheme Scheme = PayScheme.Salary, decimal BaseSalary = 0, decimal HourRate = 0, decimal Percent = 0, List<int>? GroupIds = null, List<string>? Grants = null, List<string>? Denies = null);
public record GroupReq(string Name, string? Note, List<string>? Grants);
/// <summary>Tài khoản vừa cấp; mật khẩu chỉ hiển thị một lần.</summary>
public record Credential(string UserName, string FullName, string Password);

public static class Users
{
    public static string Token(IConfiguration cfg, TimeSpan life, params Claim[] claims) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "gara", Audience = "gara", Subject = new ClaimsIdentity(claims), Expires = DateTime.UtcNow.Add(life),
        SigningCredentials = new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!)), SecurityAlgorithms.HmacSha256)
    });
    private static string TokenOf(User u, IConfiguration cfg) => Token(cfg, TimeSpan.FromHours(12), new("uid", u.Id.ToString()), new("role", u.Role.ToString()), new("stamp", u.Stamp.ToString()));
    private static object Profile(User u) => new { u.Id, u.UserName, u.FullName, u.Role, u.Trades, u.MustChangePassword };

    public static void Map(RouteGroupBuilder api)
    {
        api.MapPost("/auth/login", async (LoginReq r, GaraDb db, IConfiguration cfg, HttpContext http) =>
        {
            var name = (r.UserName ?? "").Trim().ToLowerInvariant();
            var u = await db.Users.FirstOrDefaultAsync(x => x.UserName == name);
            var ip = Audits.IpOf(http);
            if (u is { LockedUntil: { } until } && until > DateTimeOffset.UtcNow) { await Audits.Login(db, u, name, "Đăng nhập khi tài khoản đang tạm khóa", ip); throw new AppError("Tài khoản tạm khóa do nhập sai nhiều lần. Thử lại sau 15 phút.", 429); }
            if (u is null || !u.IsActive || !Passwords.Check(u, r.Password ?? ""))
            {
                if (u is not null && ++u.FailedLogins >= 5) (u.LockedUntil, u.FailedLogins) = (DateTimeOffset.UtcNow.AddMinutes(15), 0);
                await db.SaveChangesAsync();
                await Audits.Login(db, u, name, u is null ? "Đăng nhập sai tên" : !u.IsActive ? "Đăng nhập tài khoản đã khóa" : u.LockedUntil is not null ? "Sai mật khẩu, tạm khóa 15 phút" : "Đăng nhập sai mật khẩu", ip);
                throw new AppError("Sai tên đăng nhập hoặc mật khẩu.", 401);
            }
            (u.FailedLogins, u.LockedUntil) = (0, null);
            await Audits.Login(db, u, name, "Đăng nhập", ip);
            return new { token = TokenOf(u, cfg), user = Profile(u) };
        }).AllowAnonymous().RequireRateLimiting("public");
        api.MapGet("/auth/me", async (Me me, GaraDb db) => new
        {
            user = Profile(me.User), branchId = db.At, today = Clock.Today, now = Clock.UtcNow, prefs = JsonNode.Parse(me.User.Prefs), perms = me.Perms.Order(),
            branches = await db.Branches.Where(p => me.User.Role == Role.Admin || p.IsActive && me.User.BranchIds.Contains(p.Id)).OrderBy(p => p.Id).Select(p => new { p.Id, p.Code, p.Name, p.City, p.Address, p.Phone, p.LegalName, p.TaxCode, p.Cars, p.Motos, p.Open, p.Close, p.BreakFrom, p.BreakTo, p.DiscountLimit, p.PurchaseLimit }).ToListAsync()
        });
        // Tùy chọn giao diện: web gửi cả gói mỗi khi người dùng đổi.
        api.MapPut("/auth/prefs", async (JsonElement body, Me me, GaraDb db) =>
        {
            AppError.If(body.ValueKind != JsonValueKind.Object, "Dữ liệu gửi lên không hợp lệ.");
            var text = body.GetRawText();
            AppError.If(text.Length > 64_000, "Tùy chọn quá lớn, hãy đưa cấu hình bảng về mặc định bớt.");
            me.User.Prefs = text;
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
        api.MapPost("/auth/change-password", async (ChangePasswordReq r, Me me, GaraDb db, IConfiguration cfg) =>
        {
            AppError.If(!Passwords.Check(me.User, r.Current ?? ""), "Mật khẩu hiện tại không đúng.");
            AppError.If(r.Current == r.New, "Mật khẩu mới phải khác mật khẩu cũ.");
            Passwords.Set(me.User, r.New ?? "");
            me.User.MustChangePassword = false;
            await Audits.Login(db, me.User, me.User.UserName, "Đổi mật khẩu", me.Ip);
            await db.SaveChangesAsync();
            return new { token = TokenOf(me.User, cfg) };
        });
        // Danh sách rút gọn để giao việc.
        api.MapGet("/staff", async (GaraDb db, Role? role) => await db.Users.Where(u => u.IsActive && u.BranchIds.Contains(db.At) && (role == null || u.Role == role)).OrderBy(u => u.FullName).Select(u => new { u.Id, u.FullName, u.Role, u.Trades }).ToListAsync());

        // Quản lý chi nhánh cấp tài khoản cho người của mình, không đụng được tài khoản quản trị và chi nhánh khác.
        var g = api.MapGroup("/users").Need("users.edit");
        static bool Reach(Me me, User u) => me.User.Role == Role.Admin || u.Role is not (Role.Admin or Role.Manager) && u.BranchIds.Count > 0 && u.BranchIds.All(me.User.BranchIds.Contains);
        static async Task Fill(Me me, User u, UserReq r, GaraDb db, bool isNew)
        {
            AppError.If(r.BaseSalary < 0 || r.HourRate < 0 || r.Percent is < 0 or > 100, "Lương không được âm, phần trăm từ 0 đến 100.");
            (u.FullName, u.Phone, u.Role, u.BranchIds, u.IsActive) = (r.FullName.Need("họ tên", 100), r.Phone.Cut(20), r.Role, r.BranchIds?.Distinct().ToList() ?? [], r.IsActive);
            (u.Trades, u.Scheme, u.BaseSalary, u.HourRate, u.Percent) = (r.Trades?.Select(t => t.ToString()).ToList() ?? [], r.Scheme, r.BaseSalary, r.HourRate, r.Percent);
            if (!Reach(me, u)) throw AppError.Forbidden();
            // Phân quyền: không gửi thì giữ nguyên (tài khoản mới nhận nhóm theo vai trò).
            var mine = u.Id != 0 && u.Id == me.Id;
            if (r.GroupIds is not null || r.Grants is not null || r.Denies is not null)
            {
                var (groups, grants, denies) = (r.GroupIds?.Distinct().ToList() ?? u.GroupIds, r.Grants?.Where(Perms.Keys.Contains).Distinct().ToList() ?? u.Grants, r.Denies?.Where(Perms.Keys.Contains).Distinct().ToList() ?? u.Denies);
                AppError.If(mine && (!groups.Order().SequenceEqual(u.GroupIds.Order()) || !grants.Order().SequenceEqual(u.Grants.Order()) || !denies.Order().SequenceEqual(u.Denies.Order())), "Không thể tự đổi quyền của mình.");
                var found = await db.PermGroups.Where(g => groups.Contains(g.Id)).Select(g => g.Grants).ToListAsync();
                AppError.If(found.Count != groups.Count, "Nhóm quyền không tồn tại.");
                (u.GroupIds, u.Grants, u.Denies) = (groups, grants, denies);
            }
            else if (isNew) u.GroupIds = await Seed.GroupOf(db, u.Role);
            // Không cấp cho người khác quyền mà mình không có.
            if (me.User.Role != Role.Admin)
            {
                var all = Me.Resolve(u, (await db.PermGroups.Where(g => u.GroupIds.Contains(g.Id)).Select(g => g.Grants).ToListAsync()).SelectMany(x => x));
                var over = all.Except(me.Perms).ToList();
                AppError.If(over.Count > 0, $"Không cấp được quyền mà bạn không có: {string.Join(", ", over.Select(k => Perms.All.First(p => p.Key == k)).Select(p => $"{p.Feature} ({p.Action.ToLower()})").Take(5))}.");
            }
        }
        g.MapGet("/", async (GaraDb db, Me me) => (await db.Users.OrderBy(u => u.UserName).ToListAsync()).Where(u => Reach(me, u)).Select(u => new { u.Id, u.UserName, u.FullName, u.Phone, u.Role, u.BranchIds, u.Trades, u.Scheme, u.BaseSalary, u.HourRate, u.Percent, u.IsActive, u.GroupIds, u.Grants, u.Denies }));
        g.MapPost("/", (UserReq r, Me me, Ops ops) => ops.Run(async () =>
        {
            var password = Passwords.Generate();
            var u = new User { UserName = r.UserName.Need("tên đăng nhập", 50).ToLowerInvariant(), MustChangePassword = true };
            AppError.If(await ops.Db.Users.AnyAsync(x => x.UserName == u.UserName), "Tên đăng nhập đã có.");
            await Fill(me, u, r, ops.Db, u.Id == 0);
            Passwords.Set(u, password);
            ops.Db.Users.Add(u);
            ops.Log("Tạo tài khoản", $"{u.UserName} ({u.Role})");
            return new Credential(u.UserName, u.FullName, password);
        }));
        g.MapPut("/{id:int}", (int id, UserReq r, Me me, Ops ops) => ops.Run(async () =>
        {
            var u = await ops.Db.Users.FindAsync(id) ?? throw AppError.NotFound("Người dùng");
            if (!Reach(me, u)) throw AppError.Forbidden();
            AppError.If(u.Id == me.Id && (!r.IsActive || r.Role != u.Role), "Không thể tự khóa hoặc tự đổi vai trò của mình.");
            var old = Audits.Copy(u);
            await Fill(me, u, r, ops.Db, false);
            ops.Log("Sửa tài khoản", $"{u.UserName}: {u.FullName}", Audits.Diff(old, u), u.UserName);
        }));
        g.MapPost("/{id:int}/reset-password", (int id, Me me, Ops ops) => ops.Run(async () =>
        {
            var u = await ops.Db.Users.FindAsync(id) ?? throw AppError.NotFound("Người dùng");
            if (!Reach(me, u)) throw AppError.Forbidden();
            var password = Passwords.Generate();
            Passwords.Set(u, password);
            u.MustChangePassword = true;
            ops.Log("Cấp lại mật khẩu", u.UserName);
            return new Credential(u.UserName, u.FullName, password);
        }));

        // Danh mục quyền và nhóm quyền: người cấp tài khoản xem được, chỉ người có quyền nhóm mới sửa.
        api.MapGet("/perms", () => Perms.All.Select(p => new { p.Key, p.Group, p.Feature, p.Action })).Need("users.edit", "groups.edit");
        api.MapGet("/groups", async (GaraDb db) =>
        {
            var users = await db.Users.Select(u => new { u.GroupIds, u.IsActive }).ToListAsync();
            return (await db.PermGroups.OrderBy(x => x.System == null).ThenBy(x => x.System).ThenBy(x => x.Name).ToListAsync()).Select(x => new { x.Id, x.Name, x.Note, x.Grants, x.System, Users = users.Count(u => u.IsActive && u.GroupIds.Contains(x.Id)) });
        }).Need("users.edit", "groups.edit");
        var pg = api.MapGroup("/groups").Need("groups.edit");
        async Task<object> SaveGroup(int id, GroupReq r, Ops ops)
        {
            var x = id == 0 ? ops.Db.PermGroups.Add(new PermGroup { Seen = [.. Perms.Keys.Order()] }).Entity : await ops.Db.PermGroups.FindAsync(id) ?? throw AppError.NotFound("Nhóm quyền");
            var before = x.Grants.ToList();
            (x.Name, x.Note, x.Grants) = (r.Name.Need("tên nhóm", 100), r.Note.Cut(300), r.Grants?.Where(Perms.Keys.Contains).Distinct().Order().ToList() ?? []);
            var (plus, minus) = (x.Grants.Except(before).ToList(), before.Except(x.Grants).ToList());
            ops.Log(id == 0 ? "Thêm nhóm quyền" : "Sửa nhóm quyền", $"{x.Name}: {x.Grants.Count} quyền", string.Join("\n", new[] { plus.Count > 0 ? $"Thêm quyền: {string.Join(", ", plus)}" : "", minus.Count > 0 ? $"Bỏ quyền: {string.Join(", ", minus)}" : "" }.Where(s => s != "")), x.Name);
            await ops.Db.SaveChangesAsync();
            return new { x.Id };
        }
        pg.MapPost("/", (GroupReq r, Ops ops) => ops.Run(() => SaveGroup(0, r, ops)));
        pg.MapPut("/{id:int}", (int id, GroupReq r, Ops ops) => ops.Run(() => SaveGroup(id, r, ops)));
        pg.MapDelete("/{id:int}", (int id, Ops ops) => ops.Run(async () =>
        {
            var x = await ops.Db.PermGroups.FindAsync(id) ?? throw AppError.NotFound("Nhóm quyền");
            AppError.If(x.System is not null, "Nhóm tạo sẵn theo vai trò không xóa được; có thể bỏ bớt quyền.");
            AppError.If(await ops.Db.Users.AnyAsync(u => u.GroupIds.Contains(id)), "Nhóm đang được gán cho người dùng. Bỏ gán trước khi xóa.");
            ops.Db.PermGroups.Remove(x);
            ops.Log("Xóa nhóm quyền", x.Name);
        }));
    }
}
