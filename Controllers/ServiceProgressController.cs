
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class ServiceProgressController : Controller
    {
        private readonly DbConnectionFactory _connectionFactory;

        public ServiceProgressController(DbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IActionResult> Index()
        {
            var bookingServices = new List<BookingService>();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string sql = @"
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
                    b.Status AS BookingStatus,

                    
                    cu.UserID AS CustomerUserID,
                    cust.Address AS CustomerAddress,
                    cu.FullName AS CustomerFullName,
                    cu.Email AS CustomerEmail,
                    cu.Phone AS CustomerPhone,


                    s.ServiceName,
                    s.Description AS ServiceDescription,
                    s.Price AS ServicePrice,
                    s.EstimatedDurationMinutes,
                    s.IsActive AS ServiceIsActive,
                    s.CategoryID,

                    c.CategoryName,
                    c.Description AS CategoryDescription,
                    c.IsActive AS CategoryIsActive,

                    ba.AssignmentID,
                    ba.ProviderID,
                    ba.AssignedAt,
                    ba.Status AS AssignmentStatus,
                    ba.AssignedBy,
                    ba.ConfirmedAt,

                    pu.UserID AS ProviderUserID,
                    pu.FullName AS ProviderFullName,
                    pu.Email AS ProviderEmail,
                    pu.Phone AS ProviderPhone,

                    p.Description AS ProviderDescription,
                    p.Status AS ProviderStatus

                FROM BookingService bs

                INNER JOIN Booking b
                    ON bs.BookingID = b.BookingID

                INNER JOIN Customer cust
                    ON b.CustomerID = cust.CustomerID

                INNER JOIN [Users] cu
                    ON cust.UserID = cu.UserID

                INNER JOIN Service s
                    ON bs.ServiceID = s.ServiceID

                INNER JOIN Category c
                    ON s.CategoryID = c.CategoryID

                LEFT JOIN BookingAssignment ba
                    ON bs.BookingServiceID = ba.BookingServiceID

                LEFT JOIN Provider p
                    ON ba.ProviderID = p.ProviderID

                LEFT JOIN [Users] pu
                    ON p.UserID = pu.UserID

                ORDER BY b.ScheduledDate DESC, b.ScheduledTime ASC";

            // Dictionary prevents duplicate BookingService objects
            // when one service has multiple assignments.
            var bookingServiceDictionary =
                new Dictionary<int, BookingService>();

            using var command = new SqlCommand(sql, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                int bookingServiceId =
                    reader.GetInt32(reader.GetOrdinal("BookingServiceID"));

                if (!bookingServiceDictionary.TryGetValue(
                    bookingServiceId, out var bookingService))
                {
                    var customerUser = new User
                    {
                        UserID = reader.GetInt32(
                            reader.GetOrdinal("CustomerUserID")),

                        FullName = reader.GetString(
                            reader.GetOrdinal("CustomerFullName")),

                        Email = reader.GetString(
                            reader.GetOrdinal("CustomerEmail")),

                        Phone = reader.IsDBNull(
                            reader.GetOrdinal("CustomerPhone"))
                                ? null
                                : reader.GetString(
                                    reader.GetOrdinal("CustomerPhone"))
                    };

                    var customer = new Customer
                    {
                        CustomerID = reader.GetInt32(
                            reader.GetOrdinal("CustomerID")),

                        UserID = reader.GetInt32(
                            reader.GetOrdinal("CustomerUserID")),

                        Address = reader.IsDBNull(
                            reader.GetOrdinal("CustomerAddress"))
                                ? null
                                : reader.GetString(
                                    reader.GetOrdinal("CustomerAddress")),

                        User = customerUser
                    };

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
                            reader.GetOrdinal("BookingStatus")),

                        Customer = customer
                    };

                    var category = new Category
                    {
                        CategoryID = reader.GetInt32(
                            reader.GetOrdinal("CategoryID")),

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

                        EstimatedDurationMinutes =
                            reader.IsDBNull(
                                reader.GetOrdinal("EstimatedDurationMinutes"))
                                ? null
                                : reader.GetInt32(
                                    reader.GetOrdinal("EstimatedDurationMinutes")),

                        IsActive = reader.GetBoolean(
                            reader.GetOrdinal("ServiceIsActive")),

                        Category = category
                    };

                    bookingService = new BookingService
                    {
                        BookingServiceID = bookingServiceId,

                        BookingID = reader.GetInt32(
                            reader.GetOrdinal("BookingID")),

                        ServiceID = reader.GetInt32(
                            reader.GetOrdinal("ServiceID")),

                        PriceAtBooking = reader.GetDecimal(
                            reader.GetOrdinal("PriceAtBooking")),

                        Booking = booking,
                        Service = service
                    };

                    bookingServiceDictionary.Add(
                        bookingServiceId, bookingService);
                }

                // Add assignment and provider if assignment exists.
                int assignmentIdOrdinal =
                    reader.GetOrdinal("AssignmentID");

                if (!reader.IsDBNull(assignmentIdOrdinal))
                {
                    int assignmentId =
                        reader.GetInt32(assignmentIdOrdinal);

                    bool alreadyAdded = bookingService.BookingAssignments
                        .Any(a => a.AssignmentID == assignmentId);

                    if (!alreadyAdded)
                    {
                        Provider? provider = null;

                        if (!reader.IsDBNull(
                            reader.GetOrdinal("ProviderID")))
                        {
                            var providerUser = new User
                            {
                                UserID = reader.GetInt32(
                                    reader.GetOrdinal("ProviderUserID")),

                                FullName = reader.GetString(
                                    reader.GetOrdinal("ProviderFullName")),

                                Email = reader.GetString(
                                    reader.GetOrdinal("ProviderEmail")),

                                Phone = reader.IsDBNull(
                                    reader.GetOrdinal("ProviderPhone"))
                                        ? null
                                        : reader.GetString(
                                            reader.GetOrdinal("ProviderPhone"))
                            };

                            provider = new Provider
                            {
                                ProviderID = reader.GetInt32(
                                    reader.GetOrdinal("ProviderID")),

                                UserID = reader.GetInt32(
                                    reader.GetOrdinal("ProviderUserID")),

                                Description = reader.IsDBNull(
                                    reader.GetOrdinal("ProviderDescription"))
                                        ? null
                                        : reader.GetString(
                                            reader.GetOrdinal("ProviderDescription")),

                                Status = reader.GetString(
                                    reader.GetOrdinal("ProviderStatus")),

                                User = providerUser
                            };
                        }

                        var assignment = new BookingAssignment
                        {
                            AssignmentID = assignmentId,

                            BookingServiceID = bookingServiceId,

                            ProviderID = reader.GetInt32(
                                reader.GetOrdinal("ProviderID")),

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
                                        reader.GetOrdinal("ConfirmedAt")),

                            Provider = provider,
                            BookingService = bookingService
                        };

                        bookingService.BookingAssignments.Add(assignment);
                    }
                }
            }

            bookingServices = bookingServiceDictionary.Values.ToList();

            return View(bookingServices);
        }
    }
}
