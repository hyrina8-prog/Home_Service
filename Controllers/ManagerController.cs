
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Manager")]
    public class ManagerController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public ManagerController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        public async Task<IActionResult> Index()
        {
            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            // Dashboard Statistics
            string statsSql = @"
    WITH LatestAssignment AS
    (
        SELECT
            bs.BookingServiceID,
            latest.Status
        FROM BookingService bs
        OUTER APPLY
        (
            SELECT TOP 1
                ba.Status
            FROM BookingAssignment ba
            WHERE ba.BookingServiceID = bs.BookingServiceID
            ORDER BY
                ba.AssignedAt DESC,
                ba.AssignmentID DESC
        ) latest
    )
    SELECT
        (SELECT COUNT(*) FROM Booking) AS TotalBookings,

        (SELECT COUNT(DISTINCT BookingServiceID)
        FROM BookingAssignment) AS AssignedServices,

        (SELECT COUNT(*) FROM LatestAssignment
         WHERE Status = 'Started') AS StartedServices,

        (SELECT COUNT(*) FROM LatestAssignment
         WHERE Status = 'In Progress') AS InProgressServices,

        (SELECT COUNT(*) FROM LatestAssignment
         WHERE Status IN ('Completed', 'Completed (Unpaid)')
        ) AS CompletedServices,

        (SELECT COUNT(*) FROM Provider) AS TotalProviders,

        (SELECT COUNT(*) FROM Customer) AS TotalCustomers,

        (SELECT COUNT(*) FROM Service) AS TotalServices,

        (SELECT COALESCE(SUM(Amount), 0)
         FROM Payment
         WHERE PaymentStatus = 'Paid') AS TotalRevenue";

            using (var command = new SqlCommand(statsSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                if (await reader.ReadAsync())
                {
                    ViewBag.TotalBookings = reader.GetInt32(
                        reader.GetOrdinal("TotalBookings"));

                    ViewBag.PendingBookings = reader.GetInt32(
                    reader.GetOrdinal("AssignedServices"));

                    ViewBag.ConfirmedBookings = reader.GetInt32(
                        reader.GetOrdinal("StartedServices"));

                    ViewBag.InProgressBookings = reader.GetInt32(
                        reader.GetOrdinal("InProgressServices"));

                    ViewBag.CompletedBookings = reader.GetInt32(
                        reader.GetOrdinal("CompletedServices"));

                    ViewBag.TotalProviders = reader.GetInt32(
                        reader.GetOrdinal("TotalProviders"));

                    ViewBag.TotalCustomers = reader.GetInt32(
                        reader.GetOrdinal("TotalCustomers"));

                    ViewBag.TotalServices = reader.GetInt32(
                        reader.GetOrdinal("TotalServices"));

                    ViewBag.TotalRevenue = reader.GetDecimal(
                        reader.GetOrdinal("TotalRevenue"));
                }
            }

            // Recent Bookings (Latest 5)
            var recentBookings = new List<Booking>();

            string bookingsSql = @"
                SELECT TOP 5
                    b.BookingID,
                    b.CustomerID,
                    b.BookingDate,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    b.Notes,
                    b.Status,

                    c.CustomerID AS C_CustomerID,
                    c.UserID AS C_UserID,
                    c.Address AS CustomerAddress,

                    u.UserID AS U_UserID,
                    u.FullName,
                    u.Email,
                    u.Phone,
                    u.Role,
                    u.IsActive,
                    u.CreatedAt

                FROM Booking b

                LEFT JOIN Customer c
                    ON b.CustomerID = c.CustomerID

                LEFT JOIN [Users] u
                    ON c.UserID = u.UserID

                ORDER BY b.BookingDate DESC";

            using (var command = new SqlCommand(bookingsSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var booking = new Booking
                    {
                        BookingID = reader.GetInt32(
                            reader.GetOrdinal("BookingID")),

                        CustomerID = reader.GetInt32(
                            reader.GetOrdinal("CustomerID")),

                        BookingDate = reader.GetDateTime(
                            reader.GetOrdinal("BookingDate")),

                        ScheduledDate = reader.GetDateTime(
                            reader.GetOrdinal("ScheduledDate")),

                        ScheduledTime = reader.GetTimeSpan(
                            reader.GetOrdinal("ScheduledTime")),

                        Address = reader.GetString(
                            reader.GetOrdinal("Address")),

                        Notes = reader.IsDBNull(
                            reader.GetOrdinal("Notes"))
                            ? null
                            : reader.GetString(
                                reader.GetOrdinal("Notes")),

                        Status = reader.GetString(
                            reader.GetOrdinal("Status"))
                    };

                    // Customer
                    if (!reader.IsDBNull(
                        reader.GetOrdinal("C_CustomerID")))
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

                        // Customer User
                        if (!reader.IsDBNull(
                            reader.GetOrdinal("U_UserID")))
                        {
                            customer.User = new User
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

                        booking.Customer = customer;
                    }

                    recentBookings.Add(booking);
                }
            }

            ViewBag.RecentBookings = recentBookings;

            // Recent Booking Service Statuses
            var recentBookingStatuses = new Dictionary<int, List<string>>();

            string statusSql = @"
                SELECT
                    bs.BookingID,
                    COALESCE(latest.Status, b.Status) AS ServiceStatus
                FROM BookingService bs
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                OUTER APPLY
                (
                    SELECT TOP 1
                        ba.Status
                    FROM BookingAssignment ba
                    WHERE ba.BookingServiceID = bs.BookingServiceID
                    ORDER BY
                        ba.AssignedAt DESC,
                        ba.AssignmentID DESC
                ) latest
                WHERE bs.BookingID IN
                (
                    SELECT TOP 5 BookingID
                    FROM Booking
                    ORDER BY BookingDate DESC
                )
                ORDER BY bs.BookingID;
            ";

            using (var command = new SqlCommand(statusSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    int bookingId = reader.GetInt32(
                        reader.GetOrdinal("BookingID"));

                    string status = reader.GetString(
                        reader.GetOrdinal("ServiceStatus"));

                    if (!recentBookingStatuses.ContainsKey(bookingId))
                    {
                        recentBookingStatuses[bookingId] = new List<string>();
                    }

                    if (!recentBookingStatuses[bookingId].Contains(status))
                    {
                        recentBookingStatuses[bookingId].Add(status);
                    }
                }
            }

            ViewBag.RecentBookingStatuses = recentBookingStatuses;

            return View();
        }
    }
}
