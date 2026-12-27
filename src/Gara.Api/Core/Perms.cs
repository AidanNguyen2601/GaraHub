using Microsoft.AspNetCore.Authorization;
using Gara.Api.Data;
using static Gara.Api.Data.Role;

namespace Gara.Api.Core;

/// <summary>Một quyền: tính năng và thao tác, ví dụ "jobs.edit". Roles là các vai trò có quyền này khi tạo nhóm quyền mặc định.</summary>
public record Perm(string Key, string Group, string Feature, string Action, Role[] Roles);

/// <summary>
/// Danh mục quyền của hệ thống. Người dùng nhận quyền từ các nhóm quyền được gán, cộng quyền thêm riêng, trừ quyền bị bỏ riêng.
/// Quản trị chuỗi luôn có mọi quyền. Vùng dữ liệu: chi nhánh được giao (User.BranchIds) và các quyền nhóm "Vùng dữ liệu".
/// </summary>
public static class Perms
{
    public static readonly Perm[] All =
    [
        // Xưởng
        new("dashboard.view", "Xưởng", "Trang Hôm nay", "Xem", [Manager, Foreman, Advisor, Cashier, Accountant, Storekeeper]),
        new("shop.crew", "Xưởng", "Bảng xưởng", "Xem theo thợ, chưa phân thợ", [Manager, Foreman, Advisor]),
        new("shop.assign", "Xưởng", "Bảng xưởng", "Phân thợ, xếp khoang", [Manager, Foreman]),
        new("shop.check", "Xưởng", "Kiểm tra cuối", "Kiểm tra, cho làm lại", [Manager, Foreman]),
        new("shop.time", "Xưởng", "Giờ công, chấm công", "Sửa giờ, chấm công hộ", [Manager, Foreman]),
        new("shop.logs", "Xưởng", "Giờ công, chấm công", "Xem", [Manager, Foreman, Accountant]),
        new("shop.anystep", "Xưởng", "Công đoạn của thợ khác", "Báo xong thay thợ", [Manager, Foreman]),
        new("work.clock", "Xưởng", "Việc của tôi", "Nhận việc, bấm giờ, chấm công, xem công của mình", [Technician]),
        new("work.finish", "Xưởng", "Việc của tôi", "Báo xong công đoạn", [Manager, Foreman, Technician]),
        new("asks.reply", "Xưởng", "Thợ yêu cầu", "Trả lời yêu cầu", [Manager, Foreman, Advisor, Storekeeper]),
        new("files.delete", "Xưởng", "Ảnh, tệp đính kèm", "Xóa ảnh của người khác", [Manager, Foreman]),
        // Tiếp nhận
        new("jobs.view", "Tiếp nhận", "Lệnh sửa chữa", "Xem danh sách", [Manager, Foreman, Advisor, Cashier, Accountant]),
        new("jobs.add", "Tiếp nhận", "Lệnh sửa chữa", "Nhận xe, tạo lệnh", [Manager, Foreman, Advisor]),
        new("jobs.edit", "Tiếp nhận", "Lệnh sửa chữa", "Sửa lệnh, báo giá, ghi khách duyệt", [Manager, Foreman, Advisor]),
        new("jobs.cancel", "Tiếp nhận", "Lệnh sửa chữa", "Hủy lệnh", [Manager, Advisor]),
        new("jobs.pay", "Tiếp nhận", "Lệnh sửa chữa", "Thu tiền", [Manager, Cashier, Accountant]),
        new("jobs.deliver", "Tiếp nhận", "Lệnh sửa chữa", "Giao xe", [Manager, Advisor, Cashier]),
        new("customers.view", "Tiếp nhận", "Khách, xe, lịch hẹn, nhắc, đánh giá", "Xem", [Manager, Foreman, Advisor, Cashier, Accountant]),
        new("customers.edit", "Tiếp nhận", "Khách và xe", "Sửa, cấp mã khách, ghi cuộc gọi nhắc", [Manager, Foreman, Advisor, Cashier]),
        new("appointments.edit", "Tiếp nhận", "Lịch hẹn", "Đặt, đổi trạng thái", [Manager, Foreman, Advisor, Cashier]),
        new("feedbacks.reply", "Tiếp nhận", "Đánh giá", "Trả lời", [Manager, Foreman, Advisor, Cashier]),
        // Phụ tùng
        new("issue.view", "Phụ tùng", "Xuất cho lệnh", "Xem phụ tùng chờ xuất", [Manager, Storekeeper, Advisor, Foreman]),
        new("issue.do", "Phụ tùng", "Xuất cho lệnh", "Xuất, nhận trả", [Manager, Storekeeper]),
        new("stock.view", "Phụ tùng", "Tồn kho, sổ kho", "Xem", [Manager, Storekeeper, Accountant, Advisor, Foreman]),
        new("stock.edit", "Phụ tùng", "Tồn kho, sổ kho", "Chuyển kho, xuất dùng, kiểm kê", [Manager, Storekeeper]),
        new("items.edit", "Phụ tùng", "Danh mục phụ tùng", "Thêm, sửa", [Manager, Storekeeper]),
        new("warehouses.edit", "Phụ tùng", "Danh mục kho", "Thêm, sửa", [Manager]),
        new("purchases.view", "Phụ tùng", "Mua hàng", "Xem", [Manager, Storekeeper, Accountant]),
        new("purchases.edit", "Phụ tùng", "Mua hàng", "Lập đơn, nhận hàng, đóng đơn", [Manager, Storekeeper]),
        new("purchases.approve", "Phụ tùng", "Mua hàng", "Duyệt đơn", [Manager]),
        // Tiền và công
        new("payments.view", "Tiền và công", "Phiếu thu chi, sổ quỹ", "Xem", [Manager, Cashier, Accountant]),
        new("payments.void", "Tiền và công", "Phiếu thu chi, sổ quỹ", "Hủy phiếu", [Manager, Cashier, Accountant]),
        new("invoices.view", "Tiền và công", "Hóa đơn", "Xem", [Manager, Cashier, Accountant, Advisor]),
        new("partners.view", "Tiền và công", "Bảo hiểm, công ty, nhà cung cấp", "Xem danh sách", [Manager, Accountant, Cashier, Advisor, Foreman, Storekeeper]),
        new("partners.edit", "Tiền và công", "Bảo hiểm, công ty, nhà cung cấp", "Thêm, sửa", [Manager, Accountant, Storekeeper]),
        new("partners.debt", "Tiền và công", "Sổ nợ công ty", "Xem, thu nợ", [Manager, Accountant]),
        new("payroll.view", "Tiền và công", "Công thợ", "Xem", [Manager, Accountant]),
        new("payroll.edit", "Tiền và công", "Công thợ", "Thưởng phạt, chốt bảng công", [Manager, Accountant]),
        // Quản lý
        new("reports.view", "Quản lý", "Báo cáo chuẩn", "Xem, xuất Excel", [Manager, Accountant]),
        new("reports.dynamic", "Quản lý", "Báo cáo động", "Xem, chạy", [Manager, Accountant]),
        new("reports.design", "Quản lý", "Báo cáo động", "Tạo, sửa dataset và câu truy vấn", []),
        new("dashboards.edit", "Quản lý", "Dashboard", "Tạo, sửa dashboard dùng chung", [Manager]),
        new("operations.edit", "Quản lý", "Bảng giá công việc", "Thêm, sửa", [Manager, Foreman]),
        new("bays.edit", "Quản lý", "Khoang", "Thêm, sửa", [Manager, Foreman]),
        new("taxes.edit", "Quản lý", "Thuế suất", "Thêm, sửa", [Accountant]),
        new("branches.edit", "Quản lý", "Chi nhánh", "Xem, thêm, sửa", []),
        new("users.edit", "Quản lý", "Người dùng", "Thêm, sửa, cấp lại mật khẩu, gán nhóm quyền", [Manager]),
        new("groups.edit", "Quản lý", "Nhóm quyền", "Thêm, sửa, xóa", []),
        new("audit.view", "Quản lý", "Nhật ký thao tác", "Xem", [Manager, Accountant]),
        // Duyệt vượt mức
        new("approve.price", "Duyệt vượt mức", "Giá bán", "Giảm giá quá hạn mức, bán dưới giá niêm yết", [Manager]),
        new("approve.warranty", "Duyệt vượt mức", "Bảo hành, hạng mục đã duyệt", "Nhận bảo hành hết hạn, bỏ hạng mục đã duyệt", [Manager, Foreman]),
        new("approve.void", "Duyệt vượt mức", "Phiếu thu", "Hủy phiếu của ngày trước", [Manager]),
        new("approve.purchase", "Duyệt vượt mức", "Mua hàng", "Lập đơn vượt hạn mức không cần duyệt", [Manager]),
        // Vùng dữ liệu
        new("data.alljobs", "Vùng dữ liệu", "Lệnh sửa chữa", "Danh sách lệnh gồm lệnh của mọi cố vấn (bỏ chọn: chỉ lệnh mình nhận)", [Manager, Foreman, Advisor, Cashier, Accountant]),
        new("data.price", "Vùng dữ liệu", "Giá và thông tin khách", "Thấy giá, tiền, số điện thoại và địa chỉ khách trong lệnh", [Manager, Foreman, Advisor, Cashier, Accountant]),
        new("data.cost", "Vùng dữ liệu", "Giá vốn, công thợ", "Thấy giá vốn phụ tùng, công thợ trong lệnh", [Manager, Accountant, Foreman]),
        new("data.revenue", "Vùng dữ liệu", "Doanh thu", "Thấy doanh thu, tiền đã thu ở trang Hôm nay", [Manager, Accountant, Cashier]),
    ];
    public static readonly HashSet<string> Keys = All.Select(p => p.Key).ToHashSet();
    public static IEnumerable<string> Of(Role r) => r == Admin ? Keys : All.Where(p => p.Roles.Contains(r)).Select(p => p.Key);
}

public record PermReq(string[] Any) : IAuthorizationRequirement;
/// <summary>Kiểm tra quyền sau khi xác thực; Me đã được nạp ở bước kiểm tra token.</summary>
public class PermHandler : AuthorizationHandler<PermReq>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext ctx, PermReq req)
    {
        if (ctx.Resource is HttpContext http && req.Any.Any(http.RequestServices.GetRequiredService<Me>().Can)) ctx.Succeed(req);
        return Task.CompletedTask;
    }
}
