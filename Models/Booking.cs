
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("Booking")]
    public class Booking
    {
        [Key]
        public int BookingID { get; set; }

        [Required]
        public int CustomerID { get; set; }

        public DateTime BookingDate { get; set; }

        public DateTime ScheduledDate { get; set; }

        public TimeSpan ScheduledTime { get; set; }

        [Required]
        [StringLength(255)]
        public string Address { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Notes { get; set; }

        [Required]
        [StringLength(30)]
        public string Status { get; set; } = string.Empty;

        public Customer? Customer { get; set; }

        public ICollection<BookingService> BookingServices { get; set; }
            = new List<BookingService>();

        public ICollection<Payment> Payments { get; set; }
            = new List<Payment>();
    }
}
