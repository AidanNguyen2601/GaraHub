using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.IdentityModel.Tokens;
using Gara.Api.Core;
using Gara.Api.Data;
using Gara.Api.Modules;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("vi-VN"); // số trong thông báo: 1.000.000
var builder = WebApplication.CreateBuilder(args);
var key = builder.Configuration["Jwt:Key"];
if (key is null || key.Length < 32) throw new InvalidOperationException("Cần cấu hình Jwt:Key từ 32 ký tự trở lên.");

builder.Services.AddDbContext<GaraDb>(o => o
    .UseNpgsql(builder.Configuration.GetConnectionString("Gara"), n => n.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
    .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
builder.Services.AddScoped<Me>();
builder.Services.AddHttpClient("payhub");
builder.Services.AddSingleton<PayHubGate>();
builder.Services.AddScoped<Ops>();
builder.Services.AddHostedService<Keeper>();
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    o.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 12 * 1024 * 1024);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.OnRejected = async (c, ct) => { const string m = "Thao tác quá nhanh, vui lòng đợi một phút."; await c.HttpContext.Response.WriteAsJsonAsync(new { message = I18n.WantsEnglish(c.HttpContext) ? I18n.En(m) : m }, ct); };
    o.AddPolicy("public", c => RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "", _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new() { ValidIssuer = "gara", ValidAudience = "gara", RoleClaimType = "role", IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), ClockSkew = TimeSpan.FromMinutes(1) };
    o.Events = new JwtBearerEvents
    {
        // Đối chiếu ở mỗi yêu cầu: khóa tài khoản, đổi mật khẩu có hiệu lực ngay.
        OnTokenValidated = async ctx =>
        {
            var sp = ctx.HttpContext.RequestServices;
            var (db, me, who) = (sp.GetRequiredService<GaraDb>(), sp.GetRequiredService<Me>(), ctx.Principal!);
            if (who.IsInRole("Owner"))
            {
                var c = int.TryParse(who.FindFirst("cid")?.Value, out var cid) ? await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == cid) : null;
                if (c is null || c.Stamp.ToString("N") != who.FindFirst("stamp")?.Value) { ctx.Fail("expired"); return; }
                me.CustomerId = cid;
                return;
            }
            var user = int.TryParse(who.FindFirst("uid")?.Value, out var id) ? await db.Users.FindAsync(id) : null;
            if (user is null || !user.IsActive || user.Stamp.ToString() != who.FindFirst("stamp")?.Value || user.Role.ToString() != who.FindFirst("role")?.Value) { ctx.Fail("expired"); return; }
            me.User = user;
            me.Ip = Audits.IpOf(ctx.HttpContext);
            me.Perms = Me.Resolve(user, (await db.PermGroups.AsNoTracking().Where(g => user.GroupIds.Contains(g.Id)).Select(g => g.Grants).ToListAsync()).SelectMany(x => x));
            var asked = int.TryParse(ctx.HttpContext.Request.Headers["X-Branch"], out var p) ? p : 0;
            var allowed = await db.Branches.Where(x => user.Role == Role.Admin || x.IsActive && user.BranchIds.Contains(x.Id)).OrderBy(x => x.Id).Select(x => x.Id).ToListAsync();
            // Đọc thì về chi nhánh của mình; ghi thì từ chối, để không ghi nhầm chi nhánh.
            if (asked != 0 && !allowed.Contains(asked) && !HttpMethods.IsGet(ctx.HttpContext.Request.Method)) { ctx.Fail("branch"); return; }
            db.At = allowed.Contains(asked) ? asked : allowed.FirstOrDefault();
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, PermHandler>();
builder.Services.AddHealthChecks();
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);

var app = builder.Build();
using (var scope = app.Services.CreateScope()) await Seed.RunAsync(scope.ServiceProvider, app.Configuration, app.Logger);

app.UseResponseCompression();
app.Use((ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    ctx.Response.Headers.XFrameOptions = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "same-origin";
    return next(ctx);
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.Use(Errors.Handle);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

PublicApi.Map(app.MapGroup("/api/public").AllowAnonymous().RequireRateLimiting("public"));
OwnerApi.Map(app.MapGroup("/api/owner").RequireAuthorization(p => p.RequireRole("Owner")));

PayHubLink.Map(app);

var api = app.MapGroup("/api").RequireAuthorization(p => p.RequireRole(Enum.GetNames<Role>()));
api.AddEndpointFilter(async (ctx, next) =>
{
    var sp = ctx.HttpContext.RequestServices;
    var auth = ctx.HttpContext.Request.Path.StartsWithSegments("/api/auth");
    if (sp.GetRequiredService<Me>().User.MustChangePassword && !auth) throw new AppError("Hãy đổi mật khẩu trước khi sử dụng.", 403);
    if (sp.GetRequiredService<Me>().Id is not null && sp.GetRequiredService<GaraDb>().At == 0 && !auth) throw new AppError("Tài khoản chưa được giao chi nhánh nào.", 403);
    return await next(ctx);
});
Users.Map(api);
Setup.Map(api);
People.Map(api);
Jobs.Map(api);
Shop.Map(api);
Billing.Map(api);
Pay.Map(api);
Stock.Map(api);
Reports.Map(api);
Dynamic.Map(api);
Files.Map(api);
app.MapHealthChecks("/health").AllowAnonymous();
app.Map("/api/{**rest}", () => Results.NotFound(new { message = "Không tìm thấy." })).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();
app.Run();

public partial class Program;
