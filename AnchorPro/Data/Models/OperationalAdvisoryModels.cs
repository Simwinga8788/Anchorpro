using System;
using System.Collections.Generic;

namespace AnchorPro.Data.Models
{
    public class OperationalAdvisoryDto
    {
        public string Id { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty; // Bottlenecks | Schedule & Capacity | Delay Risk | Fleet Reliability | Cost Variance | Commercial
        public string Severity { get; set; } = "medium"; // critical | high | medium | info
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string RecommendedAction { get; set; } = string.Empty;
        public string MetricBadge { get; set; } = string.Empty;
        public string TargetRoute { get; set; } = "/dashboard";
        public string TargetLabel { get; set; } = "Inspect";
        public string? EntityType { get; set; }
        public int? EntityId { get; set; }
    }

    public class ScheduleSuggestionDto
    {
        public int JobCardId { get; set; }
        public string JobNumber { get; set; } = string.Empty;
        public string EquipmentName { get; set; } = string.Empty;
        public string IssueSummary { get; set; } = string.Empty;
        public string? CurrentBayCode { get; set; }
        public string? CurrentTechnicianName { get; set; }
        public int? SuggestedBayId { get; set; }
        public string? SuggestedBayCode { get; set; }
        public string? SuggestedBayName { get; set; }
        public string? SuggestedTechnicianId { get; set; }
        public string? SuggestedTechnicianName { get; set; }
        public decimal? SuggestedTechnicianUtilizationPct { get; set; }
        public DateTime SuggestedStartUtc { get; set; }
        public DateTime SuggestedEndUtc { get; set; }
        public string? PrerequisiteAction { get; set; }
        public string Rationale { get; set; } = string.Empty;
        public string TargetRoute { get; set; } = "/dashboard/planning";
    }

    public class JobCompletionForecastDto
    {
        public int JobCardId { get; set; }
        public string JobNumber { get; set; } = string.Empty;
        public string EquipmentName { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string ProductionStage { get; set; } = string.Empty;
        public string AssignedTechnicianName { get; set; } = "Unassigned";
        public DateTime? ScheduledEndDate { get; set; }
        public DateTime? RequiredCompletionDate { get; set; }
        public DateTime ProjectedCompletionDate { get; set; }
        public decimal RemainingHours { get; set; }
        public int ProgressPercent { get; set; }
        public double ProjectedSlipHours { get; set; }
        public string RiskLevel { get; set; } = "on-track"; // critical | high | medium | on-track
        public List<string> RiskFactors { get; set; } = new();
        public string TargetRoute { get; set; } = "/dashboard/jobs";
    }

    public class ExecutiveBriefQuestionDto
    {
        public int QuestionNumber { get; set; }
        public string Question { get; set; } = string.Empty;
        public string HeadlineMetric { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
        public string Tone { get; set; } = "info"; // good | warn | danger | info
    }

    public class ExecutiveManagementBriefDto
    {
        public string PeriodLabel { get; set; } = string.Empty;
        public string TenantName { get; set; } = string.Empty;
        public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
        public List<ExecutiveBriefQuestionDto> Questions { get; set; } = new();
        public string PlainTextSummary { get; set; } = string.Empty;
    }

    public class OperationalAdvisoryReportDto
    {
        public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
        public int WindowDays { get; set; } = 30;
        public bool IsReadOnlyAdvisory { get; set; } = true;
        public string GovernanceNotice { get; set; } =
            "Advisory-only operational intelligence derived from live workshop data. No approved quotations, financial records, job cards, or production schedules are altered automatically.";

        public int TotalAdvisories { get; set; }
        public int CriticalCount { get; set; }
        public int HighCount { get; set; }
        public int MediumCount { get; set; }
        public int InfoCount { get; set; }

        public Dictionary<string, int> CategoryCounts { get; set; } = new();
        public List<OperationalAdvisoryDto> Advisories { get; set; } = new();
        public List<ScheduleSuggestionDto> ScheduleSuggestions { get; set; } = new();
        public List<JobCompletionForecastDto> CompletionForecasts { get; set; } = new();
        public ExecutiveManagementBriefDto ExecutiveBrief { get; set; } = new();
    }
}
