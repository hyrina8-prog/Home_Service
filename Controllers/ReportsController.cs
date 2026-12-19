
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using System.Data;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class ReportsController : Controller
    {
        private readonly DbConnectionFactory _connectionFactory;

        public ReportsController(DbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IActionResult> Index(
            DateTime? startDate,
            DateTime? endDate)
        {
            var start = startDate?.Date ?? DateTime.Today.AddDays(-6);
            var end = endDate?.Date ?? DateTime.Today;

            if (end < start)
            {
                end = start;
            }

            var endExclusive = end.AddDays(1);

            var bookingServices = new List<BookingService>();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            // Get BookingServices with Booking and Service
            const string bookingSql = @"
                
                SELECT
                    bs.BookingServiceID,
                    bs.BookingID,
                    bs.ServiceID,
                    bs.PriceAtBooking,

                    b.CustomerID,
                    b.BookingDate,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    b.Notes,

                    COALESCE(latest.Status, b.Status) AS Status,

                    s.ServiceName,
                    s.Description AS ServiceDescription,
                    s.Price AS ServicePrice,
                    s.EstimatedDurationMinutes,
                    s.IsActive

                FROM BookingService bs
                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID
                INNER JOIN Service s
                    ON bs.ServiceID = s.ServiceID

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

                WHERE b.ScheduledDate >= @StartDate
                    AND b.ScheduledDate < @EndDate

                ORDER BY b.ScheduledDate DESC";


            using (var command = new SqlCommand(bookingSql, connection))
            {
                command.Parameters.Add("@StartDate", SqlDbType.DateTime)
                    .Value = start;

                command.Parameters.Add("@EndDate", SqlDbType.DateTime)
                    .Value = endExclusive;

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var booking = new Booking
                    {
                        BookingID = reader.GetInt32(reader.GetOrdinal("BookingID")),
                        CustomerID = reader.GetInt32(reader.GetOrdinal("CustomerID")),
                        BookingDate = reader.GetDateTime(reader.GetOrdinal("BookingDate")),
                        ScheduledDate = reader.GetDateTime(reader.GetOrdinal("ScheduledDate")),
                        ScheduledTime = reader.GetTimeSpan(reader.GetOrdinal("ScheduledTime")),
                        Address = reader.GetString(reader.GetOrdinal("Address")),
                        Notes = reader.IsDBNull(reader.GetOrdinal("Notes"))
                            ? null
                            : reader.GetString(reader.GetOrdinal("Notes")),
                        Status = reader.GetString(reader.GetOrdinal("Status"))
                    };

                    var service = new Service
                    {
                        ServiceID = reader.GetInt32(reader.GetOrdinal("ServiceID")),
                        ServiceName = reader.GetString(reader.GetOrdinal("ServiceName")),
                        Description = reader.IsDBNull(reader.GetOrdinal("ServiceDescription"))
                            ? null
                            : reader.GetString(reader.GetOrdinal("ServiceDescription")),
                        Price = reader.GetDecimal(reader.GetOrdinal("ServicePrice")),
                        EstimatedDurationMinutes =
                            reader.IsDBNull(reader.GetOrdinal("EstimatedDurationMinutes"))
                                ? null
                                : reader.GetInt32(reader.GetOrdinal("EstimatedDurationMinutes")),
                        IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
                    };

                    var bookingService = new BookingService
                    {
                        BookingServiceID = reader.GetInt32(reader.GetOrdinal("BookingServiceID")),
                        BookingID = reader.GetInt32(reader.GetOrdinal("BookingID")),
                        ServiceID = reader.GetInt32(reader.GetOrdinal("ServiceID")),
                        PriceAtBooking = reader.GetDecimal(reader.GetOrdinal("PriceAtBooking")),
                        Booking = booking,
                        Service = service
                    };

                    bookingService.Booking.BookingServices.Add(bookingService);

                    bookingServices.Add(bookingService);
                }
            }

            // Get payments within selected date range
            decimal totalRevenue = 0;

            const string paymentSql = @"
                SELECT ISNULL(SUM(Amount), 0)
                FROM Payment
                WHERE PaymentDate >= @StartDate
                    AND PaymentDate < @EndDate
                    AND PaymentStatus = 'Paid'";

            using (var command = new SqlCommand(paymentSql, connection))
            {
                command.Parameters.Add("@StartDate", SqlDbType.DateTime)
                    .Value = start;

                command.Parameters.Add("@EndDate", SqlDbType.DateTime)
                    .Value = endExclusive;

                totalRevenue = Convert.ToDecimal(
                    await command.ExecuteScalarAsync());
            }

            // Count available providers
            int availableProviders = 0;

            const string providerSql = @"
                SELECT COUNT(1)
                FROM Provider
                WHERE Status = 'Available'";

            using (var command = new SqlCommand(providerSql, connection))
            {
                availableProviders = Convert.ToInt32(
                    await command.ExecuteScalarAsync());
            }

            // Calculate report values
            ViewBag.StartDate = start.ToString("yyyy-MM-dd");
            ViewBag.EndDate = end.ToString("yyyy-MM-dd");

            ViewBag.TotalBookings = bookingServices
                .Select(bs => bs.BookingID)
                .Distinct()
                .Count();

            ViewBag.CompletedBookings = bookingServices
            .Where(bs => bs.Booking != null &&
            new[] { "Completed", "Completed (Unpaid)" }
            .Contains(bs.Booking.Status, StringComparer.OrdinalIgnoreCase))
            .Select(bs => bs.BookingID)
            .Distinct()
            .Count();

ViewBag.TotalRevenue = totalRevenue;

            ViewBag.AvailableProviders = availableProviders;

            ViewBag.BookingServices = bookingServices;

            System.Diagnostics.Debug.WriteLine("===== REPORT DEBUG =====");

            foreach (var bs in bookingServices)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"BookingID: {bs.BookingID}, " +
                    $"ServiceID: {bs.ServiceID}, " +
                    $"Status: {bs.Booking?.Status}");
            }

            System.Diagnostics.Debug.WriteLine("========================");

            return View(bookingServices);
        }
    }
}
