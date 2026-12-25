using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class FinancialService : IFinancialService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;

        public FinancialService(IDbContextFactory<ApplicationDbContext> factory)
        {
            _factory = factory;
        }

        public async Task<List<Invoice>> GetAllInvoicesAsync()
        {
            using var context = _factory.CreateDbContext();
            return await context.Invoices
                .Include(i => i.Customer)
                .Include(i => i.JobCard)
                .OrderByDescending(i => i.InvoiceDate)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<Invoice?> GetInvoiceByIdAsync(int id)
        {
            using var context = _factory.CreateDbContext();
            return await context.Invoices
                .Include(i => i.Customer)
                .Include(i => i.JobCard)
                    .ThenInclude(j => j!.Equipment)
                .Include(i => i.Payments)
                .AsNoTracking()
                .FirstOrDefaultAsync(i => i.Id == id);
        }

        public async Task<Invoice?> GetInvoiceByJobIdAsync(int jobId)
        {
            using var context = _factory.CreateDbContext();
            return await context.Invoices
                .FirstOrDefaultAsync(i => i.JobCardId == jobId);
        }

        public async Task<Invoice> CreateInvoiceFromJobAsync(int jobId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var job = await context.JobCards
                .Include(j => j.Customer)
                .FirstOrDefaultAsync(j => j.Id == jobId);

            if (job == null) throw new Exception("Job not found");

            // Check if invoice already exists
            var existing = await context.Invoices.FirstOrDefaultAsync(i => i.JobCardId == jobId);
            if (existing != null) return existing;

            var settings = await context.SystemSettings
                .Where(s => s.TenantId == job.TenantId)
                .ToListAsync();
            decimal taxRate = 16.00m;
            if (decimal.TryParse(settings.FirstOrDefault(s => s.Key == "Fin.DefaultTaxRate")?.Value, out var tr) && tr >= 0)
                taxRate = tr;
            int paymentTermsDays = 30;
            if (int.TryParse(settings.FirstOrDefault(s => s.Key == "Fin.DefaultPaymentTermsDays")?.Value, out var ptd) && ptd > 0)
                paymentTermsDays = ptd;

            var invoice = new Invoice
            {
                InvoiceNumber = !string.IsNullOrWhiteSpace(job.JobNumber) ? job.JobNumber.Trim().Replace("JOB", "INV") : $"INV-{job.Id}",
                JobCardId = jobId,
                ProjectId = job.ProjectId,
                CustomerId = job.CustomerId,
                InvoiceDate = DateTime.UtcNow,
                DueDate = DateTime.UtcNow.AddDays(paymentTermsDays),
                Subtotal = job.InvoiceAmount, // The Amount from JobCard is treated as Subtotal
                TaxRate = taxRate,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };

            invoice.TaxAmount = Math.Round(invoice.Subtotal * (invoice.TaxRate / 100), 2);
            invoice.Total = invoice.Subtotal + invoice.TaxAmount;
            invoice.Balance = invoice.Total;
            invoice.PaymentStatus = InvoicePaymentStatus.Unpaid;

            context.Invoices.Add(invoice);
            await context.SaveChangesAsync();

            return invoice;
        }

        public async Task CreateAdHocInvoiceAsync(Invoice invoice, string userId)
        {
            using var context = _factory.CreateDbContext();
            
            if (string.IsNullOrWhiteSpace(invoice.InvoiceNumber))
            {
                var dateStr = DateTime.UtcNow.ToString("yyyyMMdd");
                var prefix = $"INV-MAN-{dateStr}-";
                var countToday = await context.Invoices.CountAsync(i => i.InvoiceNumber.StartsWith(prefix)) + 1;
                invoice.InvoiceNumber = $"{prefix}{countToday:D3}";
            }

            if (context.CurrentTenantId.HasValue)
            {
                var settings = await context.SystemSettings
                    .Where(s => s.TenantId == context.CurrentTenantId)
                    .ToListAsync();
                if (decimal.TryParse(settings.FirstOrDefault(s => s.Key == "Fin.DefaultTaxRate")?.Value, out var tr) && tr >= 0)
                    invoice.TaxRate = tr;
                if (!invoice.DueDate.HasValue && int.TryParse(settings.FirstOrDefault(s => s.Key == "Fin.DefaultPaymentTermsDays")?.Value, out var ptd) && ptd > 0)
                    invoice.DueDate = DateTime.UtcNow.AddDays(ptd);
            }

            invoice.CreatedAt = DateTime.UtcNow;
            invoice.CreatedBy = userId;
            invoice.TaxAmount = Math.Round(invoice.Subtotal * (invoice.TaxRate / 100), 2);
            invoice.Total = invoice.Subtotal + invoice.TaxAmount;
            invoice.Balance = invoice.Total;
            invoice.PaymentStatus = InvoicePaymentStatus.Unpaid;

            context.Invoices.Add(invoice);
            await context.SaveChangesAsync();
        }

        public async Task UpdateInvoiceAsync(Invoice invoice, string userId)
        {
            using var context = _factory.CreateDbContext();
            var existing = await context.Invoices.FindAsync(invoice.Id);
            if (existing != null)
            {
                existing.DueDate = invoice.DueDate;
                existing.Notes = invoice.Notes;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.UpdatedBy = userId;
                await context.SaveChangesAsync();
            }
        }

        public async Task<List<InvoicePayment>> GetPaymentsByInvoiceIdAsync(int invoiceId)
        {
            using var context = _factory.CreateDbContext();
            return await context.InvoicePayments
                .Where(p => p.InvoiceId == invoiceId)
                .OrderByDescending(p => p.PaymentDate)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task RecordPaymentAsync(InvoicePayment payment, string userId)
        {
            using var context = _factory.CreateDbContext();
            using var transaction = await context.Database.BeginTransactionAsync();

            try
            {
                var invoice = await context.Invoices.FindAsync(payment.InvoiceId);
                if (invoice == null) throw new Exception("Invoice not found");

                payment.CreatedAt = DateTime.UtcNow;
                payment.CreatedBy = userId;
                payment.RecordedBy = userId;

                context.InvoicePayments.Add(payment);

                invoice.AmountPaid += payment.Amount;
                invoice.Balance = invoice.Total - invoice.AmountPaid;

                if (invoice.Balance <= 0)
                {
                    invoice.PaymentStatus = InvoicePaymentStatus.Paid;
                    invoice.Balance = 0;
                }
                else if (invoice.AmountPaid > 0)
                {
                    invoice.PaymentStatus = InvoicePaymentStatus.Partial;
                }

                var entry = new LedgerEntry
                {
                    TransactionDate = DateTime.UtcNow,
                    Type = LedgerTransactionType.Income,
                    Amount = payment.Amount,
                    Category = "Revenue - Services",
                    Description = $"Payment received for Invoice {invoice.InvoiceNumber}",
                    InvoiceId = invoice.Id,
                    RecordedBy = userId,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = userId
                };

                context.LedgerEntries.Add(entry);

                await context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<FinancialSnapshot> GetFinancialSnapshotAsync()
        {
            using var context = _factory.CreateDbContext();
            var now = DateTime.UtcNow;
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            var invoices = await context.Invoices
                .Where(i => i.InvoiceDate >= monthStart)
                .AsNoTracking()
                .ToListAsync();

            var allInvoices = await context.Invoices
                .AsNoTracking()
                .ToListAsync();

            return new FinancialSnapshot
            {
                TotalRevenueMTD = invoices.Sum(i => i.Total),
                TotalCollectedMTD = invoices.Sum(i => i.AmountPaid),
                TotalOutstanding = allInvoices.Sum(i => i.Balance),
                OverdueAmount = allInvoices.Where(i => i.DueDate < now && i.Balance > 0).Sum(i => i.Balance),
                UnpaidInvoiceCount = allInvoices.Count(i => i.Balance > 0)
            };
        }
        public async Task<AgingReportDto> GetAgingReportAsync()
        {
            using var context = _factory.CreateDbContext();
            var now = DateTime.UtcNow;

            var unpaidInvoices = await context.Invoices
                .Where(i => i.Balance > 0)
                .AsNoTracking()
                .ToListAsync();

            var report = new AgingReportDto();

            foreach (var inv in unpaidInvoices)
            {
                if (!inv.DueDate.HasValue) 
                {
                    report.Current += inv.Balance;
                    continue;
                }

                var daysOverdue = (now - inv.DueDate.Value).TotalDays;
                
                if (daysOverdue <= 0)
                {
                    // Not overdue yet, but unpaid. Consider it current or 0-30 based on invoice date.
                    report.Current += inv.Balance;
                }
                else if (daysOverdue <= 30)
                {
                    report.Current += inv.Balance;
                }
                else if (daysOverdue <= 60)
                {
                    report.Days31To60 += inv.Balance;
                }
                else if (daysOverdue <= 90)
                {
                    report.Days61To90 += inv.Balance;
                }
                else
                {
                    report.Days90Plus += inv.Balance;
                }
            }

            return report;
        }
        // ACCOUNTS PAYABLE (VENDOR BILLS)
        // ==========================================
        public async Task<List<VendorBill>> GetAllVendorBillsAsync()
        {
            using var context = _factory.CreateDbContext();
            return await context.VendorBills
                .Include(b => b.Supplier)
                .Include(b => b.PurchaseOrder)
                .OrderByDescending(b => b.BillDate)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<VendorBill?> GetVendorBillByIdAsync(int id)
        {
            using var context = _factory.CreateDbContext();
            return await context.VendorBills
                .Include(b => b.Supplier)
                .Include(b => b.PurchaseOrder)
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == id);
        }

        public async Task<VendorBill> CreateVendorBillFromPOAsync(int poId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var po = await context.PurchaseOrders
                .FirstOrDefaultAsync(p => p.Id == poId);

            if (po == null) throw new Exception("Purchase Order not found");

            // Check if bill already exists for this PO
            var existing = await context.VendorBills.FirstOrDefaultAsync(b => b.PurchaseOrderId == poId);
            if (existing != null) return existing;

            var settings = await context.SystemSettings
                .Where(s => s.TenantId == po.TenantId)
                .ToListAsync();
            int paymentTermsDays = 30;
            if (int.TryParse(settings.FirstOrDefault(s => s.Key == "Fin.DefaultPaymentTermsDays")?.Value, out var ptd) && ptd > 0)
                paymentTermsDays = ptd;

            var bill = new VendorBill
            {
                BillNumber = $"VB-PO-{po.Id}",
                SupplierId = po.SupplierId,
                PurchaseOrderId = po.Id,
                TotalAmount = po.TotalAmount,
                AmountPaid = 0,
                BillDate = DateTime.UtcNow,
                DueDate = DateTime.UtcNow.AddDays(paymentTermsDays),
                Status = VendorBillStatus.Unpaid,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };

            context.VendorBills.Add(bill);
            await context.SaveChangesAsync();

            return bill;
        }

        public async Task RecordVendorBillPaymentAsync(int billId, decimal amount, string userId)
        {
            using var context = _factory.CreateDbContext();
            using var transaction = await context.Database.BeginTransactionAsync();

            try
            {
                var bill = await context.VendorBills
                    .Include(b => b.Supplier)
                    .FirstOrDefaultAsync(b => b.Id == billId);

                if (bill == null) throw new Exception("Vendor Bill not found");

                bill.AmountPaid += amount;
                
                if (bill.Balance <= 0)
                {
                    bill.Status = VendorBillStatus.Paid;
                    bill.AmountPaid = bill.TotalAmount; // don't overpay
                }
                else
                {
                    bill.Status = VendorBillStatus.Partial;
                }

                // Add Ledger Entry for cash outflow
                var entry = new LedgerEntry
                {
                    TransactionDate = DateTime.UtcNow,
                    Type = LedgerTransactionType.Expense,
                    Amount = amount,
                    Category = "Vendor Bills",
                    Description = $"Payment for Vendor Bill {bill.BillNumber} to {bill.Supplier?.Name}",
                    VendorBillId = bill.Id,
                    RecordedBy = userId,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = userId
                };

                context.LedgerEntries.Add(entry);

                await context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        // ==========================================
        // AD-HOC EXPENSES
        // ==========================================
        public async Task<List<Expense>> GetAllExpensesAsync()
        {
            using var context = _factory.CreateDbContext();
            return await context.Expenses
                .Include(e => e.JobCard)
                .OrderByDescending(e => e.ExpenseDate)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<Expense> RecordExpenseAsync(Expense expense, string userId)
        {
            using var context = _factory.CreateDbContext();
            using var transaction = await context.Database.BeginTransactionAsync();

            try
            {
                // Phase 7: Auto-hydrate ProjectId from WorkPackageId and enforce single-owner invariant
                if (expense.WorkPackageId.HasValue && !expense.ProjectId.HasValue)
                {
                    var wp = await context.WorkPackages.AsNoTracking().FirstOrDefaultAsync(w => w.Id == expense.WorkPackageId.Value);
                    if (wp == null) throw new ArgumentException("Selected Work Package was not found.");
                    expense.ProjectId = wp.ProjectId;
                }
                if (expense.JobCardId.HasValue && expense.ProjectId.HasValue)
                {
                    throw new ArgumentException("An expense cannot be linked directly to both a Job Card and a Project. Link it to the Job Card (which inherits its Project) or directly to the Project.");
                }
                if (expense.ProjectId.HasValue)
                {
                    var projExists = await context.Projects.AnyAsync(p => p.Id == expense.ProjectId.Value);
                    if (!projExists) throw new ArgumentException("Selected Project was not found.");
                }

                expense.ExpenseDate = expense.ExpenseDate == default
                    ? DateTime.UtcNow
                    : DateTime.SpecifyKind(expense.ExpenseDate, DateTimeKind.Utc);
                expense.CreatedAt = DateTime.UtcNow;
                expense.CreatedBy = userId;
                expense.RecordedBy = userId;

                context.Expenses.Add(expense);
                await context.SaveChangesAsync(); // save to get ID

                // Add Ledger Entry for cash outflow
                var entry = new LedgerEntry
                {
                    TransactionDate = expense.ExpenseDate,
                    Type = LedgerTransactionType.Expense,
                    Amount = expense.Amount,
                    Category = expense.Category.ToString(),
                    Description = expense.Description,
                    ExpenseId = expense.Id,
                    RecordedBy = userId,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = userId
                };

                context.LedgerEntries.Add(entry);

                await context.SaveChangesAsync();
                await transaction.CommitAsync();

                return expense;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        // ==========================================
        // LEDGER & REPORTING
        // ==========================================
        public async Task<List<LedgerEntry>> GetLedgerEntriesAsync(DateTime? from, DateTime? to)
        {
            using var context = _factory.CreateDbContext();
            var query = context.LedgerEntries.AsQueryable();

            if (from.HasValue) query = query.Where(e => e.TransactionDate >= from.Value);
            if (to.HasValue) query = query.Where(e => e.TransactionDate <= to.Value);

            return await query
                .OrderByDescending(e => e.TransactionDate)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<ProfitAndLossReport> GetProfitAndLossAsync(int month, int year)
        {
            using var context = _factory.CreateDbContext();
            
            var startDate = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
            var endDate = startDate.AddMonths(1).AddSeconds(-1);

            var ledgerEntries = await context.LedgerEntries
                .Where(e => e.TransactionDate >= startDate && e.TransactionDate <= endDate)
                .AsNoTracking()
                .ToListAsync();

            var report = new ProfitAndLossReport
            {
                FromDate = startDate,
                ToDate = endDate,
                TotalIncome = ledgerEntries.Where(e => e.Type == LedgerTransactionType.Income).Sum(e => e.Amount),
                TotalVendorBills = ledgerEntries.Where(e => e.Type == LedgerTransactionType.Expense && e.VendorBillId != null).Sum(e => e.Amount),
                TotalPayroll = ledgerEntries.Where(e => e.Type == LedgerTransactionType.Expense && e.PayrollRunId != null).Sum(e => e.Amount),
                TotalAdHocExpenses = ledgerEntries.Where(e => e.Type == LedgerTransactionType.Expense && e.ExpenseId != null).Sum(e => e.Amount)
            };

            return report;
        }
    }
}
