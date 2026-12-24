using System.Reflection;
using AnchorPro.Data.Entities;
using AnchorPro.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;

namespace AnchorPro.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ICurrentTenantService tenantService) : IdentityDbContext<ApplicationUser>(options), IDataProtectionKeyContext
{
    public int? CurrentTenantId { get; } = tenantService.TenantId;
    public bool IgnoreTenantFilter { get; set; }

    public DbSet<Entities.Equipment> Equipment { get; set; }
    public DbSet<Entities.EquipmentComponent> EquipmentComponents { get; set; }
    public DbSet<Entities.ComponentUnit> ComponentUnits { get; set; }
    public DbSet<Entities.ComponentHistoryRecord> ComponentHistoryRecords { get; set; }
    public DbSet<Entities.EquipmentMeterReading> EquipmentMeterReadings { get; set; }
    public DbSet<Entities.MaintenancePlan> MaintenancePlans { get; set; }
    public DbSet<Entities.WorkshopBay> WorkshopBays { get; set; }
    public DbSet<Entities.JobCardTechnician> JobCardTechnicians { get; set; }
    public DbSet<Entities.QualityInspection> QualityInspections { get; set; }
    public DbSet<Entities.ReworkRecord> ReworkRecords { get; set; }
    public DbSet<Entities.EquipmentRelease> EquipmentReleases { get; set; }
    public DbSet<Entities.JobType> JobTypes { get; set; }
    public DbSet<Entities.DowntimeCategory> DowntimeCategories { get; set; }
    public DbSet<Entities.JobCard> JobCards { get; set; }
    public DbSet<Entities.JobTask> JobTasks { get; set; }
    public DbSet<Entities.DowntimeEntry> DowntimeEntries { get; set; }
    public DbSet<Entities.InventoryItem> InventoryItems { get; set; }
    public DbSet<Entities.JobCardPart> JobCardParts { get; set; }
    public DbSet<Entities.JobAttachment> JobAttachments { get; set; }
    public DbSet<Entities.PermitToWork> PermitsToWork { get; set; }
    public DbSet<Entities.Alert> Alerts { get; set; }
    public DbSet<Entities.Customer> Customers { get; set; }
    public DbSet<Entities.SystemSetting> SystemSettings { get; set; }
    public DbSet<Entities.Tool> Tools { get; set; }
    public DbSet<Entities.ToolTransaction> ToolTransactions { get; set; }
    public DbSet<Entities.ToolRequest> ToolRequests { get; set; }
    
    // Mini-ERP Layers
    public DbSet<Department> Departments { get; set; }
    public DbSet<Invoice> Invoices { get; set; }
    public DbSet<InvoicePayment> InvoicePayments { get; set; }
    public DbSet<Supplier> Suppliers { get; set; }
    public DbSet<PurchaseOrder> PurchaseOrders { get; set; }
    public DbSet<PurchaseOrderItem> PurchaseOrderItems { get; set; }
    public DbSet<Contract> Contracts { get; set; }
    public DbSet<Entities.Quotation> Quotations { get; set; }
    public DbSet<Entities.PurchaseRequisition> PurchaseRequisitions { get; set; }
    public DbSet<Entities.PurchaseRequisitionItem> PurchaseRequisitionItems { get; set; }
    
    // Finance Module
    public DbSet<Entities.VendorBill> VendorBills { get; set; }
    public DbSet<Entities.Expense> Expenses { get; set; }
    public DbSet<Entities.LedgerEntry> LedgerEntries { get; set; }

    // HR Module
    public DbSet<Entities.EmployeeProfile> EmployeeProfiles { get; set; }
    public DbSet<Entities.EmploymentContract> EmploymentContracts { get; set; }
    public DbSet<Entities.PayrollRun> PayrollRuns { get; set; }
    public DbSet<Entities.PayslipEntry> PayslipEntries { get; set; }


