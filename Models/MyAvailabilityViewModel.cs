
using System;
using System.Collections.Generic;

namespace HomeServiceBooking.Models
{
    public class MyAvailabilityViewModel
    {
        // Provider information
        public string ProviderName { get; set; } = string.Empty;

        // Working schedule set by Manager
        public List<ProviderAvailabilityViewModel> Schedule
        {
            get;
            set;
        } = new List<ProviderAvailabilityViewModel>();

        // Leave request form
        public ProviderLeaveRequest NewLeaveRequest
        {
            get;
            set;
        } = new ProviderLeaveRequest();

        // Provider's leave request history
        public List<ProviderLeaveRequest> LeaveRequests
        {
            get;
            set;
        } = new List<ProviderLeaveRequest>();
    }
}
