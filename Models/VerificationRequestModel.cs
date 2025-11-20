namespace ToBeDeleted.Models
{
    public class VerificationRequestModel
    {
        public string Id { get; set; }
        public string EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string EmployeeEmail { get; set; }
        public string EmployeeNumber { get; set; }
        public string Department { get; set; }
        public string IdNumber { get; set; }
        public string Status { get; set; } // Pending, Approved, Rejected
        public DateTime SubmittedDate { get; set; }
        public string ProfileImageUrl { get; set; }
        public string FaceScanImageUrl { get; set; }
        public string IdDocumentUrl { get; set; }
        public string AdditionalDocumentUrl { get; set; }
        public string Notes { get; set; }
        public DateTime ProcessedDate { get; internal set; }
        public string ProcessedBy { get; internal set; }
        public string RejectionReason { get; internal set; }
    }

    public class VerificationRequestsViewModel
    {
        public string AdminName { get; set; }
        public string AdminEmail { get; set; }
        public List<VerificationRequestModel> PendingRequests { get; set; }
        public List<VerificationRequestModel> ProcessedRequests { get; set; }
    }
}