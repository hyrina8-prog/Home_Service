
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
        status = string.IsNullOrWhiteSpace(status) ? "All" : status.Trim();

        ViewBag.Status = status;

        var bookings = await LoadBookings();

        if (!status.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            bookings = bookings
                .Where(b => string.Equals(
                    b.Status?.Trim(),
                    status,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return View(bookings);
    }

    public async Task<IActionResult> Details(string id)
    {
        if (!int.TryParse(id, out var bookingId))
            return NotFound();

        var booking = (await LoadBookings(bookingId))
            .FirstOrDefault();

        return booking == null ? NotFound() : View(booking);
    }

    // Show a separate receipt for one paid service
    public async Task<IActionResult> Receipt(int bookingServiceId)
    {
        var bookings = await LoadBookings();

        var booking = bookings.FirstOrDefault(b =>
            b.Services.Any(s => s.BookingServiceID == bookingServiceId));

        if (booking == null)
            return NotFound();

        var service = booking.Services.FirstOrDefault(s =>
            s.BookingServiceID == bookingServiceId);

        if (service == null || !service.PaymentID.HasValue)
            return NotFound();

        ViewBag.BookingId = booking.Id;
        ViewBag.ReceiptNumber = $"RCP-{service.PaymentID.Value:D6}";

        return View(service);
    }

    // Submit review for an individual service
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitReview(
        string id,
        int bookingServiceId,
        int rating,
        string? comment)
    {
        if (!int.TryParse(id, out var bookingId))
            return NotFound();

        if (rating < 1 || rating > 5)
        {
            TempData["ReviewError"] =
                "Please select a rating from 1 to 5.";

            return RedirectToAction(nameof(Details), new { id });
        }

        if (comment?.Length > 1000)
        {
            TempData["ReviewError"] =
                "Your comment cannot exceed 1000 characters.";

            return RedirectToAction(nameof(Details), new { id });
        }

        var userId = int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("User is not signed in."));

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
            IF EXISTS
            (
                SELECT 1
                FROM dbo.BookingService bs
                INNER JOIN dbo.Booking b
                    ON b.BookingID = bs.BookingID
                INNER JOIN dbo.Customer c
                    ON c.CustomerID = b.CustomerID
                WHERE bs.BookingServiceID = @BookingServiceID
                  AND bs.BookingID = @BookingID
                  AND c.UserID = @UserID
                  AND EXISTS
                  (
                      SELECT 1
                      FROM dbo.BookingAssignment ba
                      WHERE ba.BookingServiceID = bs.BookingServiceID
                        AND ba.Status = 'Completed'
                  )
                  AND NOT EXISTS
                  (
                      SELECT 1
                      FROM dbo.Review r
                      WHERE r.BookingServiceID = bs.BookingServiceID
                  )
            )
            BEGIN
                INSERT INTO dbo.Review
                    (BookingID, BookingServiceID, Rating, Comment, ReviewDate)
                VALUES
                    (@BookingID, @BookingServiceID, @Rating, @Comment, SYSDATETIME());

                SELECT 1;
            END
            ELSE
            BEGIN
                SELECT 0;
            END;";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@BookingID", SqlDbType.Int).Value = bookingId;
        command.Parameters.Add("@BookingServiceID", SqlDbType.Int).Value = bookingServiceId;
        command.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;
        command.Parameters.Add("@Rating", SqlDbType.Int).Value = rating;

        command.Parameters.Add("@Comment", SqlDbType.NVarChar, 1000).Value =
            string.IsNullOrWhiteSpace(comment)
                ? DBNull.Value
                : comment.Trim();

        var result = Convert.ToInt32(
            await command.ExecuteScalarAsync());

        TempData[result == 1 ? "ReviewSuccess" : "ReviewError"] =
            result == 1
                ? "Your review has been submitted successfully!"
                : "Review unavailable. Make sure this service is completed and has not already been reviewed.";

        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<List<BookingSummary>> LoadBookings(int? bookingId = null)
    {
        var results = new List<BookingSummary>();

        var userId = int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("User is not signed in."));

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        // Query 1: Load booking information
        var bookingSql = @"
            SELECT
                b.BookingID,
                b.Status,
                b.ScheduledDate,
                b.ScheduledTime,
                b.Address,
                COALESCE(totalInfo.TotalAmount, 0)
            FROM dbo.Booking b
            INNER JOIN dbo.Customer c
                ON c.CustomerID = b.CustomerID
            OUTER APPLY
            (
                SELECT SUM(bs.PriceAtBooking) AS TotalAmount
                FROM dbo.BookingService bs
                WHERE bs.BookingID = b.BookingID
            ) totalInfo
            WHERE c.UserID = @UserID";

        if (bookingId.HasValue)
            bookingSql += " AND b.BookingID = @BookingID";

        bookingSql += " ORDER BY b.BookingDate DESC;";

        await using (var command = new SqlCommand(bookingSql, connection))
        {
            command.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;

            if (bookingId.HasValue)
                command.Parameters.Add("@BookingID", SqlDbType.Int).Value = bookingId.Value;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var scheduledDate = reader.GetDateTime(2);
                var scheduledTime = reader.GetTimeSpan(3);

                results.Add(new BookingSummary
                {
                    Id = reader.GetInt32(0).ToString(),
                    Status = reader.GetString(1),
                    Date = scheduledDate.Date.Add(scheduledTime),
                    Address = reader.GetString(4),
                    Amount = reader.GetDecimal(5)
                });
            }
        }

        if (results.Count == 0)
            return results;

        // Query 2: Load every service, its assignment and its review
        var serviceSql = @"
            SELECT
                bs.BookingID,
                bs.BookingServiceID,
                s.ServiceID,
                s.ServiceName,
                s.ImagePath,
                bs.PriceAtBooking,
                COALESCE(assignmentInfo.AssignmentStatus, 'Unassigned') AS ServiceStatus,
                assignmentInfo.ProviderName,
                r.ReviewID,
                r.Rating,
                r.Comment,
                r.ReviewDate,
                paymentInfo.PaymentID,
                paymentInfo.Amount,
                paymentInfo.PaymentMethod,
                paymentInfo.PaymentDate
            FROM dbo.Booking b
            INNER JOIN dbo.Customer c
                ON c.CustomerID = b.CustomerID
            INNER JOIN dbo.BookingService bs
                ON bs.BookingID = b.BookingID
            INNER JOIN dbo.Service s
                ON s.ServiceID = bs.ServiceID
            OUTER APPLY
            (
                SELECT TOP (1)
                    ba.Status AS AssignmentStatus,
                    u.FullName AS ProviderName
                FROM dbo.BookingAssignment ba
                LEFT JOIN dbo.Provider p
                    ON p.ProviderID = ba.ProviderID
                LEFT JOIN dbo.Users u
                    ON u.UserID = p.UserID
                WHERE ba.BookingServiceID = bs.BookingServiceID
                ORDER BY ba.AssignedAt DESC
            ) assignmentInfo
            LEFT JOIN dbo.Review r
                ON r.BookingServiceID = bs.BookingServiceID

            OUTER APPLY
            (
                SELECT TOP (1)
                    p.PaymentID,
                    p.Amount,
                    p.PaymentMethod,
                    p.PaymentDate
                FROM dbo.Payment p
                WHERE p.BookingServiceID = bs.BookingServiceID
                  AND p.PaymentStatus = 'Paid'
                ORDER BY p.PaymentDate DESC, p.PaymentID DESC
            ) paymentInfo
            WHERE c.UserID = @UserID";

        if (bookingId.HasValue)
            serviceSql += " AND b.BookingID = @BookingID";

        serviceSql += " ORDER BY b.BookingID, bs.BookingServiceID;";

        await using (var command = new SqlCommand(serviceSql, connection))
        {
            command.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;

            if (bookingId.HasValue)
                command.Parameters.Add("@BookingID", SqlDbType.Int).Value = bookingId.Value;

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var currentBookingId = reader.GetInt32(0).ToString();

                var booking = results.FirstOrDefault(
                    b => b.Id == currentBookingId);

                if (booking == null)
                    continue;

                var service = new CustomerServiceSummary
                {
                    BookingServiceID = reader.GetInt32(1),
                    ServiceID = reader.GetInt32(2),
                    ServiceName = reader.GetString(3),
                    ImagePath = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Price = reader.GetDecimal(5),
                    Status = reader.GetString(6),
                    Technician = reader.IsDBNull(7) ? null : reader.GetString(7),

                    HasReview = !reader.IsDBNull(8),
                    ReviewRating = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                    ReviewComment = reader.IsDBNull(10) ? null : reader.GetString(10),
                    ReviewDate = reader.IsDBNull(11) ? null : reader.GetDateTime(11),

                    PaymentID = reader.IsDBNull(12) ? null : reader.GetInt32(12),
                    PaidAmount = reader.IsDBNull(13) ? null : reader.GetDecimal(13),
                    PaymentMethod = reader.IsDBNull(14) ? null : reader.GetString(14),
                    PaymentDate = reader.IsDBNull(15) ? null : reader.GetDateTime(15)
                };

                booking.Services.Add(service);
            }
        }

        // Prepare summary fields for the existing booking list

        // Prepare summary fields for the existing booking list
        foreach (var booking in results)
        {
            if (booking.Services.Count == 0)
                continue;

            var firstService = booking.Services[0];

            booking.ServiceName = booking.Services.Count == 1
                ? firstService.ServiceName
                : $"{firstService.ServiceName} + {booking.Services.Count - 1} more";

            booking.ImagePath = firstService.ImagePath;
            booking.Technician = firstService.Technician;

            var statuses = booking.Services
                .Select(s => (s.Status ?? "").Trim())
                .ToList();

            if (statuses.All(s =>
                s.Equals("Completed", StringComparison.OrdinalIgnoreCase)))
            {
                booking.Status = "Completed";
            }
            else if (statuses.Any(s =>
                s.Equals("Completed (Unpaid)", StringComparison.OrdinalIgnoreCase)))
            {
                booking.Status = "Completed (Unpaid)";
            }
            else if (statuses.Any(s =>
                s.Equals("In Progress", StringComparison.OrdinalIgnoreCase)))
            {
                booking.Status = "In Progress";
            }
            else if (statuses.Any(s =>
                s.Equals("Started", StringComparison.OrdinalIgnoreCase)))
            {
                booking.Status = "Started";
            }
            else if (statuses.Any(s =>
                s.Equals("Assigned", StringComparison.OrdinalIgnoreCase)))
            {
                booking.Status = "Assigned";
            }
            else
            {
                booking.Status = "Pending";
            }
        }


        return results;
    }
}
