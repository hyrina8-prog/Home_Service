
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class AssignProvidersController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public AssignProvidersController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        // Show booking services and available providers
        public async Task<IActionResult> Index()
        {
            var bookingServices = new List<BookingService>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            // 1. Get Booking Services with Booking, Customer,
            // Customer User, Service and Category
            string bookingSql = @"
                SELECT
                    bs.BookingServiceID,
                    bs.BookingID,
                    bs.ServiceID,
                    bs.PriceAtBooking,

                    b.BookingDate,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    b.Notes,
                    b.Status AS BookingStatus,
                    b.CustomerID,

                    c.CustomerID AS C_CustomerID,
                    c.UserID AS C_UserID,
                    c.Address AS CustomerAddress,

                    cu.UserID AS CU_UserID,
                    cu.FullName AS CustomerFullName,
                    cu.Email AS CustomerEmail,
                    cu.Phone AS CustomerPhone,
                    cu.Role AS CustomerRole,
                    cu.IsActive AS CustomerIsActive,
                    cu.CreatedAt AS CustomerCreatedAt,

                    s.ServiceID AS S_ServiceID,
                    s.CategoryID,
                    s.ServiceName,
                    s.Description AS ServiceDescription,
                    s.Price AS ServicePrice,
                    s.EstimatedDurationMinutes,
                    s.IsActive AS ServiceIsActive,

                    cat.CategoryID AS C_CategoryID,
                    cat.CategoryName,
                    cat.Description AS CategoryDescription,
                    cat.IsActive AS CategoryIsActive

                FROM BookingService bs
                LEFT JOIN Booking b
                    ON bs.BookingID = b.BookingID
                LEFT JOIN Customer c
                    ON b.CustomerID = c.CustomerID
                LEFT JOIN [Users] cu
                    ON c.UserID = cu.UserID
                LEFT JOIN [Service] s
                    ON bs.ServiceID = s.ServiceID
                LEFT JOIN Category cat
                    ON s.CategoryID = cat.CategoryID

                ORDER BY b.BookingDate DESC";

            using (var command = new SqlCommand(bookingSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var bookingService = new BookingService
                    {
                        BookingServiceID = reader.GetInt32(
                            reader.GetOrdinal("BookingServiceID")),

                        BookingID = reader.GetInt32(
                            reader.GetOrdinal("BookingID")),

                        ServiceID = reader.GetInt32(
                            reader.GetOrdinal("ServiceID")),

                        PriceAtBooking = reader.GetDecimal(
                            reader.GetOrdinal("PriceAtBooking"))
                    };

                    // Booking
                    if (!reader.IsDBNull(reader.GetOrdinal("BookingDate")))
                    {
                        var booking = new Booking
                        {
                            BookingID = bookingService.BookingID,
                            BookingDate = reader.GetDateTime(
                                reader.GetOrdinal("BookingDate")),
                            ScheduledDate = reader.GetDateTime(
                                reader.GetOrdinal("ScheduledDate")),
                            ScheduledTime = reader.GetTimeSpan(
                                reader.GetOrdinal("ScheduledTime")),
                            Address = reader.GetString(
                                reader.GetOrdinal("Address")),
                            Notes = reader.IsDBNull(reader.GetOrdinal("Notes"))
                                ? null
                                : reader.GetString(reader.GetOrdinal("Notes")),
                            Status = reader.GetString(
                                reader.GetOrdinal("BookingStatus")),
                            CustomerID = reader.GetInt32(
                                reader.GetOrdinal("CustomerID"))
                        };

                        // Customer and Customer User
                        if (!reader.IsDBNull(reader.GetOrdinal("C_CustomerID")))
                        {
                            var customer = new Customer
                            {
                                CustomerID = reader.GetInt32(
                                    reader.GetOrdinal("C_CustomerID")),
                                UserID = reader.GetInt32(
                                    reader.GetOrdinal("C_UserID")),
                                Address = reader.IsDBNull(
                                    reader.GetOrdinal("CustomerAddress"))
                                    ? null
                                    : reader.GetString(
                                        reader.GetOrdinal("CustomerAddress"))
                            };

                            if (!reader.IsDBNull(reader.GetOrdinal("CU_UserID")))
                            {
                                customer.User = new User
                                {
                                    UserID = reader.GetInt32(
                                        reader.GetOrdinal("CU_UserID")),
                                    FullName = reader.GetString(
                                        reader.GetOrdinal("CustomerFullName")),
                                    Email = reader.GetString(
                                        reader.GetOrdinal("CustomerEmail")),
                                    Phone = reader.IsDBNull(
                                        reader.GetOrdinal("CustomerPhone"))
                                        ? null
                                        : reader.GetString(
                                            reader.GetOrdinal("CustomerPhone")),
                                    Role = reader.GetString(
                                        reader.GetOrdinal("CustomerRole")),
                                    IsActive = reader.GetBoolean(
                                        reader.GetOrdinal("CustomerIsActive")),
                                    CreatedAt = reader.GetDateTime(
                                        reader.GetOrdinal("CustomerCreatedAt"))
                                };
                            }

                            booking.Customer = customer;
                        }

                        bookingService.Booking = booking;
                    }

                    // Service and Category
                    if (!reader.IsDBNull(reader.GetOrdinal("S_ServiceID")))
                    {
                        var service = new Service
                        {
                            ServiceID = reader.GetInt32(
                                reader.GetOrdinal("S_ServiceID")),
                            CategoryID = reader.GetInt32(
                                reader.GetOrdinal("CategoryID")),
                            ServiceName = reader.GetString(
                                reader.GetOrdinal("ServiceName")),
                            Description = reader.IsDBNull(
                                reader.GetOrdinal("ServiceDescription"))
                                ? null
                                : reader.GetString(
                                    reader.GetOrdinal("ServiceDescription")),
                            Price = reader.GetDecimal(
                                reader.GetOrdinal("ServicePrice")),
                            EstimatedDurationMinutes = reader.IsDBNull(
                                reader.GetOrdinal("EstimatedDurationMinutes"))
                                ? null
                                : reader.GetInt32(
                                    reader.GetOrdinal("EstimatedDurationMinutes")),
                            IsActive = reader.GetBoolean(
                                reader.GetOrdinal("ServiceIsActive"))
                        };

                        if (!reader.IsDBNull(reader.GetOrdinal("C_CategoryID")))
                        {
                            service.Category = new Category
                            {
                                CategoryID = reader.GetInt32(
                                    reader.GetOrdinal("C_CategoryID")),
                                CategoryName = reader.GetString(
                                    reader.GetOrdinal("CategoryName")),
                                Description = reader.IsDBNull(
                                    reader.GetOrdinal("CategoryDescription"))
                                    ? null
                                    : reader.GetString(
                                        reader.GetOrdinal("CategoryDescription")),
                                IsActive = reader.GetBoolean(
                                    reader.GetOrdinal("CategoryIsActive"))
                            };
                        }

                        bookingService.Service = service;
                    }

                    bookingServices.Add(bookingService);
                }
            }

            // 2. Get Booking Assignments with Provider and User
            string assignmentSql = @"
                SELECT
                    ba.AssignmentID,
                    ba.BookingServiceID,
                    ba.ProviderID,
                    ba.AssignedAt,
                    ba.Status,
                    ba.AssignedBy,
                    ba.ConfirmedAt,

                    p.ProviderID AS P_ProviderID,
                    p.UserID AS P_UserID,
                    p.Description AS ProviderDescription,
                    p.Status AS ProviderStatus,

                    u.UserID AS U_UserID,
                    u.FullName AS ProviderFullName,
                    u.Email AS ProviderEmail,
                    u.Phone AS ProviderPhone,
                    u.Role AS ProviderRole,
                    u.IsActive AS ProviderIsActive,
                    u.CreatedAt AS ProviderCreatedAt

                FROM BookingAssignment ba
                LEFT JOIN Provider p
                    ON ba.ProviderID = p.ProviderID
                LEFT JOIN [Users] u
                    ON p.UserID = u.UserID";

            using (var command = new SqlCommand(assignmentSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    int bookingServiceID = reader.GetInt32(
                        reader.GetOrdinal("BookingServiceID"));

                    var bookingService = bookingServices.FirstOrDefault(
                        bs => bs.BookingServiceID == bookingServiceID);

                    if (bookingService == null)
                        continue;

                    var assignment = new BookingAssignment
                    {
                        AssignmentID = reader.GetInt32(
                            reader.GetOrdinal("AssignmentID")),
                        BookingServiceID = bookingServiceID,
                        ProviderID = reader.GetInt32(
                            reader.GetOrdinal("ProviderID")),
                        AssignedAt = reader.GetDateTime(
                            reader.GetOrdinal("AssignedAt")),
                        Status = reader.GetString(
                            reader.GetOrdinal("Status")),
                        AssignedBy = reader.IsDBNull(
                            reader.GetOrdinal("AssignedBy"))
                            ? null
                            : reader.GetInt32(
                                reader.GetOrdinal("AssignedBy")),
                        ConfirmedAt = reader.IsDBNull(
                            reader.GetOrdinal("ConfirmedAt"))
                            ? null
                            : reader.GetDateTime(
                                reader.GetOrdinal("ConfirmedAt"))
                    };

                    if (!reader.IsDBNull(reader.GetOrdinal("P_ProviderID")))
                    {
                        var provider = new Provider
                        {
                            ProviderID = reader.GetInt32(
                                reader.GetOrdinal("P_ProviderID")),
                            UserID = reader.GetInt32(
                                reader.GetOrdinal("P_UserID")),
                            Description = reader.IsDBNull(
                                reader.GetOrdinal("ProviderDescription"))
                                ? null
                                : reader.GetString(
                                    reader.GetOrdinal("ProviderDescription")),
                            Status = reader.GetString(
                                reader.GetOrdinal("ProviderStatus"))
                        };

                        if (!reader.IsDBNull(reader.GetOrdinal("U_UserID")))
                        {
                            provider.User = new User
                            {
                                UserID = reader.GetInt32(
                                    reader.GetOrdinal("U_UserID")),
                                FullName = reader.GetString(
                                    reader.GetOrdinal("ProviderFullName")),
                                Email = reader.GetString(
                                    reader.GetOrdinal("ProviderEmail")),
                                Phone = reader.IsDBNull(
                                    reader.GetOrdinal("ProviderPhone"))
                                    ? null
                                    : reader.GetString(
                                        reader.GetOrdinal("ProviderPhone")),
                                Role = reader.GetString(
                                    reader.GetOrdinal("ProviderRole")),
                                IsActive = reader.GetBoolean(
                                    reader.GetOrdinal("ProviderIsActive")),
                                CreatedAt = reader.GetDateTime(
                                    reader.GetOrdinal("ProviderCreatedAt"))
                            };
                        }

                        assignment.Provider = provider;
                    }

                    bookingService.BookingAssignments.Add(assignment);
                }
            }

            // 3. Get Available Providers
            var providers = new List<Provider>();

            string providerSql = @"
                SELECT
                    p.ProviderID,
                    p.UserID,
                    p.Description,
                    p.Status,

                    u.FullName,
                    u.Email,
                    u.Phone,
                    u.Role,
                    u.IsActive,
                    u.CreatedAt

                FROM Provider p
                INNER JOIN [Users] u
                    ON p.UserID = u.UserID
                WHERE p.Status = @Status";

            using (var command = new SqlCommand(providerSql, connection))
            {
                command.Parameters.AddWithValue("@Status", "Available");

                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        providers.Add(new Provider
                        {
                            ProviderID = reader.GetInt32(
                                reader.GetOrdinal("ProviderID")),
                            UserID = reader.GetInt32(
                                reader.GetOrdinal("UserID")),
                            Description = reader.IsDBNull(
                                reader.GetOrdinal("Description"))
                                ? null
                                : reader.GetString(
                                    reader.GetOrdinal("Description")),
                            Status = reader.GetString(
                                reader.GetOrdinal("Status")),

                            User = new User
                            {
                                UserID = reader.GetInt32(
                                    reader.GetOrdinal("UserID")),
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
                            }
                        });
                    }
                }
            }

            ViewBag.Providers = providers;

            return View(bookingServices);
        }

        // Assign a provider to a booking service
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Assign(
            int bookingServiceID,
            int providerID)
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            using var transaction = (SqlTransaction)
                await connection.BeginTransactionAsync();

            try
            {
                // Check BookingService
                string bookingSql = @"
                    SELECT COUNT(1)
                    FROM BookingService
                    WHERE BookingServiceID = @BookingServiceID";

                using (var command = new SqlCommand(
                    bookingSql, connection, transaction))
                {
                    command.Parameters.AddWithValue(
                        "@BookingServiceID", bookingServiceID);

                    int exists = Convert.ToInt32(
                        await command.ExecuteScalarAsync());

                    if (exists == 0)
                    {
                        await transaction.RollbackAsync();
                        return NotFound();
                    }
                }

                // Check Provider availability
                string providerSql = @"
                    SELECT COUNT(1)
                    FROM Provider
                    WHERE ProviderID = @ProviderID
                    AND Status = @Status";

                using (var command = new SqlCommand(
                    providerSql, connection, transaction))
                {
                    command.Parameters.AddWithValue("@ProviderID", providerID);
                    command.Parameters.AddWithValue("@Status", "Available");

                    int exists = Convert.ToInt32(
                        await command.ExecuteScalarAsync());

                    if (exists == 0)
                    {
                        await transaction.RollbackAsync();

                        TempData["Error"] =
                            "Selected provider is not available.";

                        return RedirectToAction(nameof(Index));
                    }
                }

                // Insert or Update BookingAssignment
                string assignmentSql = @"
                    IF EXISTS (
                        SELECT 1
                        FROM BookingAssignment
                        WHERE BookingServiceID = @BookingServiceID
                    )
                    BEGIN
                        UPDATE BookingAssignment
                        SET
                            ProviderID = @ProviderID,
                            AssignedAt = @AssignedAt,
                            Status = @AssignmentStatus,
                            ConfirmedAt = NULL
                        WHERE BookingServiceID = @BookingServiceID
                    END
                    ELSE
                    BEGIN
                        INSERT INTO BookingAssignment
                        (
                            BookingServiceID,
                            ProviderID,
                            AssignedAt,
                            Status
                        )
                        VALUES
                        (
                            @BookingServiceID,
                            @ProviderID,
                            @AssignedAt,
                            @AssignmentStatus
                        )
                    END";

                using (var command = new SqlCommand(
                    assignmentSql, connection, transaction))
                {
                    command.Parameters.AddWithValue(
                        "@BookingServiceID", bookingServiceID);

                    command.Parameters.AddWithValue(
                        "@ProviderID", providerID);

                    command.Parameters.AddWithValue(
                        "@AssignedAt", DateTime.Now);

                    command.Parameters.AddWithValue(
                        "@AssignmentStatus", "Assigned");

                    await command.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();

                TempData["Success"] =
                    "Provider assigned successfully.";

                return RedirectToAction(nameof(Index));
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
    }
}
