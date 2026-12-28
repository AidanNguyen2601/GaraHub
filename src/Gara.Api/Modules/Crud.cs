using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;
using Gara.Api.Data;

namespace Gara.Api.Modules;

public static class Crud
{
    /// <summary>
    /// Thêm và sửa một danh mục: POST để thêm, PUT /{id} để sửa. Chỉ chép các cột đơn; cột ẩn khỏi JSON và chi nhánh giữ nguyên.
    /// check: kiểm dữ liệu gửi lên; after: chép danh sách con (gửi lên, bản ghi thật).
    /// </summary>
    public static void Editable<T>(this RouteGroupBuilder g, string path, string label, Func<T, Ops, Task>? check = null, Action<T, T>? after = null, string[]? keep = null, string need = "branches.edit") where T : Entity, new()
    {
        async Task<object> Save(int id, T dto, Ops ops) => await ops.Run(async () =>
        {
            var db = ops.Db;
            if (check is not null) await check(dto, ops);
            // Các đối tượng con gửi kèm trong JSON không được ghi.
            var e = id == 0 ? new T() : await Load<T>(db, id) ?? throw AppError.NotFound(label);
            var old = id == 0 ? null : Audits.Copy(e);
            var entry = db.Entry(e);
            foreach (var p in entry.Metadata.GetProperties())
            {
                var clr = p.PropertyInfo;
                if (clr is null || p.IsPrimaryKey() || p.Name == nameof(IOwned.BranchId) || keep?.Contains(p.Name) == true || clr.IsDefined(typeof(JsonIgnoreAttribute), true)) continue;
                var v = clr.GetValue(dto);
                clr.SetValue(e, v is string s ? s.Trim() : v ?? (clr.PropertyType == typeof(string) ? "" : null));
            }
            after?.Invoke(dto, e);
            if (id == 0) db.Add(e);
            await db.SaveChangesAsync();
            var name = $"{typeof(T).GetProperty("Name")?.GetValue(e) ?? typeof(T).GetProperty("Code")?.GetValue(e) ?? e.Id}";
            ops.Log((id == 0 ? "Thêm " : "Sửa ") + label.ToLower(), name, Audits.Diff(old, e), $"{typeof(T).GetProperty("Code")?.GetValue(e) ?? name}");
            return new { e.Id };
        });
        g.MapPost(path, (T dto, Ops ops) => Save(0, dto, ops)).Need(need);
        g.MapPut(path + "/{id:int}", (int id, T dto, Ops ops) => Save(id, dto, ops)).Need(need);
    }
    private static async Task<T?> Load<T>(GaraDb db, int id) where T : Entity
    {
        IQueryable<T> q = db.Set<T>();
        foreach (var n in db.Model.FindEntityType(typeof(T))!.GetNavigations().Where(n => n.IsCollection && n.Name is "Steps" or "Parts")) q = q.Include(n.Name);
        return await q.FirstOrDefaultAsync(x => x.Id == id);
    }
    public static void Remove<T>(this RouteGroupBuilder g, string path, string label, string need) where T : Entity =>
        g.MapDelete(path + "/{id:int}", (int id, Ops ops) => ops.Run(async () =>
        {
            var e = await ops.Db.Set<T>().FirstOrDefaultAsync(x => x.Id == id) ?? throw AppError.NotFound(label);
            ops.Db.Remove(e);
            ops.Log("Xóa " + label.ToLower(), $"{typeof(T).GetProperty("Name")?.GetValue(e) ?? id}");
        })).Need(need);
}
