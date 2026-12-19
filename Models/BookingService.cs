
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("BookingService")]
    public class BookingService
    {
        [Key]
        public int BookingServiceID { get; set; }

        [Required]
        public int BookingID { get; set; }

        [Required]
        public int ServiceID { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal PriceAtBooking { get; set; }

        public Booking? Booking { get; set; }

        public Service? Service { get; set; }
        public ICollection<BookingAssignment> BookingAssignments { get; set; }
            = new List<BookingAssignment>();
    }
}
