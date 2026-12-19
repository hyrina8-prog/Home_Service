
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("Review")]
    public class Review
    {
        [Key]
        public int ReviewID { get; set; }

        [Required]
        public int BookingID { get; set; }

        public int? BookingServiceID { get; set; }

        [Required]
        [Range(1, 5)]
        public int Rating { get; set; }

        [StringLength(1000)]
        public string? Comment { get; set; }

        public DateTime ReviewDate { get; set; }

        [ForeignKey(nameof(BookingID))]
        public Booking? Booking { get; set; }

        [ForeignKey(nameof(BookingServiceID))]
        public BookingService? BookingService { get; set; }
    }
}
