using HomeServiceBooking.Data;
using HomeService.Frontend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Claims;

namespace HomeServiceBooking.Areas.Customer.Controllers;

[Area("Customer")]
[Authorize(Roles = "Customer")]
public class BookingsController(DbConnectionFactory factory) : Controller
{
    public async Task<IActionResult> Index(string? status)
    {
        ViewBag.Status = string.IsNullOrWhiteSpace(status) ? "All" : status;
        return View(await LoadBookings(status));
    }

    public async Task<IActionResult> Details(string id)
    {
        if (!int.TryParse(id, out var bookingId)) return NotFound();
        var booking = (await LoadBookings(null, bookingId)).FirstOrDefault();
        return booking == null ? NotFound() : View(booking);
    }

    private async Task<List<BookingSummary>> LoadBookings(string? status = null, int? bookingId = null)
    {
        var results = new List<BookingSummary>();
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("User is not signed in."));

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        var sql = @"
            SELECT
                b.BookingID,
                COALESCE(serviceInfo.ServiceName, 'Service'),
                b.Status,
                b.ScheduledDate,
                b.ScheduledTime,
                b.Address,
                COALESCE(totalInfo.TotalAmount, 0),
                serviceInfo.ImagePath,
                providerInfo.ProviderName
            FROM Booking b
            INNER JOIN Customer c ON c.CustomerID = b.CustomerID
            OUTER APPLY
            (
                SELECT TOP (1) s.ServiceName, s.ImagePath
                FROM BookingService bs
                INNER JOIN [Service] s ON s.ServiceID = bs.ServiceID
                WHERE bs.BookingID = b.BookingID
                ORDER BY bs.BookingServiceID
            ) serviceInfo
            OUTER APPLY
            (
                SELECT SUM(bs.PriceAtBooking) AS TotalAmount
                FROM BookingService bs
                WHERE bs.BookingID = b.BookingID
            ) totalInfo
            OUTER APPLY
            (
                SELECT TOP (1) u.FullName AS ProviderName
                FROM BookingService bs
                INNER JOIN BookingAssignment ba ON ba.BookingServiceID = bs.BookingServiceID
                INNER JOIN Provider p ON p.ProviderID = ba.ProviderID
                INNER JOIN [Users] u ON u.UserID = p.UserID
                WHERE bs.BookingID = b.BookingID
                ORDER BY ba.AssignedAt DESC
            ) providerInfo
            WHERE c.UserID = @UserID";

        if (!string.IsNullOrWhiteSpace(status) && status != "All")
            sql += " AND b.Status = @Status";
        if (bookingId.HasValue)
            sql += " AND b.BookingID = @BookingID";

        sql += " ORDER BY b.BookingDate DESC;";

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;
        if (!string.IsNullOrWhiteSpace(status) && status != "All")
            command.Parameters.Add("@Status", SqlDbType.NVarChar, 50).Value = status;
        if (bookingId.HasValue)
            command.Parameters.Add("@BookingID", SqlDbType.Int).Value = bookingId.Value;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var scheduledDate = reader.GetDateTime(3);
            var scheduledTime = reader.GetTimeSpan(4);

            results.Add(new BookingSummary
            {
                Id = reader.GetInt32(0).ToString(),
                ServiceName = reader.GetString(1),
                Status = reader.GetString(2),
                Date = scheduledDate.Date.Add(scheduledTime),
                Address = reader.GetString(5),
                Amount = reader.GetDecimal(6),
                ImagePath = reader.IsDBNull(7) ? null : reader.GetString(7),
                Technician = reader.IsDBNull(8) ? null : reader.GetString(8)
            });
        }

        return results;
    }
}
