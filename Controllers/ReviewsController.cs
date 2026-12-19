
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin")]
    public class ReviewsController : Controller
    {
        private readonly DbConnectionFactory _connectionFactory;

        public ReviewsController(DbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IActionResult> Index()
        {
            var reviews = new List<Review>();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string sql = @"
                SELECT
                    r.ReviewID,
                    r.BookingID,
                    r.Rating,
                    r.Comment,
                    r.ReviewDate,

                    b.CustomerID,
                    b.BookingDate,
                    b.ScheduledDate,
                    b.ScheduledTime,
                    b.Address,
                    b.Notes,
                    b.Status,

                    c.UserID,
                    c.Address AS CustomerAddress,

                    u.FullName,
                    u.Email,
                    u.Phone
                FROM Review r
                INNER JOIN Booking b
                    ON r.BookingID = b.BookingID
                INNER JOIN Customer c
                    ON b.CustomerID = c.CustomerID
                INNER JOIN [Users] u
                    ON c.UserID = u.UserID
                ORDER BY r.ReviewDate DESC";

            using var command = new SqlCommand(sql, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var user = new User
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
                                reader.GetOrdinal("Phone"))
                };

                var customer = new Customer
                {
                    CustomerID = reader.GetInt32(
                        reader.GetOrdinal("CustomerID")),

                    UserID = reader.GetInt32(
                        reader.GetOrdinal("UserID")),

                    Address = reader.IsDBNull(
                        reader.GetOrdinal("CustomerAddress"))
                            ? null
                            : reader.GetString(
                                reader.GetOrdinal("CustomerAddress")),

                    User = user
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
                        reader.GetOrdinal("Status")),

                    Customer = customer
                };

                var review = new Review
                {
                    ReviewID = reader.GetInt32(
                        reader.GetOrdinal("ReviewID")),

                    BookingID = reader.GetInt32(
                        reader.GetOrdinal("BookingID")),

                    Rating = reader.GetInt32(
                        reader.GetOrdinal("Rating")),

                    Comment = reader.IsDBNull(
                        reader.GetOrdinal("Comment"))
                            ? null
                            : reader.GetString(
                                reader.GetOrdinal("Comment")),

                    ReviewDate = reader.GetDateTime(
                        reader.GetOrdinal("ReviewDate")),

                    Booking = booking
                };

                reviews.Add(review);
            }

            return View(reviews);
        }
    }
}
