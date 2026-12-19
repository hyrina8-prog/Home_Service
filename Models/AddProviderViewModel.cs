
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HomeServiceBooking.Models
{
    public class AddProviderViewModel
    {
        [Required(ErrorMessage = "Full Name is required")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email address")]
        public string Email { get; set; } = string.Empty;

        public string? Phone { get; set; }

        [Required(ErrorMessage = "Password is required")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters")]
        public string Password { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        // Selected categories
        public List<int> SelectedCategoryIds { get; set; } = new();

        // Categories displayed in the form
        [ValidateNever]
        public List<SelectListItem> CategoryOptions { get; set; } = new();
    }
}
