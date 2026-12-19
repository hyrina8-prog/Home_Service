using HomeServiceBooking.Data;
using HomeService.Frontend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace HomeServiceBooking.Areas.Customer.Controllers;

[Area("Customer")]
public class HomeController(DbConnectionFactory factory) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewBag.IsLoggedIn = User.Identity?.IsAuthenticated == true;
        var model = new HomePageViewModel();

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        const string categorySql = @"
            SELECT CategoryID, CategoryName, Description, ImagePath
            FROM Category
            WHERE IsActive = 1
            ORDER BY CategoryName;";

        await using (var command = new SqlCommand(categorySql, connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                model.Categories.Add(new CategoryItem
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Description = reader.IsDBNull(2) ? null : reader.GetString(2),
                    ImagePath = reader.IsDBNull(3) ? null : reader.GetString(3)
                });
            }
        }

        const string servicesSql = @"
            SELECT TOP (3)
                s.ServiceID,
                s.ServiceName,
                c.CategoryName,
                ISNULL(s.Description, ''),
                s.Price,
                ISNULL(s.EstimatedDurationMinutes, 60),
                s.ImagePath,
                ISNULL(rv.AverageRating, 0),
                ISNULL(rv.ReviewCount, 0)
            FROM [Service] s
            INNER JOIN Category c ON c.CategoryID = s.CategoryID
            OUTER APPLY
            (
                SELECT AVG(CAST(r.Rating AS decimal(10,2))) AS AverageRating,
                       COUNT(*) AS ReviewCount
                FROM Review r
                INNER JOIN Booking b ON b.BookingID = r.BookingID
                INNER JOIN BookingService bs ON bs.BookingID = b.BookingID
                WHERE bs.ServiceID = s.ServiceID
            ) rv
            OUTER APPLY
            (
                SELECT COUNT(DISTINCT bs.BookingID) AS BookingCount
                FROM BookingService bs
                INNER JOIN Booking b ON b.BookingID = bs.BookingID
                WHERE bs.ServiceID = s.ServiceID
            ) popularity
            WHERE s.IsActive = 1 AND c.IsActive = 1
            ORDER BY popularity.BookingCount DESC, s.ServiceID DESC;";

        await using (var command = new SqlCommand(servicesSql, connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                model.FeaturedServices.Add(new ServiceItem
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Category = reader.GetString(2),
                    Description = reader.GetString(3),
                    Price = reader.GetDecimal(4),
                    DurationMinutes = reader.GetInt32(5),
                    ImagePath = reader.IsDBNull(6) ? null : reader.GetString(6),
                    Rating = Convert.ToDouble(reader.GetDecimal(7)),
                    Reviews = reader.GetInt32(8)
                });
            }
        }

        return View(model);
    }

    public IActionResult HowItWorks() => View();
    public IActionResult Privacy() => View();
    public IActionResult Error() => View();
}
