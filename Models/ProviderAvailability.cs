
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("ProviderAvailability")]
    public class ProviderAvailability
    {
        [Key]
        public int AvailabilityID { get; set; }

        [Required]
        public int ProviderID { get; set; }

        [Required]
        public byte DayOfWeek { get; set; }

        [Required]
        public TimeSpan StartTime { get; set; }

        [Required]
        public TimeSpan EndTime { get; set; }

        public bool IsAvailable { get; set; } = true;

        public Provider? Provider { get; set; }
    }
}
