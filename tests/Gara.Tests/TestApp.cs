using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Gara.Api.Core;
using Gara.Api.Data;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Gara.Tests;

/// <summary>Chạy trên PostgreSQL thật. Đặt TEST_PG nếu máy chủ khác mặc định; mỗi lần chạy dùng một CSDL riêng rồi xóa.</summary>
public class App : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Demo@12345";
    private readonly string _cs = (Environment.GetEnvironmentVariable("TEST_PG") ?? "Host=localhost;Username=resort;Password=resort") + $";Database=gara_test_{Guid.NewGuid():N}";
    private readonly Dictionary<string, HttpClient> _clients = [];

    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        b.UseSetting("ConnectionStrings:Gara", _cs);
        b.UseSetting("Jwt:Key", "test-key-test-key-test-key-test-key-1234");
        b.UseSetting("Seed:AdminPassword", Password);
        b.UseSetting("Seed:DemoPassword", Password);
        b.UseSetting("Seed:DemoDays", "4");
        b.UseSetting("Storage:Path", Path.Combine(Path.GetTempPath(), "gara-test"));
    }
    public async Task<HttpClient> As(string user, int? branch = null)
    {
        var key = $"{user}/{branch}";
        if (_clients.TryGetValue(key, out var c)) return c;
        c = CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/login", new { userName = user, password = Password });
        r.EnsureSuccessStatusCode();
        c.DefaultRequestHeaders.Authorization = new("Bearer", (await r.Json()).GetProperty("token").GetString());
        if (branch is { } p) c.DefaultRequestHeaders.Add("X-Branch", p.ToString());
        return _clients[key] = c;
    }
    /// <summary>Gọi thẳng nghiệp vụ với một người dùng, ở một chi nhánh, tại một thời điểm.</summary>
    public async Task<T> Do<T>(string user, int branch, Func<Ops, GaraDb, Task<T>> act, DateTimeOffset? at = null)
    {
        using var s = Services.CreateScope();
        var (db, me, ops) = (s.ServiceProvider.GetRequiredService<GaraDb>(), s.ServiceProvider.GetRequiredService<Me>(), s.ServiceProvider.GetRequiredService<Ops>());
        me.User = await db.Users.FirstAsync(u => u.UserName == user);
        me.Perms = Me.Resolve(me.User, (await db.PermGroups.Where(g => me.User.GroupIds.Contains(g.Id)).Select(g => g.Grants).ToListAsync()).SelectMany(x => x));
        db.At = branch;
        Clock.Freeze(at);
        try { return await ops.Run(() => act(ops, db)); } finally { Clock.Freeze(null); }
    }
    public Task Do(string user, int branch, Func<Ops, GaraDb, Task> act, DateTimeOffset? at = null) => Do(user, branch, async (o, d) => { await act(o, d); return 0; }, at);
    /// <summary>Lượt chấm công cuối cùng của dữ liệu mẫu; các bài kiểm thử lùi ngày tạo thêm lượt sau số này.</summary>
    public int LastDemoLog { get; private set; }
    public async Task InitializeAsync()
    {
        _ = Server;
        using var s = Services.CreateScope();
        LastDemoLog = await s.ServiceProvider.GetRequiredService<GaraDb>().Logs.IgnoreQueryFilters().MaxAsync(l => (int?)l.Id) ?? 0;
    }
    async Task IAsyncLifetime.DisposeAsync() { using (var s = Services.CreateScope()) await s.ServiceProvider.GetRequiredService<GaraDb>().Database.EnsureDeletedAsync(); await base.DisposeAsync(); }
}

public static class Ext
{
    public static async Task<JsonElement> Json(this HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();
    public static async Task<JsonElement> Get(this HttpClient c, string url) { var r = await c.GetAsync("/api" + url); Assert.True(r.IsSuccessStatusCode, $"{url}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}"); return await r.Json(); }
    public static async Task<JsonElement> Post(this HttpClient c, string url, object? body = null)
    {
        var r = await c.PostAsJsonAsync("/api" + url, body ?? new { });
        var text = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{url}: {(int)r.StatusCode} {text}");
        return text == "" ? default : JsonDocument.Parse(text).RootElement;
    }
    public static async Task Fail(this HttpClient c, string url, object? body, HttpStatusCode code, string? text = null)
    {
        var r = await c.PostAsJsonAsync("/api" + url, body ?? new { });
        var got = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == code, $"{url}: {(int)r.StatusCode} {got}");
        if (text is not null) Assert.Contains(text, JsonDocument.Parse(got).RootElement.GetProperty("message").GetString());
    }
    public static int Id(this JsonElement e) => e.GetProperty("id").GetInt32();
    public static string Str(this JsonElement e, string p) => e.GetProperty(p).GetString()!;
    public static decimal Num(this JsonElement e, string p) => e.GetProperty(p).GetDecimal();
}
