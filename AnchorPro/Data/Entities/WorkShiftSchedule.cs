using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AnchorPro.Data.Entities
{
    public class WorkShiftSchedule : BaseEntity
    {
        [Required]
        [MaxLength(85)]
        public string TechnicianId { get; set; } = string.Empty;
        public ApplicationUser? Technician { get; set; }

        [Required]
        [MaxLength(80)]
        public string ShiftName { get; set; } = "Day Shift";

        [Required]
        [MaxLength(60)]
        public string WorkingDaysCsv { get; set; } = "Mon,Tue,Wed,Thu,Fri";

        [MaxLength(10)]
        public string StartTime { get; set; } = "07:30";

        [MaxLength(10)]
        public string EndTime { get; set; } = "16:30";

        [Column(TypeName = "decimal(5,2)")]
        public decimal DailyCapacityHours { get; set; } = 8.0m;

        public bool IsActive { get; set; } = true;
    }
}
