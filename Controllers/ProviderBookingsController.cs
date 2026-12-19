
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Security.Claims;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Provider")]
    public class ProviderBookingsController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public ProviderBookingsController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        // ==========================================
        // MY JOBS - GET ALL ASSIGNED JOBS
        // ==========================================
        public async Task<IActionResult> Index()
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
                return Unauthorized();

            var jobs = new List<ProviderJobViewModel>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            const string providerSql = @"
                SELECT ProviderID
                FROM Provider
                WHERE UserID = @UserID;";

            int providerId;

            using (var command = new SqlCommand(providerSql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@UserID", userId);

                var result = await command.ExecuteScalarAsync();

                if (result == null || result == DBNull.Value)
                    return NotFound("Provider profile was not found.");

                providerId = Convert.ToInt32(result);
            }

            const string jobsSql = @"
                SELECT
                    ba.AssignmentID,
                    b.BookingID,
                    s.ServiceName,
                    s.ImagePath,
                    cu.FullName AS CustomerName,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    ba.Status
                FROM BookingAssignment ba
                INNER JOIN BookingService bs
                    ON ba.BookingServiceID = bs.BookingServiceID
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                INNER JOIN Service s
                    ON bs.ServiceID = s.ServiceID
                INNER JOIN Customer c
                    ON b.CustomerID = c.CustomerID
                INNER JOIN Users cu
                    ON c.UserID = cu.UserID
                WHERE ba.ProviderID = @ProviderID
                ORDER BY b.ScheduledDate DESC, b.ScheduledTime DESC;";

            using (var command = new SqlCommand(jobsSql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    jobs.Add(new ProviderJobViewModel
                    {
                        AssignmentID = Convert.ToInt32(reader["AssignmentID"]),
                        BookingID = Convert.ToInt32(reader["BookingID"]),
                        ServiceName = reader["ServiceName"]?.ToString() ?? "",

                        ImagePath = reader["ImagePath"] == DBNull.Value
                            ? null
                            : reader["ImagePath"].ToString(),

                        CustomerName = reader["CustomerName"]?.ToString() ?? "",
                        ScheduledDate = Convert.ToDateTime(reader["ScheduledDate"]),
                        ScheduledTime = (TimeSpan)reader["ScheduledTime"],
                        Address = reader["Address"]?.ToString() ?? "",
                        Status = reader["Status"]?.ToString() ?? ""
                    });
                }
            }

            return View(jobs);
        }

        // ==========================================
        // JOB DETAILS - GET SELECTED JOB + TEAM
        // ==========================================
        public async Task<IActionResult> Details(int id)
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
                return Unauthorized();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            // Find logged-in Provider
            const string providerSql = @"
                SELECT ProviderID
                FROM Provider
                WHERE UserID = @UserID;";

            int providerId;

            using (var command = new SqlCommand(providerSql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@UserID", userId);

                var result = await command.ExecuteScalarAsync();

                if (result == null || result == DBNull.Value)
                    return NotFound("Provider profile was not found.");

                providerId = Convert.ToInt32(result);
            }

            // Get selected job details
            const string sql = @"
                SELECT
                    ba.AssignmentID,
                    ba.BookingServiceID,
                    b.BookingID,
                    s.ServiceName,
                    s.ImagePath,
                    s.Description,
                    s.Price,
                    cu.FullName AS CustomerName,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    ba.Status
                FROM BookingAssignment ba
                INNER JOIN BookingService bs
                    ON ba.BookingServiceID = bs.BookingServiceID
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                INNER JOIN Service s
                    ON bs.ServiceID = s.ServiceID
                INNER JOIN Customer c
                    ON b.CustomerID = c.CustomerID
                INNER JOIN Users cu
                    ON c.UserID = cu.UserID
                WHERE ba.AssignmentID = @AssignmentID
                  AND ba.ProviderID = @ProviderID;";

            ProviderJobDetailViewModel model;
            int bookingServiceId;

            using (var command = new SqlCommand(sql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@AssignmentID", id);
                command.Parameters.AddWithValue("@ProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();

                if (!await reader.ReadAsync())
                    return NotFound("Job not found.");

                bookingServiceId = Convert.ToInt32(reader["BookingServiceID"]);

                model = new ProviderJobDetailViewModel
                {
                    AssignmentID = Convert.ToInt32(reader["AssignmentID"]),
                    BookingID = Convert.ToInt32(reader["BookingID"]),

                    ServiceName = reader["ServiceName"]?.ToString() ?? "",

                    ImagePath = reader["ImagePath"] == DBNull.Value
                        ? null
                        : reader["ImagePath"].ToString(),

                    Description = reader["Description"] == DBNull.Value
                        ? ""
                        : reader["Description"].ToString(),

                    Price = Convert.ToDecimal(reader["Price"]),
                    CustomerName = reader["CustomerName"]?.ToString() ?? "",
                    ScheduledDate = Convert.ToDateTime(reader["ScheduledDate"]),
                    ScheduledTime = (TimeSpan)reader["ScheduledTime"],
                    Address = reader["Address"]?.ToString() ?? "",
                    Status = reader["Status"]?.ToString() ?? ""
                };
            }

            // ==========================================
            // GET ALL TEAM MEMBERS FOR THIS SERVICE
            // ==========================================
            const string teamSql = @"
                SELECT
                    p.ProviderID,
                    u.FullName
                FROM BookingAssignment ba
                INNER JOIN Provider p
                    ON ba.ProviderID = p.ProviderID
                INNER JOIN Users u
                    ON p.UserID = u.UserID
                WHERE ba.BookingServiceID = @BookingServiceID
                ORDER BY
                    CASE
                        WHEN p.ProviderID = @CurrentProviderID THEN 0
                        ELSE 1
                    END,
                    u.FullName;";

            using (var command = new SqlCommand(teamSql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@BookingServiceID", bookingServiceId);
                command.Parameters.AddWithValue("@CurrentProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    model.TeamMembers.Add(new ProviderTeamMemberViewModel
                    {
                        ProviderID = Convert.ToInt32(reader["ProviderID"]),
                        FullName = reader["FullName"]?.ToString() ?? "",
                        IsCurrentProvider =
                            Convert.ToInt32(reader["ProviderID"]) == providerId
                    });
                }
            }

            return View(model);
        }

        // UPDATE JOB STATUS - PROVIDER ONLY


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int assignmentId)
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
                return Unauthorized();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            using var transaction =
                (SqlTransaction)await connection.BeginTransactionAsync();

            try
            {
                // Get the current provider's assignment and its team status
                const string statusSql = @"
            SELECT ba.BookingServiceID, ba.Status
            FROM BookingAssignment ba
            INNER JOIN Provider p ON ba.ProviderID = p.ProviderID
            WHERE ba.AssignmentID = @AssignmentID
              AND p.UserID = @UserID;";

                int bookingServiceId;
                string currentStatus;

                using (var command = new SqlCommand(
                    statusSql, (SqlConnection)connection, transaction))
                {
                    command.Parameters.AddWithValue("@AssignmentID", assignmentId);
                    command.Parameters.AddWithValue("@UserID", userId);

                    using var reader = await command.ExecuteReaderAsync();

                    if (!await reader.ReadAsync())
                    {
                        await transaction.RollbackAsync();
                        return NotFound("Job not found.");
                    }

                    bookingServiceId = Convert.ToInt32(reader["BookingServiceID"]);
                    currentStatus = reader["Status"]?.ToString() ?? "";
                }

                // Move to the next status
                string? nextStatus = currentStatus switch
                {
                    "Assigned" => "Started",
                    "Started" => "In Progress",
                    "In Progress" => "Completed (Unpaid)",
                    _ => null
                };

                if (nextStatus == null)
                {
                    await transaction.RollbackAsync();

                    TempData["StatusMessage"] =
                        "This job cannot be updated to another status.";

                    return RedirectToAction(nameof(Details), new { id = assignmentId });
                }

                // Update ALL providers assigned to this same service
                const string updateSql = @"
            UPDATE BookingAssignment
            SET Status = @NextStatus
            WHERE BookingServiceID = @BookingServiceID;";

                using (var command = new SqlCommand(
                    updateSql, (SqlConnection)connection, transaction))
                {
                    command.Parameters.AddWithValue("@NextStatus", nextStatus);
                    command.Parameters.AddWithValue("@BookingServiceID", bookingServiceId);

                    await command.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();

                TempData["StatusMessage"] =
                    $"Team status updated to {nextStatus}.";

            }
            catch
            {
                await transaction.RollbackAsync();

                TempData["StatusMessage"] =
                    "Unable to update team status.";
            }

            return RedirectToAction(nameof(Details), new { id = assignmentId });
        }

    }
}