    // Data Protection Keys
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }

    // Platform/System Level
    public DbSet<Entities.Tenant> Tenants { get; set; }
    public DbSet<Entities.SubscriptionPlan> SubscriptionPlans { get; set; }
    public DbSet<Entities.TenantSubscription> TenantSubscriptions { get; set; }
    public DbSet<Entities.SystemAuditLog> SystemAuditLogs { get; set; }
    public DbSet<Entities.PaymentTransaction> PaymentTransactions { get; set; }
    public DbSet<Entities.ReportDefinition> ReportDefinitions { get; set; }
    public DbSet<Entities.TenantRolePermission> TenantRolePermissions { get; set; }

    // Phase 3: Commercial & Financial Maturity
    public DbSet<Entities.QuotationLineItem> QuotationLineItems { get; set; }
    public DbSet<Entities.QuotationRevision> QuotationRevisions { get; set; }
    public DbSet<Entities.InvoiceLineItem> InvoiceLineItems { get; set; }
    public DbSet<Entities.CreditNote> CreditNotes { get; set; }

    // Phase 4: Workshop Production Planning & Capacity Control
    public DbSet<Entities.ScheduleRevision> ScheduleRevisions { get; set; }
    public DbSet<Entities.TechnicianSkill> TechnicianSkills { get; set; }
    public DbSet<Entities.WorkShiftSchedule> WorkShiftSchedules { get; set; }

    // Phase 7: Enterprise Project Management Integration
    public DbSet<Entities.Project> Projects { get; set; }
    public DbSet<Entities.ProjectPhase> ProjectPhases { get; set; }
    public DbSet<Entities.WorkPackage> WorkPackages { get; set; }
    public DbSet<Entities.ProjectMilestone> ProjectMilestones { get; set; }
    public DbSet<Entities.ProjectBaseline> ProjectBaselines { get; set; }
    public DbSet<Entities.ProjectChangeRequest> ProjectChangeRequests { get; set; }
    public DbSet<Entities.ProjectHoldEvent> ProjectHoldEvents { get; set; }
    public DbSet<Entities.ProjectRiskIssue> ProjectRisksAndIssues { get; set; }
    public DbSet<Entities.ProjectDocument> ProjectDocuments { get; set; }
    public DbSet<Entities.ProjectCloseout> ProjectCloseouts { get; set; }
    public DbSet<Entities.ProjectCostAllocation> ProjectCostAllocations { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); // Must call base for Identity

        // Map PaymentTransaction to existing 'Payments' table
        builder.Entity<PaymentTransaction>().ToTable("Payments");

        // Fix for "Column 'Id' in table 'AspNetRoles' is of a type that is invalid for use as a key column in an index"
        builder.Entity<ApplicationUser>(entity => entity.Property(m => m.Id).HasMaxLength(85));
        builder.Entity<IdentityRole>(entity => entity.Property(m => m.Id).HasMaxLength(85));
        builder.Entity<IdentityUserClaim<string>>(entity => entity.Property(m => m.Id).HasMaxLength(85));
        builder.Entity<IdentityRoleClaim<string>>(entity => entity.Property(m => m.Id).HasMaxLength(85));
        builder.Entity<IdentityUserLogin<string>>(entity => entity.Property(m => m.LoginProvider).HasMaxLength(85));
        builder.Entity<IdentityUserLogin<string>>(entity => entity.Property(m => m.ProviderKey).HasMaxLength(85));
        builder.Entity<IdentityUserToken<string>>(entity => entity.Property(m => m.LoginProvider).HasMaxLength(85));
        builder.Entity<IdentityUserToken<string>>(entity => entity.Property(m => m.Name).HasMaxLength(85));

        // Fix Decimal Precision Warnings
        builder.Entity<ApplicationUser>().Property(e => e.HourlyRate).HasPrecision(18, 2);
        builder.Entity<SubscriptionPlan>().Property(e => e.MonthlyPrice).HasPrecision(18, 2);
        builder.Entity<SubscriptionPlan>().Property(e => e.AnnualPrice).HasPrecision(18, 2);

        builder.Entity<Quotation>().Property(e => e.Subtotal).HasPrecision(18, 2);
        builder.Entity<Quotation>().Property(e => e.TaxRate).HasPrecision(5, 2);
        builder.Entity<Quotation>().Property(e => e.TaxAmount).HasPrecision(18, 2);
        builder.Entity<Quotation>().Property(e => e.Total).HasPrecision(18, 2);

        // Global Query Filter for Multi-Tenancy
        // 1. ApplicationUser - REMOVED to allow Login
        // builder.Entity<ApplicationUser>().HasQueryFilter(e => IgnoreTenantFilter || !e.TenantId.HasValue || e.TenantId == CurrentTenantId);

        // 2. All BaseEntity derivatives
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
            {
                 // Use reflection to invoke 'SetTenantFilter<T>'
                 var method = typeof(ApplicationDbContext)
                     .GetMethod(nameof(SetTenantFilter), BindingFlags.NonPublic | BindingFlags.Instance)
                     ?.MakeGenericMethod(entityType.ClrType);
                 
                 method?.Invoke(this, new object[] { builder });
            }
        }

        // SystemSetting Configuration
        builder.Entity<SystemSetting>().HasQueryFilter(s => IgnoreTenantFilter || s.TenantId == CurrentTenantId);
        builder.Entity<SystemSetting>().HasIndex(s => new { s.TenantId, s.Key }).IsUnique();

        // ── Phase 1: Equipment & Asset Management Configuration ───────────────
        builder.Entity<Equipment>(entity =>
        {
            entity.Property<uint>("xmin").IsRowVersion();
            entity.Property(e => e.MeterUnit).HasDefaultValue("Hours");
            entity.Property(e => e.CurrentOperatingHours).HasPrecision(12, 2);
            entity.Property(e => e.LatestRawMeterReading).HasPrecision(12, 2);
            entity.Property(e => e.MeterOffsetHours).HasPrecision(12, 2);
            entity.Property(e => e.ScheduledHoursPerDay).HasPrecision(5, 2);

            entity.HasOne(e => e.Customer)
                .WithMany()
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(e => new { e.TenantId, e.FleetNumber })
                .IsUnique()
                .HasFilter("\"FleetNumber\" IS NOT NULL")
                .HasDatabaseName("UX_Equipment_Tenant_FleetNumber");

            entity.HasIndex(e => new { e.TenantId, e.Status })
                .HasDatabaseName("IX_Equipment_Tenant_Status");

            entity.HasIndex(e => e.CustomerId)
                .HasDatabaseName("IX_Equipment_CustomerId");
        });

        builder.Entity<ComponentUnit>(entity =>
        {
            entity.Property(u => u.HoursAtLastInstall).HasPrecision(12, 2);
            entity.HasIndex(u => new { u.TenantId, u.SerialNumber })
                .HasDatabaseName("IX_ComponentUnits_Tenant_Serial");
        });

        builder.Entity<EquipmentComponent>(entity =>
        {
            entity.Property(c => c.ExpectedLifeHours).HasPrecision(12, 2);
            entity.Property(c => c.InstalledAtEquipmentHours).HasPrecision(12, 2);

            entity.HasOne(c => c.Equipment)
                .WithMany(e => e.Components)
                .HasForeignKey(c => c.EquipmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.ParentComponent)
                .WithMany(c => c.ChildComponents)
                .HasForeignKey(c => c.ParentComponentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.CurrentUnit)
                .WithOne(u => u.ActivePosition)
                .HasForeignKey<EquipmentComponent>(c => c.CurrentUnitId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(c => c.CurrentUnitId)
                .IsUnique()
                .HasFilter("\"CurrentUnitId\" IS NOT NULL")
                .HasDatabaseName("UX_EquipmentComponents_CurrentUnitId");

            entity.HasIndex(c => new { c.TenantId, c.EquipmentId, c.PositionCode })
                .IsUnique()
                .HasFilter("\"PositionCode\" IS NOT NULL")
                .HasDatabaseName("UX_EquipmentComponents_Tenant_Equip_PosCode");

            entity.HasIndex(c => new { c.TenantId, c.EquipmentId })
                .HasDatabaseName("IX_EquipmentComponents_Tenant_Equipment");

            entity.HasIndex(c => c.ParentComponentId)
                .HasDatabaseName("IX_EquipmentComponents_ParentComponentId");

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_EquipmentComponents_NotSelfParent",
                "\"ParentComponentId\" IS NULL OR \"ParentComponentId\" <> \"Id\""));
        });

        builder.Entity<ComponentHistoryRecord>(entity =>
        {
            entity.Property(h => h.EquipmentHoursAtEvent).HasPrecision(12, 2);
            entity.Property(h => h.UnitHoursAtEvent).HasPrecision(12, 2);
            entity.Property(h => h.Cost).HasPrecision(18, 2);

            entity.HasOne(h => h.EquipmentComponent)
                .WithMany(c => c.HistoryRecords)
                .HasForeignKey(h => h.EquipmentComponentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(h => h.Equipment)
                .WithMany(e => e.ComponentHistoryRecords)
                .HasForeignKey(h => h.EquipmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(h => h.ComponentUnit)
                .WithMany(u => u.HistoryRecords)
                .HasForeignKey(h => h.ComponentUnitId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(h => h.ReplacedByComponentUnit)
                .WithMany()
                .HasForeignKey(h => h.ReplacedByComponentUnitId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(h => h.JobCard)
                .WithMany()
                .HasForeignKey(h => h.JobCardId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(h => new { h.TenantId, h.EquipmentComponentId, h.EventDate })
                .HasDatabaseName("IX_ComponentHistory_Tenant_Component_Date");

            entity.HasIndex(h => new { h.TenantId, h.ComponentUnitId, h.EventDate })
                .HasDatabaseName("IX_ComponentHistory_Tenant_Unit_Date");

            entity.HasIndex(h => new { h.TenantId, h.EquipmentId })
                .HasDatabaseName("IX_ComponentHistory_Tenant_Equipment");
        });

        builder.Entity<EquipmentMeterReading>(entity =>
        {
            entity.Property(r => r.RawMeterReading).HasPrecision(12, 2);
            entity.Property(r => r.AppliedMeterOffsetHours).HasPrecision(12, 2);
            entity.Property(r => r.CumulativeEquipmentHours).HasPrecision(12, 2);
            entity.Property(r => r.PreviousCumulativeHours).HasPrecision(12, 2);
            entity.Property(r => r.DeltaHours).HasPrecision(12, 2);

            entity.HasOne(r => r.Equipment)
                .WithMany(e => e.MeterReadings)
                .HasForeignKey(r => r.EquipmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.CorrectsReading)
                .WithMany()
                .HasForeignKey(r => r.CorrectsReadingId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(r => r.JobCard)
                .WithMany()
                .HasForeignKey(r => r.JobCardId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(r => new { r.TenantId, r.EquipmentId, r.RecordedAt, r.Id })
                .HasDatabaseName("IX_MeterReadings_Tenant_Equipment_RecordedAt");

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_MeterReadings_NonNegative",
                "\"RawMeterReading\" >= 0 AND \"CumulativeEquipmentHours\" >= 0"));
        });

        builder.Entity<MaintenancePlan>(entity =>
        {
            entity.Property<uint>("xmin").IsRowVersion();
            entity.Property(p => p.IntervalHours).HasPrecision(12, 2);
            entity.Property(p => p.WarningThresholdHours).HasPrecision(12, 2);
            entity.Property(p => p.LastServicedHours).HasPrecision(12, 2);
            entity.Property(p => p.NextDueHours).HasPrecision(12, 2);
            entity.Property(p => p.EstimatedLaborHours).HasPrecision(18, 2);

            entity.HasOne(p => p.Equipment)
                .WithMany(e => e.MaintenancePlans)
                .HasForeignKey(p => p.EquipmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.EquipmentComponent)
                .WithMany(c => c.MaintenancePlans)
                .HasForeignKey(p => p.EquipmentComponentId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(p => p.DefaultJobType)
                .WithMany()
                .HasForeignKey(p => p.DefaultJobTypeId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(p => p.ActiveJobCard)
                .WithMany()
                .HasForeignKey(p => p.ActiveJobCardId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(p => p.LastCompletedJobCard)
                .WithMany()
                .HasForeignKey(p => p.LastCompletedJobCardId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(p => new { p.TenantId, p.EquipmentId, p.IsActive })
                .HasDatabaseName("IX_MaintenancePlans_Tenant_Equipment_Active");

            entity.HasIndex(p => p.ActiveJobCardId)
                .IsUnique()
                .HasFilter("\"ActiveJobCardId\" IS NOT NULL")
                .HasDatabaseName("UX_MaintenancePlans_ActiveJobCardId");
        });

        // ── Phase 2: Job Card WBS, Material Readiness, Safety & QC Release ───
        builder.Entity<WorkshopBay>(entity =>
        {
            entity.HasIndex(b => new { b.TenantId, b.Code })
                .IsUnique()
                .HasDatabaseName("UX_WorkshopBays_Tenant_Code");
        });

        builder.Entity<JobCard>(entity =>
        {
            entity.HasOne(j => j.Supervisor)
                .WithMany()
                .HasForeignKey(j => j.SupervisorId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(j => j.WorkshopBay)
                .WithMany()
                .HasForeignKey(j => j.WorkshopBayId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(j => new { j.TenantId, j.ProductionStage })
                .HasDatabaseName("IX_JobCards_Tenant_ProductionStage");
        });

        builder.Entity<JobTask>(entity =>
        {
            entity.HasOne(t => t.AssignedTechnician)
                .WithMany()
                .HasForeignKey(t => t.AssignedTechnicianId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(t => t.DependsOnTask)
                .WithMany()
                .HasForeignKey(t => t.DependsOnTaskId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_JobTasks_NotSelfDependency",
                "\"DependsOnTaskId\" IS NULL OR \"DependsOnTaskId\" <> \"Id\""));
        });

        builder.Entity<JobCardTechnician>(entity =>
        {
            entity.Property(jt => jt.AllocatedHours).HasPrecision(8, 2);

            entity.HasOne(jt => jt.JobCard)
                .WithMany(j => j.JobCardTechnicians)
                .HasForeignKey(jt => jt.JobCardId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(jt => jt.Technician)
                .WithMany()
                .HasForeignKey(jt => jt.TechnicianId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(jt => new { jt.JobCardId, jt.TechnicianId })
                .IsUnique()
                .HasDatabaseName("UX_JobCardTechnicians_Job_Tech");
        });

        builder.Entity<QualityInspection>(entity =>
        {
            entity.HasOne(q => q.JobCard)
                .WithMany(j => j.QualityInspections)
                .HasForeignKey(q => q.JobCardId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(q => new { q.TenantId, q.JobCardId, q.InspectionDate })
                .HasDatabaseName("IX_QualityInspections_Tenant_Job_Date");
        });

        builder.Entity<ReworkRecord>(entity =>
        {
            entity.Property(r => r.AdditionalHours).HasPrecision(8, 2);
            entity.Property(r => r.AdditionalCost).HasPrecision(18, 2);

            entity.HasOne(r => r.JobCard)
                .WithMany(j => j.ReworkRecords)
                .HasForeignKey(r => r.JobCardId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.QualityInspection)
                .WithMany()
                .HasForeignKey(r => r.QualityInspectionId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(r => r.AssignedTechnician)
                .WithMany()
                .HasForeignKey(r => r.AssignedTechnicianId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<EquipmentRelease>(entity =>
        {
            entity.Property(r => r.ReleaseMeterReading).HasPrecision(12, 2);

            entity.HasOne(r => r.JobCard)
                .WithOne(j => j.EquipmentRelease)
                .HasForeignKey<EquipmentRelease>(r => r.JobCardId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Equipment)
                .WithMany()
                .HasForeignKey(r => r.EquipmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(r => r.JobCardId)
                .IsUnique()
                .HasDatabaseName("UX_EquipmentReleases_JobCardId");

            entity.HasIndex(r => new { r.TenantId, r.GatePassNumber })
                .IsUnique()
                .HasDatabaseName("UX_EquipmentReleases_Tenant_GatePass");
        });

        builder.Entity<DowntimeEntry>(entity =>
        {
            entity.HasOne(d => d.Equipment)
                .WithMany()
                .HasForeignKey(d => d.EquipmentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // PHASE 3: QUOTATION LIFECYCLE, PROGRESSIVE BILLING & CREDIT NOTES
        // ═══════════════════════════════════════════════════════════════════════

        builder.Entity<QuotationLineItem>(entity =>
        {
            entity.Property(l => l.Quantity).HasPrecision(12, 2);
            entity.Property(l => l.UnitPrice).HasPrecision(18, 2);
            entity.Property(l => l.LineTotal).HasPrecision(18, 2);

            entity.HasOne(l => l.Quotation)
                .WithMany(q => q.LineItems)
                .HasForeignKey(l => l.QuotationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<QuotationRevision>(entity =>
        {
            entity.Property(r => r.Subtotal).HasPrecision(18, 2);
            entity.Property(r => r.DiscountAmount).HasPrecision(18, 2);
            entity.Property(r => r.TaxRate).HasPrecision(5, 2);
            entity.Property(r => r.TaxAmount).HasPrecision(18, 2);
            entity.Property(r => r.Total).HasPrecision(18, 2);

            entity.HasOne(r => r.Quotation)
                .WithMany(q => q.Revisions)
                .HasForeignKey(r => r.QuotationId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(r => new { r.QuotationId, r.VersionNumber })
                .IsUnique()
                .HasDatabaseName("UX_QuotationRevisions_Quote_Version");
        });

        builder.Entity<Invoice>(entity =>
        {
            entity.Property(i => i.DiscountAmount).HasPrecision(18, 2);
            entity.Property(i => i.CreditAppliedAmount).HasPrecision(18, 2);

            entity.HasOne(i => i.Quotation)
                .WithMany()
                .HasForeignKey(i => i.QuotationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<InvoiceLineItem>(entity =>
        {
            entity.Property(l => l.Quantity).HasPrecision(12, 2);
            entity.Property(l => l.UnitPrice).HasPrecision(18, 2);
            entity.Property(l => l.LineTotal).HasPrecision(18, 2);

            entity.HasOne(l => l.Invoice)
                .WithMany(i => i.LineItems)
                .HasForeignKey(l => l.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CreditNote>(entity =>
        {
            entity.Property(c => c.Subtotal).HasPrecision(18, 2);
            entity.Property(c => c.TaxRate).HasPrecision(5, 2);
            entity.Property(c => c.TaxAmount).HasPrecision(18, 2);
            entity.Property(c => c.Total).HasPrecision(18, 2);

            entity.HasOne(c => c.Invoice)
                .WithMany(i => i.CreditNotes)
                .HasForeignKey(c => c.InvoiceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.Customer)
                .WithMany()
                .HasForeignKey(c => c.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => new { c.TenantId, c.CreditNoteNumber })
                .IsUnique()
                .HasDatabaseName("UX_CreditNotes_Tenant_Number");
        });

        // ═══════════════════════════════════════════════════════════════════════
        // PHASE 4: WORKSHOP PRODUCTION PLANNING & CAPACITY CONTROL
        // ═══════════════════════════════════════════════════════════════════════

        builder.Entity<ScheduleRevision>(entity =>
        {
            entity.HasOne(r => r.JobCard)
                .WithMany()
                .HasForeignKey(r => r.JobCardId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(r => new { r.TenantId, r.JobCardId, r.RevisedAt })
                .HasDatabaseName("IX_ScheduleRevisions_Tenant_Job_Date");
        });

        builder.Entity<TechnicianSkill>(entity =>
        {
            entity.HasOne(s => s.Technician)
                .WithMany()
                .HasForeignKey(s => s.TechnicianId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(s => new { s.TenantId, s.TechnicianId, s.SkillName })
                .IsUnique()
                .HasDatabaseName("UX_TechnicianSkills_Tenant_Tech_Skill");
        });

        builder.Entity<WorkShiftSchedule>(entity =>
        {
            entity.Property(w => w.DailyCapacityHours).HasPrecision(5, 2);

            entity.HasOne(w => w.Technician)
                .WithMany()
                .HasForeignKey(w => w.TechnicianId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(w => new { w.TenantId, w.TechnicianId })
                .IsUnique()
                .HasDatabaseName("UX_WorkShiftSchedules_Tenant_Tech");
        });

        // ═══════════════════════════════════════════════════════════════════════
        // PHASE 7: ENTERPRISE PROJECT MANAGEMENT INTEGRATION
        // ═══════════════════════════════════════════════════════════════════════

        builder.Entity<Project>(entity =>
        {
            entity.Property<uint>("xmin").IsRowVersion();

            entity.HasOne(p => p.Customer)
                .WithMany()
                .HasForeignKey(p => p.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Contract)
                .WithMany()
                .HasForeignKey(p => p.ContractId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(p => p.ProjectManager)
                .WithMany()
                .HasForeignKey(p => p.ProjectManagerId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(p => new { p.TenantId, p.ProjectCode })
                .IsUnique()
                .HasDatabaseName("UX_Projects_Tenant_Code");

            entity.HasIndex(p => new { p.TenantId, p.Status })
                .HasDatabaseName("IX_Projects_Tenant_Status");

            entity.HasIndex(p => p.CustomerId)
                .HasDatabaseName("IX_Projects_CustomerId");
        });

        builder.Entity<ProjectPhase>(entity =>
        {
            entity.HasOne(ph => ph.Project)
                .WithMany(p => p.Phases)
                .HasForeignKey(ph => ph.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(ph => ph.DependsOnPhase)
                .WithMany()
                .HasForeignKey(ph => ph.DependsOnPhaseId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(ph => new { ph.ProjectId, ph.Code })
                .IsUnique()
                .HasDatabaseName("UX_ProjectPhases_Project_Code");

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_ProjectPhases_NotSelfDependency",
                "\"DependsOnPhaseId\" IS NULL OR \"DependsOnPhaseId\" <> \"Id\""));
        });

        builder.Entity<WorkPackage>(entity =>
        {
            entity.Property<uint>("xmin").IsRowVersion();

            entity.HasOne(wp => wp.Project)
                .WithMany(p => p.WorkPackages)
                .HasForeignKey(wp => wp.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(wp => wp.ProjectPhase)
                .WithMany(ph => ph.WorkPackages)
                .HasForeignKey(wp => wp.ProjectPhaseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(wp => wp.ParentWorkPackage)
                .WithMany(wp => wp.ChildWorkPackages)
                .HasForeignKey(wp => wp.ParentWorkPackageId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(wp => wp.DependsOnWorkPackage)
                .WithMany()
                .HasForeignKey(wp => wp.DependsOnWorkPackageId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(wp => wp.Owner)
                .WithMany()
                .HasForeignKey(wp => wp.OwnerId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(wp => new { wp.ProjectId, wp.Code })
                .IsUnique()
                .HasDatabaseName("UX_WorkPackages_Project_Code");

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_WorkPackages_NotSelfParent", "\"ParentWorkPackageId\" IS NULL OR \"ParentWorkPackageId\" <> \"Id\"");
                t.HasCheckConstraint("CK_WorkPackages_NotSelfDependency", "\"DependsOnWorkPackageId\" IS NULL OR \"DependsOnWorkPackageId\" <> \"Id\"");
            });
        });

        builder.Entity<ProjectMilestone>(entity =>
        {
            entity.HasOne(m => m.Project)
                .WithMany(p => p.Milestones)
                .HasForeignKey(m => m.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(m => m.ProjectPhase)
                .WithMany()
                .HasForeignKey(m => m.ProjectPhaseId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(m => m.WorkPackage)
                .WithMany()
                .HasForeignKey(m => m.WorkPackageId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(m => m.LinkedInvoice)
                .WithMany()
                .HasForeignKey(m => m.LinkedInvoiceId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(m => new { m.ProjectId, m.MilestoneCode })
                .IsUnique()
                .HasDatabaseName("UX_ProjectMilestones_Project_Code");
        });

        builder.Entity<ProjectBaseline>(entity =>
        {
            entity.HasOne(b => b.Project)
                .WithMany(p => p.Baselines)
                .HasForeignKey(b => b.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.ChangeRequest)
                .WithMany()
                .HasForeignKey(b => b.ChangeRequestId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(b => new { b.ProjectId, b.BaselineNumber })
                .IsUnique()
                .HasDatabaseName("UX_ProjectBaselines_Project_Number");
        });

        builder.Entity<ProjectChangeRequest>(entity =>
        {
            entity.Property<uint>("xmin").IsRowVersion();

            entity.HasOne(cr => cr.Project)
                .WithMany(p => p.ChangeRequests)
                .HasForeignKey(cr => cr.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(cr => cr.WorkPackage)
                .WithMany()
                .HasForeignKey(cr => cr.WorkPackageId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(cr => cr.LinkedQuotation)
                .WithMany()
                .HasForeignKey(cr => cr.LinkedQuotationId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(cr => new { cr.ProjectId, cr.ChangeNumber })
                .IsUnique()
                .HasDatabaseName("UX_ProjectChangeRequests_Project_Number");
        });

        builder.Entity<ProjectHoldEvent>(entity =>
        {
            entity.HasOne(h => h.Project)
                .WithMany(p => p.HoldEvents)
                .HasForeignKey(h => h.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(h => h.ProjectId)
                .IsUnique()
                .HasFilter("\"ResumedAt\" IS NULL")
                .HasDatabaseName("UX_ProjectHoldEvents_OneActivePerProject");
        });

        builder.Entity<ProjectRiskIssue>(entity =>
        {
            entity.HasOne(r => r.Project)
                .WithMany(p => p.RisksAndIssues)
                .HasForeignKey(r => r.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.WorkPackage)
                .WithMany()
                .HasForeignKey(r => r.WorkPackageId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(r => r.Owner)
                .WithMany()
                .HasForeignKey(r => r.OwnerId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(r => new { r.ProjectId, r.Code })
                .IsUnique()
                .HasDatabaseName("UX_ProjectRisksAndIssues_Project_Code");
        });

        builder.Entity<ProjectDocument>(entity =>
        {
            entity.HasOne(d => d.Project)
                .WithMany(p => p.Documents)
                .HasForeignKey(d => d.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(d => d.ProjectPhase)
                .WithMany()
                .HasForeignKey(d => d.ProjectPhaseId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(d => d.WorkPackage)
                .WithMany()
                .HasForeignKey(d => d.WorkPackageId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(d => d.Milestone)
                .WithMany()
                .HasForeignKey(d => d.MilestoneId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(d => d.ChangeRequest)
                .WithMany()
                .HasForeignKey(d => d.ChangeRequestId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(d => d.SupersedesDocument)
                .WithMany()
                .HasForeignKey(d => d.SupersedesDocumentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<ProjectCloseout>(entity =>
        {
            entity.HasOne(c => c.Project)
                .WithOne(p => p.Closeout)
                .HasForeignKey<ProjectCloseout>(c => c.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => c.ProjectId)
                .IsUnique()
                .HasDatabaseName("UX_ProjectCloseouts_ProjectId");
        });

        builder.Entity<ProjectCostAllocation>(entity =>
        {
            entity.HasOne(a => a.Expense)
                .WithMany(e => e.ProjectAllocations)
                .HasForeignKey(a => a.ExpenseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Project)
                .WithMany()
                .HasForeignKey(a => a.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.WorkPackage)
                .WithMany()
                .HasForeignKey(a => a.WorkPackageId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(a => new { a.TenantId, a.ProjectId })
                .HasDatabaseName("IX_ProjectCostAllocations_Tenant_Project");

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_ProjectCostAllocations_ValidAmount",
                "\"AllocatedAmount\" > 0 AND \"AllocationPercent\" > 0 AND \"AllocationPercent\" <= 100"));
        });

        // Additive Project / WorkPackage links on existing authoritative tables
        builder.Entity<JobCard>(entity =>
        {
            entity.HasOne(j => j.Equipment)
                .WithMany(e => e.JobCards)
                .HasForeignKey(j => j.EquipmentId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(j => j.Project)
                .WithMany()
                .HasForeignKey(j => j.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(j => j.WorkPackage)
                .WithMany()
                .HasForeignKey(j => j.WorkPackageId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(j => new { j.TenantId, j.ProjectId })
                .HasDatabaseName("IX_JobCards_Tenant_Project");

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_JobCards_EquipmentOrProject",
                "\"EquipmentId\" IS NOT NULL OR \"ProjectId\" IS NOT NULL"));
        });

        builder.Entity<PurchaseRequisition>(entity =>
        {
            entity.HasOne(r => r.Project)
                .WithMany()
                .HasForeignKey(r => r.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.WorkPackage)
                .WithMany()
                .HasForeignKey(r => r.WorkPackageId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PurchaseRequisitionItem>(entity =>
        {
            entity.HasOne(i => i.Project)
                .WithMany()
                .HasForeignKey(i => i.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.WorkPackage)
                .WithMany()
                .HasForeignKey(i => i.WorkPackageId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PurchaseOrder>(entity =>
        {
            entity.HasOne(po => po.Project)
                .WithMany()
                .HasForeignKey(po => po.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(po => po.WorkPackage)
                .WithMany()
                .HasForeignKey(po => po.WorkPackageId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(po => new { po.TenantId, po.ProjectId })
                .HasDatabaseName("IX_PurchaseOrders_Tenant_Project");
        });

        builder.Entity<PurchaseOrderItem>(entity =>
        {
            entity.HasOne(i => i.Project)
                .WithMany()
                .HasForeignKey(i => i.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.WorkPackage)
                .WithMany()
                .HasForeignKey(i => i.WorkPackageId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Expense>(entity =>
        {
            entity.HasOne(e => e.Project)
                .WithMany()
                .HasForeignKey(e => e.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.WorkPackage)
                .WithMany()
                .HasForeignKey(e => e.WorkPackageId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => new { e.TenantId, e.ProjectId })
                .HasDatabaseName("IX_Expenses_Tenant_Project");

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_Expenses_SingleOwner",
                "NOT (\"JobCardId\" IS NOT NULL AND \"ProjectId\" IS NOT NULL)"));
        });

        builder.Entity<Quotation>(entity =>
        {
            entity.HasOne(q => q.JobCard)
                .WithMany()
                .HasForeignKey(q => q.JobCardId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(q => q.Project)
                .WithMany()
                .HasForeignKey(q => q.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_Quotations_JobOrProject",
                "\"JobCardId\" IS NOT NULL OR \"ProjectId\" IS NOT NULL"));
        });

        builder.Entity<Invoice>(entity =>
        {
            entity.HasOne(i => i.Project)
                .WithMany()
                .HasForeignKey(i => i.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.ProjectMilestone)
                .WithMany()
                .HasForeignKey(i => i.ProjectMilestoneId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(i => new { i.TenantId, i.ProjectId })
                .HasDatabaseName("IX_Invoices_Tenant_Project");
        });
    }

    private void SetTenantFilter<T>(ModelBuilder builder) where T : BaseEntity
    {
        // When a tenant is active: show ONLY that tenant's records (never null-TenantId records).
        // When no tenant is set (Platform Owner): show everything.
        builder.Entity<T>().HasQueryFilter(e => IgnoreTenantFilter || CurrentTenantId == null || e.TenantId == CurrentTenantId);
    }

    public override int SaveChanges()
    {
        SetTenantIdOnBaseEntities();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SetTenantIdOnBaseEntities();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void SetTenantIdOnBaseEntities()
    {
        var entries = ChangeTracker.Entries<BaseEntity>()
            .Where(e => e.State == EntityState.Added);

        foreach (var entry in entries)
        {
            if (entry.Entity.TenantId == null && CurrentTenantId.HasValue)
            {
                entry.Entity.TenantId = CurrentTenantId;
            }
        }
    }
}

