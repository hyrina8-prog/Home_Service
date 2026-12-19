
using HomeServiceBooking.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Claims;

namespace HomeServiceBooking.Areas.Customer.Controllers;

[Area("Customer")]
[Authorize(Roles = "Customer")]
public class PaymentsController(DbConnectionFactory factory) : Controller
{
    // Display Demo Payment page
    [HttpGet]
    public async Task<IActionResult> Checkout(int bookingServiceId)
    {
        var userId = int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!
        );

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
            SELECT
                bs.BookingServiceID,
                bs.BookingID,
                s.ServiceName,
                bs.PriceAtBooking,
                b.ScheduledDate,
                b.ScheduledTime,
                b.Address
            FROM dbo.BookingService bs
            INNER JOIN dbo.Booking b
                ON b.BookingID = bs.BookingID
            INNER JOIN dbo.Customer c
                ON c.CustomerID = b.CustomerID
            INNER JOIN dbo.Service s
                ON s.ServiceID = bs.ServiceID
            WHERE bs.BookingServiceID = @BookingServiceID
              AND c.UserID = @UserID
              AND EXISTS (
                  SELECT 1
                  FROM dbo.BookingAssignment ba
                  WHERE ba.BookingServiceID = bs.BookingServiceID
                    AND ba.Status = 'Completed (Unpaid)'
              )
              AND NOT EXISTS (
                  SELECT 1
                  FROM dbo.Payment p
                  WHERE p.BookingServiceID = bs.BookingServiceID
                    AND p.PaymentStatus = 'Paid'
              );";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@BookingServiceID", SqlDbType.Int)
            .Value = bookingServiceId;

        command.Parameters.Add("@UserID", SqlDbType.Int)
            .Value = userId;

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return NotFound();

        ViewBag.BookingServiceID = reader.GetInt32(0);
        ViewBag.BookingID = reader.GetInt32(1);
        ViewBag.ServiceName = reader.GetString(2);
        ViewBag.Amount = reader.GetDecimal(3);
        ViewBag.BookingDate = reader.GetDateTime(4);
        ViewBag.BookingTime = reader.GetTimeSpan(5);
        ViewBag.Address = reader.IsDBNull(6)
            ? "Address not available"
            : reader.GetString(6);

        return View();
    }


    // Display Confirm Payment page before processing payment
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(
        int bookingServiceId,
        string paymentMethod)
    {
        var userId = int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!
        );

        var allowedMethods = new[]
        {
            "Demo ABA",
            "Demo KHQR",
            "Demo Cash"
        };

        if (string.IsNullOrWhiteSpace(paymentMethod) ||
            !allowedMethods.Contains(paymentMethod))
        {
            TempData["PaymentError"] = "Please select a valid payment method.";

            return RedirectToAction(
                nameof(Checkout),
                new { bookingServiceId }
            );
        }

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
            SELECT
                bs.BookingServiceID,
                bs.BookingID,
                s.ServiceName,
                bs.PriceAtBooking,
                b.ScheduledDate,
                b.ScheduledTime,
                b.Address
            FROM dbo.BookingService bs
            INNER JOIN dbo.Booking b
                ON b.BookingID = bs.BookingID
            INNER JOIN dbo.Customer c
                ON c.CustomerID = b.CustomerID
            INNER JOIN dbo.Service s
                ON s.ServiceID = bs.ServiceID
            WHERE bs.BookingServiceID = @BookingServiceID
              AND c.UserID = @UserID
              AND EXISTS (
                  SELECT 1
                  FROM dbo.BookingAssignment ba
                  WHERE ba.BookingServiceID = bs.BookingServiceID
                    AND ba.Status = 'Completed (Unpaid)'
              )
              AND NOT EXISTS (
                  SELECT 1
                  FROM dbo.Payment p
                  WHERE p.BookingServiceID = bs.BookingServiceID
                    AND p.PaymentStatus = 'Paid'
              );";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@BookingServiceID", SqlDbType.Int)
            .Value = bookingServiceId;

        command.Parameters.Add("@UserID", SqlDbType.Int)
            .Value = userId;

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return NotFound();

        ViewBag.BookingServiceID = reader.GetInt32(0);
        ViewBag.BookingID = reader.GetInt32(1);
        ViewBag.ServiceName = reader.GetString(2);
        ViewBag.Amount = reader.GetDecimal(3);
        ViewBag.BookingDate = reader.GetDateTime(4);
        ViewBag.BookingTime = reader.GetTimeSpan(5);
        ViewBag.Address = reader.IsDBNull(6)
            ? "Address not available"
            : reader.GetString(6);

        ViewBag.PaymentMethod = paymentMethod;

        return View("Confirm");
    }


    // Confirm Demo Payment
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(
        int bookingServiceId,
        string paymentMethod)
    {
        var userId = int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!
        );

        // Allow only the Demo payment methods
        var allowedMethods = new[]
        {
            "Demo ABA",
            "Demo KHQR",
            "Demo Cash"
        };

        if (!allowedMethods.Contains(paymentMethod))
        {
            TempData["PaymentError"] = "Invalid payment method.";

            return RedirectToAction(
                nameof(Checkout),
                new { bookingServiceId }
            );
        }

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                IsolationLevel.Serializable
            );

        try
        {
            // 1. Verify customer ownership and unpaid service
            const string checkSql = @"
            SELECT
                bs.BookingID,
                bs.PriceAtBooking,
                ba.AssignmentID
            FROM dbo.BookingService bs WITH (UPDLOCK, HOLDLOCK)
            INNER JOIN dbo.Booking b
                ON b.BookingID = bs.BookingID
            INNER JOIN dbo.Customer c
                ON c.CustomerID = b.CustomerID
            INNER JOIN dbo.BookingAssignment ba WITH (UPDLOCK, HOLDLOCK)
                ON ba.BookingServiceID = bs.BookingServiceID
            WHERE bs.BookingServiceID = @BookingServiceID
              AND c.UserID = @UserID
              AND ba.Status = 'Completed (Unpaid)'
              AND NOT EXISTS (
                  SELECT 1
                  FROM dbo.Payment p WITH (UPDLOCK, HOLDLOCK)
                  WHERE p.BookingServiceID = bs.BookingServiceID
                    AND p.PaymentStatus = 'Paid'
              );";

            int bookingId;
            int assignmentId;
            decimal amount;

            await using (var checkCommand =
                new SqlCommand(checkSql, connection, transaction))
            {
                checkCommand.Parameters.Add(
                    "@BookingServiceID", SqlDbType.Int
                ).Value = bookingServiceId;

                checkCommand.Parameters.Add(
                    "@UserID", SqlDbType.Int
                ).Value = userId;

                await using var reader =
                    await checkCommand.ExecuteReaderAsync();

                if (!await reader.ReadAsync())
                {
                    await reader.CloseAsync();
                    await transaction.RollbackAsync();

                    TempData["PaymentError"] =
                        "Payment unavailable. This service may already be paid or is not eligible for payment.";

                    return RedirectToAction(
                        "Index", "Bookings",
                        new { area = "Customer" }
                    );
                }

                bookingId = reader.GetInt32(0);
                amount = reader.GetDecimal(1);
                assignmentId = reader.GetInt32(2);
            }

            // 2. Update the service assignment
            const string updateSql = @"
                UPDATE dbo.BookingAssignment
                SET Status = 'Completed'
                WHERE AssignmentID = @AssignmentID
                  AND BookingServiceID = @BookingServiceID
                  AND Status = 'Completed (Unpaid)';";

            int updatedRows;

            await using (var updateCommand =
                new SqlCommand(updateSql, connection, transaction))
            {
                updateCommand.Parameters.Add(
                     "@AssignmentID", SqlDbType.Int
                 ).Value = assignmentId;

                updateCommand.Parameters.Add(
                    "@BookingServiceID", SqlDbType.Int
                ).Value = bookingServiceId;

                updatedRows =
                    await updateCommand.ExecuteNonQueryAsync();
            }

            if (updatedRows == 0)
            {
                await transaction.RollbackAsync();

                TempData["PaymentError"] =
                    "Service status could not be updated.";

                return RedirectToAction(
                    "Index", "Bookings",
                    new { area = "Customer" }
                );
            }

            // 3. Save Demo Payment
            const string insertSql = @"
                INSERT INTO dbo.Payment
                (
                    BookingID,
                    BookingServiceID,
                    Amount,
                    PaymentMethod,
                    PaymentStatus,
                    PaymentDate
                )
                VALUES
                (
                    @BookingID,
                    @BookingServiceID,
                    @Amount,
                    @PaymentMethod,
                    'Paid',
                    SYSDATETIME()
                );";

            await using (var insertCommand =
                new SqlCommand(insertSql, connection, transaction))
            {
                insertCommand.Parameters.Add(
                    "@BookingID", SqlDbType.Int
                ).Value = bookingId;

                insertCommand.Parameters.Add(
                    "@BookingServiceID", SqlDbType.Int
                ).Value = bookingServiceId;

                var amountParameter = insertCommand.Parameters.Add(
                    "@Amount", SqlDbType.Decimal
                );
                amountParameter.Precision = 18;
                amountParameter.Scale = 2;
                amountParameter.Value = amount;

                insertCommand.Parameters.Add(
                    "@PaymentMethod", SqlDbType.NVarChar, 60
                ).Value = paymentMethod;

                await insertCommand.ExecuteNonQueryAsync();
            }

            // 4. Commit both database changes
            await transaction.CommitAsync();

            TempData["PaymentSuccess"] =
                "Demo payment completed successfully!";

            return RedirectToAction(
                "Details", "Bookings",
                new
                {
                    area = "Customer",
                    id = bookingId.ToString()
                }
            );
        }
        catch
        {
            await transaction.RollbackAsync();

            TempData["PaymentError"] =
                "Payment failed. No changes were saved.";

            return RedirectToAction(
                nameof(Checkout),
                new { bookingServiceId }
            );
        }
    }
}
