
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeServiceBooking.Models
{
    [Table("ProviderSkills")]
    public class ProviderSkill
    {
        [Key]
        public int ProviderSkillID { get; set; }

        [Required]
        public int ProviderID { get; set; }

        [Required]
        public int CategoryID { get; set; }

        public Provider? Provider { get; set; }

        public Category? Category { get; set; }
    }
}
