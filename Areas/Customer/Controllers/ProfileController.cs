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
public class ProfileController(DbConnectionFactory factory) : Controller
{
    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("User is not signed in."));

    public async Task<IActionResult> Index()
    {
        var model = new CustomerProfileViewModel();

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
            SELECT u.UserID, u.FullName, u.Email, ISNULL(u.Phone, ''),
                   ISNULL(c.Address, ''), u.CreatedAt,
                   COUNT(DISTINCT b.BookingID) AS TotalBookings,
                   COUNT(DISTINCT CASE WHEN b.Status = 'Completed' THEN b.BookingID END) AS CompletedBookings
            FROM [Users] u
            LEFT JOIN Customer c ON c.UserID = u.UserID
            LEFT JOIN Booking b ON b.CustomerID = c.CustomerID
            WHERE u.UserID = @UserID
            GROUP BY u.UserID, u.FullName, u.Email, u.Phone, c.Address, u.CreatedAt;";

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@UserID", SqlDbType.Int).Value = CurrentUserId;

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return NotFound();

        var fullName = reader.GetString(1).Trim();
        var split = fullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);

        model.UserId = reader.GetInt32(0);
        model.FirstName = split.Length > 0 ? split[0] : "";
        model.LastName = split.Length > 1 ? split[1] : "";
        model.Email = reader.GetString(2);
        model.Phone = reader.GetString(3);
        model.Address = reader.GetString(4);
        model.MemberSince = reader.GetDateTime(5);
        model.TotalBookings = reader.GetInt32(6);
        model.CompletedBookings = reader.GetInt32(7);

        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(CustomerProfileViewModel input)
    {
        if (string.IsNullOrWhiteSpace(input.FirstName) || string.IsNullOrWhiteSpace(input.LastName))
        {
            ModelState.AddModelError("", "Please enter your first and last name.");
            return View("Index", input);
        }

        var fullName = (input.FirstName.Trim() + " " + input.LastName.Trim()).Trim();

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            await using (var updateUser = new SqlCommand(
                "UPDATE [Users] SET FullName=@FullName, Phone=@Phone WHERE UserID=@UserID",
                connection, (SqlTransaction)transaction))
            {
                updateUser.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = fullName;
                updateUser.Parameters.Add("@Phone", SqlDbType.NVarChar, 20).Value =
                    string.IsNullOrWhiteSpace(input.Phone) ? DBNull.Value : input.Phone.Trim();
                updateUser.Parameters.Add("@UserID", SqlDbType.Int).Value = CurrentUserId;

                if (await updateUser.ExecuteNonQueryAsync() == 0)
                    throw new InvalidOperationException("Customer account was not found.");
            }

            await using (var updateCustomer = new SqlCommand(
                @"IF EXISTS (SELECT 1 FROM Customer WHERE UserID=@UserID)
                      UPDATE Customer SET Address=@Address WHERE UserID=@UserID;
                  ELSE
                      INSERT INTO Customer(UserID, Address) VALUES(@UserID, @Address);",
                connection, (SqlTransaction)transaction))
            {
                updateCustomer.Parameters.Add("@UserID", SqlDbType.Int).Value = CurrentUserId;
                updateCustomer.Parameters.Add("@Address", SqlDbType.NVarChar, 255).Value =
                    string.IsNullOrWhiteSpace(input.Address) ? DBNull.Value : input.Address.Trim();
                await updateCustomer.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
            TempData["Notice"] = "Your profile has been updated.";
            return RedirectToAction(nameof(Index));
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}
