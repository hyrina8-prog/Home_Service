
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Security.Claims;
using System.Data;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Provider")]
    public class MyAvailabilityController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public MyAvailabilityController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        // GET: MyAvailability
        public async Task<IActionResult> Index()
        {
            var userIdValue = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
                return Unauthorized();

            var model = new MyAvailabilityViewModel();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            // Get logged-in provider
            const string providerSql = @"
                SELECT p.ProviderID, u.FullName
                FROM Provider p
                INNER JOIN [Users] u ON p.UserID = u.UserID
                WHERE p.UserID = @UserID
                  AND u.IsActive = 1;";

            int providerId;

            using (var command = new SqlCommand(
                providerSql, (SqlConnection)connection))
            {
                command.Parameters.Add("@UserID", SqlDbType.Int)
                    .Value = userId;

                using var reader = await command.ExecuteReaderAsync();

                if (!await reader.ReadAsync())
                    return NotFound("Provider profile not found.");

                providerId = reader.GetInt32(
                    reader.GetOrdinal("ProviderID"));

                model.ProviderName = reader.GetString(
                    reader.GetOrdinal("FullName"));
            }

            // Get schedule assigned by Manager
            const string scheduleSql = @"
                SELECT
                    AvailabilityID,
                    ProviderID,
                    DayOfWeek,
                    StartTime,
                    EndTime,
                    IsAvailable
                FROM ProviderAvailability
                WHERE ProviderID = @ProviderID
                ORDER BY DayOfWeek, StartTime;";

            using (var command = new SqlCommand(
                scheduleSql, (SqlConnection)connection))
            {
                command.Parameters.Add("@ProviderID", SqlDbType.Int)
                    .Value = providerId;

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    model.Schedule.Add(new ProviderAvailabilityViewModel
                    {
                        AvailabilityID = reader.GetInt32(
                            reader.GetOrdinal("AvailabilityID")),

                        ProviderID = providerId,

                        ProviderName = model.ProviderName,

                        DayOfWeek = reader.GetByte(
                            reader.GetOrdinal("DayOfWeek")),

                        StartTime = reader.GetTimeSpan(
                            reader.GetOrdinal("StartTime")),

                        EndTime = reader.GetTimeSpan(
                            reader.GetOrdinal("EndTime")),

                        IsAvailable = reader.GetBoolean(
                            reader.GetOrdinal("IsAvailable"))
                    });
                }
            }

            // Get this provider's leave request history
            const string leaveSql = @"
                SELECT
                    LeaveRequestID,
                    ProviderID,
                    StartDate,
                    EndDate,
                    Reason,
                    Status,
                    ManagerNote,
                    RequestedAt,
                    ReviewedAt
                FROM ProviderLeaveRequest
                WHERE ProviderID = @ProviderID
                ORDER BY RequestedAt DESC;";

            using (var command = new SqlCommand(
                leaveSql, (SqlConnection)connection))
            {
                command.Parameters.Add("@ProviderID", SqlDbType.Int)
                    .Value = providerId;

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    model.LeaveRequests.Add(new ProviderLeaveRequest
                    {
                        LeaveRequestID = reader.GetInt32(
                            reader.GetOrdinal("LeaveRequestID")),

                        ProviderID = providerId,

                        StartDate = reader.GetDateTime(
                            reader.GetOrdinal("StartDate")),

                        EndDate = reader.GetDateTime(
                            reader.GetOrdinal("EndDate")),

                        Reason = reader.GetString(
                            reader.GetOrdinal("Reason")),

                        Status = reader.GetString(
                            reader.GetOrdinal("Status")),

                        ManagerNote = reader.IsDBNull(
                            reader.GetOrdinal("ManagerNote"))
                            ? null
                            : reader.GetString(
                                reader.GetOrdinal("ManagerNote")),

                        RequestedAt = reader.GetDateTime(
                            reader.GetOrdinal("RequestedAt")),

                        ReviewedAt = reader.IsDBNull(
                            reader.GetOrdinal("ReviewedAt"))
                            ? null
                            : reader.GetDateTime(
                                reader.GetOrdinal("ReviewedAt"))
                    });
                }
            }

            return View(model);
        }

        // POST: MyAvailability/SubmitLeaveRequest
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitLeaveRequest(
            MyAvailabilityViewModel model)
        {
            var userIdValue = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
                return Unauthorized();

            var request = model.NewLeaveRequest;

            if (request.StartDate.Date < DateTime.Today)
                ModelState.AddModelError(
                    "NewLeaveRequest.StartDate",
                    "Start date cannot be in the past.");

            if (request.EndDate.Date < request.StartDate.Date)
                ModelState.AddModelError(
                    "NewLeaveRequest.EndDate",
                    "End date must be on or after start date.");

            if (string.IsNullOrWhiteSpace(request.Reason))
                ModelState.AddModelError(
                    "NewLeaveRequest.Reason",
                    "Please enter a reason.");

            if (!ModelState.IsValid)
            {
                TempData["Error"] =
                    "Please check your leave request information.";

                return RedirectToAction(nameof(Index));
            }

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            // Get provider ID from authenticated user
            const string providerSql = @"
                SELECT ProviderID
                FROM Provider
                WHERE UserID = @UserID;";

            int providerId;

            using (var command = new SqlCommand(
                providerSql, (SqlConnection)connection))
            {
                command.Parameters.Add("@UserID", SqlDbType.Int)
                    .Value = userId;

                var result = await command.ExecuteScalarAsync();

                if (result == null)
                    return NotFound("Provider profile not found.");

                providerId = Convert.ToInt32(result);
            }

            // Prevent overlapping pending or approved leave requests
            const string overlapSql = @"
                SELECT COUNT(1)
                FROM ProviderLeaveRequest
                WHERE ProviderID = @ProviderID
                  AND Status IN ('Pending', 'Approved')
                  AND @StartDate <= EndDate
                  AND @EndDate >= StartDate;";

            using (var command = new SqlCommand(
                overlapSql, (SqlConnection)connection))
            {
                command.Parameters.Add("@ProviderID", SqlDbType.Int)
                    .Value = providerId;

                command.Parameters.Add("@StartDate", SqlDbType.Date)
                    .Value = request.StartDate.Date;

                command.Parameters.Add("@EndDate", SqlDbType.Date)
                    .Value = request.EndDate.Date;

                int overlap = Convert.ToInt32(
                    await command.ExecuteScalarAsync());

                if (overlap > 0)
                {
                    TempData["Error"] =
                        "You already have a pending or approved leave request for these dates.";

                    return RedirectToAction(nameof(Index));
                }
            }

            // Save leave request as Pending
            const string insertSql = @"
                INSERT INTO ProviderLeaveRequest
                (
                    ProviderID,
                    StartDate,
                    EndDate,
                    Reason,
                    Status,
                    RequestedAt
                )
                VALUES
                (
                    @ProviderID,
                    @StartDate,
                    @EndDate,
                    @Reason,
                    'Pending',
                    SYSDATETIME()
                );";

            using (var command = new SqlCommand(
                insertSql, (SqlConnection)connection))
            {
                command.Parameters.Add("@ProviderID", SqlDbType.Int)
                    .Value = providerId;

                command.Parameters.Add("@StartDate", SqlDbType.Date)
                    .Value = request.StartDate.Date;

                command.Parameters.Add("@EndDate", SqlDbType.Date)
                    .Value = request.EndDate.Date;

                command.Parameters.Add("@Reason", SqlDbType.NVarChar, 500)
                    .Value = request.Reason.Trim();

                await command.ExecuteNonQueryAsync();
            }

            TempData["Success"] =
                "Leave request submitted successfully. Please wait for Manager approval.";

            return RedirectToAction(nameof(Index));
        }
    }
}
