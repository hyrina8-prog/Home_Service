
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class ProviderAvailabilityController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public ProviderAvailabilityController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        // READ

        public async Task<IActionResult> Index()
        {
            var result = new List<ProviderAvailabilityViewModel>();
            var leaveDatesByProvider = new Dictionary<int, List<DateTime>>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
        SELECT
            0 AS AvailabilityID,
            p.ProviderID,
            u.FullName AS ProviderName,

            ISNULL(
                (
                    SELECT STRING_AGG(c.CategoryName, ', ')
                    FROM ProviderSkills ps
                    INNER JOIN Category c
                        ON ps.CategoryID = c.CategoryID
                    WHERE ps.ProviderID = p.ProviderID
                ), ''
            ) AS CategoryNames,

            ISNULL(schedule.WorkingDays, 'No Working Days') AS WorkingDays,

            ISNULL(schedule.StartTime, CAST('07:00' AS TIME)) AS StartTime,
            ISNULL(schedule.EndTime, CAST('17:00' AS TIME)) AS EndTime,

            CAST(ISNULL(schedule.IsAvailable, 1) AS BIT) AS IsAvailable,

            CASE
                WHEN EXISTS
                (
                    SELECT 1
                    FROM ProviderLeaveRequest lr
                    WHERE lr.ProviderID = p.ProviderID
                      AND lr.Status = 'Approved'
                      AND CAST(GETDATE() AS date)
                          BETWEEN CAST(lr.StartDate AS date)
                          AND CAST(lr.EndDate AS date)
                )
                THEN 'On Leave'

                WHEN ISNULL(schedule.IsAvailable, 1) = 1
                THEN 'Available'

                ELSE 'Unavailable'
            END AS AvailabilityStatus,

            (
                SELECT COUNT(*)
                FROM BookingAssignment ba
                INNER JOIN BookingService bs
                    ON ba.BookingServiceID = bs.BookingServiceID
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                WHERE ba.ProviderID = p.ProviderID
                  AND b.ScheduledDate >= @Today
                  AND b.ScheduledDate < @Tomorrow
            ) AS AssignedJobs

        FROM Provider p
        INNER JOIN [Users] u
            ON p.UserID = u.UserID
            AND u.IsActive = 1

        OUTER APPLY
        (
            SELECT
                MIN(StartTime) AS StartTime,
                MAX(EndTime) AS EndTime,
                MIN(CAST(IsAvailable AS INT)) AS IsAvailable,

                STRING_AGG(
                    CASE DayOfWeek
                        WHEN 1 THEN 'Monday'
                        WHEN 2 THEN 'Tuesday'
                        WHEN 3 THEN 'Wednesday'
                        WHEN 4 THEN 'Thursday'
                        WHEN 5 THEN 'Friday'
                    END,
                    ', '
                ) WITHIN GROUP (ORDER BY DayOfWeek) AS WorkingDays

            FROM ProviderAvailability
            WHERE ProviderID = p.ProviderID
              AND DayOfWeek BETWEEN 1 AND 5
        ) schedule

        ORDER BY u.FullName";

            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@Today", DateTime.Today);
                command.Parameters.AddWithValue("@Tomorrow", DateTime.Today.AddDays(1));

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    result.Add(new ProviderAvailabilityViewModel
                    {
                        AvailabilityID = reader.GetInt32(
                            reader.GetOrdinal("AvailabilityID")),

                        ProviderID = reader.GetInt32(
                            reader.GetOrdinal("ProviderID")),

                        ProviderName = reader.GetString(
                            reader.GetOrdinal("ProviderName")),

                        CategoryNames = reader.GetString(
                            reader.GetOrdinal("CategoryNames")),

                        WorkingDays = reader.GetString(
                            reader.GetOrdinal("WorkingDays")),

                        StartTime = reader.GetTimeSpan(
                            reader.GetOrdinal("StartTime")),

                        EndTime = reader.GetTimeSpan(
                            reader.GetOrdinal("EndTime")),

                        IsAvailable = reader.GetBoolean(
                            reader.GetOrdinal("IsAvailable")),

                        AvailabilityStatus = reader.GetString(
                            reader.GetOrdinal("AvailabilityStatus")),

                        AssignedJobs = reader.GetInt32(
                            reader.GetOrdinal("AssignedJobs"))
                    });
                }
            }

            // LOAD ALL APPROVED LEAVE DATES
            string leaveSql = @"
                SELECT
                    ProviderID,
                    CAST(StartDate AS date) AS StartDate,
                    CAST(EndDate AS date) AS EndDate
                FROM ProviderLeaveRequest
                WHERE Status = 'Approved'
                ORDER BY StartDate";

            using (var leaveCommand = new SqlCommand(leaveSql, connection))
            using (var leaveReader = await leaveCommand.ExecuteReaderAsync())
            {
                while (await leaveReader.ReadAsync())
                {
                    int providerId = leaveReader.GetInt32(
                        leaveReader.GetOrdinal("ProviderID"));

                    DateTime startDate = leaveReader.GetDateTime(
                        leaveReader.GetOrdinal("StartDate"));

                    DateTime endDate = leaveReader.GetDateTime(
                        leaveReader.GetOrdinal("EndDate"));

                    if (!leaveDatesByProvider.ContainsKey(providerId))
                    {
                        leaveDatesByProvider[providerId] = new List<DateTime>();
                    }

                    for (DateTime date = startDate;
                         date <= endDate;
                         date = date.AddDays(1))
                    {
                        leaveDatesByProvider[providerId].Add(date);
                    }
                }
            }

            // ASSIGN LEAVE DATES TO EACH PROVIDER
            foreach (var provider in result)
            {
                if (leaveDatesByProvider.TryGetValue(
                    provider.ProviderID, out var dates))
                {
                    provider.ApprovedLeaveDates = dates;
                }
            }

            return View(result);

           
        }


        // CREATE - GET
        public async Task<IActionResult> Create()
        {
            await LoadProvidersAsync();
            return View();
        }

        // CREATE - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            ProviderAvailability availability)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            if (availability.SelectedDays == null ||
               !availability.SelectedDays.Any())
            {
                ModelState.AddModelError(
                    "SelectedDays",
                    "Please select at least one working day.");
            }

            if (availability.SelectedDays != null &&
                availability.SelectedDays.Any(d => d < 1 || d > 5))
            {
                ModelState.AddModelError(
                    "SelectedDays",
                    "Invalid working day selected.");
            }

            if (!await ProviderExistsAsync(connection, availability.ProviderID))
            {
                ModelState.AddModelError(
                    "ProviderID",
                    "Please select a valid provider.");
            }

            if (availability.EndTime <= availability.StartTime)
            {
                ModelState.AddModelError(
                    "EndTime",
                    "End time must be later than start time.");
            }

            if (ModelState.IsValid)
            {
                string sql = @"
                    INSERT INTO ProviderAvailability
                    (
                        ProviderID,
                        DayOfWeek,
                        StartTime,
                        EndTime,
                        IsAvailable
                    )
                    VALUES
                    (
                        @ProviderID,
                        @DayOfWeek,
                        @StartTime,
                        @EndTime,
                        @IsAvailable
                    )";

                foreach (var day in availability.SelectedDays.Distinct())
                {
                    using var command = new SqlCommand(sql, connection);

                    command.Parameters.AddWithValue(
                        "@ProviderID", availability.ProviderID);

                    command.Parameters.AddWithValue(
                        "@DayOfWeek", day);

                    command.Parameters.AddWithValue(
                        "@StartTime", availability.StartTime);

                    command.Parameters.AddWithValue(
                        "@EndTime", availability.EndTime);

                    command.Parameters.AddWithValue(
                        "@IsAvailable", availability.IsAvailable);

                    await command.ExecuteNonQueryAsync();
                }

                TempData["Success"] =
                    "Provider schedule added successfully.";

                return RedirectToAction(nameof(Index));
            }

            await LoadProvidersAsync(availability.ProviderID);
            return View(availability);
        }

       

        // DELETE - GET
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
                SELECT
                    a.AvailabilityID,
                    a.ProviderID,
                    a.DayOfWeek,
                    a.StartTime,
                    a.EndTime,
                    a.IsAvailable,
                    u.FullName
                FROM ProviderAvailability a
                INNER JOIN Provider p
                    ON a.ProviderID = p.ProviderID
                INNER JOIN [Users] u
                    ON p.UserID = u.UserID
                WHERE a.AvailabilityID = @ID";

            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@ID", id.Value);

            using var reader = await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                return NotFound();

            var availability = new ProviderAvailability
            {
                AvailabilityID = reader.GetInt32(
                    reader.GetOrdinal("AvailabilityID")),

                ProviderID = reader.GetInt32(
                    reader.GetOrdinal("ProviderID")),

                DayOfWeek = reader.GetByte(
                    reader.GetOrdinal("DayOfWeek")),

                StartTime = reader.GetTimeSpan(
                    reader.GetOrdinal("StartTime")),

                EndTime = reader.GetTimeSpan(
                    reader.GetOrdinal("EndTime")),

                IsAvailable = reader.GetBoolean(
                    reader.GetOrdinal("IsAvailable")),

                Provider = new Provider
                {
                    ProviderID = reader.GetInt32(
                        reader.GetOrdinal("ProviderID")),

                    User = new User
                    {
                        FullName = reader.GetString(
                            reader.GetOrdinal("FullName"))
                    }
                }
            };

            return View(availability);
        }

        // DELETE - POST
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
                DELETE FROM ProviderAvailability
                WHERE AvailabilityID = @ID";

            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@ID", id);

            int rows = await command.ExecuteNonQueryAsync();

            if (rows > 0)
            {
                TempData["Success"] =
                    "Provider schedule deleted successfully.";
            }

            return RedirectToAction(nameof(Index));
        }

        // LOAD PROVIDER DROPDOWN
        private async Task LoadProvidersAsync(
            int? selectedProviderId = null)
        {
            var providers = new List<SelectListItem>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
                SELECT
                    p.ProviderID,
                    u.FullName
                FROM Provider p
                INNER JOIN [Users] u
                    ON p.UserID = u.UserID
                ORDER BY u.FullName";

            using var command = new SqlCommand(sql, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                int providerId = reader.GetInt32(
                    reader.GetOrdinal("ProviderID"));

                providers.Add(new SelectListItem
                {
                    Value = providerId.ToString(),

                    Text = reader.GetString(
                        reader.GetOrdinal("FullName")),

                    Selected = providerId == selectedProviderId
                });
            }

            ViewBag.ProviderList = providers;
        }

        // EDIT - GET
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
        SELECT
            p.ProviderID,
            u.FullName,
            ISNULL(MIN(a.StartTime), CAST('07:00' AS TIME)) AS StartTime,
            ISNULL(MAX(a.EndTime), CAST('17:00' AS TIME)) AS EndTime,
            ISNULL(MIN(CAST(a.IsAvailable AS INT)), 1) AS IsAvailable
        FROM Provider p
        INNER JOIN [Users] u ON p.UserID = u.UserID
        LEFT JOIN ProviderAvailability a
            ON p.ProviderID = a.ProviderID
            AND a.DayOfWeek BETWEEN 1 AND 5
        WHERE p.ProviderID = @ProviderID
        GROUP BY p.ProviderID, u.FullName";

            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@ProviderID", id.Value);

            using var reader = await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                return NotFound();

            var availability = new ProviderAvailability
            {
                ProviderID = reader.GetInt32(reader.GetOrdinal("ProviderID")),
                StartTime = reader.GetTimeSpan(reader.GetOrdinal("StartTime")),
                EndTime = reader.GetTimeSpan(reader.GetOrdinal("EndTime")),
                IsAvailable = Convert.ToBoolean(
                    reader.GetInt32(reader.GetOrdinal("IsAvailable")))
            };

            availability.SelectedDays = new List<byte> { 1, 2, 3, 4, 5 };

            ViewBag.ProviderName = reader.GetString(
                reader.GetOrdinal("FullName"));

            return View(availability);
        }

        // EDIT - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            ProviderAvailability availability)
        {
            if (id != availability.ProviderID)
                return NotFound();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            if (availability.SelectedDays == null ||
                !availability.SelectedDays.Any())
            {
                ModelState.AddModelError(
                    "SelectedDays",
                    "Please select at least one working day.");
            }

            if (availability.SelectedDays != null &&
                availability.SelectedDays.Any(d => d < 1 || d > 5))
            {
                ModelState.AddModelError(
                    "SelectedDays",
                    "Invalid working day selected.");
            }

            if (availability.EndTime <= availability.StartTime)
            {
                ModelState.AddModelError(
                    "EndTime",
                    "End time must be later than start time.");
            }

            if (!await ProviderExistsAsync(connection, id))
                return NotFound();

            if (!ModelState.IsValid)
            {
                return View(availability);
            }

            using var transaction = connection.BeginTransaction();

            try
            {
                // Remove old Monday-Friday schedules
                string deleteSql = @"
            DELETE FROM ProviderAvailability
            WHERE ProviderID = @ProviderID
              AND DayOfWeek BETWEEN 1 AND 5";

                using (var deleteCommand = new SqlCommand(
                    deleteSql, connection, transaction))
                {
                    deleteCommand.Parameters.AddWithValue("@ProviderID", id);
                    await deleteCommand.ExecuteNonQueryAsync();
                }

                // Insert selected working days
                string insertSql = @"
            INSERT INTO ProviderAvailability
            (ProviderID, DayOfWeek, StartTime, EndTime, IsAvailable)
            VALUES
            (@ProviderID, @DayOfWeek, @StartTime, @EndTime, @IsAvailable)";

                foreach (var day in availability.SelectedDays.Distinct())
                {
                    using var insertCommand = new SqlCommand(
                        insertSql, connection, transaction);

                    insertCommand.Parameters.AddWithValue("@ProviderID", id);
                    insertCommand.Parameters.AddWithValue("@DayOfWeek", day);
                    insertCommand.Parameters.AddWithValue("@StartTime", availability.StartTime);
                    insertCommand.Parameters.AddWithValue("@EndTime", availability.EndTime);
                    insertCommand.Parameters.AddWithValue("@IsAvailable", availability.IsAvailable);

                    await insertCommand.ExecuteNonQueryAsync();
                }

                transaction.Commit();

                TempData["Success"] =
                    "Provider working schedule updated successfully.";

                return RedirectToAction(nameof(Index));
            }
            catch
            {
                transaction.Rollback();
                ModelState.AddModelError("", "Unable to update schedule.");
                return View(availability);
            }
        }

        // VALIDATION
        private void ValidateAvailability(
            ProviderAvailability availability)
        {
            if (availability.DayOfWeek < 1 ||
                availability.DayOfWeek > 7)
            {
                ModelState.AddModelError(
                    "DayOfWeek",
                    "Please select a valid working day.");
            }

            if (availability.EndTime <= availability.StartTime)
            {
                ModelState.AddModelError(
                    "EndTime",
                    "End time must be later than start time.");
            }
        }

        // ADD SQL PARAMETERS
        private static void AddAvailabilityParameters(
            SqlCommand command,
            ProviderAvailability availability)
        {
            command.Parameters.AddWithValue(
                "@ProviderID", availability.ProviderID);

            command.Parameters.AddWithValue(
                "@DayOfWeek", availability.DayOfWeek);

            command.Parameters.AddWithValue(
                "@StartTime", availability.StartTime);

            command.Parameters.AddWithValue(
                "@EndTime", availability.EndTime);

            command.Parameters.AddWithValue(
                "@IsAvailable", availability.IsAvailable);
        }

        // CHECK PROVIDER
        private static async Task<bool> ProviderExistsAsync(
            SqlConnection connection,
            int providerId)
        {
            string sql = @"
                SELECT COUNT(1)
                FROM Provider
                WHERE ProviderID = @ProviderID";

            using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue(
                "@ProviderID", providerId);

            var result = await command.ExecuteScalarAsync();

            return Convert.ToInt32(result) > 0;
        }

        // GET AVAILABILITY USING FACTORY
        private async Task<ProviderAvailability?> GetAvailabilityAsync(
            int id)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            return await GetAvailabilityAsync(id, connection);
        }

        // GET AVAILABILITY USING EXISTING CONNECTION
        private static async Task<ProviderAvailability?> GetAvailabilityAsync(
            int id,
            SqlConnection connection)
        {
            string sql = @"
                SELECT
                    AvailabilityID,
                    ProviderID,
                    DayOfWeek,
                    StartTime,
                    EndTime,
                    IsAvailable
                FROM ProviderAvailability
                WHERE AvailabilityID = @ID";

            using var command = new SqlCommand(sql, connection);

            command.Parameters.AddWithValue("@ID", id);

            using var reader = await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                return null;

            return new ProviderAvailability
            {
                AvailabilityID = reader.GetInt32(
                    reader.GetOrdinal("AvailabilityID")),

                ProviderID = reader.GetInt32(
                    reader.GetOrdinal("ProviderID")),

                DayOfWeek = reader.GetByte(
                    reader.GetOrdinal("DayOfWeek")),

                StartTime = reader.GetTimeSpan(
                    reader.GetOrdinal("StartTime")),

                EndTime = reader.GetTimeSpan(
                    reader.GetOrdinal("EndTime")),

                IsAvailable = reader.GetBoolean(
                    reader.GetOrdinal("IsAvailable"))
            };
        }
    }
}
