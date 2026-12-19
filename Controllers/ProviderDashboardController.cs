
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Security.Claims;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Provider")]
    public class ProviderDashboardController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public ProviderDashboardController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        public async Task<IActionResult> Index()
        {
            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
            {
                return Unauthorized();
            }

            var model = new ProviderDashboardViewModel();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            // 1. Get Provider information using logged-in UserID
            const string providerSql = @"
                SELECT
                    p.ProviderID,
                    u.FullName
                FROM Provider p
                INNER JOIN Users u ON p.UserID = u.UserID
                WHERE p.UserID = @UserID;";

            int providerId;

            using (var command = new SqlCommand(providerSql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@UserID", userId);

                using var reader = await command.ExecuteReaderAsync();

                if (!await reader.ReadAsync())
                {
                    return NotFound("Provider profile was not found.");
                }

                providerId = reader.GetInt32(reader.GetOrdinal("ProviderID"));
                model.ProviderName = reader["FullName"]?.ToString() ?? "";
            }

            // 2. Get dashboard summary
            const string summarySql = @"
                SELECT
                    COUNT(DISTINCT ba.BookingServiceID) AS TodaysJobs,

                    SUM(CASE
                        WHEN LOWER(LTRIM(RTRIM(ISNULL(ba.Status, '')))) = 'in progress'
                        THEN 1 ELSE 0
                    END) AS InProgress,

                    SUM(CASE
                        WHEN LOWER(LTRIM(RTRIM(ISNULL(ba.Status, '')))) = 'completed'
                        THEN 1 ELSE 0
                    END) AS Completed,

                    SUM(CASE
                        WHEN LOWER(LTRIM(RTRIM(ISNULL(ba.Status, '')))) = 'assigned'
                        THEN 1 ELSE 0
                    END) AS PendingJobs

                FROM BookingAssignment ba
                INNER JOIN BookingService bs
                    ON ba.BookingServiceID = bs.BookingServiceID
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                WHERE ba.ProviderID = @ProviderID;";

            using (var command = new SqlCommand(summarySql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    model.TodaysJobs = reader["TodaysJobs"] == DBNull.Value
                        ? 0 : Convert.ToInt32(reader["TodaysJobs"]);

                    model.InProgress = reader["InProgress"] == DBNull.Value
                        ? 0 : Convert.ToInt32(reader["InProgress"]);

                    model.Completed = reader["Completed"] == DBNull.Value
                        ? 0 : Convert.ToInt32(reader["Completed"]);

                    model.PendingJobs = reader["PendingJobs"] == DBNull.Value
                        ? 0 : Convert.ToInt32(reader["PendingJobs"]);
                }
            }

            // 3. Get today's jobs

            const string jobsSql = @"
            SELECT
                ba.AssignmentID,
                b.BookingID,
                s.ServiceName,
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
            ORDER BY b.ScheduledDate, b.ScheduledTime;";


            using (var command = new SqlCommand(jobsSql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    model.TodaysJobList.Add(new ProviderJobViewModel
                    {
                        AssignmentID = Convert.ToInt32(reader["AssignmentID"]),
                        BookingID = Convert.ToInt32(reader["BookingID"]),
                        ServiceName = reader["ServiceName"]?.ToString() ?? "",
                        CustomerName = reader["CustomerName"]?.ToString() ?? "",
                        ScheduledDate = Convert.ToDateTime(reader["ScheduledDate"]),
                        ScheduledTime = (TimeSpan)reader["ScheduledTime"],
                        Address = reader["Address"]?.ToString() ?? "",
                        Status = reader["Status"]?.ToString() ?? ""
                    });
                }
            }

            // 4. Get the next upcoming assigned job
            const string upcomingSql = @"
                SELECT TOP 1
                    ba.AssignmentID,
                    b.BookingID,
                    s.ServiceName,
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
                  AND b.ScheduledDate >= CAST(GETDATE() AS date)
                  AND LOWER(LTRIM(RTRIM(ISNULL(ba.Status, '')))) <> 'completed'
                  AND LOWER(LTRIM(RTRIM(ISNULL(ba.Status, '')))) <> 'cancelled'
                ORDER BY b.ScheduledDate, b.ScheduledTime;";

            using (var command = new SqlCommand(upcomingSql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    model.UpcomingJob = new ProviderJobViewModel
                    {
                        AssignmentID = Convert.ToInt32(reader["AssignmentID"]),
                        BookingID = Convert.ToInt32(reader["BookingID"]),
                        ServiceName = reader["ServiceName"]?.ToString() ?? "",
                        CustomerName = reader["CustomerName"]?.ToString() ?? "",
                        ScheduledDate = Convert.ToDateTime(reader["ScheduledDate"]),
                        ScheduledTime = (TimeSpan)reader["ScheduledTime"],
                        Address = reader["Address"]?.ToString() ?? "",
                        Status = reader["Status"]?.ToString() ?? ""
                    };
                }
            }


            // 5. Get provider availability schedule
            const string availabilitySql = @"
                SELECT
                    DayOfWeek,
                    StartTime,
                    EndTime,
                    IsAvailable
                FROM ProviderAvailability
                WHERE ProviderID = @ProviderID
                ORDER BY DayOfWeek;";

            using (var command = new SqlCommand(availabilitySql, (SqlConnection)connection))
            {
                command.Parameters.AddWithValue("@ProviderID", providerId);

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    byte dayOfWeek = Convert.ToByte(reader["DayOfWeek"]);

                    model.Availability.Add(new ProviderAvailabilityViewModel
                    {
                        DayOfWeek = dayOfWeek,
                        StartTime = (TimeSpan)reader["StartTime"],
                        EndTime = (TimeSpan)reader["EndTime"],
                        IsAvailable = Convert.ToBoolean(reader["IsAvailable"])
                    });
                }
            }


            return View(model);
        }
    }
}
