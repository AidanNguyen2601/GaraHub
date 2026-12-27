using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public record LoginReq(string UserName, string Password);
public record ChangePasswordReq(string Current, string New);
public record UserReq(string UserName, string FullName, Role Role, List<int>? BranchIds, string? Phone = null, bool IsActive = true, List<Trade>? Trades = null, PayScheme Scheme = PayScheme.Salary, decimal BaseSalary = 0, decimal HourRate = 0, decimal Percent = 0);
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
        api.MapPost("/auth/login", async (LoginReq r, GaraDb db, IConfiguration cfg) =>
        {
            var name = (r.UserName ?? "").Trim().ToLowerInvariant();
            var u = await db.Users.FirstOrDefaultAsync(x => x.UserName == name);
            if (u is { LockedUntil: { } until } && until > DateTimeOffset.UtcNow) throw new AppError("Tài khoản tạm khóa do nhập sai nhiều lần. Thử lại sau 15 phút.", 429);
            if (u is null || !u.IsActive || !Passwords.Check(u, r.Password ?? ""))
            {
                if (u is not null && ++u.FailedLogins >= 5) (u.LockedUntil, u.FailedLogins) = (DateTimeOffset.UtcNow.AddMinutes(15), 0);
                await db.SaveChangesAsync();
                throw new AppError("Sai tên đăng nhập hoặc mật khẩu.", 401);
            }
            (u.FailedLogins, u.LockedUntil) = (0, null);
            await db.SaveChangesAsync();
            return new { token = TokenOf(u, cfg), user = Profile(u) };
        }).AllowAnonymous().RequireRateLimiting("public");
        api.MapGet("/auth/me", async (Me me, GaraDb db) => new
        {
            user = Profile(me.User), branchId = db.At, today = Clock.Today, now = Clock.UtcNow,
            branches = await db.Branches.Where(p => me.User.Role == Role.Admin || p.IsActive && me.User.BranchIds.Contains(p.Id)).OrderBy(p => p.Id).Select(p => new { p.Id, p.Code, p.Name, p.City, p.Address, p.Phone, p.LegalName, p.TaxCode, p.Cars, p.Motos, p.Open, p.Close, p.BreakFrom, p.BreakTo, p.DiscountLimit, p.PurchaseLimit }).ToListAsync()
        });
        api.MapPost("/auth/change-password", async (ChangePasswordReq r, Me me, GaraDb db, IConfiguration cfg) =>
        {
            AppError.If(!Passwords.Check(me.User, r.Current ?? ""), "Mật khẩu hiện tại không đúng.");
            AppError.If(r.Current == r.New, "Mật khẩu mới phải khác mật khẩu cũ.");
            Passwords.Set(me.User, r.New ?? "");
            me.User.MustChangePassword = false;
            await db.SaveChangesAsync();
            return new { token = TokenOf(me.User, cfg) };
        });
        // Danh sách rút gọn để giao việc.
        api.MapGet("/staff", async (GaraDb db, Role? role) => await db.Users.Where(u => u.IsActive && u.BranchIds.Contains(db.At) && (role == null || u.Role == role)).OrderBy(u => u.FullName).Select(u => new { u.Id, u.FullName, u.Role, u.Trades }).ToListAsync());

        // Quản lý chi nhánh cấp tài khoản cho người của mình, không đụng được tài khoản quản trị và chi nhánh khác.
        var g = api.MapGroup("/users").Allow(Role.Manager);
        static bool Reach(Me me, User u) => me.User.Role == Role.Admin || u.Role is not (Role.Admin or Role.Manager) && u.BranchIds.Count > 0 && u.BranchIds.All(me.User.BranchIds.Contains);
        static void Fill(Me me, User u, UserReq r)
        {
            AppError.If(r.BaseSalary < 0 || r.HourRate < 0 || r.Percent is < 0 or > 100, "Lương không được âm, phần trăm từ 0 đến 100.");
            (u.FullName, u.Phone, u.Role, u.BranchIds, u.IsActive) = (r.FullName.Need("họ tên", 100), r.Phone.Cut(20), r.Role, r.BranchIds?.Distinct().ToList() ?? [], r.IsActive);
            (u.Trades, u.Scheme, u.BaseSalary, u.HourRate, u.Percent) = (r.Trades?.Select(t => t.ToString()).ToList() ?? [], r.Scheme, r.BaseSalary, r.HourRate, r.Percent);
            if (!Reach(me, u)) throw AppError.Forbidden();
        }
        g.MapGet("/", async (GaraDb db, Me me) => (await db.Users.OrderBy(u => u.UserName).ToListAsync()).Where(u => Reach(me, u)).Select(u => new { u.Id, u.UserName, u.FullName, u.Phone, u.Role, u.BranchIds, u.Trades, u.Scheme, u.BaseSalary, u.HourRate, u.Percent, u.IsActive }));
        g.MapPost("/", (UserReq r, Me me, Ops ops) => ops.Run(async () =>
        {
            var password = Passwords.Generate();
            var u = new User { UserName = r.UserName.Need("tên đăng nhập", 50).ToLowerInvariant(), MustChangePassword = true };
            AppError.If(await ops.Db.Users.AnyAsync(x => x.UserName == u.UserName), "Tên đăng nhập đã có.");
            Fill(me, u, r);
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
            ops.Log("Sửa tài khoản", $"{u.UserName}: {u.Role} → {r.Role}, {(r.IsActive ? "hoạt động" : "khóa")}");
            Fill(me, u, r);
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
    }
}
