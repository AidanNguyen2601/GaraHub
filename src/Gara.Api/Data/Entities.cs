using System.Text.Json.Serialization;

namespace Gara.Api.Data;

public enum Role { Admin, Manager, Foreman, Advisor, Technician, Storekeeper, Cashier, Accountant }
public enum VehicleKind { Car, Moto }
/// <summary>Tổ nghề: máy gầm, điện lạnh, lốp, đồng, sơn, chăm sóc xe.</summary>
public enum Trade { Mechanic, Electric, Tire, Body, Paint, Care }

public interface IOwned { int BranchId { get; set; } }
public abstract class Entity { public int Id { get; set; } }
public abstract class Owned : Entity, IOwned { public int BranchId { get; set; } [JsonIgnore] public Branch? Branch { get; set; } }

// ---------- Chuỗi ----------
public class Branch : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string City { get; set; } = "";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string LegalName { get; set; } = "";
    public string TaxCode { get; set; } = "";
    public bool Cars { get; set; } = true;
    public bool Motos { get; set; } = true;
    public TimeOnly Open { get; set; } = new(7, 30);
    public TimeOnly Close { get; set; } = new(17, 30);
    public TimeOnly BreakFrom { get; set; } = new(11, 30);
    public TimeOnly BreakTo { get; set; } = new(13, 0);
    /// <summary>Số xe nhận trong mỗi khung 30 phút khi khách đặt lịch.</summary>
    public int SlotCars { get; set; } = 3;
    /// <summary>Cố vấn được giảm tối đa, phần trăm; hơn mức này cần quản lý.</summary>
    public decimal DiscountLimit { get; set; } = 10;
    /// <summary>Đơn mua từ mức này cần quản lý duyệt; 0 là không cần.</summary>
    public decimal PurchaseLimit { get; set; }
    public string BankBin { get; set; } = "";
    public string BankAccount { get; set; } = "";
    public string BankHolder { get; set; } = "";
    public string Intro { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
public class TaxRate : Entity { public DateOnly From { get; set; } public decimal Percent { get; set; } public string Note { get; set; } = ""; }
/// <summary>Cách tính phần lương biến đổi của thợ.</summary>
public enum PayScheme { Piece, Hours, Percent, Salary }
public class User : Entity
{
    public string UserName { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    [JsonIgnore] public string PasswordHash { get; set; } = "";
    [JsonIgnore] public Guid Stamp { get; set; }
    public Role Role { get; set; }
    /// <summary>Các chi nhánh được vào; chi nhánh đầu là nơi tính lương cơ bản.</summary>
    public List<int> BranchIds { get; set; } = [];
    /// <summary>Tổ nghề của thợ, tên theo <see cref="Trade"/>.</summary>
    public List<string> Trades { get; set; } = [];
    public PayScheme Scheme { get; set; } = PayScheme.Salary;
    public decimal BaseSalary { get; set; }
    public decimal HourRate { get; set; }
    public decimal Percent { get; set; }
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    [JsonIgnore] public int FailedLogins { get; set; }
    [JsonIgnore] public DateTimeOffset? LockedUntil { get; set; }
    /// <summary>Tùy chọn giao diện của người dùng (JSON): màu, font, vị trí menu, cột bảng, số dòng mỗi trang.</summary>
    [JsonIgnore] public string Prefs { get; set; } = "{}";
    /// <summary>Nhóm quyền được gán.</summary>
    public List<int> GroupIds { get; set; } = [];
    /// <summary>Quyền cộng thêm riêng cho người này, ngoài các nhóm.</summary>
    public List<string> Grants { get; set; } = [];
    /// <summary>Quyền bỏ riêng cho người này, dù nhóm có cho.</summary>
    public List<string> Denies { get; set; } = [];
}
/// <summary>Nhóm quyền: tập quyền gán cho nhiều người dùng. Nhóm hệ thống tạo sẵn theo vai trò, sửa được nhưng không xóa được.</summary>
public class PermGroup : Entity { public string Name { get; set; } = ""; public string Note { get; set; } = ""; public List<string> Grants { get; set; } = []; public Role? System { get; set; } [JsonIgnore] public List<string> Seen { get; set; } = []; }
/// <summary>Nhật ký thao tác: ai làm gì, lúc nào, ở đâu, đổi gì.</summary>
public class AuditLog : Owned
{
    public int? UserId { get; set; }
    public User? User { get; set; }
    public DateTimeOffset At { get; set; }
    /// <summary>Nhóm thao tác: Job, Shop, Stock, Money, Pay, Customer, Catalog, Access, Login, System.</summary>
    public string Kind { get; set; } = "";
    public string Action { get; set; } = "";
    /// <summary>Mã đối tượng (mã lệnh, mã phiếu, tên đăng nhập...) để tìm nhanh.</summary>
    public string Ref { get; set; } = "";
    public string Detail { get; set; } = "";
    /// <summary>Thay đổi từng trường, mỗi dòng "Trường: cũ → mới".</summary>
    public string Changes { get; set; } = "";
    public string Ip { get; set; } = "";
}
public class Sequence { public string Key { get; set; } = ""; public int Value { get; set; } }
public class StoredFile { public Guid Id { get; set; } public string Owner { get; set; } = ""; public string Name { get; set; } = ""; public string ContentType { get; set; } = ""; public long Size { get; set; } public DateTimeOffset At { get; set; } public int? UserId { get; set; } }

// ---------- Khách và xe, dùng chung toàn chuỗi ----------
public enum PartnerKind { Insurer, Company, Supplier }
public class Partner : Entity { public PartnerKind Kind { get; set; } public string Code { get; set; } = ""; public string Name { get; set; } = ""; public string TaxCode { get; set; } = ""; public string Address { get; set; } = ""; public string Phone { get; set; } = ""; public string Email { get; set; } = ""; public decimal CreditLimit { get; set; } public int TermDays { get; set; } = 30; public bool IsActive { get; set; } = true; }
public class Customer : Entity
{
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string TaxCode { get; set; } = "";
    /// <summary>Công ty đứng tên trả tiền, nếu có.</summary>
    public int? PartnerId { get; set; }
    public Partner? Partner { get; set; }
    /// <summary>Mã vào app, in trên phiếu tiếp nhận.</summary>
    public string AccessCode { get; set; } = "";
    public string Note { get; set; } = "";
    [JsonIgnore] public Guid Stamp { get; set; } = Guid.NewGuid();
}
public class Vehicle : Entity
{
    /// <summary>Biển số viết liền, chữ hoa: 51K12345.</summary>
    public string Plate { get; set; } = "";
    public VehicleKind Kind { get; set; }
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int? Year { get; set; }
    public string Color { get; set; } = "";
    public string Vin { get; set; } = "";
    public string EngineNo { get; set; } = "";
    public int Km { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateOnly? NextDate { get; set; }
    public int? NextKm { get; set; }
    /// <summary>Hạn đăng kiểm.</summary>
    public DateOnly? InspectionDue { get; set; }
    public string Note { get; set; } = "";
}
/// <summary>Lần gọi nhắc khách bảo dưỡng, đăng kiểm.</summary>
public class CareCall : Owned { public int VehicleId { get; set; } public Vehicle? Vehicle { get; set; } public DateTimeOffset At { get; set; } public int? UserId { get; set; } public User? User { get; set; } public string Result { get; set; } = ""; public DateOnly? Again { get; set; } }

// ---------- Danh mục công việc ----------
public class Operation : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Loại xe áp dụng; để trống là cả hai.</summary>
    public VehicleKind? Kind { get; set; }
    public Trade Trade { get; set; }
    /// <summary>Tiền công, đã gồm thuế GTGT.</summary>
    public decimal Price { get; set; }
    public int WarrantyMonths { get; set; }
    public int WarrantyKm { get; set; }
    /// <summary>Chu kỳ nhắc làm lại; 0 là không nhắc.</summary>
    public int IntervalMonths { get; set; }
    public int IntervalKm { get; set; }
    public string Description { get; set; } = "";
    public bool IsPublic { get; set; }
    public bool IsActive { get; set; } = true;
    public List<OperationStep> Steps { get; set; } = [];
    public List<OperationPart> Parts { get; set; } = [];
}
public class OperationStep : Entity { [JsonIgnore] public int OperationId { get; set; } public int Seq { get; set; } public string Name { get; set; } = ""; public Trade Trade { get; set; } public int Minutes { get; set; } public decimal PieceRate { get; set; } public bool Parallel { get; set; } public bool NeedsPhoto { get; set; } public bool NeedsCheck { get; set; } }
public class OperationPart : Entity { [JsonIgnore] public int OperationId { get; set; } public int ItemId { get; set; } public StockItem? Item { get; set; } public decimal Qty { get; set; } }
public class Bay : Owned { public string Name { get; set; } = ""; public Trade Trade { get; set; } public int SortOrder { get; set; } public bool IsActive { get; set; } = true; }

// ---------- Lịch hẹn, lệnh sửa chữa ----------
public enum AppointmentStatus { Booked, Arrived, NoShow, Cancelled }
public class Appointment : Owned
{
    public string Code { get; set; } = "";
    public DateTimeOffset At { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Plate { get; set; } = "";
    public VehicleKind Kind { get; set; }
    public string Vehicle { get; set; } = "";
    public string Want { get; set; } = "";
    public AppointmentStatus Status { get; set; }
    /// <summary>Khách tự đặt trên web hoặc app.</summary>
    public bool Online { get; set; }
    public int? CustomerId { get; set; }
    public int? JobId { get; set; }
}
public enum JobStatus { Received, Quoted, Working, Checking, Ready, Delivered, Cancelled }
/// <summary>Lệnh sửa chữa.</summary>
public class Job : Owned
{
    public string Code { get; set; } = "";
    [JsonIgnore] public Guid Secret { get; set; } = Guid.NewGuid();
    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? AdvisorId { get; set; }
    public User? Advisor { get; set; }
    public JobStatus Status { get; set; }
    public int Km { get; set; }
    /// <summary>Mức nhiên liệu khi nhận, phần tám bình.</summary>
    public int Fuel { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset PromisedAt { get; set; }
    public string Symptoms { get; set; } = "";
    /// <summary>Đồ khách để lại trong xe.</summary>
    public string Belongings { get; set; } = "";
    /// <summary>Tình trạng xe khi nhận, mỗi dòng một điểm.</summary>
    public string Condition { get; set; } = "";
    public string Note { get; set; } = "";
    public int? InsurerId { get; set; }
    public Partner? Insurer { get; set; }
    public string ClaimNo { get; set; } = "";
    /// <summary>Mức miễn thường: phần khách tự trả trong số bảo hiểm duyệt.</summary>
    public decimal Deductible { get; set; }
    public DateTimeOffset? QuotedAt { get; set; }
    public DateTimeOffset? ReadyAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public string CheckNote { get; set; } = "";
    public string CheckedBy { get; set; } = "";
    public string CancelReason { get; set; } = "";
    public List<JobLine> Lines { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
}
public enum Payer { Customer, Insurer, Warranty }
public enum LineState { Proposed, Approved, Declined }
/// <summary>Hạng mục trên lệnh.</summary>
public class JobLine : Entity
{
    public int JobId { get; set; }
    [JsonIgnore] public Job? Job { get; set; }
    public int? OperationId { get; set; }
    public string Name { get; set; } = "";
    public Trade Trade { get; set; }
    public decimal Price { get; set; }
    public decimal DiscountPercent { get; set; }
    public Payer Payer { get; set; }
    public LineState State { get; set; }
    public DateTimeOffset? StateAt { get; set; }
    public string StateBy { get; set; } = "";
    /// <summary>Phát sinh sau khi đã bắt đầu sửa.</summary>
    public bool Extra { get; set; }
    public int WarrantyMonths { get; set; }
    public int WarrantyKm { get; set; }
    public int? WarrantyOfId { get; set; }
    /// <summary>Thời gian định mức của hạng mục tự nhập, dùng khi không lấy từ danh mục.</summary>
    [JsonIgnore] public int Minutes { get; set; }
    [JsonIgnore] public decimal PieceRate { get; set; }
    public List<JobPart> Parts { get; set; } = [];
    public List<Step> Steps { get; set; } = [];
}
public class JobPart : Entity
{
    public int LineId { get; set; }
    [JsonIgnore] public JobLine? Line { get; set; }
    public int ItemId { get; set; }
    public StockItem? Item { get; set; }
    public decimal Qty { get; set; }
    public decimal Price { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal Issued { get; set; }
    /// <summary>Tổng giá vốn phần đã xuất.</summary>
    [JsonIgnore] public decimal Cost { get; set; }
}
public enum StepStatus { Waiting, Working, Paused, Check, Done }
public enum PauseReason { Parts, Customer, Bay, Break, Switch, Done, Closing }
/// <summary>Công đoạn của một hạng mục đã duyệt.</summary>
public class Step : Owned
{
    public int JobId { get; set; }
    [JsonIgnore] public Job? Job { get; set; }
    public int LineId { get; set; }
    [JsonIgnore] public JobLine? Line { get; set; }
    public int Seq { get; set; }
    public string Name { get; set; } = "";
    public Trade Trade { get; set; }
    public int Minutes { get; set; }
    public decimal PieceRate { get; set; }
    public bool Parallel { get; set; }
    public bool NeedsPhoto { get; set; }
    public bool NeedsCheck { get; set; }
    public int? BayId { get; set; }
    public Bay? Bay { get; set; }
    public StepStatus Status { get; set; }
    public PauseReason? Reason { get; set; }
    public DateTimeOffset? PlannedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? DoneAt { get; set; }
    public string Note { get; set; } = "";
    public string CheckedBy { get; set; } = "";
    /// <summary>Số lần bị trả lại làm lại.</summary>
    public int Redo { get; set; }
    public string RedoNote { get; set; } = "";
    public List<StepWorker> Workers { get; set; } = [];
    public List<WorkLog> Logs { get; set; } = [];
}
public class StepWorker : Entity { [JsonIgnore] public int StepId { get; set; } public int UserId { get; set; } public User? User { get; set; } public decimal Share { get; set; } = 100; }
/// <summary>Một lượt bấm giờ của một thợ.</summary>
public class WorkLog : Owned
{
    public int StepId { get; set; }
    [JsonIgnore] public Step? Step { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public int Minutes { get; set; }
    public PauseReason? Reason { get; set; }
    public bool Rework { get; set; }
    /// <summary>Hệ thống tự dừng vì quên tắt.</summary>
    public bool Auto { get; set; }
}
public class Attendance : Owned { public int UserId { get; set; } public User? User { get; set; } public DateOnly Date { get; set; } public DateTimeOffset InAt { get; set; } public DateTimeOffset? OutAt { get; set; } public int Minutes { get; set; } public bool Auto { get; set; } }
public enum AskKind { Part, Extra }
public enum AskStatus { Open, Done, Refused }
/// <summary>Thợ xin thêm phụ tùng hoặc báo hư hỏng phát sinh.</summary>
public class Ask : Owned { public AskKind Kind { get; set; } public int StepId { get; set; } public Step? Step { get; set; } public int? UserId { get; set; } public User? User { get; set; } public int? ItemId { get; set; } public StockItem? Item { get; set; } public decimal Qty { get; set; } public string Text { get; set; } = ""; public DateTimeOffset At { get; set; } public AskStatus Status { get; set; } public string Reply { get; set; } = ""; public string DoneBy { get; set; } = ""; }

// ---------- Công thợ ----------
/// <summary>Công của một thợ trên một công đoạn, ghi khi xe qua kiểm tra cuối.</summary>
public class Earning : Owned { public int UserId { get; set; } public User? User { get; set; } public int StepId { get; set; } public Step? Step { get; set; } public DateOnly Date { get; set; } public PayScheme Scheme { get; set; } public decimal Share { get; set; } public decimal StdMinutes { get; set; } public int RealMinutes { get; set; } public decimal Amount { get; set; } }
public class PayAdjust : Owned { public int UserId { get; set; } public User? User { get; set; } public DateOnly Month { get; set; } public decimal Amount { get; set; } public string Note { get; set; } = ""; public int? ById { get; set; } }
public class Payroll : Owned { public DateOnly Month { get; set; } public DateTimeOffset ClosedAt { get; set; } public string ClosedBy { get; set; } = ""; public List<PayrollLine> Lines { get; set; } = []; }
public class PayrollLine : Entity { [JsonIgnore] public int PayrollId { get; set; } public int UserId { get; set; } public User? User { get; set; } public PayScheme Scheme { get; set; } public decimal Base { get; set; } public decimal Variable { get; set; } public decimal Adjust { get; set; } public decimal StdMinutes { get; set; } public int RealMinutes { get; set; } public int PresentMinutes { get; set; } public int Days { get; set; } public int Steps { get; set; } }

// ---------- Tiền ----------
public enum PayMethod { Cash, Transfer, Card, Wallet, Account }
public enum PayKind { Deposit, Payment, Refund }
public class Payment : Owned
{
    public int JobId { get; set; }
    [JsonIgnore] public Job? Job { get; set; }
    public string Code { get; set; } = "";
    public PayKind Kind { get; set; }
    public PayMethod Method { get; set; }
    /// <summary>Hoàn tiền là số âm.</summary>
    public decimal Amount { get; set; }
    /// <summary>Phần của bảo hiểm, ghi nợ khi giao xe.</summary>
    public bool ForInsurer { get; set; }
    public int? PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public string Ref { get; set; } = "";
    public DateOnly Date { get; set; }
    public DateTimeOffset At { get; set; }
    public int? UserId { get; set; }
    public User? User { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
    public string VoidReason { get; set; } = "";
}
public class Invoice : Owned
{
    public string Code { get; set; } = "";
    public int JobId { get; set; }
    public Job? Job { get; set; }
    public Payer Payer { get; set; }
    public int? PartnerId { get; set; }
    public string Name { get; set; } = "";
    public string TaxCode { get; set; } = "";
    public string Address { get; set; } = "";
    public DateOnly Date { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal Labor { get; set; }
    public decimal Parts { get; set; }
    public decimal Net { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public decimal Cost { get; set; }
    public List<InvoiceLine> Lines { get; set; } = [];
}
public class InvoiceLine : Entity { [JsonIgnore] public int InvoiceId { get; set; } public string Text { get; set; } = ""; public bool IsPart { get; set; } public string Unit { get; set; } = ""; public decimal Qty { get; set; } public decimal Price { get; set; } public decimal Amount { get; set; } }
public class PartnerReceipt : Owned { public int PartnerId { get; set; } public Partner? Partner { get; set; } public DateOnly Date { get; set; } public decimal Amount { get; set; } public PayMethod Method { get; set; } public string Note { get; set; } = ""; public DateTimeOffset At { get; set; } public int? UserId { get; set; } }
public class Feedback : Owned { public int JobId { get; set; } public Job? Job { get; set; } public int Score { get; set; } public string Comment { get; set; } = ""; public string Reply { get; set; } = ""; public DateTimeOffset At { get; set; } }

// ---------- Kho ----------
public class Warehouse : Owned { public string Code { get; set; } = ""; public string Name { get; set; } = ""; public bool IsActive { get; set; } = true; }
public class StockItem : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Unit { get; set; } = "";
    /// <summary>Giá bán đã gồm thuế GTGT.</summary>
    public decimal Price { get; set; }
    public decimal MinQty { get; set; }
    /// <summary>Dùng cho xe nào, ví dụ: Vios 2018-2023, Accent.</summary>
    public string Fits { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
public class StockBalance : Entity { public int WarehouseId { get; set; } public Warehouse? Warehouse { get; set; } public int ItemId { get; set; } public StockItem? Item { get; set; } public decimal Qty { get; set; } public decimal AvgCost { get; set; } }
public enum MoveKind { Receive, Job, JobReturn, TransferOut, TransferIn, Issue, Waste, Count, SupplierReturn }
public class StockMove : Entity { public int WarehouseId { get; set; } public Warehouse? Warehouse { get; set; } public int ItemId { get; set; } public StockItem? Item { get; set; } public decimal Qty { get; set; } public decimal UnitCost { get; set; } public MoveKind Kind { get; set; } public DateTimeOffset At { get; set; } public string Note { get; set; } = ""; public int? UserId { get; set; } public User? User { get; set; } public int? PurchaseId { get; set; } public int? JobPartId { get; set; } }
public enum PurchaseStatus { Pending, Approved, Received, Closed, Cancelled }
public class Purchase : Owned { public string Code { get; set; } = ""; public int SupplierId { get; set; } public Partner? Supplier { get; set; } public int WarehouseId { get; set; } public Warehouse? Warehouse { get; set; } public DateOnly Date { get; set; } public DateOnly? Expected { get; set; } public PurchaseStatus Status { get; set; } public string Note { get; set; } = ""; public int? UserId { get; set; } public User? User { get; set; } public string ApprovedBy { get; set; } = ""; public List<PurchaseLine> Lines { get; set; } = []; }
public class PurchaseLine : Entity { [JsonIgnore] public int PurchaseId { get; set; } public int ItemId { get; set; } public StockItem? Item { get; set; } public decimal Qty { get; set; } public decimal Price { get; set; } public decimal Received { get; set; } }

// ---------- Báo cáo động, dashboard ----------
/// <summary>Dataset của báo cáo động: một câu SELECT (SQL của PostgreSQL) với tham số, cách hiển thị cột và biểu đồ.</summary>
public class Dataset : Entity
{
    public string Name { get; set; } = "";
    public string Folder { get; set; } = "";
    public string Note { get; set; } = "";
    public string Sql { get; set; } = "";
    /// <summary>JSON: [{name, label, type: date|text|number, def}]</summary>
    public string Params { get; set; } = "[]";
    /// <summary>JSON: [{key, label, format: text|number|money|date|datetime|percent, hidden}]</summary>
    public string Columns { get; set; } = "[]";
    /// <summary>JSON: {type: none|bar|line|pie|number, x, y: []}</summary>
    public string Chart { get; set; } = "{}";
    /// <summary>Nhóm quyền được xem; rỗng là ai có quyền xem báo cáo động cũng xem được.</summary>
    public List<int> GroupIds { get; set; } = [];
    public DateTimeOffset UpdatedAt { get; set; }
    public string UpdatedBy { get; set; } = "";
}
/// <summary>Dashboard ghép từ các widget. UserId rỗng là dashboard dùng chung.</summary>
public class Dashboard : Entity
{
    public string Name { get; set; } = "";
    public int? UserId { get; set; }
    /// <summary>JSON: [{id, type, title, w, h, config}]</summary>
    public string Widgets { get; set; } = "[]";
    public int SortOrder { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
