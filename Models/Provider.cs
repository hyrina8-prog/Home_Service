
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("Provider")]
    public class Provider
    {
        public int ProviderID { get; set; }

        public int UserID { get; set; }

        public string? Description { get; set; }

        public string Status { get; set; } = string.Empty;

        public User? User { get; set; }
    }
}
