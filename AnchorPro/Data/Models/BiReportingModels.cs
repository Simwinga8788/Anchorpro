namespace AnchorPro.Data.Models
{
    public class GlobalSearchItemDto
    {
        public string EntityType { get; set; } = string.Empty; // JobCard | Equipment | Customer | Quotation | Invoice
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string? Badge { get; set; }
        public string Route { get; set; } = string.Empty;
    }

    public class GlobalSearchResponseDto
    {
        public string Query { get; set; } = string.Empty;
        public int TotalCount { get; set; }
        public List<GlobalSearchItemDto> Results { get; set; } = new();
    }

    public class BiReportFilter
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int? CustomerId { get; set; }
        public int? EquipmentId { get; set; }
        public string? TechnicianId { get; set; }
        public int? JobCategory { get; set; }
        public int? Status { get; set; }
    }

    public class BiKpiDto
    {
        public string Label { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string? Subtext { get; set; }
        public string Tone { get; set; } = "blue"; // blue | green | amber | rose | muted
    }

    public class BiSuiteReportDto
    {
        public string Suite { get; set; } = "production";
        public string Title { get; set; } = string.Empty;
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public List<BiKpiDto> Kpis { get; set; } = new();
        public List<string> Columns { get; set; } = new();
        public List<Dictionary<string, object?>> Rows { get; set; } = new();
        public List<BiBreakdownBarDto> Breakdown { get; set; } = new();
    }

    public class BiBreakdownBarDto
    {
        public string Label { get; set; } = string.Empty;
        public decimal Value { get; set; }
        public string DisplayValue { get; set; } = string.Empty;
        public decimal Percent { get; set; }
    }
}
