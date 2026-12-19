
namespace HomeServiceBooking.Models
{
    public class ProviderJobDetailViewModel
    {
        public int AssignmentID { get; set; }
        public int BookingID { get; set; }

        // Service Information
        public string ServiceName { get; set; } = "";
        public string? ImagePath { get; set; }
        public string Description { get; set; } = "";
        public decimal Price { get; set; }

        // Customer Information
        public string CustomerName { get; set; } = "";

        // Booking Information
        public DateTime ScheduledDate { get; set; }
        public TimeSpan ScheduledTime { get; set; }
        public string Address { get; set; } = "";

        // Job Status
        public string Status { get; set; } = "";

        // Assigned Team
        public List<ProviderTeamMemberViewModel> TeamMembers { get; set; } = new();
    }

    public class ProviderTeamMemberViewModel
    {
        public int ProviderID { get; set; }
        public string FullName { get; set; } = "";
        public bool IsCurrentProvider { get; set; }
    }
}
