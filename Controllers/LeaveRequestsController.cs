
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Manager")]
    public class LeaveRequestsController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public LeaveRequestsController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        public async Task<IActionResult> Index()
        {
            var requests = new List<ProviderLeaveRequest>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
                SELECT
                    lr.LeaveRequestID,
                    lr.ProviderID,
                    lr.StartDate,
                    lr.EndDate,
                    lr.Reason,
                    lr.Status AS LeaveStatus,
                    lr.ManagerNote,
                    lr.RequestedAt,
                    lr.ReviewedAt,

                    p.ProviderID AS P_ProviderID,
                    p.UserID AS ProviderUserID,
                    p.Description AS ProviderDescription,
                    p.Status AS ProviderStatus,

                    u.UserID AS U_UserID,
                    u.FullName,
                    u.Email,
                    u.Phone,
                    u.Role,
                    u.IsActive,
                    u.CreatedAt

                FROM ProviderLeaveRequest lr

                LEFT JOIN Provider p
                    ON lr.ProviderID = p.ProviderID

                LEFT JOIN [Users] u
                    ON p.UserID = u.UserID

                ORDER BY lr.RequestedAt DESC";

            using var command = new SqlCommand(sql, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var request = new ProviderLeaveRequest
                {
                    LeaveRequestID = reader.GetInt32(
                        reader.GetOrdinal("LeaveRequestID")),

                    ProviderID = reader.GetInt32(
                        reader.GetOrdinal("ProviderID")),

                    StartDate = reader.GetDateTime(
                        reader.GetOrdinal("StartDate")),

                    EndDate = reader.GetDateTime(
                        reader.GetOrdinal("EndDate")),

                    Reason = reader.GetString(
                        reader.GetOrdinal("Reason")),

                    Status = reader.GetString(
                        reader.GetOrdinal("LeaveStatus")),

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
                };

                // Provider
                if (!reader.IsDBNull(
                    reader.GetOrdinal("P_ProviderID")))
                {
                    var provider = new Provider
                    {
                        ProviderID = reader.GetInt32(
                            reader.GetOrdinal("P_ProviderID")),

                        UserID = reader.GetInt32(
                            reader.GetOrdinal("ProviderUserID")),

                        Description = reader.IsDBNull(
                            reader.GetOrdinal("ProviderDescription"))
                            ? null
                            : reader.GetString(
                                reader.GetOrdinal("ProviderDescription")),

                        Status = reader.GetString(
                            reader.GetOrdinal("ProviderStatus"))
                    };

                    // Provider User
                    if (!reader.IsDBNull(
                        reader.GetOrdinal("U_UserID")))
                    {
                        provider.User = new User
                        {
                            UserID = reader.GetInt32(
                                reader.GetOrdinal("U_UserID")),

                            FullName = reader.GetString(
                                reader.GetOrdinal("FullName")),

                            Email = reader.GetString(
                                reader.GetOrdinal("Email")),

                            Phone = reader.IsDBNull(
                                reader.GetOrdinal("Phone"))
                                ? null
                                : reader.GetString(
                                    reader.GetOrdinal("Phone")),

                            Role = reader.GetString(
                                reader.GetOrdinal("Role")),

                            IsActive = reader.GetBoolean(
                                reader.GetOrdinal("IsActive")),

                            CreatedAt = reader.GetDateTime(
                                reader.GetOrdinal("CreatedAt"))
                        };
                    }

                    request.Provider = provider;
                }

                requests.Add(request);
            }

            return View(requests);
        }


        // APPROVE LEAVE REQUEST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(
            int id,
            string? managerNote)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
        UPDATE ProviderLeaveRequest
        SET
            Status = 'Approved',
            ManagerNote = @ManagerNote,
            ReviewedAt = GETDATE()
        WHERE LeaveRequestID = @ID
          AND Status = 'Pending'";

            using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue("@ID", id);
            command.Parameters.AddWithValue(
                "@ManagerNote",
                string.IsNullOrWhiteSpace(managerNote)
                    ? DBNull.Value
                    : managerNote.Trim());

            int rows = await command.ExecuteNonQueryAsync();

            if (rows > 0)
            {
                TempData["Success"] = "Leave request approved successfully.";
            }
            else
            {
                TempData["Error"] =
                    "Leave request not found or already reviewed.";
            }

            return RedirectToAction(nameof(Index));
        }


        // REJECT LEAVE REQUEST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(
            int id,
            string? managerNote)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
        UPDATE ProviderLeaveRequest
        SET
            Status = 'Rejected',
            ManagerNote = @ManagerNote,
            ReviewedAt = GETDATE()
        WHERE LeaveRequestID = @ID
          AND Status = 'Pending'";

            using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue("@ID", id);
            command.Parameters.AddWithValue(
                "@ManagerNote",
                string.IsNullOrWhiteSpace(managerNote)
                    ? DBNull.Value
                    : managerNote.Trim());

            int rows = await command.ExecuteNonQueryAsync();

            if (rows > 0)
            {
                TempData["Success"] = "Leave request rejected successfully.";
            }
            else
            {
                TempData["Error"] =
                    "Leave request not found or already reviewed.";
            }

            return RedirectToAction(nameof(Index));
        }

    }
}
