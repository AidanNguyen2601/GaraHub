using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Gara.Api.Core;

namespace Gara.Api.Data;

public class GaraDb(DbContextOptions<GaraDb> options) : DbContext(options)
{
    /// <summary>Chi nhánh đang làm việc. Bản ghi của chi nhánh khác không đọc được qua truy vấn thường.</summary>
    public int At { get; set; }

    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<TaxRate> TaxRates => Set<TaxRate>();
    public DbSet<User> Users => Set<User>();
    public DbSet<PermGroup> PermGroups => Set<PermGroup>();
    public DbSet<Dataset> Datasets => Set<Dataset>();
    public DbSet<Dashboard> Dashboards => Set<Dashboard>();
    public DbSet<AuditLog> Audit => Set<AuditLog>();
    public DbSet<Sequence> Sequences => Set<Sequence>();
    public DbSet<StoredFile> Files => Set<StoredFile>();
    public DbSet<Partner> Partners => Set<Partner>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<CareCall> Calls => Set<CareCall>();
    public DbSet<Operation> Operations => Set<Operation>();
    public DbSet<Bay> Bays => Set<Bay>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<JobLine> JobLines => Set<JobLine>();
    public DbSet<JobPart> JobParts => Set<JobPart>();
    public DbSet<Step> Steps => Set<Step>();
    public DbSet<StepWorker> StepWorkers => Set<StepWorker>();
    public DbSet<WorkLog> Logs => Set<WorkLog>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<Ask> Asks => Set<Ask>();
    public DbSet<Earning> Earnings => Set<Earning>();
    public DbSet<PayAdjust> Adjusts => Set<PayAdjust>();
    public DbSet<Payroll> Payrolls => Set<Payroll>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<PartnerReceipt> PartnerReceipts => Set<PartnerReceipt>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<StockItem> StockItems => Set<StockItem>();
    public DbSet<StockBalance> Balances => Set<StockBalance>();
    public DbSet<StockMove> Moves => Set<StockMove>();
    public DbSet<Purchase> Purchases => Set<Purchase>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        c.Properties<decimal>().HavePrecision(18, 4);
        c.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
        c.Properties<string>().HaveMaxLength(300);
        c.Properties<DateTimeOffset>().HaveConversion<UtcConverter>();
    }
    private class UtcConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v);

    protected override void OnModelCreating(ModelBuilder b)
    {
        foreach (var t in b.Model.GetEntityTypes().ToList())
        {
            foreach (var fk in t.GetForeignKeys()) fk.DeleteBehavior = DeleteBehavior.Restrict;
            if (typeof(IOwned).IsAssignableFrom(t.ClrType)) typeof(GaraDb).GetMethod(nameof(Filter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.MakeGenericMethod(t.ClrType).Invoke(this, [b]);
        }
        void Long<T>(int max, params string[] names) where T : class { foreach (var n in names) b.Entity<T>().Property(n).HasMaxLength(max); }
        b.Entity<Sequence>().HasKey(x => x.Key);
        b.Entity<Branch>().HasIndex(x => x.Code).IsUnique();
        Long<Branch>(2000, "Intro"); Long<AuditLog>(500, "Detail"); Long<AuditLog>(4000, "Changes"); Long<AuditLog>(60, "Ip"); Long<Operation>(1000, "Description"); Long<Job>(2000, "Symptoms", "Belongings", "Condition", "Note", "CheckNote"); Long<Step>(1000, "Note", "RedoNote"); Long<Feedback>(1000, "Comment", "Reply"); Long<Ask>(1000, "Text", "Reply"); Long<Appointment>(1000, "Want"); Long<Customer>(1000, "Note"); Long<Vehicle>(1000, "Note");
        b.Entity<TaxRate>().HasIndex(x => x.From).IsUnique();
        b.Entity<User>(e => { e.HasIndex(x => x.UserName).IsUnique(); e.Property(x => x.Prefs).HasColumnType("jsonb"); });
        b.Entity<PermGroup>(e => { e.HasIndex(x => x.Name).IsUnique(); e.HasIndex(x => x.System).IsUnique(); });
        b.Entity<Dataset>(e => { e.HasIndex(x => x.Name).IsUnique(); e.Property(x => x.Sql).HasMaxLength(20_000); e.Property(x => x.Note).HasMaxLength(1000); foreach (var p in new[] { "Params", "Columns", "Chart" }) e.Property(p).HasColumnType("jsonb"); });
        b.Entity<Dashboard>(e => { e.HasIndex(x => x.UserId); e.Property(x => x.Widgets).HasColumnType("jsonb"); });
        b.Entity<AuditLog>(e => { e.HasIndex(x => new { x.BranchId, x.At }); e.HasIndex(x => x.Ref); e.HasIndex(x => new { x.UserId, x.At }); });
        b.Entity<StoredFile>().HasIndex(x => x.Owner);
        b.Entity<Partner>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Customer>().HasIndex(x => x.Phone).IsUnique();
        b.Entity<Vehicle>(e => { e.HasIndex(x => x.Plate).IsUnique(); e.HasIndex(x => x.NextDate); });
        b.Entity<Operation>(e => { e.HasIndex(x => x.Code).IsUnique(); e.HasMany(x => x.Steps).WithOne().HasForeignKey(x => x.OperationId).OnDelete(DeleteBehavior.Cascade); e.HasMany(x => x.Parts).WithOne().HasForeignKey(x => x.OperationId).OnDelete(DeleteBehavior.Cascade); });
        b.Entity<Appointment>(e => { e.HasIndex(x => x.Code).IsUnique(); e.HasIndex(x => new { x.BranchId, x.At }); });
        b.Entity<Job>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.Status });
            // Một xe chỉ có một lệnh đang mở trên toàn chuỗi.
            e.HasIndex(x => x.VehicleId).IsUnique().HasFilter("\"Status\" NOT IN ('Delivered', 'Cancelled')").HasDatabaseName("UX_Job_Open");
        });
        b.Entity<JobLine>().HasOne(x => x.Job).WithMany(x => x.Lines).HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<JobPart>().HasOne(x => x.Line).WithMany(x => x.Parts).HasForeignKey(x => x.LineId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Step>(e => { e.HasOne(x => x.Line).WithMany(x => x.Steps).HasForeignKey(x => x.LineId).OnDelete(DeleteBehavior.Restrict); e.HasIndex(x => new { x.BranchId, x.Status }); e.HasMany(x => x.Workers).WithOne().HasForeignKey(x => x.StepId).OnDelete(DeleteBehavior.Cascade); });
        b.Entity<StepWorker>().HasIndex(x => new { x.StepId, x.UserId }).IsUnique();
        // Một thợ chỉ chạy một đồng hồ.
        b.Entity<WorkLog>(e => { e.HasOne(x => x.Step).WithMany(x => x.Logs).HasForeignKey(x => x.StepId); e.HasIndex(x => x.UserId).IsUnique().HasFilter("\"EndedAt\" IS NULL").HasDatabaseName("UX_Log_Running"); e.HasIndex(x => new { x.BranchId, x.StartedAt }); });
        b.Entity<Attendance>().HasIndex(x => new { x.BranchId, x.UserId, x.Date });
        b.Entity<Ask>().HasIndex(x => new { x.BranchId, x.Status });
        b.Entity<Earning>(e => { e.HasIndex(x => new { x.StepId, x.UserId }).IsUnique(); e.HasIndex(x => new { x.BranchId, x.Date }); });
        b.Entity<Payroll>(e => { e.HasIndex(x => new { x.BranchId, x.Month }).IsUnique(); e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.PayrollId).OnDelete(DeleteBehavior.Cascade); });
        b.Entity<Payment>(e => { e.HasIndex(x => x.Code).IsUnique(); e.HasIndex(x => new { x.BranchId, x.Date }); e.HasOne(x => x.Job).WithMany(x => x.Payments).HasForeignKey(x => x.JobId); });
        b.Entity<Invoice>(e => { e.HasIndex(x => x.Code).IsUnique(); e.HasIndex(x => new { x.JobId, x.Payer }).IsUnique(); e.HasIndex(x => new { x.BranchId, x.Date }); e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade); });
        b.Entity<Feedback>().HasIndex(x => x.JobId).IsUnique();
        b.Entity<Warehouse>().HasIndex(x => new { x.BranchId, x.Code }).IsUnique();
        b.Entity<StockItem>().HasIndex(x => x.Code).IsUnique();
        b.Entity<StockBalance>(e => { e.HasIndex(x => new { x.WarehouseId, x.ItemId }).IsUnique(); e.ToTable(t => t.HasCheckConstraint("CK_Balance_NotNegative", "\"Qty\" >= 0")); });
        b.Entity<StockMove>().HasIndex(x => new { x.WarehouseId, x.At });
        b.Entity<Purchase>(e => { e.HasIndex(x => x.Code).IsUnique(); e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Cascade); });
    }
    private void Filter<T>(ModelBuilder b) where T : class, IOwned => b.Entity<T>().HasQueryFilter((Expression<Func<T, bool>>)(x => x.BranchId == At));

    public override Task<int> SaveChangesAsync(bool all, CancellationToken ct = default)
    {
        foreach (var e in ChangeTracker.Entries<IOwned>())
            if (e.State == EntityState.Added && e.Entity.BranchId == 0)
            {
                if (At == 0) throw new AppError("Chưa chọn chi nhánh làm việc.");
                e.Entity.BranchId = At;
            }
        return base.SaveChangesAsync(all, ct);
    }
}

public class DesignTime : IDesignTimeDbContextFactory<GaraDb>
{
    public GaraDb CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<GaraDb>().UseNpgsql("Host=localhost;Database=design").Options);
}
