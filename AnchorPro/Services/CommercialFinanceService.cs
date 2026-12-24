using System.Text.Json;
using AnchorPro.Data;
using AnchorPro.Data.Entities;
using AnchorPro.Data.Enums;
using AnchorPro.Data.Models;
using AnchorPro.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AnchorPro.Services
{
    public class CommercialFinanceService : ICommercialFinanceService
    {
        private readonly IDbContextFactory<ApplicationDbContext> _factory;
        private readonly ICurrentTenantService _tenantService;
        private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public CommercialFinanceService(
            IDbContextFactory<ApplicationDbContext> factory,
            ICurrentTenantService tenantService)
        {
            _factory = factory;
            _tenantService = tenantService;
        }

        private async Task<int?> ResolveTenantIdAsync(ApplicationDbContext context, string userId)
        {
            if (_tenantService.TenantId.HasValue) return _tenantService.TenantId;
            if (string.IsNullOrWhiteSpace(userId)) return null;
            return await context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.TenantId)
                .FirstOrDefaultAsync();
        }

        private static bool IsTenantAuthorized(int? entityTenantId, int? callerTenantId)
            => !callerTenantId.HasValue || entityTenantId == callerTenantId;

        private async Task<string> ResolveUserNameAsync(ApplicationDbContext context, string? userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return "System";
            var u = await context.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId);
            if (u == null) return userId;
            var full = $"{u.FirstName} {u.LastName}".Trim();
            return string.IsNullOrWhiteSpace(full) ? (u.Email ?? u.UserName ?? userId) : full;
        }

        private static int EffectiveVersion(Quotation q) => q.VersionNumber < 1 ? 1 : q.VersionNumber;

        // ═══════════════════════════════════════════════════════════════════════
        // 1. QUOTATION LIFECYCLE, LINE ITEMS, VERSIONING & INTERNAL APPROVAL
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<QuotationCommercialDetailDto?> GetQuotationDetailAsync(int quotationId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;

            var q = await context.Quotations
                .Include(x => x.Customer)
                .Include(x => x.JobCard)
                .Include(x => x.LineItems)
                .Include(x => x.Revisions)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == quotationId);

            if (q == null || !IsTenantAuthorized(q.TenantId, tenantId))
                return null;

            return await MapQuotationDetailAsync(context, q);
        }

        public async Task<QuotationCommercialDetailDto> UpdateQuotationCommercialDetailsAsync(
            int quotationId, UpdateQuotationCommercialRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var q = await context.Quotations
                .Include(x => x.Customer)
                .Include(x => x.JobCard)
                .Include(x => x.LineItems)
                .Include(x => x.Revisions)
                .FirstOrDefaultAsync(x => x.Id == quotationId);

            if (q == null || !IsTenantAuthorized(q.TenantId, tenantId))
                throw new KeyNotFoundException($"Quotation #{quotationId} not found.");

            if (q.Status == QuotationStatus.Accepted)
                throw new ConflictDomainException("Accepted quotations are locked commercial records and cannot be edited.");

            if (req.DiscountAmount < 0)
                throw new ArgumentException("Discount amount cannot be negative.");

            // Update line items if provided
            decimal subtotal = req.Subtotal ?? q.Subtotal;
            if (req.LineItems != null)
            {
                context.QuotationLineItems.RemoveRange(q.LineItems);
                q.LineItems.Clear();

                int order = 1;
                decimal lineSum = 0m;
                foreach (var item in req.LineItems.Where(i => !string.IsNullOrWhiteSpace(i.Description)))
                {
                    var qty = Math.Max(0m, item.Quantity);
                    var price = Math.Max(0m, item.UnitPrice);
                    var lineTotal = Math.Round(qty * price, 2);
                    lineSum += lineTotal;
                    q.LineItems.Add(new QuotationLineItem
                    {
                        TenantId = q.TenantId,
                        QuotationId = q.Id,
                        Category = item.Category,
                        Description = item.Description.Trim(),
                        Quantity = qty,
                        UnitPrice = price,
                        LineTotal = lineTotal,
                        SortOrder = order++,
                        CreatedAt = DateTime.UtcNow,
                        CreatedBy = userId
                    });
                }

                // Only override subtotal from line items when line items exist and caller didn't force an explicit negotiated subtotal
                if (q.LineItems.Any() && !req.Subtotal.HasValue)
                {
                    subtotal = Math.Round(lineSum, 2);
                }
            }

            if (req.DiscountAmount > subtotal)
                throw new ArgumentException("Discount amount cannot exceed the quotation subtotal.");

            q.VersionNumber = EffectiveVersion(q);
            q.Subtotal = Math.Round(subtotal, 2);
            q.DiscountAmount = Math.Round(req.DiscountAmount, 2);
            decimal taxableBase = Math.Max(0m, q.Subtotal - q.DiscountAmount);
            q.TaxAmount = Math.Round(taxableBase * (q.TaxRate / 100m), 2);
            q.Total = taxableBase + q.TaxAmount;
            q.PaymentTerms = req.PaymentTerms?.Trim();
            q.CommercialConditions = req.CommercialConditions?.Trim();
            if (req.Notes != null) q.Notes = req.Notes.Trim();
            if (req.ExpiryDate.HasValue) q.ExpiryDate = req.ExpiryDate.Value;
            q.PreparedById ??= userId;
            q.UpdatedAt = DateTime.UtcNow;
            q.UpdatedBy = userId;

            await context.SaveChangesAsync();
            return await MapQuotationDetailAsync(context, q);
        }

        public async Task<QuotationCommercialDetailDto> SubmitQuotationForApprovalAsync(int quotationId, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var q = await context.Quotations
                .Include(x => x.Customer).Include(x => x.JobCard).Include(x => x.LineItems).Include(x => x.Revisions)
                .FirstOrDefaultAsync(x => x.Id == quotationId);

            if (q == null || !IsTenantAuthorized(q.TenantId, tenantId))
                throw new KeyNotFoundException($"Quotation #{quotationId} not found.");

            if (q.Status is not (QuotationStatus.Draft or QuotationStatus.Revised))
                throw new ConflictDomainException($"Only Draft or Revised quotations can be submitted for internal approval (current: {q.Status}).");

            q.VersionNumber = EffectiveVersion(q);
            q.Status = QuotationStatus.PendingInternalApproval;
            q.PreparedById ??= userId;
            q.UpdatedAt = DateTime.UtcNow;
            q.UpdatedBy = userId;

            await context.SaveChangesAsync();
            return await MapQuotationDetailAsync(context, q);
        }

        public async Task<QuotationCommercialDetailDto> ApproveQuotationInternallyAsync(
            int quotationId, InternalApprovalRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var q = await context.Quotations
                .Include(x => x.Customer).Include(x => x.JobCard).Include(x => x.LineItems).Include(x => x.Revisions)
                .FirstOrDefaultAsync(x => x.Id == quotationId);

            if (q == null || !IsTenantAuthorized(q.TenantId, tenantId))
                throw new KeyNotFoundException($"Quotation #{quotationId} not found.");

            if (q.Status == QuotationStatus.Accepted)
                throw new ConflictDomainException("Quotation is already accepted by the customer.");

            if (q.Status == QuotationStatus.Rejected)
                throw new ConflictDomainException("Create a revision before re-approving a rejected quotation.");

            var nowUtc = DateTime.UtcNow;
            q.VersionNumber = EffectiveVersion(q);
            q.InternalApprovedById = userId;
            q.InternalApprovedAt = nowUtc;
            q.InternalApprovalNotes = req.Notes?.Trim();
            if (req.IssueToCustomerImmediately)
            {
                q.Status = QuotationStatus.Sent;
                q.IssuedAt = nowUtc;
            }
            q.UpdatedAt = nowUtc;
            q.UpdatedBy = userId;

            await context.SaveChangesAsync();
            return await MapQuotationDetailAsync(context, q);
        }

        public async Task<QuotationCommercialDetailDto> ReviseQuotationAsync(
            int quotationId, ReviseQuotationRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var q = await context.Quotations
                .Include(x => x.Customer).Include(x => x.JobCard).Include(x => x.LineItems).Include(x => x.Revisions)
                .FirstOrDefaultAsync(x => x.Id == quotationId);

            if (q == null || !IsTenantAuthorized(q.TenantId, tenantId))
                throw new KeyNotFoundException($"Quotation #{quotationId} not found.");

            if (q.Status == QuotationStatus.Accepted)
                throw new ConflictDomainException("Accepted quotations cannot be revised. Issue an additional work quotation or variation instead.");

            int currentVer = EffectiveVersion(q);
            var revByName = await ResolveUserNameAsync(context, userId);
            var nowUtc = DateTime.UtcNow;

            // Snapshot current version if not already snapshotted
            bool alreadySnapshotted = q.Revisions.Any(r => r.VersionNumber == currentVer);
            if (!alreadySnapshotted)
            {
                var snap = new QuotationRevision
                {
                    TenantId = q.TenantId,
                    QuotationId = q.Id,
                    VersionNumber = currentVer,
                    Subtotal = q.Subtotal,
                    DiscountAmount = q.DiscountAmount,
                    TaxRate = q.TaxRate,
                    TaxAmount = q.TaxAmount,
                    Total = q.Total,
                    ChangeSummary = string.IsNullOrWhiteSpace(req.ChangeSummary)
                        ? $"Archived v{currentVer} prior to revision"
                        : req.ChangeSummary.Trim(),
                    LineItemsSnapshotJson = q.LineItems.Any()
                        ? JsonSerializer.Serialize(q.LineItems.OrderBy(l => l.SortOrder).Select(l => new
                        {
                            l.Category, l.Description, l.Quantity, l.UnitPrice, l.LineTotal
                        }), JsonOpts)
                        : null,
                    RevisedBy = revByName,
                    RevisedAt = nowUtc,
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                };
                context.QuotationRevisions.Add(snap);
            }

            q.VersionNumber = currentVer + 1;
            q.Status = QuotationStatus.Revised;
            q.InternalApprovedById = null;
            q.InternalApprovedAt = null;
            q.RejectionReason = null;
            q.UpdatedAt = nowUtc;
            q.UpdatedBy = userId;

            await context.SaveChangesAsync();
            return await MapQuotationDetailAsync(context, q);
        }

        private async Task<QuotationCommercialDetailDto> MapQuotationDetailAsync(ApplicationDbContext context, Quotation q)
        {
            return new QuotationCommercialDetailDto
            {
                Id = q.Id,
                QuotationNumber = q.QuotationNumber,
                JobCardId = q.JobCardId ?? 0,
                JobNumber = q.JobCard?.JobNumber,
                CustomerId = q.CustomerId ?? q.JobCard?.CustomerId,
                CustomerName = q.Customer?.Name ?? q.JobCard?.Customer?.Name,
                VersionNumber = EffectiveVersion(q),
                Status = q.Status,
                QuoteDate = q.QuoteDate,
                ExpiryDate = q.ExpiryDate,
                Subtotal = q.Subtotal,
                DiscountAmount = q.DiscountAmount,
                TaxRate = q.TaxRate,
                TaxAmount = q.TaxAmount,
                Total = q.Total,
                PaymentTerms = q.PaymentTerms,
                CommercialConditions = q.CommercialConditions,
                Notes = q.Notes,
                RejectionReason = q.RejectionReason,
                PreparedByName = !string.IsNullOrWhiteSpace(q.PreparedById)
                    ? await ResolveUserNameAsync(context, q.PreparedById)
                    : await ResolveUserNameAsync(context, q.CreatedBy),
                InternalApprovedByName = !string.IsNullOrWhiteSpace(q.InternalApprovedById)
                    ? await ResolveUserNameAsync(context, q.InternalApprovedById)
                    : null,
                InternalApprovedAt = q.InternalApprovedAt,
                InternalApprovalNotes = q.InternalApprovalNotes,
                IssuedAt = q.IssuedAt,
                AcceptedAt = q.AcceptedAt,
                CustomerAcceptedBy = q.CustomerAcceptedBy,
                LineItems = q.LineItems.OrderBy(l => l.SortOrder).Select(l => new QuotationLineItemDto
                {
                    Id = l.Id,
                    Category = l.Category,
                    Description = l.Description,
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                    LineTotal = l.LineTotal,
                    SortOrder = l.SortOrder
                }).ToList(),
                Revisions = q.Revisions.OrderByDescending(r => r.VersionNumber).Select(r => new QuotationRevisionDto
                {
                    Id = r.Id,
                    VersionNumber = r.VersionNumber,
                    Subtotal = r.Subtotal,
                    DiscountAmount = r.DiscountAmount,
                    TaxRate = r.TaxRate,
                    TaxAmount = r.TaxAmount,
                    Total = r.Total,
                    ChangeSummary = r.ChangeSummary,
                    RevisedBy = r.RevisedBy,
                    RevisedAt = r.RevisedAt
                }).ToList()
            };
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 2. PROGRESSIVE BILLING (DEPOSIT / PROGRESS / FINAL INVOICES)
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<JobBillingSummaryDto?> GetJobBillingSummaryAsync(int jobCardId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;

            var job = await context.JobCards.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobCardId);
            if (job == null || !IsTenantAuthorized(job.TenantId, tenantId))
                return null;

            var quote = await context.Quotations.AsNoTracking()
                .OrderByDescending(q => q.Status == QuotationStatus.Accepted)
                .ThenByDescending(q => q.CreatedAt)
                .FirstOrDefaultAsync(q => q.JobCardId == jobCardId);

            var invoices = await context.Invoices.AsNoTracking()
                .Where(i => i.JobCardId == jobCardId && i.PaymentStatus != InvoicePaymentStatus.Cancelled)
                .OrderBy(i => i.InvoiceDate)
                .ToListAsync();

            decimal quotedSub = quote != null ? Math.Max(0m, quote.Subtotal - quote.DiscountAmount) : job.InvoiceAmount;
            decimal quotedTot = quote != null ? quote.Total : job.InvoiceAmount;
            decimal totalInvSub = invoices.Sum(i => Math.Max(0m, i.Subtotal - i.DiscountAmount));
            decimal totalInv = invoices.Sum(i => i.Total);
            decimal totalCredits = invoices.Sum(i => i.CreditAppliedAmount);
            decimal totalPaid = invoices.Sum(i => i.AmountPaid);

            return new JobBillingSummaryDto
            {
                JobCardId = job.Id,
                JobNumber = job.JobNumber,
                QuotedSubtotal = quotedSub,
                QuotedTotal = quotedTot,
                TotalInvoicedSubtotal = totalInvSub,
                TotalInvoiced = totalInv,
                TotalCreditNotes = totalCredits,
                NetInvoiced = Math.Max(0m, totalInv - totalCredits),
                TotalCollected = totalPaid,
                RemainingUnbilledSubtotal = Math.Max(0m, quotedSub - totalInvSub),
                OutstandingBalance = invoices.Sum(i => i.Balance),
                Invoices = invoices.Select(i => new JobInvoiceRowDto
                {
                    Id = i.Id,
                    InvoiceNumber = i.InvoiceNumber ?? $"INV-{i.Id}",
                    InvoiceType = i.InvoiceType,
                    InvoiceDate = i.InvoiceDate,
                    DueDate = i.DueDate,
                    Subtotal = i.Subtotal,
                    TaxAmount = i.TaxAmount,
                    Total = i.Total,
                    CreditAppliedAmount = i.CreditAppliedAmount,
                    AmountPaid = i.AmountPaid,
                    Balance = i.Balance,
                    PaymentStatus = (int)i.PaymentStatus,
                    Notes = i.Notes
                }).ToList()
            };
        }

        public async Task<JobInvoiceRowDto> CreateProgressiveInvoiceForJobAsync(
            int jobCardId, CreateJobInvoiceRequest req, string userId)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            var job = await context.JobCards
                .Include(j => j.Customer)
                .Include(j => j.Equipment)
                .FirstOrDefaultAsync(j => j.Id == jobCardId);

            if (job == null || !IsTenantAuthorized(job.TenantId, tenantId))
                throw new KeyNotFoundException($"Job Card #{jobCardId} not found.");

            var quote = await context.Quotations
                .Include(q => q.LineItems)
                .OrderByDescending(q => q.Status == QuotationStatus.Accepted)
                .ThenByDescending(q => q.CreatedAt)
                .FirstOrDefaultAsync(q => q.JobCardId == jobCardId);

            var existingActive = await context.Invoices.AsNoTracking()
                .Where(i => i.JobCardId == jobCardId && i.PaymentStatus != InvoicePaymentStatus.Cancelled)
                .ToListAsync();

            var settings = await context.SystemSettings.AsNoTracking()
                .Where(s => s.TenantId == job.TenantId)
                .ToListAsync();

            decimal taxRate = quote?.TaxRate ?? 16.00m;
            if (quote == null && decimal.TryParse(settings.FirstOrDefault(s => s.Key == "Fin.DefaultTaxRate")?.Value, out var tr) && tr >= 0)
                taxRate = tr;

            int paymentTermsDays = 30;
            if (int.TryParse(settings.FirstOrDefault(s => s.Key == "Fin.DefaultPaymentTermsDays")?.Value, out var ptd) && ptd > 0)
                paymentTermsDays = ptd;

            decimal baseQuoteSub = quote != null
                ? Math.Max(0m, quote.Subtotal - quote.DiscountAmount)
                : (job.InvoiceAmount > 0 ? job.InvoiceAmount : job.TotalCost);

            decimal previouslyInvoicedSub = existingActive.Sum(i => Math.Max(0m, i.Subtotal - i.DiscountAmount));
            decimal subtotal;

            if (req.CustomSubtotal.HasValue && req.CustomSubtotal.Value > 0)
            {
                subtotal = Math.Round(req.CustomSubtotal.Value, 2);
            }
            else if (req.PercentageOfQuote.HasValue && req.PercentageOfQuote.Value > 0)
            {
                if (req.PercentageOfQuote.Value > 100m)
                    throw new ArgumentException("Percentage of quote cannot exceed 100%.");
                if (baseQuoteSub <= 0)
                    throw new ArgumentException("No quoted value available to calculate a percentage invoice. Provide a custom subtotal.");
                subtotal = Math.Round(baseQuoteSub * (req.PercentageOfQuote.Value / 100m), 2);
            }
            else if (req.InvoiceType == InvoiceType.Final)
            {
                // Final invoice bills remaining unbilled balance after prior deposits/progress billings
                subtotal = Math.Round(Math.Max(0m, baseQuoteSub - previouslyInvoicedSub), 2);
                if (subtotal <= 0)
                    throw new ConflictDomainException("This job's full quoted value has already been invoiced. Provide a custom subtotal for additional work.");
            }
            else
            {
                throw new ArgumentException("Provide either a percentage of quote or a custom subtotal for a Deposit/Progress invoice.");
            }

            if (req.DiscountAmount < 0 || req.DiscountAmount > subtotal)
                throw new ArgumentException("Discount must be between 0 and subtotal.");

            string typeCode = req.InvoiceType switch
            {
                InvoiceType.Deposit => "DEP",
                InvoiceType.Progress => "PRG",
                InvoiceType.Final => "FIN",
                _ => "STD"
            };
            int seq = existingActive.Count + 1;
            var cleanJobNum = string.IsNullOrWhiteSpace(job.JobNumber) ? job.Id.ToString() : job.JobNumber.Trim().Replace("JOB-", "").Replace("JOB", "");
            var invNumber = $"INV-{cleanJobNum}-{typeCode}-{seq:D2}";

            // Ensure unique invoice number within tenant
            while (await context.Invoices.AnyAsync(i => i.TenantId == job.TenantId && i.InvoiceNumber == invNumber))
            {
                seq++;
                invNumber = $"INV-{cleanJobNum}-{typeCode}-{seq:D2}";
            }

            decimal taxable = Math.Max(0m, subtotal - req.DiscountAmount);
            decimal taxAmount = Math.Round(taxable * (taxRate / 100m), 2);
            decimal total = taxable + taxAmount;
            var nowUtc = DateTime.UtcNow;

            var invoice = new Invoice
            {
                TenantId = job.TenantId,
                InvoiceNumber = invNumber,
                InvoiceType = req.InvoiceType,
                QuotationId = quote?.Id,
                JobCardId = job.Id,
                CustomerId = job.CustomerId ?? quote?.CustomerId,
                InvoiceDate = nowUtc,
                DueDate = req.DueDate ?? nowUtc.AddDays(paymentTermsDays),
                Subtotal = subtotal,
                DiscountAmount = Math.Round(req.DiscountAmount, 2),
                TaxRate = taxRate,
                TaxAmount = taxAmount,
                Total = total,
                AmountPaid = 0m,
                CreditAppliedAmount = 0m,
                Balance = total,
                PaymentStatus = InvoicePaymentStatus.Unpaid,
                Notes = string.IsNullOrWhiteSpace(req.Notes)
                    ? $"{req.InvoiceType} Invoice for Job #{job.JobNumber} ({job.Equipment?.Name ?? "Equipment"})"
                    : req.Notes.Trim(),
                CreatedAt = nowUtc,
                CreatedBy = userId
            };

            // Add itemized lines
            if (req.LineItems != null && req.LineItems.Any())
            {
                int ord = 1;
                foreach (var li in req.LineItems.Where(x => !string.IsNullOrWhiteSpace(x.Description)))
                {
                    invoice.LineItems.Add(new InvoiceLineItem
                    {
                        TenantId = job.TenantId,
                        Category = li.Category,
                        Description = li.Description.Trim(),
                        Quantity = li.Quantity,
                        UnitPrice = li.UnitPrice,
                        LineTotal = Math.Round(li.Quantity * li.UnitPrice, 2),
                        SortOrder = ord++,
                        CreatedAt = nowUtc,
                        CreatedBy = userId
                    });
                }
            }
            else
            {
                invoice.LineItems.Add(new InvoiceLineItem
                {
                    TenantId = job.TenantId,
                    Category = QuotationLineCategory.Other,
                    Description = req.InvoiceType == InvoiceType.Final && previouslyInvoicedSub > 0
                        ? $"Final balance for Job #{job.JobNumber} (less prior deposits/progress billings of {previouslyInvoicedSub:N2})"
                        : $"{req.InvoiceType} billing for Job #{job.JobNumber} — {job.Description}",
                    Quantity = 1m,
                    UnitPrice = subtotal,
                    LineTotal = subtotal,
                    SortOrder = 1,
                    CreatedAt = nowUtc,
                    CreatedBy = userId
                });
            }

            context.Invoices.Add(invoice);
            await context.SaveChangesAsync();

            return new JobInvoiceRowDto
            {
                Id = invoice.Id,
                InvoiceNumber = invoice.InvoiceNumber!,
                InvoiceType = invoice.InvoiceType,
                InvoiceDate = invoice.InvoiceDate,
                DueDate = invoice.DueDate,
                Subtotal = invoice.Subtotal,
                TaxAmount = invoice.TaxAmount,
                Total = invoice.Total,
                CreditAppliedAmount = invoice.CreditAppliedAmount,
                AmountPaid = invoice.AmountPaid,
                Balance = invoice.Balance,
                PaymentStatus = (int)invoice.PaymentStatus,
                Notes = invoice.Notes
            };
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 3. CREDIT NOTES (TRANSACTIONAL AR ADJUSTMENT)
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<List<CreditNoteDto>> GetCreditNotesAsync()
        {
            using var context = _factory.CreateDbContext();
            var list = await context.CreditNotes
                .Include(c => c.Invoice)
                .Include(c => c.Customer)
                .OrderByDescending(c => c.IssueDate)
                .AsNoTracking()
                .ToListAsync();

            return list.Select(c => new CreditNoteDto
            {
                Id = c.Id,
                CreditNoteNumber = c.CreditNoteNumber,
                InvoiceId = c.InvoiceId,
                InvoiceNumber = c.Invoice?.InvoiceNumber ?? $"INV-{c.InvoiceId}",
                CustomerId = c.CustomerId,
                CustomerName = c.Customer?.Name ?? "—",
                IssueDate = c.IssueDate,
                Subtotal = c.Subtotal,
                TaxRate = c.TaxRate,
                TaxAmount = c.TaxAmount,
                Total = c.Total,
                Reason = c.Reason,
                Status = c.Status,
                IssuedBy = c.IssuedBy
            }).ToList();
        }

        public async Task<CreditNoteDto> IssueCreditNoteAsync(CreateCreditNoteRequest req, string userId)
        {
            if (req.Subtotal <= 0)
                throw new ArgumentException("Credit note subtotal must be greater than zero.");
            if (string.IsNullOrWhiteSpace(req.Reason))
                throw new ArgumentException("Reason is required to issue a credit note.");

            using var context = _factory.CreateDbContext();
            var tenantId = await ResolveTenantIdAsync(context, userId);

            using var tx = await context.Database.BeginTransactionAsync();
            await context.Database.ExecuteSqlRawAsync(
                "SELECT 1 FROM \"Invoices\" WHERE \"Id\" = {0} FOR UPDATE", req.InvoiceId);

            var invoice = await context.Invoices
                .Include(i => i.Customer)
                .FirstOrDefaultAsync(i => i.Id == req.InvoiceId);

            if (invoice == null || !IsTenantAuthorized(invoice.TenantId, tenantId))
                throw new KeyNotFoundException($"Invoice #{req.InvoiceId} not found.");

            if (invoice.PaymentStatus == InvoicePaymentStatus.Cancelled)
                throw new ConflictDomainException("Cannot issue a credit note against a cancelled invoice.");

            decimal taxAmount = Math.Round(req.Subtotal * (invoice.TaxRate / 100m), 2);
            decimal cnTotal = Math.Round(req.Subtotal + taxAmount, 2);
            decimal maxCreditable = Math.Max(0m, invoice.Total - invoice.CreditAppliedAmount);

            if (cnTotal > maxCreditable + 0.01m)
                throw new ConflictDomainException(
                    $"Credit note total ({cnTotal:N2}) exceeds remaining creditable invoice value ({maxCreditable:N2}).");

            var nowUtc = DateTime.UtcNow;
            var issuerName = await ResolveUserNameAsync(context, userId);
            var existingCount = await context.CreditNotes.CountAsync(c => c.TenantId == invoice.TenantId);
            var cnNumber = $"CN-{nowUtc.Year}-{1001 + existingCount}";
            while (await context.CreditNotes.AnyAsync(c => c.TenantId == invoice.TenantId && c.CreditNoteNumber == cnNumber))
            {
                existingCount++;
                cnNumber = $"CN-{nowUtc.Year}-{1001 + existingCount}";
            }

            var cn = new CreditNote
            {
                TenantId = invoice.TenantId,
                CreditNoteNumber = cnNumber,
                InvoiceId = invoice.Id,
                CustomerId = invoice.CustomerId,
                IssueDate = nowUtc,
                Subtotal = Math.Round(req.Subtotal, 2),
                TaxRate = invoice.TaxRate,
                TaxAmount = taxAmount,
                Total = cnTotal,
                Reason = req.Reason.Trim(),
                Status = CreditNoteStatus.Applied,
                IssuedBy = issuerName,
                CreatedAt = nowUtc,
                CreatedBy = userId
            };

            context.CreditNotes.Add(cn);

            // Reduce invoice balance atomically
            invoice.CreditAppliedAmount = Math.Round(invoice.CreditAppliedAmount + cnTotal, 2);
            invoice.Balance = Math.Max(0m, Math.Round(invoice.Total - invoice.AmountPaid - invoice.CreditAppliedAmount, 2));
            if (invoice.Balance <= 0m)
            {
                invoice.Balance = 0m;
                invoice.PaymentStatus = InvoicePaymentStatus.Paid;
            }
            invoice.UpdatedAt = nowUtc;
            invoice.UpdatedBy = userId;

            await context.SaveChangesAsync();
            await tx.CommitAsync();

            return new CreditNoteDto
            {
                Id = cn.Id,
                CreditNoteNumber = cn.CreditNoteNumber,
                InvoiceId = invoice.Id,
                InvoiceNumber = invoice.InvoiceNumber ?? $"INV-{invoice.Id}",
                CustomerId = cn.CustomerId,
                CustomerName = invoice.Customer?.Name ?? "—",
                IssueDate = cn.IssueDate,
                Subtotal = cn.Subtotal,
                TaxRate = cn.TaxRate,
                TaxAmount = cn.TaxAmount,
                Total = cn.Total,
                Reason = cn.Reason,
                Status = cn.Status,
                IssuedBy = cn.IssuedBy
            };
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 4. CUSTOMER ACCOUNT STATEMENTS
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<CustomerAccountStatementDto?> GetCustomerAccountStatementAsync(
            int customerId, DateTime? from, DateTime? to)
        {
            using var context = _factory.CreateDbContext();
            var tenantId = _tenantService.TenantId;

            var customer = await context.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId);
            if (customer == null || !IsTenantAuthorized(customer.TenantId, tenantId))
                return null;

            var endUtc = to ?? DateTime.UtcNow;
            var startUtc = from ?? endUtc.AddDays(-90);

            var invoices = await context.Invoices
                .Include(i => i.Payments)
                .Include(i => i.CreditNotes)
                .AsNoTracking()
                .Where(i => i.CustomerId == customerId && i.PaymentStatus != InvoicePaymentStatus.Cancelled)
                .ToListAsync();

            var allEvents = new List<CustomerStatementLineDto>();
            foreach (var inv in invoices)
            {
                allEvents.Add(new CustomerStatementLineDto
                {
                    Date = inv.InvoiceDate,
                    DocumentType = "Invoice",
                    Reference = inv.InvoiceNumber ?? $"INV-{inv.Id}",
                    Description = $"{inv.InvoiceType} Invoice{(string.IsNullOrWhiteSpace(inv.Notes) ? "" : $" — {inv.Notes}")}",
                    Debit = inv.Total,
                    Credit = 0m
                });

                foreach (var p in inv.Payments)
                {
                    allEvents.Add(new CustomerStatementLineDto
                    {
                        Date = p.PaymentDate,
                        DocumentType = "Payment",
                        Reference = string.IsNullOrWhiteSpace(p.ReferenceNumber) ? $"PAY-{p.Id}" : p.ReferenceNumber,
                        Description = $"Payment ({p.Method}) for {inv.InvoiceNumber}",
                        Debit = 0m,
                        Credit = p.Amount
                    });
                }

                foreach (var cn in inv.CreditNotes.Where(c => c.Status != CreditNoteStatus.Voided))
                {
                    allEvents.Add(new CustomerStatementLineDto
                    {
                        Date = cn.IssueDate,
                        DocumentType = "CreditNote",
                        Reference = cn.CreditNoteNumber,
                        Description = $"Credit Note for {inv.InvoiceNumber}: {cn.Reason}",
                        Debit = 0m,
                        Credit = cn.Total
                    });
                }
            }

            var ordered = allEvents.OrderBy(e => e.Date).ThenBy(e => e.DocumentType == "Invoice" ? 0 : 1).ToList();
            decimal opening = ordered.Where(e => e.Date < startUtc).Sum(e => e.Debit - e.Credit);
            decimal running = opening;
            var periodLines = new List<CustomerStatementLineDto>();
            foreach (var ev in ordered.Where(e => e.Date >= startUtc && e.Date <= endUtc))
            {
                running += ev.Debit - ev.Credit;
                ev.RunningBalance = Math.Round(running, 2);
                periodLines.Add(ev);
            }

            // Aging on current open balances
            var now = DateTime.UtcNow;
            decimal agCur = 0, ag31 = 0, ag61 = 0, ag90 = 0;
            foreach (var inv in invoices.Where(i => i.Balance > 0))
            {
                double daysOver = inv.DueDate.HasValue ? (now - inv.DueDate.Value).TotalDays : 0;
                if (daysOver <= 30) agCur += inv.Balance;
                else if (daysOver <= 60) ag31 += inv.Balance;
                else if (daysOver <= 90) ag61 += inv.Balance;
                else ag90 += inv.Balance;
            }

            return new CustomerAccountStatementDto
            {
                CustomerId = customer.Id,
                CustomerName = customer.Name,
                CustomerNumber = customer.CustomerNumber,
                Email = customer.Email,
                Phone = customer.Phone,
                FromDate = startUtc,
                ToDate = endUtc,
                OpeningBalance = Math.Round(opening, 2),
                TotalDebits = Math.Round(periodLines.Sum(l => l.Debit), 2),
                TotalCredits = Math.Round(periodLines.Sum(l => l.Credit), 2),
                ClosingBalance = Math.Round(running, 2),
                AgingCurrent = Math.Round(agCur, 2),
                Aging31To60 = Math.Round(ag31, 2),
                Aging61To90 = Math.Round(ag61, 2),
                Aging90Plus = Math.Round(ag90, 2),
                Lines = periodLines
            };
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 5. ACCRUAL VS CASH FLOW & JOB COST PROFITABILITY RECONCILIATION
        // ═══════════════════════════════════════════════════════════════════════

        public async Task<FinancialReconciliationDto> GetFinancialReconciliationAsync(DateTime? from, DateTime? to)
        {
            using var context = _factory.CreateDbContext();
            var endUtc = to ?? DateTime.UtcNow;
            var startUtc = from ?? new DateTime(endUtc.Year, endUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-2);

            var settings = await context.SystemSettings.AsNoTracking().ToListAsync();
            decimal defaultLaborRate = 400m;
            if (decimal.TryParse(settings.FirstOrDefault(s => s.Key == "Fin.DefaultLaborBillingRate")?.Value, out var lr) && lr > 0)
                defaultLaborRate = lr;

            var periodInvoices = await context.Invoices.AsNoTracking()
                .Where(i => i.PaymentStatus != InvoicePaymentStatus.Cancelled && i.InvoiceDate >= startUtc && i.InvoiceDate <= endUtc)
                .ToListAsync();

            var allOpenInvoices = await context.Invoices.AsNoTracking()
                .Where(i => i.PaymentStatus != InvoicePaymentStatus.Cancelled && i.Balance > 0)
                .ToListAsync();

            var periodPayments = await context.InvoicePayments.AsNoTracking()
                .Where(p => p.PaymentDate >= startUtc && p.PaymentDate <= endUtc)
                .ToListAsync();

            var periodCredits = await context.CreditNotes.AsNoTracking()
                .Where(c => c.Status != CreditNoteStatus.Voided && c.IssueDate >= startUtc && c.IssueDate <= endUtc)
                .ToListAsync();

            var periodLedgerOut = await context.LedgerEntries.AsNoTracking()
                .Where(l => l.Type == LedgerTransactionType.Expense && l.TransactionDate >= startUtc && l.TransactionDate <= endUtc)
                .ToListAsync();

            // Job Profitability (excluding Cancelled)
            var jobs = await context.JobCards
                .Include(j => j.Equipment)
                .Include(j => j.Customer)
                .Include(j => j.AssignedTechnician)
                .AsNoTracking()
                .Where(j => j.Status != JobStatus.Cancelled && j.CreatedAt >= startUtc && j.CreatedAt <= endUtc)
                .OrderByDescending(j => j.CreatedAt)
                .ToListAsync();

            var jobIds = jobs.Select(j => j.Id).ToList();
            var jobQuotes = await context.Quotations.AsNoTracking()
                .Where(q => q.JobCardId.HasValue && jobIds.Contains(q.JobCardId.Value))
                .ToListAsync();
            var jobInvoices = await context.Invoices.AsNoTracking()
                .Where(i => i.JobCardId.HasValue && jobIds.Contains(i.JobCardId.Value) && i.PaymentStatus != InvoicePaymentStatus.Cancelled)
                .ToListAsync();
            var jobExpenses = await context.Expenses.AsNoTracking()
                .Where(e => e.JobCardId.HasValue && jobIds.Contains(e.JobCardId.Value))
                .ToListAsync();

            var profitRows = new List<JobCostProfitabilityRowDto>();
            foreach (var job in jobs)
            {
                var q = jobQuotes
                    .Where(x => x.JobCardId == job.Id)
                    .OrderByDescending(x => x.Status == QuotationStatus.Accepted)
                    .ThenByDescending(x => x.CreatedAt)
                    .FirstOrDefault();
                var invs = jobInvoices.Where(i => i.JobCardId == job.Id).ToList();
                var exps = jobExpenses.Where(e => e.JobCardId == job.Id).Sum(e => e.Amount);

                decimal quotedVal = q != null ? Math.Max(0m, q.Subtotal - q.DiscountAmount) : job.InvoiceAmount;
                decimal netInvoiced = invs.Sum(i => Math.Max(0m, i.Subtotal - i.DiscountAmount) - i.CreditAppliedAmount);
                decimal cashCollected = invs.Sum(i => i.AmountPaid);

                decimal hourlyCostRate = job.AssignedTechnician?.HourlyRate > 0 ? job.AssignedTechnician.HourlyRate : defaultLaborRate * 0.5m;
                decimal estLaborCost = Math.Round(job.EstimatedLaborHours * hourlyCostRate, 2);
                decimal totalEstCost = Math.Round(estLaborCost + job.PartsCost + job.DirectPurchaseCost + job.SubcontractingCost, 2);
                decimal totalActualCost = Math.Round(job.LaborCost + job.PartsCost + job.DirectPurchaseCost + job.SubcontractingCost + exps, 2);

                decimal commercialBasis = invs.Any() ? netInvoiced : quotedVal;
                decimal grossContrib = Math.Round(commercialBasis - totalActualCost, 2);
                decimal marginPct = commercialBasis > 0 ? Math.Round((grossContrib / commercialBasis) * 100m, 1) : 0m;

                profitRows.Add(new JobCostProfitabilityRowDto
                {
                    JobCardId = job.Id,
                    JobNumber = job.JobNumber,
                    EquipmentName = job.Equipment?.Name ?? "—",
                    CustomerName = job.Customer?.Name ?? "Internal",
                    JobStatus = job.Status.ToString(),
                    QuotedValue = Math.Round(quotedVal, 2),
                    NetInvoicedValue = Math.Round(netInvoiced, 2),
                    CashCollected = Math.Round(cashCollected, 2),
                    EstimatedLaborCost = estLaborCost,
                    ActualLaborCost = Math.Round(job.LaborCost, 2),
                    PartsCost = Math.Round(job.PartsCost, 2),
                    DirectPurchaseCost = Math.Round(job.DirectPurchaseCost, 2),
                    SubcontractingCost = Math.Round(job.SubcontractingCost, 2),
                    LinkedAdHocExpenses = Math.Round(exps, 2),
                    TotalEstimatedCost = totalEstCost,
                    TotalActualCost = totalActualCost,
                    CostVariance = Math.Round(totalActualCost - totalEstCost, 2),
                    GrossContribution = grossContrib,
                    GrossMarginPercent = marginPct,
                    IsBilled = invs.Any()
                });
            }

            decimal grossRev = periodInvoices.Sum(i => i.Total);
            decimal creditsTotal = periodCredits.Sum(c => c.Total);
            decimal netAccrual = Math.Max(0m, grossRev - creditsTotal);
            decimal cashIn = periodPayments.Sum(p => p.Amount);
            decimal cashVendor = periodLedgerOut.Where(l => l.VendorBillId != null).Sum(l => l.Amount);
            decimal cashPayroll = periodLedgerOut.Where(l => l.PayrollRunId != null).Sum(l => l.Amount);
            decimal cashOpEx = periodLedgerOut.Where(l => l.ExpenseId != null).Sum(l => l.Amount);

            decimal totalCommercialBasis = profitRows.Sum(r => r.IsBilled ? r.NetInvoicedValue : r.QuotedValue);
            decimal totalActCosts = profitRows.Sum(r => r.TotalActualCost);
            decimal totalContrib = Math.Round(totalCommercialBasis - totalActCosts, 2);

            var now = DateTime.UtcNow;
            return new FinancialReconciliationDto
            {
                FromDate = startUtc,
                ToDate = endUtc,
                GrossInvoicedRevenue = Math.Round(grossRev, 2),
                CreditNotesIssued = Math.Round(creditsTotal, 2),
                NetAccrualRevenue = Math.Round(netAccrual, 2),
                CashCollectedInPeriod = Math.Round(cashIn, 2),
                OutstandingReceivables = Math.Round(allOpenInvoices.Sum(i => i.Balance), 2),
                OverdueReceivables = Math.Round(allOpenInvoices.Where(i => i.DueDate.HasValue && i.DueDate < now).Sum(i => i.Balance), 2),
                TotalActualJobCosts = Math.Round(totalActCosts, 2),
                TotalEstimatedJobCosts = Math.Round(profitRows.Sum(r => r.TotalEstimatedCost), 2),
                TotalWorkshopGrossContribution = totalContrib,
                WorkshopGrossMarginPercent = totalCommercialBasis > 0 ? Math.Round((totalContrib / totalCommercialBasis) * 100m, 1) : 0m,
                CashVendorBillPayments = Math.Round(cashVendor, 2),
                CashPayrollPayments = Math.Round(cashPayroll, 2),
                CashOperatingExpenses = Math.Round(cashOpEx, 2),
                NetCashFlowInPeriod = Math.Round(cashIn - (cashVendor + cashPayroll + cashOpEx), 2),
                JobProfitability = profitRows
            };
        }
    }
}
