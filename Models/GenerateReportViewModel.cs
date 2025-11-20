namespace ToBeDeleted.Models
{
    public class GenerateReportViewModel
    {
        public string AdminName { get; set; }
        public string AdminEmail { get; set; }
        public int TotalUsers { get; set; }
        public int TotalAdmins { get; set; }
        public int TotalEmployees { get; set; }
        public int TotalVerifications { get; set; }
        public int PendingVerifications { get; set; }
        public int ApprovedVerifications { get; set; }
        public int RejectedVerifications { get; set; }
        public List<DepartmentStat> DepartmentStats { get; set; }
        public List<RecentVerificationModel> RecentVerifications { get; set; }
    }

    public class DepartmentStat
    {
        public string DepartmentName { get; set; }
        public int EmployeeCount { get; set; }
    }

    public class RecentVerificationModel
    {
        public string EmployeeName { get; set; }
        public string EmployeeEmail { get; set; }
        public string Status { get; set; }
        public DateTime SubmittedDate { get; set; }
    }
}