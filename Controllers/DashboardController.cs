
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class DashboardController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public DashboardController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        // Helper: Get integer count
        private async Task<int> GetCountAsync(string sql)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            using var command = new SqlCommand(sql, connection);
            return Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        // Helper: Get decimal value
        private async Task<decimal> GetDecimalAsync(string sql)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            using var command = new SqlCommand(sql, connection);
            return Convert.ToDecimal(await command.ExecuteScalarAsync());
        }


        private async Task<int> GetServiceStatusCountAsync(
     string sql, string status, DateTime selectedDate)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue("@Status", status);
            command.Parameters.AddWithValue("@SelectedDate", selectedDate.Date);

            return Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        // DASHBOARD OVERVIEW
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index(DateTime? selectedDate)
        {
            var filterDate = selectedDate?.Date ?? DateTime.Today;

            ViewBag.SelectedDate = filterDate.ToString("yyyy-MM-dd");

            ViewBag.TotalUsers = await GetCountAsync(
                "SELECT COUNT(*) FROM [Users]");

            ViewBag.TotalProviders = await GetCountAsync(
                "SELECT COUNT(*) FROM Provider");

            ViewBag.TotalServices = await GetCountAsync(
                "SELECT COUNT(*) FROM [Service]");

            ViewBag.TotalBookings = await GetCountAsync(
                "SELECT COUNT(*) FROM Booking");

            ViewBag.PaidPayments = await GetCountAsync(
                "SELECT COUNT(*) FROM Payment WHERE PaymentStatus = 'Paid'");

            ViewBag.PendingPayments = await GetCountAsync(
                "SELECT COUNT(*) FROM Payment WHERE PaymentStatus = 'Pending'");

            ViewBag.TotalRevenue = await GetDecimalAsync(
                "SELECT COALESCE(SUM(Amount), 0) FROM Payment WHERE PaymentStatus = 'Paid'");

            // Today's Revenue
            ViewBag.TodayRevenue = await GetDecimalAsync(@"
                SELECT COALESCE(SUM(Amount), 0)
                FROM Payment
                WHERE PaymentStatus = 'Paid'
                  AND PaymentDate >= CAST(GETDATE() AS DATE)
                  AND PaymentDate < DATEADD(DAY, 1, CAST(GETDATE() AS DATE))
            ");

            // This Month's Revenue

                    ViewBag.MonthRevenue = await GetDecimalAsync($@"
            SELECT COALESCE(SUM(Amount), 0)
            FROM Payment
            WHERE PaymentStatus = 'Paid'
              AND PaymentDate >= '{filterDate:yyyy-MM-01}'
              AND PaymentDate < DATEADD(
                  MONTH, 1, '{filterDate:yyyy-MM-01}'
              )
        ");



            // Count service statuses from BookingAssignment
            // Use the latest assignment for each BookingService

            string serviceStatusSql = @"
                SELECT COUNT(*)
                FROM BookingService bs
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                OUTER APPLY
                (
                    SELECT TOP 1 ba.Status
                    FROM BookingAssignment ba
                    WHERE ba.BookingServiceID = bs.BookingServiceID
                    ORDER BY ba.AssignedAt DESC
                ) latest
                WHERE CAST(b.ScheduledDate AS DATE) = @SelectedDate
                  AND LOWER(LTRIM(RTRIM(
                      COALESCE(latest.Status, b.Status, 'Pending')
                  ))) = @Status";

            ViewBag.PendingBookings =
                await GetServiceStatusCountAsync(
                    serviceStatusSql, "pending", filterDate);

            ViewBag.ConfirmedBookings =
                await GetServiceStatusCountAsync(
                    serviceStatusSql, "confirmed", filterDate);

            ViewBag.InProgressBookings =
                await GetServiceStatusCountAsync(
                    serviceStatusSql, "in progress", filterDate) +
                await GetServiceStatusCountAsync(
                    serviceStatusSql, "started", filterDate);

            ViewBag.CompletedBookings =
                await GetServiceStatusCountAsync(
                    serviceStatusSql, "completed", filterDate) +
                await GetServiceStatusCountAsync(
                    serviceStatusSql, "completed (unpaid)", filterDate);



            // Recent Users
            var recentUsers = new List<User>();

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                string sql = @"
                    SELECT TOP 5
                        UserID, FullName, Email, PasswordHash,
                        Phone, Role, IsActive, CreatedAt
                    FROM [Users]
                    ORDER BY CreatedAt DESC";

                using var command = new SqlCommand(sql, connection);
                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    recentUsers.Add(new User
                    {
                        UserID = reader.GetInt32(reader.GetOrdinal("UserID")),
                        FullName = reader.GetString(reader.GetOrdinal("FullName")),
                        Email = reader.GetString(reader.GetOrdinal("Email")),
                        PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
                        Phone = reader.IsDBNull(reader.GetOrdinal("Phone"))
                            ? null : reader.GetString(reader.GetOrdinal("Phone")),
                        Role = reader.GetString(reader.GetOrdinal("Role")),
                        IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                        CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
                    });
                }
            }

            ViewBag.RecentUsers = recentUsers;

            // Recent Bookings
            ViewBag.RecentBookings = await LoadBookingsAsync(5);

            return View();
        }

        // LOAD BOOKINGS USING ADO.NET
        private async Task<List<Booking>> LoadBookingsAsync(int? top = null)
        {
            var bookings = new List<Booking>();
            var lookup = new Dictionary<int, Booking>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string topSql = top.HasValue ? $"TOP ({top.Value})" : "";

            string sql = $@"
                SELECT
                    b.BookingID, b.CustomerID, b.BookingDate,
                    b.ScheduledDate, b.ScheduledTime,
                    b.Address, b.Notes, b.Status AS BookingStatus,

                    c.CustomerID AS C_CustomerID,
                    c.UserID AS CustomerUserID,
                    c.Address AS CustomerAddress,

                    cu.UserID AS CU_UserID,
                    cu.FullName AS CustomerFullName,
                    cu.Email AS CustomerEmail,
                    cu.Phone AS CustomerPhone,
                    cu.Role AS CustomerRole,
                    cu.IsActive AS CustomerIsActive,
                    cu.CreatedAt AS CustomerCreatedAt,

                    bs.BookingServiceID, bs.ServiceID, bs.PriceAtBooking,

                    s.CategoryID, s.ServiceName,
                    s.Description AS ServiceDescription,
                    s.Price AS ServicePrice,
                    s.EstimatedDurationMinutes,
                    s.IsActive AS ServiceIsActive,

                    cat.CategoryID AS C_CategoryID,
                    cat.CategoryName,
                    cat.Description AS CategoryDescription,
                    cat.IsActive AS CategoryIsActive,

                    ba.AssignmentID,
                    ba.ProviderID AS AssignedProviderID,
                    ba.AssignedAt,
                    ba.Status AS AssignmentStatus,
                    ba.AssignedBy,
                    ba.ConfirmedAt,

                    p.ProviderID AS P_ProviderID,
                    p.UserID AS ProviderUserID,
                    p.Description AS ProviderDescription,
                    p.Status AS ProviderStatus,

                    pu.UserID AS PU_UserID,
                    pu.FullName AS ProviderFullName,
                    pu.Email AS ProviderEmail,
                    pu.Phone AS ProviderPhone,
                    pu.Role AS ProviderRole,
                    pu.IsActive AS ProviderIsActive,
                    pu.CreatedAt AS ProviderCreatedAt,

                    pay.PaymentID,
                    pay.Amount AS PaymentAmount,
                    pay.PaymentMethod,
                    pay.PaymentStatus,
                    pay.PaymentDate

                FROM
                    (SELECT {topSql} * FROM Booking
                     ORDER BY BookingDate DESC) b

                LEFT JOIN Customer c ON b.CustomerID = c.CustomerID
                LEFT JOIN [Users] cu ON c.UserID = cu.UserID
                LEFT JOIN BookingService bs ON b.BookingID = bs.BookingID
                LEFT JOIN [Service] s ON bs.ServiceID = s.ServiceID
                LEFT JOIN Category cat ON s.CategoryID = cat.CategoryID
                LEFT JOIN BookingAssignment ba ON bs.BookingServiceID = ba.BookingServiceID
                LEFT JOIN Provider p ON ba.ProviderID = p.ProviderID
                LEFT JOIN [Users] pu ON p.UserID = pu.UserID
                LEFT JOIN Payment pay ON b.BookingID = pay.BookingID

                ORDER BY b.BookingDate DESC";

            using var command = new SqlCommand(sql, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                int bookingID = reader.GetInt32(reader.GetOrdinal("BookingID"));

                if (!lookup.TryGetValue(bookingID, out var booking))
                {
                    booking = new Booking
                    {
                        BookingID = bookingID,
                        CustomerID = reader.GetInt32(reader.GetOrdinal("CustomerID")),
                        BookingDate = reader.GetDateTime(reader.GetOrdinal("BookingDate")),
                        ScheduledDate = reader.GetDateTime(reader.GetOrdinal("ScheduledDate")),
                        ScheduledTime = reader.GetTimeSpan(reader.GetOrdinal("ScheduledTime")),
                        Address = reader.GetString(reader.GetOrdinal("Address")),
                        Notes = reader.IsDBNull(reader.GetOrdinal("Notes"))
                            ? null : reader.GetString(reader.GetOrdinal("Notes")),
                        Status = reader.GetString(reader.GetOrdinal("BookingStatus"))
                    };

                    // Customer
                    if (!reader.IsDBNull(reader.GetOrdinal("C_CustomerID")))
                    {
                        var customer = new Customer
                        {
                            CustomerID = reader.GetInt32(reader.GetOrdinal("C_CustomerID")),
                            UserID = reader.GetInt32(reader.GetOrdinal("CustomerUserID")),
                            Address = reader.IsDBNull(reader.GetOrdinal("CustomerAddress"))
                                ? null : reader.GetString(reader.GetOrdinal("CustomerAddress"))
                        };

                        if (!reader.IsDBNull(reader.GetOrdinal("CU_UserID")))
                        {
                            customer.User = new User
                            {
                                UserID = reader.GetInt32(reader.GetOrdinal("CU_UserID")),
                                FullName = reader.GetString(reader.GetOrdinal("CustomerFullName")),
                                Email = reader.GetString(reader.GetOrdinal("CustomerEmail")),
                                Phone = reader.IsDBNull(reader.GetOrdinal("CustomerPhone"))
                                    ? null : reader.GetString(reader.GetOrdinal("CustomerPhone")),
                                Role = reader.GetString(reader.GetOrdinal("CustomerRole")),
                                IsActive = reader.GetBoolean(reader.GetOrdinal("CustomerIsActive")),
                                CreatedAt = reader.GetDateTime(reader.GetOrdinal("CustomerCreatedAt"))
                            };
                        }

                        booking.Customer = customer;
                    }

                    lookup.Add(bookingID, booking);
                    bookings.Add(booking);
                }

                // Booking Service
                if (!reader.IsDBNull(reader.GetOrdinal("BookingServiceID")))
                {
                    int bsID = reader.GetInt32(reader.GetOrdinal("BookingServiceID"));

                    var bs = booking.BookingServices
                        .FirstOrDefault(x => x.BookingServiceID == bsID);

                    if (bs == null)
                    {
                        bs = new BookingService
                        {
                            BookingServiceID = bsID,
                            BookingID = bookingID,
                            ServiceID = reader.GetInt32(reader.GetOrdinal("ServiceID")),
                            PriceAtBooking = reader.GetDecimal(reader.GetOrdinal("PriceAtBooking"))
                        };

                        if (!reader.IsDBNull(reader.GetOrdinal("ServiceName")))
                        {
                            var service = new Service
                            {
                                ServiceID = reader.GetInt32(reader.GetOrdinal("ServiceID")),
                                CategoryID = reader.GetInt32(reader.GetOrdinal("CategoryID")),
                                ServiceName = reader.GetString(reader.GetOrdinal("ServiceName")),
                                Description = reader.IsDBNull(reader.GetOrdinal("ServiceDescription"))
                                    ? null : reader.GetString(reader.GetOrdinal("ServiceDescription")),
                                Price = reader.GetDecimal(reader.GetOrdinal("ServicePrice")),
                                EstimatedDurationMinutes = reader.IsDBNull(reader.GetOrdinal("EstimatedDurationMinutes"))
                                    ? null : reader.GetInt32(reader.GetOrdinal("EstimatedDurationMinutes")),
                                IsActive = reader.GetBoolean(reader.GetOrdinal("ServiceIsActive"))
                            };

                            if (!reader.IsDBNull(reader.GetOrdinal("C_CategoryID")))
                            {
                                service.Category = new Category
                                {
                                    CategoryID = reader.GetInt32(reader.GetOrdinal("C_CategoryID")),
                                    CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
                                    Description = reader.IsDBNull(reader.GetOrdinal("CategoryDescription"))
                                        ? null : reader.GetString(reader.GetOrdinal("CategoryDescription")),
                                    IsActive = reader.GetBoolean(reader.GetOrdinal("CategoryIsActive"))
                                };
                            }

                            bs.Service = service;
                        }

                        booking.BookingServices.Add(bs);
                    }

                    // Booking Assignment
                    if (!reader.IsDBNull(reader.GetOrdinal("AssignmentID")))
                    {
                        int assignmentID = reader.GetInt32(reader.GetOrdinal("AssignmentID"));

                        if (!bs.BookingAssignments.Any(x => x.AssignmentID == assignmentID))
                        {
                            var assignment = new BookingAssignment
                            {
                                AssignmentID = assignmentID,
                                BookingServiceID = bsID,
                                ProviderID = reader.GetInt32(reader.GetOrdinal("AssignedProviderID")),
                                AssignedAt = reader.GetDateTime(reader.GetOrdinal("AssignedAt")),
                                Status = reader.GetString(reader.GetOrdinal("AssignmentStatus")),
                                AssignedBy = reader.IsDBNull(reader.GetOrdinal("AssignedBy"))
                                    ? null : reader.GetInt32(reader.GetOrdinal("AssignedBy")),
                                ConfirmedAt = reader.IsDBNull(reader.GetOrdinal("ConfirmedAt"))
                                    ? null : reader.GetDateTime(reader.GetOrdinal("ConfirmedAt"))
                            };

                            if (!reader.IsDBNull(reader.GetOrdinal("P_ProviderID")))
                            {
                                var provider = new Provider
                                {
                                    ProviderID = reader.GetInt32(reader.GetOrdinal("P_ProviderID")),
                                    UserID = reader.GetInt32(reader.GetOrdinal("ProviderUserID")),
                                    Description = reader.IsDBNull(reader.GetOrdinal("ProviderDescription"))
                                        ? null : reader.GetString(reader.GetOrdinal("ProviderDescription")),
                                    Status = reader.GetString(reader.GetOrdinal("ProviderStatus"))
                                };

                                if (!reader.IsDBNull(reader.GetOrdinal("PU_UserID")))
                                {
                                    provider.User = new User
                                    {
                                        UserID = reader.GetInt32(reader.GetOrdinal("PU_UserID")),
                                        FullName = reader.GetString(reader.GetOrdinal("ProviderFullName")),
                                        Email = reader.GetString(reader.GetOrdinal("ProviderEmail")),
                                        Phone = reader.IsDBNull(reader.GetOrdinal("ProviderPhone"))
                                            ? null : reader.GetString(reader.GetOrdinal("ProviderPhone")),
                                        Role = reader.GetString(reader.GetOrdinal("ProviderRole")),
                                        IsActive = reader.GetBoolean(reader.GetOrdinal("ProviderIsActive")),
                                        CreatedAt = reader.GetDateTime(reader.GetOrdinal("ProviderCreatedAt"))
                                    };
                                }

                                assignment.Provider = provider;
                            }

                            bs.BookingAssignments.Add(assignment);
                        }
                    }
                }

                // Payment
                if (!reader.IsDBNull(reader.GetOrdinal("PaymentID")))
                {
                    int paymentID = reader.GetInt32(reader.GetOrdinal("PaymentID"));

                    if (!booking.Payments.Any(x => x.PaymentID == paymentID))
                    {
                        booking.Payments.Add(new Payment
                        {
                            PaymentID = paymentID,
                            BookingID = bookingID,
                            Amount = reader.GetDecimal(reader.GetOrdinal("PaymentAmount")),
                            PaymentMethod = reader.GetString(reader.GetOrdinal("PaymentMethod")),
                            PaymentStatus = reader.GetString(reader.GetOrdinal("PaymentStatus")),
                            PaymentDate = reader.IsDBNull(reader.GetOrdinal("PaymentDate"))
                                ? null : reader.GetDateTime(reader.GetOrdinal("PaymentDate"))
                        });
                    }
                }
            }

            return bookings;
        }

        // CHANGE PASSWORD
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["PasswordError"] =
                    "Please check your password information.";

                return RedirectToAction("Profile");
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(userId, out int id))
                return Challenge();

            User? admin = null;

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                string sql = @"
                    SELECT UserID, FullName, Email, PasswordHash,
                           Phone, Role, IsActive, CreatedAt
                    FROM [Users]
                    WHERE UserID = @UserID AND IsActive = 1";

                using var command = new SqlCommand(sql, connection);
                command.Parameters.AddWithValue("@UserID", id);

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    admin = new User
                    {
                        UserID = reader.GetInt32(reader.GetOrdinal("UserID")),
                        FullName = reader.GetString(reader.GetOrdinal("FullName")),
                        Email = reader.GetString(reader.GetOrdinal("Email")),
                        PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
                        Phone = reader.IsDBNull(reader.GetOrdinal("Phone"))
                            ? null : reader.GetString(reader.GetOrdinal("Phone")),
                        Role = reader.GetString(reader.GetOrdinal("Role")),
                        IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                        CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
                    };
                }
            }

            if (admin == null)
                return NotFound();

            var hasher = new PasswordHasher<User>();

            var result = hasher.VerifyHashedPassword(
                admin, admin.PasswordHash, model.CurrentPassword);

            if (result == PasswordVerificationResult.Failed)
            {
                TempData["PasswordError"] =
                    "Current password is incorrect.";

                return RedirectToAction("Profile");
            }

            admin.PasswordHash = hasher.HashPassword(admin, model.NewPassword);

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                string sql = @"
                    UPDATE [Users]
                    SET PasswordHash = @PasswordHash
                    WHERE UserID = @UserID";

                using var command = new SqlCommand(sql, connection);
                command.Parameters.AddWithValue("@PasswordHash", admin.PasswordHash);
                command.Parameters.AddWithValue("@UserID", id);

                await command.ExecuteNonQueryAsync();
            }

            TempData["PasswordSuccess"] =
                "Password updated successfully.";

            return RedirectToAction("Profile");
        }

        // ADMIN PROFILE
        public async Task<IActionResult> Profile()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(userId, out int id))
                return Challenge();

            User? admin = null;

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                string sql = @"
                    SELECT UserID, FullName, Email, PasswordHash,
                           Phone, Role, IsActive, CreatedAt
                    FROM [Users]
                    WHERE UserID = @UserID AND IsActive = 1";

                using var command = new SqlCommand(sql, connection);
                command.Parameters.AddWithValue("@UserID", id);

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    admin = new User
                    {
                        UserID = reader.GetInt32(reader.GetOrdinal("UserID")),
                        FullName = reader.GetString(reader.GetOrdinal("FullName")),
                        Email = reader.GetString(reader.GetOrdinal("Email")),
                        PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
                        Phone = reader.IsDBNull(reader.GetOrdinal("Phone"))
                            ? null : reader.GetString(reader.GetOrdinal("Phone")),
                        Role = reader.GetString(reader.GetOrdinal("Role")),
                        IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                        CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
                    };
                }
            }

            if (admin == null)
                return NotFound();

            var nameParts = admin.FullName.Split(
                ' ', 2, StringSplitOptions.RemoveEmptyEntries);

            var model = new AdminProfileViewModel
            {
                UserID = admin.UserID,
                FirstName = nameParts.Length > 0 ? nameParts[0] : "",
                LastName = nameParts.Length > 1 ? nameParts[1] : "",
                Email = admin.Email,
                Phone = admin.Phone,
                Role = admin.Role,
                IsActive = admin.IsActive,
                CreatedAt = admin.CreatedAt
            };

            return View(model);
        }

        // UPDATE ADMIN PROFILE
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(
            string firstName, string lastName, string? phone)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(userId, out int id))
                return Challenge();

            if (string.IsNullOrWhiteSpace(firstName) ||
                string.IsNullOrWhiteSpace(lastName))
            {
                TempData["ProfileError"] =
                    "First Name and Last Name are required.";

                return RedirectToAction(nameof(Profile));
            }

            string fullName = $"{firstName.Trim()} {lastName.Trim()}";

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                string sql = @"
                    UPDATE [Users]
                    SET FullName = @FullName,
                        Phone = @Phone
                    WHERE UserID = @UserID
                    AND IsActive = 1";

                using var command = new SqlCommand(sql, connection);

                command.Parameters.AddWithValue("@FullName", fullName);
                command.Parameters.AddWithValue(
                    "@Phone",
                    string.IsNullOrWhiteSpace(phone)
                        ? DBNull.Value
                        : phone.Trim());

                command.Parameters.AddWithValue("@UserID", id);

                int rows = await command.ExecuteNonQueryAsync();

                if (rows == 0)
                    return NotFound();
            }

            TempData["ProfileSuccess"] =
                "Your profile has been updated successfully.";

            return RedirectToAction(nameof(Profile));
        }

        // SETTINGS
        public IActionResult Settings()
        {
            return View();
        }

        // ADMIN BOOKINGS
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Bookings()
        {
            var bookings = await LoadBookingsAsync();

            return View(bookings);
        }
    }
}
