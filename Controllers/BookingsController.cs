
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class BookingsController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public BookingsController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        public async Task<IActionResult> Index()
        {
            var bookings = new List<Booking>();

            using var connection = _factory.CreateConnection();
            await connection.OpenAsync();

            string sql = @"
                SELECT
                    b.BookingID,
                    b.CustomerID,
                    b.BookingDate,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    b.Notes,
                    b.Status AS BookingStatus,

                    c.CustomerID AS C_CustomerID,
                    c.UserID AS CustomerUserID,
                    c.Address AS CustomerAddress,

                    cu.UserID AS CU_UserID,
                    cu.FullName AS CustomerFullName,
                    cu.Email AS CustomerEmail,
                    cu.Phone AS CustomerPhone,
                    cu.Role AS CustomerRole,
                    cu.IsActive AS CustomerIsActive,
                    cu.CreatedAt AS CustomerCreatedAt,

                    bs.BookingServiceID,
                    bs.ServiceID,
                    bs.PriceAtBooking,

                    s.CategoryID,
                    s.ServiceName,
                    s.Description AS ServiceDescription,
                    s.Price AS ServicePrice,
                    s.EstimatedDurationMinutes,
                    s.IsActive AS ServiceIsActive,

                    cat.CategoryID AS C_CategoryID,
                    cat.CategoryName,
                    cat.Description AS CategoryDescription,
                    cat.IsActive AS CategoryIsActive,

                    ba.AssignmentID,
                    ba.ProviderID AS AssignedProviderID,
                    ba.AssignedAt,
                    ba.Status AS AssignmentStatus,
                    ba.AssignedBy,
                    ba.ConfirmedAt,

                    p.ProviderID AS P_ProviderID,
                    p.UserID AS ProviderUserID,
                    p.Description AS ProviderDescription,
                    p.Status AS ProviderStatus,

                    pu.UserID AS PU_UserID,
                    pu.FullName AS ProviderFullName,
                    pu.Email AS ProviderEmail,
                    pu.Phone AS ProviderPhone,
                    pu.Role AS ProviderRole,
                    pu.IsActive AS ProviderIsActive,
                    pu.CreatedAt AS ProviderCreatedAt,

                    pay.PaymentID,
                    pay.Amount AS PaymentAmount,
                    pay.PaymentMethod,
                    pay.PaymentStatus,
                    pay.PaymentDate

                FROM Booking b

                LEFT JOIN Customer c
                    ON b.CustomerID = c.CustomerID

                LEFT JOIN [Users] cu
                    ON c.UserID = cu.UserID

                LEFT JOIN BookingService bs
                    ON b.BookingID = bs.BookingID

                LEFT JOIN [Service] s
                    ON bs.ServiceID = s.ServiceID

                LEFT JOIN Category cat
                    ON s.CategoryID = cat.CategoryID

                OUTER APPLY
                (
                    SELECT TOP 1
                        ba.AssignmentID,
                        ba.ProviderID,
                        ba.AssignedAt,
                        ba.Status,
                        ba.AssignedBy,
                        ba.ConfirmedAt
                    FROM BookingAssignment ba
                    WHERE ba.BookingServiceID = bs.BookingServiceID
                    ORDER BY
                        ba.AssignedAt DESC,
                        ba.AssignmentID DESC
                ) ba

                LEFT JOIN Provider p
                    ON ba.ProviderID = p.ProviderID

                LEFT JOIN [Users] pu
                    ON p.UserID = pu.UserID

                LEFT JOIN Payment pay
                    ON b.BookingID = pay.BookingID

                ORDER BY b.BookingDate DESC";

            using (var command = new SqlCommand(sql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                var bookingLookup = new Dictionary<int, Booking>();

                while (await reader.ReadAsync())
                {
                    int bookingID = reader.GetInt32(
                        reader.GetOrdinal("BookingID"));

                    // Create Booking only once
                    if (!bookingLookup.TryGetValue(
                        bookingID, out var booking))
                    {
                        booking = new Booking
                        {
                            BookingID = bookingID,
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
                                reader.GetOrdinal("BookingStatus"))
                        };

                        bookingLookup.Add(bookingID, booking);
                        bookings.Add(booking);

                        // Customer
                        if (!reader.IsDBNull(
                            reader.GetOrdinal("C_CustomerID")))
                        {
                            var customer = new Customer
                            {
                                CustomerID = reader.GetInt32(
                                    reader.GetOrdinal("C_CustomerID")),
                                UserID = reader.GetInt32(
                                    reader.GetOrdinal("CustomerUserID")),
                                Address = reader.IsDBNull(
                                    reader.GetOrdinal("CustomerAddress"))
                                    ? null
                                    : reader.GetString(
                                        reader.GetOrdinal("CustomerAddress"))
                            };

                            if (!reader.IsDBNull(
                                reader.GetOrdinal("CU_UserID")))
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
                    }

                    // Booking Service
                    if (!reader.IsDBNull(
                        reader.GetOrdinal("BookingServiceID")))
                    {
                        int bookingServiceID = reader.GetInt32(
                            reader.GetOrdinal("BookingServiceID"));

                        var bookingService = booking.BookingServices
                            .FirstOrDefault(x =>
                                x.BookingServiceID == bookingServiceID);

                        if (bookingService == null)
                        {
                            bookingService = new BookingService
                            {
                                BookingServiceID = bookingServiceID,
                                BookingID = bookingID,
                                ServiceID = reader.GetInt32(
                                    reader.GetOrdinal("ServiceID")),
                                PriceAtBooking = reader.GetDecimal(
                                    reader.GetOrdinal("PriceAtBooking"))
                            };

                            // Service and Category
                            if (!reader.IsDBNull(
                                reader.GetOrdinal("ServiceName")))
                            {
                                var service = new Service
                                {
                                    ServiceID = reader.GetInt32(
                                        reader.GetOrdinal("ServiceID")),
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

                                if (!reader.IsDBNull(
                                    reader.GetOrdinal("C_CategoryID")))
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

                            booking.BookingServices.Add(bookingService);
                        }

                        // Booking Assignment
                        if (!reader.IsDBNull(
                            reader.GetOrdinal("AssignmentID")))
                        {
                            int assignmentID = reader.GetInt32(
                                reader.GetOrdinal("AssignmentID"));

                            var assignment = bookingService.BookingAssignments
                                .FirstOrDefault(x =>
                                    x.AssignmentID == assignmentID);

                            if (assignment == null)
                            {
                                assignment = new BookingAssignment
                                {
                                    AssignmentID = assignmentID,
                                    BookingServiceID = bookingServiceID,
                                    ProviderID = reader.GetInt32(
                                        reader.GetOrdinal("AssignedProviderID")),
                                    AssignedAt = reader.GetDateTime(
                                        reader.GetOrdinal("AssignedAt")),
                                    Status = reader.GetString(
                                        reader.GetOrdinal("AssignmentStatus")),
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

                                    if (!reader.IsDBNull(
                                        reader.GetOrdinal("PU_UserID")))
                                    {
                                        provider.User = new User
                                        {
                                            UserID = reader.GetInt32(
                                                reader.GetOrdinal("PU_UserID")),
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
                    }

                    // Payment
                    if (!reader.IsDBNull(
                        reader.GetOrdinal("PaymentID")))
                    {
                        int paymentID = reader.GetInt32(
                            reader.GetOrdinal("PaymentID"));

                        if (!booking.Payments.Any(
                            x => x.PaymentID == paymentID))
                        {
                            booking.Payments.Add(new Payment
                            {
                                PaymentID = paymentID,
                                BookingID = bookingID,
                                Amount = reader.GetDecimal(
                                    reader.GetOrdinal("PaymentAmount")),
                                PaymentMethod = reader.GetString(
                                    reader.GetOrdinal("PaymentMethod")),
                                PaymentStatus = reader.GetString(
                                    reader.GetOrdinal("PaymentStatus")),
                                PaymentDate = reader.IsDBNull(
                                    reader.GetOrdinal("PaymentDate"))
                                    ? null
                                    : reader.GetDateTime(
                                        reader.GetOrdinal("PaymentDate"))
                            });
                        }
                    }
                }
            }

            if (User.IsInRole("Manager"))
            {
                return View("ManagerIndex", bookings);
            }

            return View("AdminIndex", bookings);
        }
    }
}
