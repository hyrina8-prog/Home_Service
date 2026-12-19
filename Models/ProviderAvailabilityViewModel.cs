
using System;
using System.Collections.Generic;
namespace HomeServiceBooking.Models
{
    public class ProviderAvailabilityViewModel
    {
        public int AvailabilityID { get; set; }

        public int ProviderID { get; set; }

        public string ProviderName { get; set; } = string.Empty;

        public string CategoryNames { get; set; } = string.Empty;

        public string WorkingDays { get; set; } = "Monday - Friday";
        public byte DayOfWeek { get; set; }

        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }

        public bool IsAvailable { get; set; }

        public string AvailabilityStatus { get; set; } = "Available";

        public int AssignedJobs { get; set; }
        public List<DateTime> ApprovedLeaveDates { get; set; } = new();
    }
}