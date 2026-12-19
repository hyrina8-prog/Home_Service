
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using System.Data;
using System.Security.Claims;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin")]
    public class NotificationsController : Controller
    {
        private readonly DbConnectionFactory _connectionFactory;

        public NotificationsController(DbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        // GET: Notifications
        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(userId, out int id))
            {
                return Challenge();
            }

            var notifications = new List<Notification>();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string sql = @"
                SELECT
                    NotificationID,
                    UserID,
                    Title,
                    Message,
                    NotificationType,
                    IsRead,
                    CreatedAt
                FROM Notification
                WHERE UserID = @UserID
                ORDER BY CreatedAt DESC";

            using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@UserID", SqlDbType.Int)
                .Value = id;

            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                notifications.Add(MapNotification(reader));
            }

            return View(notifications);
        }

        // GET: Notifications/Recent
        [HttpGet]
        public async Task<IActionResult> Recent()
        {
            var userId = User.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(userId, out int id))
            {
                return Unauthorized();
            }

            var notifications = new List<object>();
            int unreadCount;

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            // Get 5 most recent notifications
            const string notificationSql = @"
                SELECT TOP 5
                    NotificationID,
                    Title,
                    Message,
                    NotificationType,
                    IsRead,
                    CreatedAt
                FROM Notification
                WHERE UserID = @UserID
                ORDER BY CreatedAt DESC";

            using (var command = new SqlCommand(notificationSql, connection))
            {
                command.Parameters.Add("@UserID", SqlDbType.Int)
                    .Value = id;

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    notifications.Add(new
                    {
                        NotificationID = reader.GetInt32(
                            reader.GetOrdinal("NotificationID")),

                        Title = reader.GetString(
                            reader.GetOrdinal("Title")),

                        Message = reader.GetString(
                            reader.GetOrdinal("Message")),

                        NotificationType = reader.GetString(
                            reader.GetOrdinal("NotificationType")),

                        IsRead = reader.GetBoolean(
                            reader.GetOrdinal("IsRead")),

                        CreatedAt = reader.GetDateTime(
                            reader.GetOrdinal("CreatedAt"))
                    });
                }
            }

            // Count unread notifications
            const string countSql = @"
                SELECT COUNT(1)
                FROM Notification
                WHERE UserID = @UserID
                AND IsRead = 0";

            using (var command = new SqlCommand(countSql, connection))
            {
                command.Parameters.Add("@UserID", SqlDbType.Int)
                    .Value = id;

                unreadCount = Convert.ToInt32(
                    await command.ExecuteScalarAsync());
            }

            return Json(new
            {
                notifications,
                unreadCount
            });
        }

        // Map SQL Data to Notification Model
        private static Notification MapNotification(SqlDataReader reader)
        {
            return new Notification
            {
                NotificationID = reader.GetInt32(
                    reader.GetOrdinal("NotificationID")),

                UserID = reader.GetInt32(
                    reader.GetOrdinal("UserID")),

                Title = reader.GetString(
                    reader.GetOrdinal("Title")),

                Message = reader.GetString(
                    reader.GetOrdinal("Message")),

                NotificationType = reader.GetString(
                    reader.GetOrdinal("NotificationType")),

                IsRead = reader.GetBoolean(
                    reader.GetOrdinal("IsRead")),

                CreatedAt = reader.GetDateTime(
                    reader.GetOrdinal("CreatedAt"))
            };
        }
    }
}
