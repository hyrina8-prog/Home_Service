
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("ProviderLeaveRequest")]
    public class ProviderLeaveRequest
    {
        [Key]
        public int LeaveRequestID { get; set; }

        public int ProviderID { get; set; }

        [Required]
        public DateTime StartDate { get; set; }

        [Required]
        public DateTime EndDate { get; set; }

        [Required]
        [StringLength(500)]
        public string Reason { get; set; } = string.Empty;

        // Pending, Approved, Rejected
        public string Status { get; set; } = "Pending";

        public string? ManagerNote { get; set; }

        public DateTime RequestedAt { get; set; } = DateTime.Now;

        public DateTime? ReviewedAt { get; set; }

        [ForeignKey("ProviderID")]
        public Provider? Provider { get; set; }
    }
}
