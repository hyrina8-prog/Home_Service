using HomeServiceBooking.Data;
using HomeService.Frontend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;

namespace HomeServiceBooking.Areas.Customer.Controllers;

[Area("Customer")]
public class ContactController(DbConnectionFactory factory) : Controller
{
    [HttpGet]
    public IActionResult Index() => View(new ContactInput());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ContactInput input)
    {
        if (!ModelState.IsValid) return View(input);

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
            INSERT INTO ContactMessage (Name, Email, Subject, Message, CreatedAt, Status)
            VALUES (@Name, @Email, @Subject, @Message, @CreatedAt, 'New');";

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 150).Value = input.Name.Trim();
        command.Parameters.Add("@Email", SqlDbType.NVarChar, 255).Value = input.Email.Trim();
        command.Parameters.Add("@Subject", SqlDbType.NVarChar, 200).Value = input.Subject.Trim();
        command.Parameters.Add("@Message", SqlDbType.NVarChar, 2000).Value = input.Message.Trim();
        command.Parameters.Add("@CreatedAt", SqlDbType.DateTime2).Value = DateTime.Now;

        await command.ExecuteNonQueryAsync();

        TempData["Notice"] = "Your message has been submitted successfully.";
        return RedirectToAction(nameof(Index));
    }
}
