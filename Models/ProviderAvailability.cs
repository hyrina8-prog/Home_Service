
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Collections.Generic;

namespace HomeServiceBooking.Models
{
    [Table("ProviderAvailability")]
    public class ProviderAvailability
    {
        [Key]
        public int AvailabilityID { get; set; }

        [Required]
        public int ProviderID { get; set; }

        [NotMapped]
        public List<byte> SelectedDays { get; set; } = new List<byte>();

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
