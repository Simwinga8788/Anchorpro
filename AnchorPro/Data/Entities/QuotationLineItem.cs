using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AnchorPro.Data.Enums;

namespace AnchorPro.Data.Entities
{
    public class QuotationLineItem : BaseEntity
    {
        public int QuotationId { get; set; }
        public Quotation? Quotation { get; set; }

        public QuotationLineCategory Category { get; set; } = QuotationLineCategory.Labour;

        [Required]
        [MaxLength(300)]
        public string Description { get; set; } = string.Empty;

        [Column(TypeName = "decimal(12,2)")]
        public decimal Quantity { get; set; } = 1m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitPrice { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal LineTotal { get; set; }

        public int SortOrder { get; set; }
    }
}
