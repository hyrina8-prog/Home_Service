
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class PaymentsController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public PaymentsController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        public async Task<IActionResult> Index()
        {
            var payments = new List<Payment>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
                SELECT
                    p.PaymentID,
                    p.BookingID,
                    p.Amount,
                    p.PaymentMethod,
                    p.PaymentStatus,
                    p.PaymentDate,

                    b.BookingID AS B_BookingID,
                    b.CustomerID,
                    b.BookingDate,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address AS BookingAddress,
                    b.Notes,
                    b.Status AS BookingStatus,

                    c.CustomerID AS C_CustomerID,
                    c.UserID AS C_UserID,
                    c.Address AS CustomerAddress,

                    u.UserID AS U_UserID,
                    u.FullName,
                    u.Email,
                    u.Phone,
                    u.Role,
                    u.IsActive,
                    u.CreatedAt,

                    bs.BookingServiceID,
                    bs.ServiceID,
                    bs.PriceAtBooking,

                    s.ServiceName,
                    s.Description AS ServiceDescription,
                    s.Price AS ServicePrice,
                    s.EstimatedDurationMinutes,
                    s.IsActive AS ServiceIsActive

                FROM Payment p

                LEFT JOIN Booking b
                    ON p.BookingID = b.BookingID

                LEFT JOIN Customer c
                    ON b.CustomerID = c.CustomerID

                LEFT JOIN [Users] u
                    ON c.UserID = u.UserID

                LEFT JOIN BookingService bs
                    ON b.BookingID = bs.BookingID

                LEFT JOIN Service s
                    ON bs.ServiceID = s.ServiceID

                ORDER BY p.PaymentDate DESC";

            using var command = new SqlCommand(sql, connection);
            using var reader = await command.ExecuteReaderAsync();

            var paymentDictionary = new Dictionary<int, Payment>();

            while (await reader.ReadAsync())
            {
                int paymentId = reader.GetInt32(
                    reader.GetOrdinal("PaymentID"));

                if (!paymentDictionary.TryGetValue(paymentId, out var payment))
                {
                    payment = new Payment
                    {
                        PaymentID = paymentId,
                        BookingID = reader.GetInt32(
                            reader.GetOrdinal("BookingID")),
                        Amount = reader.GetDecimal(
                            reader.GetOrdinal("Amount")),
                        PaymentMethod = reader.GetString(
                            reader.GetOrdinal("PaymentMethod")),
                        PaymentStatus = reader.GetString(
                            reader.GetOrdinal("PaymentStatus")),
                        PaymentDate = reader.IsDBNull(
                            reader.GetOrdinal("PaymentDate"))
                            ? null
                            : reader.GetDateTime(
                                reader.GetOrdinal("PaymentDate"))
                    };

                    // Booking
                    if (!reader.IsDBNull(
                        reader.GetOrdinal("B_BookingID")))
                    {
                        var booking = new Booking
                        {
                            BookingID = reader.GetInt32(
                                reader.GetOrdinal("B_BookingID")),

                            CustomerID = reader.GetInt32(
                                reader.GetOrdinal("CustomerID")),

                            BookingDate = reader.GetDateTime(
                                reader.GetOrdinal("BookingDate")),

                            ScheduledDate = reader.GetDateTime(
                                reader.GetOrdinal("ScheduledDate")),

                            ScheduledTime = reader.GetTimeSpan(
                                reader.GetOrdinal("ScheduledTime")),

                            Address = reader.GetString(
                                reader.GetOrdinal("BookingAddress")),

                            Notes = reader.IsDBNull(
                                reader.GetOrdinal("Notes"))
                                ? null
                                : reader.GetString(
                                    reader.GetOrdinal("Notes")),

                            Status = reader.GetString(
                                reader.GetOrdinal("BookingStatus"))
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

                            // User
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

                        payment.Booking = booking;
                    }

                    paymentDictionary.Add(paymentId, payment);
                }

                // Booking Services
                if (payment.Booking != null &&
                    !reader.IsDBNull(
                        reader.GetOrdinal("BookingServiceID")))
                {
                    int bookingServiceId = reader.GetInt32(
                        reader.GetOrdinal("BookingServiceID"));

                    bool alreadyExists = payment.Booking.BookingServices
                        .Any(bs => bs.BookingServiceID == bookingServiceId);

                    if (!alreadyExists)
                    {
                        var bookingService = new BookingService
                        {
                            BookingServiceID = bookingServiceId,

                            BookingID = payment.BookingID,

                            ServiceID = reader.GetInt32(
                                reader.GetOrdinal("ServiceID")),

                            PriceAtBooking = reader.GetDecimal(
                                reader.GetOrdinal("PriceAtBooking")),

                            Service = new Service
                            {
                                ServiceID = reader.GetInt32(
                                    reader.GetOrdinal("ServiceID")),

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
                            }
                        };

                        payment.Booking.BookingServices.Add(bookingService);
                    }
                }
            }

            payments = paymentDictionary.Values.ToList();

            return View(payments);
        }
    }
}
