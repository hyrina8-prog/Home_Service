
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("BookingAssignment")]
    public class BookingAssignment
    {
        [Key]
        public int AssignmentID { get; set; }

        [Required]
        public int BookingServiceID { get; set; }

        [Required]
        public int ProviderID { get; set; }

        public DateTime AssignedAt { get; set; }

        [Required]
        [StringLength(30)]
        public string Status { get; set; } = string.Empty;

        public int? AssignedBy { get; set; }

        public DateTime? ConfirmedAt { get; set; }

        public BookingService? BookingService { get; set; }

        public Provider? Provider { get; set; }
    }
}
