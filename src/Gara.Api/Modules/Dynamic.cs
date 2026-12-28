using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public record DatasetReq(string Name, string? Folder, string? Note, string Sql, JsonElement? Params, JsonElement? Columns, JsonElement? Chart, List<int>? GroupIds);
public record RunReq(Dictionary<string, JsonElement>? Values);
public record TryReq(string Sql, JsonElement? Params, Dictionary<string, JsonElement>? Values);
public record DashboardReq(string Name, bool Shared, JsonElement Widgets, int SortOrder = 0);

/// <summary>Báo cáo động từ dataset và dashboard ghép widget.</summary>
public static class Dynamic
{
    private static string JsonOf(JsonElement? e, string empty, JsonValueKind kind) => e is { } x && x.ValueKind == kind ? x.GetRawText() : empty;
    private static Task<bool> Sees(GaraDb db, Me me, Dataset d) => Task.FromResult(me.Can("reports.design") || d.GroupIds.Count == 0 || d.GroupIds.Intersect(me.User.GroupIds).Any());
    private static object View(Dataset d, bool design) => new
    {
        d.Id, d.Name, d.Folder, d.Note, Sql = design ? d.Sql : null, Params = JsonNode.Parse(d.Params), Columns = JsonNode.Parse(d.Columns), Chart = JsonNode.Parse(d.Chart), d.GroupIds, d.UpdatedAt, d.UpdatedBy,
    };

