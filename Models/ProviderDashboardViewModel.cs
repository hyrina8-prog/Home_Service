
namespace HomeServiceBooking.Models
{
    public class ProviderDashboardViewModel
    {
        public string ProviderName { get; set; } = "";

        public int TodaysJobs { get; set; }

        public int InProgress { get; set; }

        public int Completed { get; set; }

        public int PendingJobs { get; set; }

        public List<ProviderJobViewModel> TodaysJobList { get; set; }
            = new();

        public ProviderJobViewModel? UpcomingJob { get; set; }

        public List<ProviderAvailabilityViewModel> Availability { get; set; }
            = new();
    }

    public class ProviderJobViewModel
    {
        public int AssignmentID { get; set; }
        public int BookingID { get; set; }
        public string ServiceName { get; set; } = "";
        public string? ImagePath { get; set; }
        public string CustomerName { get; set; } = "";
        public DateTime ScheduledDate { get; set; }
        public TimeSpan ScheduledTime { get; set; }
        public string Address { get; set; } = "";
        public string Status { get; set; } = "";
    }


}
