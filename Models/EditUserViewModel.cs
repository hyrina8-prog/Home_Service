using System.ComponentModel.DataAnnotations;

namespace HomeServiceBooking.ViewModels
{
    public class EditUserViewModel
    {
        public int UserID { get; set; }

        [Required(ErrorMessage = "Full Name is required")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email address")]
        public string Email { get; set; } = string.Empty;

        public string? Phone { get; set; }
    }
}