    public static void Map(RouteGroupBuilder api)
    {
        var ds = api.MapGroup("/datasets");
        ds.MapGet("/", async (GaraDb db, Me me) =>
        {
            var design = me.Can("reports.design");
            var list = await db.Datasets.AsNoTracking().OrderBy(d => d.Folder).ThenBy(d => d.Name).ToListAsync();
            return list.Where(d => design || d.GroupIds.Count == 0 || d.GroupIds.Intersect(me.User.GroupIds).Any()).Select(d => View(d, design));
        }).Need("reports.dynamic", "reports.design");
        ds.MapGet("/{id:int}", async (int id, GaraDb db, Me me) =>
        {
            var d = await db.Datasets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound("Báo cáo");
            if (!await Sees(db, me, d)) throw AppError.Forbidden();
            return View(d, me.Can("reports.design"));
        }).Need("reports.dynamic", "reports.design");
        ds.MapPost("/{id:int}/run", async (int id, RunReq r, GaraDb db, Me me, CancellationToken ct) =>
        {
            var d = await db.Datasets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw AppError.NotFound("Báo cáo");
            if (!await Sees(db, me, d)) throw AppError.Forbidden();
            return await ReportDb.Run(db, me, d.Sql, ReportDb.Params(d.Params), r.Values, ct);
        }).Need("reports.dynamic", "reports.design");
        ds.MapPost("/try", async (TryReq r, GaraDb db, Me me, CancellationToken ct) => await ReportDb.Run(db, me, r.Sql, ReportDb.Params(JsonOf(r.Params, "[]", JsonValueKind.Array)), r.Values, ct)).Need("reports.design");
        ds.MapGet("/schema", async (GaraDb db, CancellationToken ct) => await ReportDb.Schema(db, ct)).Need("reports.design");
        async Task<object> Save(int id, DatasetReq r, Ops ops)
        {
            var d = id == 0 ? ops.Db.Datasets.Add(new Dataset()).Entity : await ops.Db.Datasets.FindAsync(id) ?? throw AppError.NotFound("Báo cáo");
            var old = id == 0 ? null : Audits.Copy(d);
            (d.Name, d.Folder, d.Note, d.Sql) = (r.Name.Need("tên báo cáo", 150), r.Folder.Cut(100), r.Note.Cut(1000), ReportDb.Check(r.Sql));
            (d.Params, d.Columns, d.Chart, d.GroupIds) = (JsonOf(r.Params, "[]", JsonValueKind.Array), JsonOf(r.Columns, "[]", JsonValueKind.Array), JsonOf(r.Chart, "{}", JsonValueKind.Object), r.GroupIds?.Distinct().ToList() ?? []);
            AppError.If(d.Params.Length + d.Columns.Length + d.Chart.Length > 50_000, "Cấu hình báo cáo quá lớn.");
            (d.UpdatedAt, d.UpdatedBy) = (Clock.UtcNow, ops.Me.Name);
            ops.Log(id == 0 ? "Thêm báo cáo động" : "Sửa báo cáo động", d.Name, Audits.Diff(old, d), d.Name);
            await ops.Db.SaveChangesAsync();
            return new { d.Id };
        }
        ds.MapPost("/", (DatasetReq r, Ops ops) => ops.Run(() => Save(0, r, ops))).Need("reports.design");
        ds.MapPut("/{id:int}", (int id, DatasetReq r, Ops ops) => ops.Run(() => Save(id, r, ops))).Need("reports.design");
        ds.MapDelete("/{id:int}", (int id, Ops ops) => ops.Run(async () =>
        {
            var d = await ops.Db.Datasets.FindAsync(id) ?? throw AppError.NotFound("Báo cáo");
            ops.Db.Datasets.Remove(d);
            ops.Log("Xóa báo cáo động", d.Name);
        })).Need("reports.design");

        // Dashboard: của riêng mình, hoặc dùng chung (sửa dùng chung cần quyền).
        var db_ = api.MapGroup("/dashboards");
        static bool Mine(Dashboard d, Me me) => d.UserId == me.Id || d.UserId is null && me.Can("dashboards.edit");
        db_.MapGet("/", async (GaraDb db, Me me) => (await db.Dashboards.AsNoTracking().Where(d => d.UserId == me.Id || d.UserId == null).OrderBy(d => d.UserId == null).ThenBy(d => d.SortOrder).ThenBy(d => d.Id).ToListAsync())
            .Select(d => new { d.Id, d.Name, Shared = d.UserId == null, Widgets = JsonNode.Parse(d.Widgets), d.SortOrder, d.UpdatedAt, Editable = Mine(d, me) }));
        async Task<object> SaveBoard(int id, DashboardReq r, Ops ops)
        {
            AppError.If(r.Widgets.ValueKind != JsonValueKind.Array, "Danh sách widget không hợp lệ.");
            var text = r.Widgets.GetRawText();
            AppError.If(text.Length > 200_000, "Dashboard quá lớn.");
            AppError.If(r.Shared && !ops.Me.Can("dashboards.edit"), "Tạo, sửa dashboard dùng chung cần quyền Dashboard: tạo, sửa dùng chung.");
            var d = id == 0 ? ops.Db.Dashboards.Add(new Dashboard()).Entity : await ops.Db.Dashboards.FindAsync(id) ?? throw AppError.NotFound("Dashboard");
            if (id != 0 && !Mine(d, ops.Me)) throw AppError.Forbidden();
            (d.Name, d.Widgets, d.SortOrder, d.UserId, d.UpdatedAt) = (r.Name.Need("tên dashboard", 100), text, r.SortOrder, r.Shared ? null : ops.Me.Id, Clock.UtcNow);
            await ops.Db.SaveChangesAsync();
            return new { d.Id };
        }
        db_.MapPost("/", (DashboardReq r, Ops ops) => ops.Run(() => SaveBoard(0, r, ops)));
        db_.MapPut("/{id:int}", (int id, DashboardReq r, Ops ops) => ops.Run(() => SaveBoard(id, r, ops)));
        db_.MapDelete("/{id:int}", (int id, Ops ops) => ops.Run(async () =>
        {
            var d = await ops.Db.Dashboards.FindAsync(id) ?? throw AppError.NotFound("Dashboard");
            if (!Mine(d, ops.Me)) throw AppError.Forbidden();
            ops.Db.Dashboards.Remove(d);
        }));
    }
}
