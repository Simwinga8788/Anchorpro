using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class QuotationService : IQuotationService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly IFinancialService _financialService;
        private readonly ICurrentTenantService _tenantService;

        public QuotationService(IDbContextFactory<ApplicationDbContext> factory, IFinancialService financialService, ICurrentTenantService tenantService)
        {
            _factory = factory;
            _financialService = financialService;
            _tenantService = tenantService;
        }

        public async Task<Quotation?> GetQuotationByIdAsync(int id)
        {
            using var context = _factory.CreateDbContext();
            return await context.Quotations
                .Include(q => q.Customer)
                .Include(q => q.JobCard)
                .AsNoTracking()
                .FirstOrDefaultAsync(q => q.Id == id);
        }

        public async Task<Quotation?> GetQuotationByJobIdAsync(int jobId)
        {
            using var context = _factory.CreateDbContext();
            return await context.Quotations
                .Include(q => q.Customer)
                .AsNoTracking()
                .FirstOrDefaultAsync(q => q.JobCardId == jobId);
        }

        public async Task<Quotation> CreateQuotationFromJobAsync(int jobId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var job = await context.JobCards
                .Include(j => j.Customer)
                .FirstOrDefaultAsync(j => j.Id == jobId);

            if (job == null) throw new Exception("Job not found");

            // Check if quotation already exists
            var existing = await context.Quotations.FirstOrDefaultAsync(q => q.JobCardId == jobId);
            if (existing != null) return existing;

            // Use JobNumber as the QuotationNumber
            var qtnNumber = !string.IsNullOrWhiteSpace(job.JobNumber) ? job.JobNumber.Trim().Replace("JOB", "QTN") : $"QTN-{job.Id}";

            // Retrieve Global Financial & Markup settings for this tenant
            var settings = await context.SystemSettings
                .Where(s => s.TenantId == job.TenantId)
                .ToListAsync();

            decimal partsMarkupPercent = 20m; // Fallback default
            decimal laborBillingRate = 400m; // Fallback default
            decimal laborMarkupPercent = 10m; // Fallback default

            var partsMarkupSetting = settings.FirstOrDefault(s => s.Key == "Fin.DefaultPartsMarkupPercent");
            if (partsMarkupSetting != null && decimal.TryParse(partsMarkupSetting.Value, out var pm))
            {
                partsMarkupPercent = pm;
            }

            var laborRateSetting = settings.FirstOrDefault(s => s.Key == "Fin.DefaultLaborBillingRate");
            if (laborRateSetting != null && decimal.TryParse(laborRateSetting.Value, out var lr))
            {
                laborBillingRate = lr;
            }

            var laborMarkupSetting = settings.FirstOrDefault(s => s.Key == "Fin.DefaultLaborMarkupPercent");
            if (laborMarkupSetting != null && decimal.TryParse(laborMarkupSetting.Value, out var lm))
            {
                laborMarkupPercent = lm;
            }

            // Calculation
            // Quoted Parts = JobCard.PartsCost * (1 + partsMarkupPercent / 100)
            decimal quotedParts = job.PartsCost * (1 + (partsMarkupPercent / 100));

            // Quoted Labor = JobCard.EstimatedLaborHours * laborBillingRate * (1 + laborMarkupPercent / 100)
            decimal quotedLabor = job.EstimatedLaborHours * laborBillingRate * (1 + (laborMarkupPercent / 100));

            // Quotation Subtotal = Quoted Parts + Quoted Labor + DirectPurchaseCost + SubcontractingCost
            decimal subtotal = Math.Round(quotedParts + quotedLabor + job.DirectPurchaseCost + job.SubcontractingCost, 2);

            // Fallback: If subtotal is 0, use the job's invoiceAmount or totalCost
            if (subtotal <= 0)
            {
                subtotal = job.InvoiceAmount > 0 ? job.InvoiceAmount : job.TotalCost;
            }

            decimal taxRate = 16.00m;
            var taxSetting = settings.FirstOrDefault(s => s.Key == "Fin.DefaultTaxRate");
            if (taxSetting != null && decimal.TryParse(taxSetting.Value, out var tr) && tr >= 0)
            {
                taxRate = tr;
            }

            int validityDays = 30;
            var validitySetting = settings.FirstOrDefault(s => s.Key == "Fin.DefaultQuoteValidityDays");
            if (validitySetting != null && int.TryParse(validitySetting.Value, out var vd) && vd > 0)
            {
                validityDays = vd;
            }

            var quotation = new Quotation
            {
                QuotationNumber = qtnNumber,
                JobCardId = jobId,
                CustomerId = job.CustomerId,
                QuoteDate = DateTime.UtcNow,
                ExpiryDate = DateTime.UtcNow.AddDays(validityDays),
                Subtotal = subtotal,
                TaxRate = taxRate,
                Status = QuotationStatus.Draft,
                VersionNumber = 1,
                PreparedById = userId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                TenantId = job.TenantId
            };

            quotation.TaxAmount = Math.Round(quotation.Subtotal * (quotation.TaxRate / 100), 2);
            quotation.Total = quotation.Subtotal + quotation.TaxAmount;

            context.Quotations.Add(quotation);
            await context.SaveChangesAsync();

            return quotation;
        }

        public async Task<Quotation> CreateAdHocQuotationAsync(Quotation quotation, string userId)
        {
            using var context = _factory.CreateDbContext();
            
            // Resolve tenant strictly from current tenant context — never guess FirstOrDefault tenant
            if (!quotation.TenantId.HasValue || quotation.TenantId == 0)
            {
                quotation.TenantId = _tenantService.TenantId;
            }

            var tenantSettings = quotation.TenantId.HasValue
                ? await context.SystemSettings.Where(s => s.TenantId == quotation.TenantId).ToListAsync()
                : new List<SystemSetting>();

            var taxSetting = tenantSettings.FirstOrDefault(s => s.Key == "Fin.DefaultTaxRate");
            if (taxSetting != null && decimal.TryParse(taxSetting.Value, out var tr) && tr >= 0)
            {
                quotation.TaxRate = tr;
            }

            var validitySetting = tenantSettings.FirstOrDefault(s => s.Key == "Fin.DefaultQuoteValidityDays");
            int validityDays = (validitySetting != null && int.TryParse(validitySetting.Value, out var vd) && vd > 0) ? vd : 30;

            // Set defaults for ad-hoc creation
            quotation.QuotationNumber = $"QTN-AH-{DateTime.UtcNow:yyyyMMddHHmmss}";
            quotation.QuoteDate = DateTime.UtcNow;
            if (quotation.ExpiryDate == default)
                quotation.ExpiryDate = DateTime.UtcNow.AddDays(validityDays);

            quotation.TaxAmount = Math.Round(quotation.Subtotal * (quotation.TaxRate / 100), 2);
            quotation.Total = quotation.Subtotal + quotation.TaxAmount;

            quotation.Status = QuotationStatus.Draft;
            quotation.CreatedAt = DateTime.UtcNow;
            quotation.CreatedBy = userId;

            context.Quotations.Add(quotation);
            await context.SaveChangesAsync();

            return quotation;
        }

        public async Task<Quotation> UpdateQuotationAsync(int id, decimal subtotal, string? notes, string userId)
        {
            using var context = _factory.CreateDbContext();
            var quotation = await context.Quotations.FindAsync(id);
            if (quotation == null) throw new Exception("Quotation not found");
            if (quotation.Status == QuotationStatus.Accepted || quotation.Status == QuotationStatus.Rejected)
                throw new Exception("Cannot edit an accepted or rejected quotation");

            quotation.Subtotal   = subtotal;
            quotation.TaxAmount  = Math.Round(subtotal * (quotation.TaxRate / 100), 2);
            quotation.Total      = subtotal + quotation.TaxAmount;
            quotation.Notes      = notes;
            quotation.UpdatedAt  = DateTime.UtcNow;
            quotation.UpdatedBy  = userId;

            await context.SaveChangesAsync();
            return quotation;
        }

        public async Task AcceptQuotationAsync(int id, string userId)
        {
            using var context = _factory.CreateDbContext();
            var quote = await context.Quotations.FindAsync(id);
            if (quote != null)
            {
                quote.Status = QuotationStatus.Accepted;
                quote.AcceptedAt = DateTime.UtcNow;
                if (quote.VersionNumber < 1) quote.VersionNumber = 1;
                quote.UpdatedAt = DateTime.UtcNow;
                quote.UpdatedBy = userId;
                await context.SaveChangesAsync();

                // Carry approved commercial value to the JobCard and authorize production planning
                if (quote.JobCardId.HasValue && quote.JobCardId.Value > 0)
                {
                    var job = await context.JobCards.FindAsync(quote.JobCardId.Value);
                    if (job != null)
                    {
                        job.InvoiceAmount = quote.Subtotal;
                        if (job.Status == JobStatus.Unscheduled)
                        {
                            job.Status = JobStatus.Scheduled;
                        }
                        job.UpdatedAt = DateTime.UtcNow;
                        job.UpdatedBy = userId;
                        await context.SaveChangesAsync();
                    }

                    // Decision 2: By default, accepting a quotation authorizes production planning
                    // without generating a full invoice prematurely. Organizations preferring the
                    // legacy immediate-invoicing workflow can enable Fin.AutoInvoiceOnQuoteAccept.
                    var autoInvoiceSetting = await context.SystemSettings
                        .Where(s => s.TenantId == quote.TenantId && s.Key == "Fin.AutoInvoiceOnQuoteAccept")
                        .Select(s => s.Value)
                        .FirstOrDefaultAsync();

                    if (string.Equals(autoInvoiceSetting, "true", StringComparison.OrdinalIgnoreCase))
                    {
                        await _financialService.CreateInvoiceFromJobAsync(quote.JobCardId.Value, userId);
                    }
                }
            }
        }

        public async Task RejectQuotationAsync(int id, string reason, string userId)
        {
            using var context = _factory.CreateDbContext();
            var quote = await context.Quotations.FindAsync(id);
            if (quote != null)
            {
                quote.Status = QuotationStatus.Rejected;
                quote.RejectionReason = reason;
                quote.UpdatedAt = DateTime.UtcNow;
                quote.UpdatedBy = userId;
                await context.SaveChangesAsync();
            }
        }

        public async Task<List<Quotation>> GetAllQuotationsAsync()
        {
            using var context = _factory.CreateDbContext();
            return await context.Quotations
                .Include(q => q.JobCard)
                    .ThenInclude(j => j!.Customer)
                .OrderByDescending(q => q.CreatedAt)
                .AsNoTracking()
                .ToListAsync();
        }
    }
}
