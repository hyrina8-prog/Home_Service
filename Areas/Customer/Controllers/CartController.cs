using HomeServiceBooking.Data;
using HomeService.Frontend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Text.Json;

namespace HomeServiceBooking.Areas.Customer.Controllers;

[Area("Customer")]
public class CartController(DbConnectionFactory factory) : Controller
{
    private const string CartSessionKey = "CustomerCart";

    private List<int> GetCartIds()
    {
        var json = HttpContext.Session.GetString(CartSessionKey);
        if (string.IsNullOrWhiteSpace(json)) return new List<int>();

        try
        {
            return JsonSerializer.Deserialize<List<int>>(json)?.Distinct().ToList() ?? new List<int>();
        }
        catch (JsonException)
        {
            return new List<int>();
        }
    }

    private void SaveCartIds(List<int> ids)
    {
        HttpContext.Session.SetString(CartSessionKey, JsonSerializer.Serialize(ids.Distinct().ToList()));
    }

    public async Task<IActionResult> Index()
    {
        var ids = GetCartIds();
        var lines = new List<CartLine>();
        if (ids.Count == 0) return View(lines);

        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        var parameters = ids.Select((id, index) => $"@id{index}").ToArray();
        var sql = $@"
            SELECT s.ServiceID, s.ServiceName, c.CategoryName, ISNULL(s.Description, ''),
                   s.Price, ISNULL(s.EstimatedDurationMinutes, 60), s.ImagePath
            FROM [Service] s
            INNER JOIN Category c ON c.CategoryID = s.CategoryID
            WHERE s.IsActive = 1 AND c.IsActive = 1
              AND s.ServiceID IN ({string.Join(",", parameters)})
            ORDER BY s.ServiceName;";

        await using var command = new SqlCommand(sql, connection);
        for (var i = 0; i < ids.Count; i++)
            command.Parameters.Add(parameters[i], SqlDbType.Int).Value = ids[i];

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lines.Add(new CartLine
            {
                Service = new ServiceItem
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Category = reader.GetString(2),
                    Description = reader.GetString(3),
                    Price = reader.GetDecimal(4),
                    DurationMinutes = reader.GetInt32(5),
                    ImagePath = reader.IsDBNull(6) ? null : reader.GetString(6)
                },
                Quantity = 1
            });
        }

        // Remove services that were deleted or deactivated since they were added.
        SaveCartIds(lines.Select(x => x.Service.Id).ToList());
        return View(lines);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int id)
    {
        await using var connection = factory.CreateConnection();
        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT COUNT(1) FROM [Service] s INNER JOIN Category c ON c.CategoryID=s.CategoryID WHERE s.ServiceID=@id AND s.IsActive=1 AND c.IsActive=1",
            connection);
        command.Parameters.Add("@id", SqlDbType.Int).Value = id;

        if (Convert.ToInt32(await command.ExecuteScalarAsync()) == 0)
        {
            TempData["Notice"] = "This service is currently unavailable.";
            return RedirectToAction("Index", "Services");
        }

        var ids = GetCartIds();
        if (!ids.Contains(id)) ids.Add(id);
        SaveCartIds(ids);

        TempData["Notice"] = "Service added to your cart.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Remove(int id)
    {
        var ids = GetCartIds();
        ids.Remove(id);
        SaveCartIds(ids);
        TempData["Notice"] = "The selected service was removed from your cart.";
        return RedirectToAction(nameof(Index));
    }
}
