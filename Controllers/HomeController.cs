using System.Diagnostics;
using Firebase.Auth;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using ToBeDeleted.Models;
using Microsoft.AspNetCore.Http;
using System.Security.AccessControl;
using Firebase.Database;
using Google.Cloud.Firestore;
using Firebase.Database.Query;
using User = Firebase.Auth.User;
using Google.Cloud.Storage.V1;

namespace ToBeDeleted.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;

        FirebaseAuthProvider _firebaseAuth;

        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
            _firebaseAuth = new FirebaseAuthProvider(new FirebaseConfig("AIzaSyBVehNAN4II2QVI_gw8FuDG31LQkh4LUNU"));
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public IActionResult RegisterView()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> RegisterView(RegisterModel vm)
        {
            if (!ModelState.IsValid)
                return View(vm);

            try
            {
                var authLink = await _firebaseAuth.CreateUserWithEmailAndPasswordAsync(vm.EmailAddress, vm.Password);
                var userId = authLink.User.LocalId;

                // Upload image to Firebase Storage
                string imageUrl = "/images/default-pic.jpg"; // fallback
                if (vm.ProfileImage != null && vm.ProfileImage.Length > 0)
                {
                    string bucketName = "emp-verif-proto.firebasestorage.app"; // your actual bucket name
                    string objectName = $"profile-images/{userId}_{Path.GetFileName(vm.ProfileImage.FileName)}";
                    string contentType = vm.ProfileImage.ContentType;

                    var storageClient = StorageClient.Create();
                    using var stream = vm.ProfileImage.OpenReadStream();
                    await storageClient.UploadObjectAsync(bucketName, objectName, contentType, stream);

                    imageUrl = $"https://storage.googleapis.com/{bucketName}/{objectName}";
                }
                //profile pic upload end

                var firestoreDb = FirestoreDb.Create("emp-verif-proto");
                var docRef = firestoreDb.Collection("users").Document(userId);

                var userData = new Dictionary<string, object>
                {
                    { "email", vm.EmailAddress },
                    { "role", vm.Role },
                    { "firstName", vm.FirstName ?? vm.EmailAddress },
                    { "lastName", vm.LastName ?? vm.EmailAddress },
                    { "department", vm.Department ?? "Unassigned" },
                    { "idNumber", vm.IdNum ?? "N/A" },
                    { "employeeNumber", vm.EmployeeNumber ?? "N/A" },
                    { "profileImageUrl", imageUrl }
                };
                await docRef.SetAsync(userData);

                TempData["Success"] = "User registered successfully!";
                return RedirectToAction("Dashboard");
            }
            catch (FirebaseAuthException ex)
            {
                var firebasex = JsonConvert.DeserializeObject<ErroModel>(ex.RequestData);
                ModelState.AddModelError(string.Empty, firebasex?.message ?? "Registration failed.");
                return View(vm);
            }
        }

        [HttpGet]
        public IActionResult LoginView()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> LoginView(LoginModel vm)
        {
            if (!ModelState.IsValid)
                return View(vm);

            try
            {
                var firebaseLink = await _firebaseAuth.SignInWithEmailAndPasswordAsync(vm.EmailAddress, vm.Password);
                string accessToken = firebaseLink.FirebaseToken;

                if (firebaseLink != null)
                {
                    HttpContext.Session.SetString("AccessToken", accessToken);
                    var email = firebaseLink.User?.Email ?? vm.EmailAddress;
                    HttpContext.Session.SetString("UserEmail", email);
                    HttpContext.Session.SetString("UserId", firebaseLink.User.LocalId);

                    var userId = firebaseLink.User.LocalId;
                    FirestoreDb firestoreDb = FirestoreDb.Create("emp-verif-proto");
                    DocumentReference docRef = firestoreDb.Collection("users").Document(userId);
                    DocumentSnapshot snapshot = await docRef.GetSnapshotAsync();

                    var role = snapshot.Exists && snapshot.ContainsField("role")
                        ? snapshot.GetValue<string>("role")
                        : "Employee";

                    if (role != "Admin")
                    {
                        return RedirectToAction("AccessDenied");
                    }

                    HttpContext.Session.SetString("UserRole", role);
                    HttpContext.Session.SetString("UserId", userId);
                    HttpContext.Session.SetString("AccessToken", firebaseLink.FirebaseToken);
                    HttpContext.Session.SetString("UserEmail", firebaseLink.User?.Email ?? "unknown");

                    return RedirectToAction("Dashboard");
                }
                else
                {
                    ModelState.AddModelError("", "Login failed.");
                    return View(vm);
                }
            }
            catch (FirebaseAuthException ex)
            {
                var firebasex = JsonConvert.DeserializeObject<ErroModel>(ex.RequestData);
                ModelState.AddModelError(string.Empty, firebasex?.message ?? "Login error.");
                return View(vm);
            }
        }

        public async Task<IActionResult> Logout()
        {
            // Clear the session data
            HttpContext.Session.Clear();
            // Redirect to the home page or login page after logout
            return RedirectToAction("LoginView");
        }

        public async Task<IActionResult> Dashboard(string searchEmployeeNumber)
        {
            var accessToken = HttpContext.Session.GetString("AccessToken");
            var userId = HttpContext.Session.GetString("UserId") ?? "User";
            var role = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(userId))
            {
                TempData["Error"] = "Session expired or invalid. Please log in again.";
                return RedirectToAction("LoginView");
            }
            if (role != "Admin")
            {
                TempData["Error"] = "Access denied. Admins only.";
                return RedirectToAction("LoginView");
            }

            var firestoreDb = FirestoreDb.Create("emp-verif-proto");

            // Get logged-in user details
            var userDoc = await firestoreDb.Collection("users").Document(userId).GetSnapshotAsync();
            var firstName = userDoc.ContainsField("firstName") ? userDoc.GetValue<string>("firstName") : "First name";
            var lastName = userDoc.ContainsField("lastName") ? userDoc.GetValue<string>("lastName") : "Last name";
            var email = userDoc.ContainsField("email") ? userDoc.GetValue<string>("email") : "email addy";

            var imageUrl = userDoc.ContainsField("profileImageUrl") ? userDoc.GetValue<string>("profileImageUrl") : "/images/default-pic.jpg";
            var profileImage = !string.IsNullOrWhiteSpace(imageUrl) ? imageUrl : "/images/default-pic.jpg";

            // Get all employees
            var employees = new List<EmployeeModel>();
            var querySnapshot = await firestoreDb.Collection("users").GetSnapshotAsync();

            foreach (var doc in querySnapshot.Documents)
            {
                var empImageUrl = doc.ContainsField("profileImageUrl") ? doc.GetValue<string>("profileImageUrl") : "/images/default-pic.jpg";

                var emp = new EmployeeModel
                {
                    Id = doc.Id,
                    EmailAddress = doc.ContainsField("email") ? doc.GetValue<string>("email") : "Couldn't find it, chief",
                    Role = doc.GetValue<string>("role"),
                    Department = doc.ContainsField("department") ? doc.GetValue<string>("department") : "Unknown",
                    EmployeeNumber = doc.ContainsField("employeeNumber") ? doc.GetValue<string>("employeeNumber") : "N/A",
                    ProfileImageUrl = !string.IsNullOrWhiteSpace(empImageUrl) ? "/images/default-pic.jpg" :empImageUrl 
                };

                // Filter by employee number if search is active
                if (string.IsNullOrEmpty(searchEmployeeNumber) || emp.EmployeeNumber.Contains(searchEmployeeNumber, StringComparison.OrdinalIgnoreCase))
                {
                    employees.Add(emp);
                }
            }

            var model = new DashboardModel
            {
                FirstName = firstName,
                LastName = lastName,
                EmailAddress = email,
                ProfileImageUrl = profileImage,
                Employees = employees
            };

            return View(model);
        }

        public IActionResult ProfileDetails()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
                return RedirectToAction("LoginView", "Home");

            var firestoreDb = FirestoreDb.Create("emp-verif-proto");
            var docRef = firestoreDb.Collection("users").Document(userId);
            var snapshot = docRef.GetSnapshotAsync().Result;

            if (!snapshot.Exists)
                return NotFound();

            var profileImageUrl = snapshot.ContainsField("profileImageUrl") ? snapshot.GetValue<string>("profileImageUrl") : "/images/default-pic.jpg";

            var model = new ProfileModel
            {
                FirstName = snapshot.GetValue<string>("firstName"),
                LastName = snapshot.GetValue<string>("lastName"),
                IdNum = snapshot.GetValue<string>("idNumber"),
                EmailAddress = snapshot.GetValue<string>("email"),
                Department = snapshot.ContainsField("department") ? snapshot.GetValue<string>("department") : "",
                EmployeeNumber = snapshot.ContainsField("employeeNumber") ? snapshot.GetValue<string>("employeeNumber") : "",
                ProfileImageUrl = snapshot.ContainsField("profileImageUrl") ? "/images/default-pic.jpg" : snapshot.GetValue<string>(profileImageUrl) 
            };

            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> ProfileDetails(ProfileModel model)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
                return RedirectToAction("LoginView", "Home");

            var firestoreDb = FirestoreDb.Create("emp-verif-proto");
            var docRef = firestoreDb.Collection("users").Document(userId);

            var updates = new Dictionary<string, object>
            {
                { "firstName", model.FirstName },
                { "lastName", model.LastName }
            };

            await docRef.UpdateAsync(updates);

            TempData["Success"] = "Profile updated successfully!";
            return RedirectToAction("ProfileDetails");
        }

        public IActionResult EmployeeDetails(string id)
        {
            if (string.IsNullOrEmpty(id))
                return RedirectToAction("Dashboard", "Home");

            var firestoreDb = FirestoreDb.Create("emp-verif-proto");
            var docRef = firestoreDb.Collection("users").Document(id);
            var snapshot = docRef.GetSnapshotAsync().Result;

            if (!snapshot.Exists)
                return NotFound();

            //var profileImageUrl = snapshot.ContainsField("profileImageUrl") ? snapshot.GetValue<string>("profileImageUrl") : "/images/default-pic.jpg";

            var model = new ProfileModel
            {
                FirstName = snapshot.ContainsField("firstName") ? snapshot.GetValue<string>("firstName") : "",
                LastName = snapshot.ContainsField("lastName") ? snapshot.GetValue<string>("lastName") : "",
                IdNum = snapshot.ContainsField("idNumber") ? snapshot.GetValue<string>("idNumber") : "",
                EmailAddress = snapshot.GetValue<string>("email"),
                Department = snapshot.ContainsField("department") ? snapshot.GetValue<string>("department") : "",
                EmployeeNumber = snapshot.ContainsField("employeeNumber") ? snapshot.GetValue<string>("employeeNumber") : "",
                ProfileImageUrl = !string.IsNullOrWhiteSpace("profileImageUrl") ? "/images/default-pic.jpg" : snapshot.GetValue<string>("profileImageUrl")
            };

            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> EmployeeDetails(string id, ProfileModel model)
        {
            if (string.IsNullOrEmpty(id))
                return RedirectToAction("Dashboard", "Home");

            var firestoreDb = FirestoreDb.Create("emp-verif-proto");
            var docRef = firestoreDb.Collection("users").Document(id);

            var updates = new Dictionary<string, object>
            {
                { "firstName", model.FirstName },
                { "lastName", model.LastName },
                { "department", model.Department }
            };

            await docRef.UpdateAsync(updates);

            TempData["Success"] = "Employee profile updated successfully!";
            return RedirectToAction("EmployeeDetails", new { id = id });
        }

        // VERIFICATION REQUESTS SECTION
        [HttpGet]
        public async Task<IActionResult> VerificationRequests(string filter = "pending")
        {
            var accessToken = HttpContext.Session.GetString("AccessToken");
            var userId = HttpContext.Session.GetString("UserId");
            var role = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(userId))
            {
                TempData["Error"] = "Session expired. Please log in again.";
                return RedirectToAction("LoginView");
            }

            if (role != "Admin")
            {
                TempData["Error"] = "Access denied. Admins only.";
                return RedirectToAction("AccessDenied");
            }

            var firestoreDb = FirestoreDb.Create("emp-verif-proto");

            // Get admin details
            var adminDoc = await firestoreDb.Collection("users").Document(userId).GetSnapshotAsync();
            var adminName = $"{adminDoc.GetValue<string>("firstName")} {adminDoc.GetValue<string>("lastName")}";
            var adminEmail = adminDoc.GetValue<string>("email");

            // Get verification requests from Firebase
            var requestsCollection = firestoreDb.Collection("verification_requests");
            var querySnapshot = await requestsCollection.GetSnapshotAsync();

            var pendingRequests = new List<VerificationRequestModel>();
            var processedRequests = new List<VerificationRequestModel>();

            foreach (var doc in querySnapshot.Documents)
            {
                try
                {
                    // Get userId from verification request
                    var requestUserId = doc.ContainsField("userId") ? doc.GetValue<string>("userId") : "";

                    // Fetch user details from users collection
                    string employeeName = "Unknown";
                    string employeeEmail = "";
                    string employeeNumber = "N/A";
                    string department = "Unknown";
                    string idNumber = "N/A";
                    string profileImageUrl = "/images/default-pic.jpg";

                    if (!string.IsNullOrEmpty(requestUserId))
                    {
                        var userDoc = await firestoreDb.Collection("users").Document(requestUserId).GetSnapshotAsync();
                        if (userDoc.Exists)
                        {
                            employeeName = $"{(userDoc.ContainsField("firstName") ? userDoc.GetValue<string>("firstName") : "")} {(userDoc.ContainsField("lastName") ? userDoc.GetValue<string>("lastName") : "")}".Trim();
                            employeeEmail = userDoc.ContainsField("email") ? userDoc.GetValue<string>("email") : "";
                            employeeNumber = userDoc.ContainsField("employeeNumber") ? userDoc.GetValue<string>("employeeNumber") : "N/A";
                            department = userDoc.ContainsField("department") ? userDoc.GetValue<string>("department") : "Unknown";
                            idNumber = userDoc.ContainsField("idNumber") ? userDoc.GetValue<string>("idNumber") : "N/A";

                            // Get profile image from user document
                            if (userDoc.ContainsField("profileImageUrl"))
                            {
                                var userProfileUrl = userDoc.GetValue<string>("profileImageUrl");
                                if (!string.IsNullOrWhiteSpace(userProfileUrl))
                                {
                                    profileImageUrl = userProfileUrl;
                                }
                            }
                        }
                    }

                    // Parse timestamp - Firebase stores it as Timestamp object
                    DateTime submittedDate = DateTime.Now;
                    if (doc.ContainsField("timestamp"))
                    {
                        var timestamp = doc.GetValue<Google.Cloud.Firestore.Timestamp>("timestamp");
                        submittedDate = timestamp.ToDateTime();
                    }
                    else if (doc.ContainsField("submittedAt"))
                    {
                        var submittedAtStr = doc.GetValue<string>("submittedAt");
                        DateTime.TryParse(submittedAtStr, out submittedDate);
                    }

                    // Get document URLs from verification request and Firebase Storage
                    string faceScanUrl = "";
                    string idDocumentUrl = "";
                    string additionalDocUrl = "";

                    // Get face scan image - check multiple field names
                    if (doc.ContainsField("faceScanImageUrl"))
                    {
                        faceScanUrl = doc.GetValue<string>("faceScanImageUrl");
                    }
                    else if (doc.ContainsField("imageUrl"))
                    {
                        faceScanUrl = doc.GetValue<string>("imageUrl");
                    }
                    else if (doc.ContainsField("faceImageUrl"))
                    {
                        faceScanUrl = doc.GetValue<string>("faceImageUrl");
                    }

                    // Get ID document - check multiple field names
                    if (doc.ContainsField("idDocumentUrl"))
                    {
                        idDocumentUrl = doc.GetValue<string>("idDocumentUrl");
                    }
                    else if (doc.ContainsField("idDocumentUrl"))
                    {
                        idDocumentUrl = doc.GetValue<string>("idDocumentUrl");
                    }

                    // Get additional document
                    if (doc.ContainsField("additionalDocumentUrl"))
                    {
                        additionalDocUrl = doc.GetValue<string>("additionalDocumentUrl");
                    }

                    // If URLs are not in Firestore, try to get them from Storage
                    try
                    {
                        var storageClient = StorageClient.Create();
                        string bucketName = "emp-verif-proto.firebasestorage.app";

                        // Try to find face scan in Storage if not found in Firestore
                        if (string.IsNullOrEmpty(faceScanUrl) && !string.IsNullOrEmpty(requestUserId))
                        {
                            var faceScans = storageClient.ListObjects(bucketName, $"face_scans/");
                            var userFaceScan = faceScans.FirstOrDefault(obj => obj.Name.Contains(requestUserId));
                            if (userFaceScan != null)
                            {
                                faceScanUrl = $"https://storage.googleapis.com/{bucketName}/{userFaceScan.Name}";
                            }
                        }

                        // Try to find ID document in Storage if not found in Firestore
                        if (string.IsNullOrEmpty(idDocumentUrl) && !string.IsNullOrEmpty(requestUserId))
                        {
                            var idDocuments = storageClient.ListObjects(bucketName, $"id_documents/");
                            var userIdDoc = idDocuments.FirstOrDefault(obj => obj.Name.Contains(requestUserId));
                            if (userIdDoc != null)
                            {
                                idDocumentUrl = $"https://storage.googleapis.com/{bucketName}/{userIdDoc.Name}";
                            }
                        }
                    }
                    catch (Exception storageEx)
                    {
                        _logger.LogWarning($"Could not fetch from Storage for request {doc.Id}: {storageEx.Message}");
                    }

                    var request = new VerificationRequestModel
                    {
                        Id = doc.Id,
                        EmployeeId = requestUserId,
                        EmployeeName = string.IsNullOrWhiteSpace(employeeName) ? "Unknown Employee" : employeeName,
                        EmployeeEmail = employeeEmail,
                        EmployeeNumber = employeeNumber,
                        Department = department,
                        IdNumber = idNumber,
                        Status = doc.ContainsField("status") ? doc.GetValue<string>("status") : "pending",
                        SubmittedDate = submittedDate,
                        ProfileImageUrl = !string.IsNullOrWhiteSpace(profileImageUrl) ? profileImageUrl : "/images/default-pic.jpg",
                        FaceScanImageUrl = !string.IsNullOrWhiteSpace(faceScanUrl) ? faceScanUrl : "",
                        IdDocumentUrl = !string.IsNullOrWhiteSpace(idDocumentUrl) ? idDocumentUrl : "",
                        AdditionalDocumentUrl = !string.IsNullOrWhiteSpace(additionalDocUrl) ? additionalDocUrl : "",
                        Notes = doc.ContainsField("notes") ? doc.GetValue<string>("notes") : ""
                    };

                    // Categorize by status
                    if (request.Status.Equals("pending", StringComparison.OrdinalIgnoreCase))
                    {
                        pendingRequests.Add(request);
                    }
                    else
                    {
                        processedRequests.Add(request);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Error processing verification request {doc.Id}: {ex.Message}");
                    continue;
                }
            }

            // Sort by date (newest first)
            pendingRequests = pendingRequests.OrderByDescending(r => r.SubmittedDate).ToList();
            processedRequests = processedRequests.OrderByDescending(r => r.SubmittedDate).ToList();

            var model = new VerificationRequestsViewModel
            {
                AdminName = adminName,
                AdminEmail = adminEmail,
                PendingRequests = pendingRequests,
                ProcessedRequests = processedRequests
            };

            ViewBag.Filter = filter;
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> ApproveVerification(string requestId)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
                return RedirectToAction("LoginView");

            try
            {
                var firestoreDb = FirestoreDb.Create("emp-verif-proto");
                var docRef = firestoreDb.Collection("verification_requests").Document(requestId);

                // Get the verification request to find the user
                var requestDoc = await docRef.GetSnapshotAsync();
                if (!requestDoc.Exists)
                {
                    TempData["Error"] = "Verification request not found.";
                    return RedirectToAction("VerificationRequests");
                }

                var updates = new Dictionary<string, object>
                {
                    { "status", "approved" },
                    { "processedBy", userId },
                    { "processedDate", DateTime.UtcNow },
                    { "processedTimestamp", Google.Cloud.Firestore.Timestamp.GetCurrentTimestamp() }
                };

                await docRef.UpdateAsync(updates);

                TempData["Success"] = "Verification request approved successfully!";
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error approving verification: {ex.Message}");
                TempData["Error"] = "Failed to approve verification request.";
            }

            return RedirectToAction("VerificationRequests");
        }

        [HttpPost]
        public async Task<IActionResult> RejectVerification(string requestId, string reason)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
                return RedirectToAction("LoginView");

            try
            {
                var firestoreDb = FirestoreDb.Create("emp-verif-proto");
                var docRef = firestoreDb.Collection("verification_requests").Document(requestId);

                // Get the verification request
                var requestDoc = await docRef.GetSnapshotAsync();
                if (!requestDoc.Exists)
                {
                    TempData["Error"] = "Verification request not found.";
                    return RedirectToAction("VerificationRequests");
                }

                var updates = new Dictionary<string, object>
                {
                    { "status", "rejected" },
                    { "processedBy", userId },
                    { "processedDate", DateTime.UtcNow },
                    { "processedTimestamp", Google.Cloud.Firestore.Timestamp.GetCurrentTimestamp() },
                    { "rejectionReason", reason ?? "Documents do not match" }
                };

                await docRef.UpdateAsync(updates);

                TempData["Success"] = "Verification request rejected.";
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error rejecting verification: {ex.Message}");
                TempData["Error"] = "Failed to reject verification request.";
            }

            return RedirectToAction("VerificationRequests");
        }

        public IActionResult Privacy()
        {
            return View();
        }

        // GENERATE REPORT SECTION
        [HttpGet]
        public async Task<IActionResult> GenerateReport()
        {
            var accessToken = HttpContext.Session.GetString("AccessToken");
            var userId = HttpContext.Session.GetString("UserId");
            var role = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(userId))
            {
                TempData["Error"] = "Session expired. Please log in again.";
                return RedirectToAction("LoginView");
            }

            if (role != "Admin")
            {
                TempData["Error"] = "Access denied. Admins only.";
                return RedirectToAction("AccessDenied");
            }

            var firestoreDb = FirestoreDb.Create("emp-verif-proto");

            // Get admin details
            var adminDoc = await firestoreDb.Collection("users").Document(userId).GetSnapshotAsync();
            var adminName = $"{adminDoc.GetValue<string>("firstName")} {adminDoc.GetValue<string>("lastName")}";
            var adminEmail = adminDoc.GetValue<string>("email");

            // Get all users
            var usersSnapshot = await firestoreDb.Collection("users").GetSnapshotAsync();
            var totalUsers = usersSnapshot.Count;
            var totalAdmins = usersSnapshot.Documents.Count(d => d.ContainsField("role") && d.GetValue<string>("role") == "Admin");
            var totalEmployees = totalUsers - totalAdmins;

            // Get verification requests statistics
            var verificationsSnapshot = await firestoreDb.Collection("verification_requests").GetSnapshotAsync();
            var totalVerifications = verificationsSnapshot.Count;
            var pendingVerifications = verificationsSnapshot.Documents.Count(d =>
                d.ContainsField("status") && d.GetValue<string>("status").Equals("pending", StringComparison.OrdinalIgnoreCase));
            var approvedVerifications = verificationsSnapshot.Documents.Count(d =>
                d.ContainsField("status") && d.GetValue<string>("status").Equals("approved", StringComparison.OrdinalIgnoreCase));
            var rejectedVerifications = verificationsSnapshot.Documents.Count(d =>
                d.ContainsField("status") && d.GetValue<string>("status").Equals("rejected", StringComparison.OrdinalIgnoreCase));

            // Get department statistics
            var departmentStats = usersSnapshot.Documents
                .Where(d => d.ContainsField("department"))
                .GroupBy(d => d.GetValue<string>("department"))
                .Select(g => new DepartmentStat
                {
                    DepartmentName = g.Key,
                    EmployeeCount = g.Count()
                })
                .OrderByDescending(d => d.EmployeeCount)
                .ToList();

            // Get recent verifications
            var recentVerifications = new List<RecentVerificationModel>();
            foreach (var doc in verificationsSnapshot.Documents.OrderByDescending(d =>
                d.ContainsField("timestamp") ? d.GetValue<Google.Cloud.Firestore.Timestamp>("timestamp").ToDateTime() : DateTime.MinValue).Take(10))
            {
                try
                {
                    var requestUserId = doc.ContainsField("userId") ? doc.GetValue<string>("userId") : "";
                    string employeeName = "Unknown";
                    string employeeEmail = "";

                    if (!string.IsNullOrEmpty(requestUserId))
                    {
                        var userDoc = await firestoreDb.Collection("users").Document(requestUserId).GetSnapshotAsync();
                        if (userDoc.Exists)
                        {
                            employeeName = $"{(userDoc.ContainsField("firstName") ? userDoc.GetValue<string>("firstName") : "")} {(userDoc.ContainsField("lastName") ? userDoc.GetValue<string>("lastName") : "")}".Trim();
                            employeeEmail = userDoc.ContainsField("email") ? userDoc.GetValue<string>("email") : "";
                        }
                    }

                    DateTime submittedDate = DateTime.Now;
                    if (doc.ContainsField("timestamp"))
                    {
                        var timestamp = doc.GetValue<Google.Cloud.Firestore.Timestamp>("timestamp");
                        submittedDate = timestamp.ToDateTime();
                    }

                    recentVerifications.Add(new RecentVerificationModel
                    {
                        EmployeeName = employeeName,
                        EmployeeEmail = employeeEmail,
                        Status = doc.ContainsField("status") ? doc.GetValue<string>("status") : "pending",
                        SubmittedDate = submittedDate
                    });
                }
                catch { continue; }
            }

            var model = new GenerateReportViewModel
            {
                AdminName = adminName,
                AdminEmail = adminEmail,
                TotalUsers = totalUsers,
                TotalAdmins = totalAdmins,
                TotalEmployees = totalEmployees,
                TotalVerifications = totalVerifications,
                PendingVerifications = pendingVerifications,
                ApprovedVerifications = approvedVerifications,
                RejectedVerifications = rejectedVerifications,
                DepartmentStats = departmentStats,
                RecentVerifications = recentVerifications
            };

            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> DownloadReport(string reportType, DateTime? startDate, DateTime? endDate)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
                return RedirectToAction("LoginView");

            try
            {
                var firestoreDb = FirestoreDb.Create("emp-verif-proto");
                var csvContent = "";

                if (reportType == "users")
                {
                    // Generate Users Report
                    var usersSnapshot = await firestoreDb.Collection("users").GetSnapshotAsync();
                    csvContent = "Email,First Name,Last Name,Role,Department,Employee Number,ID Number\n";

                    foreach (var doc in usersSnapshot.Documents)
                    {
                        var email = doc.ContainsField("email") ? doc.GetValue<string>("email") : "";
                        var firstName = doc.ContainsField("firstName") ? doc.GetValue<string>("firstName") : "";
                        var lastName = doc.ContainsField("lastName") ? doc.GetValue<string>("lastName") : "";
                        var role = doc.ContainsField("role") ? doc.GetValue<string>("role") : "";
                        var department = doc.ContainsField("department") ? doc.GetValue<string>("department") : "";
                        var empNum = doc.ContainsField("employeeNumber") ? doc.GetValue<string>("employeeNumber") : "";
                        var idNum = doc.ContainsField("idNumber") ? doc.GetValue<string>("idNumber") : "";

                        csvContent += $"\"{email}\",\"{firstName}\",\"{lastName}\",\"{role}\",\"{department}\",\"{empNum}\",\"{idNum}\"\n";
                    }
                }
                else if (reportType == "verifications")
                {
                    // Generate Verifications Report
                    var verificationsSnapshot = await firestoreDb.Collection("verification_requests").GetSnapshotAsync();
                    csvContent = "Employee Name,Email,Status,Submitted Date,Department,Employee Number\n";

                    foreach (var doc in verificationsSnapshot.Documents)
                    {
                        var requestUserId = doc.ContainsField("userId") ? doc.GetValue<string>("userId") : "";
                        string employeeName = "Unknown";
                        string employeeEmail = "";
                        string department = "";
                        string empNum = "";

                        if (!string.IsNullOrEmpty(requestUserId))
                        {
                            var userDoc = await firestoreDb.Collection("users").Document(requestUserId).GetSnapshotAsync();
                            if (userDoc.Exists)
                            {
                                employeeName = $"{(userDoc.ContainsField("firstName") ? userDoc.GetValue<string>("firstName") : "")} {(userDoc.ContainsField("lastName") ? userDoc.GetValue<string>("lastName") : "")}".Trim();
                                employeeEmail = userDoc.ContainsField("email") ? userDoc.GetValue<string>("email") : "";
                                department = userDoc.ContainsField("department") ? userDoc.GetValue<string>("department") : "";
                                empNum = userDoc.ContainsField("employeeNumber") ? userDoc.GetValue<string>("employeeNumber") : "";
                            }
                        }

                        var status = doc.ContainsField("status") ? doc.GetValue<string>("status") : "pending";
                        DateTime submittedDate = DateTime.Now;
                        if (doc.ContainsField("timestamp"))
                        {
                            var timestamp = doc.GetValue<Google.Cloud.Firestore.Timestamp>("timestamp");
                            submittedDate = timestamp.ToDateTime();
                        }

                        // Apply date filter if provided
                        if (startDate.HasValue && submittedDate < startDate.Value)
                            continue;
                        if (endDate.HasValue && submittedDate > endDate.Value.AddDays(1))
                            continue;

                        csvContent += $"\"{employeeName}\",\"{employeeEmail}\",\"{status}\",\"{submittedDate:yyyy-MM-dd HH:mm}\",\"{department}\",\"{empNum}\"\n";
                    }
                }
                else if (reportType == "departments")
                {
                    // Generate Departments Report
                    var usersSnapshot = await firestoreDb.Collection("users").GetSnapshotAsync();
                    var deptGroups = usersSnapshot.Documents
                        .Where(d => d.ContainsField("department"))
                        .GroupBy(d => d.GetValue<string>("department"));

                    csvContent = "Department,Employee Count,Admins,Employees\n";

                    foreach (var group in deptGroups.OrderBy(g => g.Key))
                    {
                        var deptName = group.Key;
                        var total = group.Count();
                        var admins = group.Count(d => d.ContainsField("role") && d.GetValue<string>("role") == "Admin");
                        var employees = total - admins;

                        csvContent += $"\"{deptName}\",{total},{admins},{employees}\n";
                    }
                }

                // Return CSV file
                var bytes = System.Text.Encoding.UTF8.GetBytes(csvContent);
                var fileName = $"{reportType}_report_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
                return File(bytes, "text/csv", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error generating report: {ex.Message}");
                TempData["Error"] = "Failed to generate report.";
                return RedirectToAction("GenerateReport");
            }
        }

        public IActionResult AccessDenied()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}