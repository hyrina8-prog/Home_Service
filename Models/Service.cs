
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("Service")]
    public class Service
    {
        [Key]
        public int ServiceID { get; set; }

        [Required]
        public int CategoryID { get; set; }

        [Required]
        [StringLength(150)]
        public string ServiceName { get; set; } = string.Empty;
        public string? ImagePath { get; set; }

        

        [StringLength(1000)]
        public string? Description { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal Price { get; set; }

        public int? EstimatedDurationMinutes { get; set; }

        public bool IsActive { get; set; } = true;

        [ForeignKey(nameof(CategoryID))]
        public Category? Category { get; set; }
    }
}
