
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
                    u.FullName AS ProviderName,

                    (
                        SELECT STRING_AGG(c.CategoryName, ', ')
                        FROM ProviderSkills ps
                        INNER JOIN Category c
                            ON ps.CategoryID = c.CategoryID
                        WHERE ps.ProviderID = a.ProviderID
                    ) AS CategoryNames,

                    (
                        SELECT COUNT(*)
                        FROM BookingAssignment ba
                        INNER JOIN BookingService bs
                            ON ba.BookingServiceID = bs.BookingServiceID
                        INNER JOIN Booking b
                            ON bs.BookingID = b.BookingID
                        WHERE ba.ProviderID = a.ProviderID
                          AND b.ScheduledDate >= @Today
                          AND b.ScheduledDate < @Tomorrow
                    ) AS AssignedJobs

                FROM ProviderAvailability a
                INNER JOIN Provider p
                    ON a.ProviderID = p.ProviderID
                INNER JOIN [Users] u
                    ON p.UserID = u.UserID

                ORDER BY u.FullName, a.DayOfWeek, a.StartTime";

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

                        ProviderName = reader.IsDBNull(
                            reader.GetOrdinal("ProviderName"))
                            ? "Unknown Provider"
                            : reader.GetString(
                                reader.GetOrdinal("ProviderName")),

                        CategoryNames = reader.IsDBNull(
                            reader.GetOrdinal("CategoryNames"))
                            ? string.Empty
                            : reader.GetString(
                                reader.GetOrdinal("CategoryNames")),

                        DayOfWeek = reader.GetByte(
                            reader.GetOrdinal("DayOfWeek")),

                        StartTime = reader.GetTimeSpan(
                            reader.GetOrdinal("StartTime")),

                        EndTime = reader.GetTimeSpan(
                            reader.GetOrdinal("EndTime")),

                        IsAvailable = reader.GetBoolean(
                            reader.GetOrdinal("IsAvailable")),

                        AssignedJobs = reader.GetInt32(
                            reader.GetOrdinal("AssignedJobs"))
                    });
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

            if (!await ProviderExistsAsync(connection, availability.ProviderID))
            {
                ModelState.AddModelError(
                    "ProviderID",
                    "Please select a valid provider.");
            }

            ValidateAvailability(availability);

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

                using var command = new SqlCommand(sql, connection);
                AddAvailabilityParameters(command, availability);

                await command.ExecuteNonQueryAsync();

                TempData["Success"] =
                    "Provider schedule added successfully.";

                return RedirectToAction(nameof(Index));
            }

            await LoadProvidersAsync(availability.ProviderID);
            return View(availability);
        }

        // EDIT - GET
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var availability = await GetAvailabilityAsync(id.Value);

            if (availability == null)
                return NotFound();

            await LoadProvidersAsync(availability.ProviderID);

            return View(availability);
        }

        // EDIT - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            ProviderAvailability availability)
        {
            if (id != availability.AvailabilityID)
                return NotFound();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            var existing = await GetAvailabilityAsync(id, connection);

            if (existing == null)
                return NotFound();

            if (!await ProviderExistsAsync(connection, availability.ProviderID))
            {
                ModelState.AddModelError(
                    "ProviderID",
                    "Please select a valid provider.");
            }

            ValidateAvailability(availability);

            if (ModelState.IsValid)
            {
                string sql = @"
                    UPDATE ProviderAvailability
                    SET
                        ProviderID = @ProviderID,
                        DayOfWeek = @DayOfWeek,
                        StartTime = @StartTime,
                        EndTime = @EndTime,
                        IsAvailable = @IsAvailable
                    WHERE AvailabilityID = @AvailabilityID";

                using var command = new SqlCommand(sql, connection);

                AddAvailabilityParameters(command, availability);

                command.Parameters.AddWithValue(
                    "@AvailabilityID", id);

                await command.ExecuteNonQueryAsync();

                TempData["Success"] =
                    "Provider schedule updated successfully.";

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

        // EDIT MODAL - GET
        [HttpGet]
        public async Task<IActionResult> EditModal(int id)
        {
            var availability = await GetAvailabilityAsync(id);

            if (availability == null)
                return NotFound();

            await LoadProvidersAsync(availability.ProviderID);

            return PartialView("_EditModal", availability);
        }

        // EDIT MODAL - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditModal(
            int id,
            ProviderAvailability availability)
        {
            if (id != availability.AvailabilityID)
                return NotFound();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            var existing = await GetAvailabilityAsync(id, connection);

            if (existing == null)
                return NotFound();

            if (!await ProviderExistsAsync(connection, availability.ProviderID))
            {
                ModelState.AddModelError(
                    "ProviderID",
                    "Please select a valid provider.");
            }

            ValidateAvailability(availability);

            if (!ModelState.IsValid)
            {
                await LoadProvidersAsync(availability.ProviderID);

                return PartialView("_EditModal", availability);
            }

            string sql = @"
                UPDATE ProviderAvailability
                SET
                    ProviderID = @ProviderID,
                    DayOfWeek = @DayOfWeek,
                    StartTime = @StartTime,
                    EndTime = @EndTime,
                    IsAvailable = @IsAvailable
                WHERE AvailabilityID = @AvailabilityID";

            using var command = new SqlCommand(sql, connection);

            AddAvailabilityParameters(command, availability);

            command.Parameters.AddWithValue(
                "@AvailabilityID", id);

            await command.ExecuteNonQueryAsync();

            return Json(new
            {
                success = true,
                message = "Provider schedule updated successfully."
            });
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
