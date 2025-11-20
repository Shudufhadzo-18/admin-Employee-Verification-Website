using System.ComponentModel.DataAnnotations;
namespace ToBeDeleted.Models
{
    public class RegisterModel
    {
        [Required]
        public string EmailAddress { get; set; }

        [Required]
        public string Password { get; set; }

        [Required]
        public string Role { get; set; }
        [Required]
        public string FirstName { get; set; }
        [Required]
        public string LastName { get; set; }
        [Required]
        public string Department { get; set; }

        [Required]
        public string IdNum { get; set; }

        [Required]
        public string EmployeeNumber { get; set; }
        [Required]
        public IFormFile ProfileImage { get; set; } // Optional for now
    }

}
