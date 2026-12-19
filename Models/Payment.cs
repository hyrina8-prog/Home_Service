using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("Payment")]
    public class Payment
    {
        [Key]
        public int PaymentID { get; set; }

        [Required]
        public int BookingID { get; set; }

        [Required]
        public int BookingServiceID { get; set; }

        public decimal Amount { get; set; }

        [Required]
        [StringLength(60)]
        public string PaymentMethod { get; set; } = string.Empty;

        [Required]
        [StringLength(40)]
        public string PaymentStatus { get; set; } = string.Empty;

        public DateTime? PaymentDate { get; set; }

        public Booking? Booking { get; set; }

        public BookingService? BookingService { get; set; }
    }
}