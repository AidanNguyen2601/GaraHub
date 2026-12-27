using Microsoft.EntityFrameworkCore;
using Gara.Api.Core;

namespace Gara.Api.Data;

/// <summary>Vài báo cáo động mẫu, tạo một lần khi chưa có báo cáo nào, để người dùng có chỗ bắt đầu và sửa theo ý.</summary>
public static class Samples
{
    private const string Range = """[{"name":"from","label":"Từ ngày","type":"date","def":"-29d"},{"name":"to","label":"Đến ngày","type":"date","def":"today"}]""";
    private const string RangeTop = """[{"name":"from","label":"Từ ngày","type":"date","def":"-29d"},{"name":"to","label":"Đến ngày","type":"date","def":"today"},{"name":"top","label":"Số khách","type":"number","def":"20"}]""";
    private static readonly (string Name, string Folder, string Note, string Sql, string Params, string Columns, string Chart)[] List =
    [
        ("Doanh thu theo ngày", "Doanh thu", "Hóa đơn của chi nhánh đang chọn, theo ngày giao xe.", """
            SELECT i."Date" AS "Ngày", count(DISTINCT i."JobId") AS "Số xe", sum(i."Net") AS "Trước thuế", sum(i."Tax") AS "Thuế", sum(i."Total") AS "Tổng tiền"
            FROM "Invoices" i
            WHERE i."BranchId" = @branch AND i."Date" BETWEEN @from AND @to
            GROUP BY i."Date"
            ORDER BY i."Date"
            """, Range, """[{"key":"Trước thuế","format":"money"},{"key":"Thuế","format":"money"},{"key":"Tổng tiền","format":"money"}]""", """{"type":"line","x":"Ngày","y":["Trước thuế"]}"""),
        ("Doanh thu theo cố vấn", "Doanh thu", "Xe đã có hóa đơn trong kỳ, chia theo cố vấn nhận xe.", """
            SELECT coalesce(u."FullName", 'Chưa ghi') AS "Cố vấn", count(DISTINCT i."JobId") AS "Số xe", sum(i."Net") AS "Trước thuế"
            FROM "Invoices" i
            JOIN "Jobs" j ON j."Id" = i."JobId"
            LEFT JOIN "Users" u ON u."Id" = j."AdvisorId"
            WHERE i."BranchId" = @branch AND i."Date" BETWEEN @from AND @to
            GROUP BY u."FullName"
            ORDER BY 3 DESC
            """, Range, """[{"key":"Trước thuế","format":"money"}]""", """{"type":"bar","x":"Cố vấn","y":["Trước thuế"]}"""),
        ("Khách hàng mang lại doanh thu cao nhất", "Doanh thu", "Số dòng lấy theo tham số Số khách.", """
            SELECT c."Name" AS "Khách hàng", c."Phone" AS "Điện thoại", count(DISTINCT i."JobId") AS "Số lần sửa", sum(i."Total") AS "Tổng tiền"
            FROM "Invoices" i
            JOIN "Jobs" j ON j."Id" = i."JobId"
            JOIN "Customers" c ON c."Id" = j."CustomerId"
            WHERE i."BranchId" = @branch AND i."Date" BETWEEN @from AND @to AND i."Payer" = 'Customer'
            GROUP BY c."Id", c."Name", c."Phone"
            ORDER BY 4 DESC
            LIMIT @top::int
            """, RangeTop, """[{"key":"Tổng tiền","format":"money"}]""", """{"type":"bar","x":"Khách hàng","y":["Tổng tiền"]}"""),
        ("Tiền thu theo hình thức", "Tiền", "Phiếu thu chưa hủy; phiếu hoàn tiền trừ ra.", """
            SELECT CASE p."Method" WHEN 'Cash' THEN 'Tiền mặt' WHEN 'Transfer' THEN 'Chuyển khoản' WHEN 'Card' THEN 'Thẻ' WHEN 'Wallet' THEN 'Ví điện tử' ELSE 'Ghi nợ công ty' END AS "Hình thức",
                   count(*) AS "Số phiếu", sum(CASE WHEN p."Kind" = 'Refund' THEN -p."Amount" ELSE p."Amount" END) AS "Số tiền"
            FROM "Payments" p
            WHERE p."BranchId" = @branch AND p."VoidedAt" IS NULL AND p."Date" BETWEEN @from AND @to
            GROUP BY p."Method"
            ORDER BY 3 DESC
            """, Range, """[{"key":"Số tiền","format":"money"}]""", """{"type":"pie","x":"Hình thức","y":["Số tiền"]}"""),
        ("Xe đang trong xưởng theo trạng thái", "Xưởng", "Các lệnh chưa giao, chưa hủy.", """
            SELECT CASE j."Status" WHEN 'Received' THEN 'Mới nhận' WHEN 'Quoted' THEN 'Chờ khách duyệt' WHEN 'Working' THEN 'Đang sửa' WHEN 'Checking' THEN 'Chờ kiểm tra cuối' ELSE 'Chờ giao' END AS "Trạng thái",
                   count(*) AS "Số xe", count(*) FILTER (WHERE j."PromisedAt" < now()) AS "Đã trễ hẹn"
            FROM "Jobs" j
            WHERE j."BranchId" = @branch AND j."Status" NOT IN ('Delivered', 'Cancelled')
            GROUP BY j."Status"
            ORDER BY min(array_position(ARRAY['Received','Quoted','Working','Checking','Ready'], j."Status"::text))
            """, "[]", "[]", """{"type":"bar","x":"Trạng thái","y":["Số xe","Đã trễ hẹn"]}"""),
        ("Phụ tùng dưới mức tối thiểu", "Kho", "Tồn ở các kho của chi nhánh đang chọn thấp hơn mức tối thiểu của mặt hàng.", """
            SELECT it."Code" AS "Mã", it."Name" AS "Tên hàng", w."Name" AS "Kho", b."Qty" AS "Tồn", it."MinQty" AS "Tối thiểu", it."Unit" AS "Đơn vị"
            FROM "Balances" b
            JOIN "StockItems" it ON it."Id" = b."ItemId"
            JOIN "Warehouses" w ON w."Id" = b."WarehouseId"
            WHERE w."BranchId" = @branch AND it."IsActive" AND b."Qty" < it."MinQty"
            ORDER BY it."Name"
            """, "[]", "[]", """{"type":"none"}"""),
    ];

    public static async Task Run(GaraDb db)
    {
        if (await db.Datasets.AnyAsync()) return;
        foreach (var x in List)
            db.Datasets.Add(new Dataset { Name = x.Name, Folder = x.Folder, Note = x.Note, Sql = x.Sql, Params = x.Params, Columns = x.Columns, Chart = x.Chart, UpdatedAt = Clock.UtcNow, UpdatedBy = "Hệ thống" });
        await db.SaveChangesAsync();
    }
}
