
namespace HomeServiceBooking.Models
{
    public class ProviderAvailabilityViewModel
    {
        public int AvailabilityID { get; set; }

        public int ProviderID { get; set; }

        public string ProviderName { get; set; } = string.Empty;

        public string CategoryNames { get; set; } = string.Empty;

        public byte DayOfWeek { get; set; }

        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }

        public bool IsAvailable { get; set; }

        public int AssignedJobs { get; set; }
    }
}
