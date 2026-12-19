
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("Customer")]
    public class Customer
    {
        [Key]
        public int CustomerID { get; set; }

        [Required]
        public int UserID { get; set; }

        [StringLength(255)]
        public string? Address { get; set; }

        public User? User { get; set; }
    }
}
