using System.ComponentModel.DataAnnotations;

namespace ToBeDeleted.Models
{
    public class DashboardModel
    {
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string EmailAddress { get; set; }
        public string IdNum { get; set; }
        public string ProfileImageUrl { get; set; } // Optional for now

        public List<EmployeeModel> Employees { get; set; }
    }

public class EmployeeModel
{
    public string Id { get; set; } // Firestore document ID
    public string EmailAddress { get; set; }
    public string Role { get; set; }
    public string Department { get; set; }
    public string IdNum { get; set; }
    public string EmployeeNumber { get; set; }
    public string ProfileImageUrl { get; set; } // Optional for now
    }
public class ProfileModel
{
    public string Id { get; set; } // Firestore document ID
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string EmailAddress { get; set; }
    public string Role { get; set; }
    public string Department { get; set; }
    public string IdNum { get; set; }
    public string EmployeeNumber { get; set; }
    public string ProfileImageUrl { get; set; } // Optional for now
    }
}
