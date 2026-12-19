using HomeServiceBooking.Data;
using HomeService.Frontend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;

namespace HomeServiceBooking.Areas.Customer.Controllers;

[Area("Customer")]
public class ServicesController(DbConnectionFactory factory) : Controller
{
    private async Task<List<ServiceItem>> Load(string? category = null, string? query = null, int? id = null)
    {
        var services = new List<ServiceItem>();

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        var sql = @"
            SELECT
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
            WHERE s.IsActive = 1 AND c.IsActive = 1";

        if (id.HasValue) sql += " AND s.ServiceID = @Id";
        if (!string.IsNullOrWhiteSpace(category)) sql += " AND c.CategoryName = @Category";
        if (!string.IsNullOrWhiteSpace(query)) sql += " AND (s.ServiceName LIKE @Query OR s.Description LIKE @Query)";
        sql += " ORDER BY s.ServiceName;";

        await using var command = new SqlCommand(sql, connection);
        if (id.HasValue)
            command.Parameters.Add("@Id", SqlDbType.Int).Value = id.Value;
        if (!string.IsNullOrWhiteSpace(category))
            command.Parameters.Add("@Category", SqlDbType.NVarChar, 100).Value = category;
        if (!string.IsNullOrWhiteSpace(query))
            command.Parameters.Add("@Query", SqlDbType.NVarChar, 300).Value = "%" + query.Trim() + "%";

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            services.Add(new ServiceItem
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

        return services;
    }

    public async Task<IActionResult> Index(string? category, string? q)
    {
        ViewBag.Category = category;
        ViewBag.Query = q;

        var services = await Load(category, q);
        var categories = new List<string>();

        await using (var connection = factory.CreateConnection())
        {
            await connection.OpenAsync();
            const string sql = "SELECT CategoryName FROM Category WHERE IsActive = 1 ORDER BY CategoryName;";
            await using var command = new SqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                categories.Add(reader.GetString(0));
        }

        ViewBag.Categories = categories;
        return View(services);
    }



    public async Task<IActionResult> Categories()
    {
        var categories = new List<CategoryItem>();

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
        SELECT
            c.CategoryID,
            c.CategoryName,
            c.Description,
            c.ImagePath,
            (
                SELECT COUNT(*)
                FROM [Service] s
                WHERE s.CategoryID = c.CategoryID
                  AND s.IsActive = 1
            ) AS ServiceCount
        FROM Category c
        WHERE c.IsActive = 1
        ORDER BY c.CategoryName;";

        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            categories.Add(new CategoryItem
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Description = reader.IsDBNull(2) ? null : reader.GetString(2),
                ImagePath = reader.IsDBNull(3) ? null : reader.GetString(3),
                ServiceCount = reader.GetInt32(4)
            });
        }

        return View(categories);
    }



    public async Task<IActionResult> Details(int id)
    {
        var service = (await Load(id: id)).FirstOrDefault();
        return service == null ? NotFound() : View(service);
    }
}
