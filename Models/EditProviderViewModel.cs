using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HomeServiceBooking.Models
{
    public class EditProviderViewModel
    {
        public int ProviderID { get; set; }

        public int UserID { get; set; }

        [Required(ErrorMessage = "Full Name is required")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email address")]
        public string Email { get; set; } = string.Empty;

        public string? Phone { get; set; }

        [StringLength(500)]
        public string? Description { get; set; }

        public string Status { get; set; } = "Available";

        public List<int> SelectedCategoryIds { get; set; } = new();

        [ValidateNever]
        public List<SelectListItem> CategoryOptions { get; set; } = new();
    }
}