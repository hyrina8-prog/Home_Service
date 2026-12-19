using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using System.Data;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin")]
    public class ServicesController : Controller
    {
        private readonly DbConnectionFactory _connectionFactory;
        private readonly IWebHostEnvironment _environment;

        public ServicesController(DbConnectionFactory connectionFactory, IWebHostEnvironment environment)
        {
            _connectionFactory = connectionFactory;
            _environment = environment;
        }

        public async Task<IActionResult> Index()
        {
            var services = new List<Service>();
            var categories = new List<Category>();
            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string serviceSql = @"SELECT s.ServiceID, s.CategoryID, s.ServiceName, s.Description, s.Price,
                s.EstimatedDurationMinutes, s.IsActive, s.ImagePath,
                c.CategoryName, c.Description AS CategoryDescription, c.IsActive AS CategoryIsActive
                FROM Service s INNER JOIN Category c ON s.CategoryID = c.CategoryID ORDER BY s.ServiceID";
            using (var command = new SqlCommand(serviceSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var category = new Category
                    {
                        CategoryID = reader.GetInt32(reader.GetOrdinal("CategoryID")),
                        CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
                        Description = reader.IsDBNull(reader.GetOrdinal("CategoryDescription")) ? null : reader.GetString(reader.GetOrdinal("CategoryDescription")),
                        IsActive = reader.GetBoolean(reader.GetOrdinal("CategoryIsActive"))
                    };
                    services.Add(new Service
                    {
                        ServiceID = reader.GetInt32(reader.GetOrdinal("ServiceID")),
                        CategoryID = reader.GetInt32(reader.GetOrdinal("CategoryID")),
                        ServiceName = reader.GetString(reader.GetOrdinal("ServiceName")),
                        Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? null : reader.GetString(reader.GetOrdinal("Description")),
                        Price = reader.GetDecimal(reader.GetOrdinal("Price")),
                        EstimatedDurationMinutes = reader.IsDBNull(reader.GetOrdinal("EstimatedDurationMinutes")) ? null : reader.GetInt32(reader.GetOrdinal("EstimatedDurationMinutes")),
                        IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                        ImagePath = reader.IsDBNull(reader.GetOrdinal("ImagePath")) ? null : reader.GetString(reader.GetOrdinal("ImagePath")),
                        Category = category
                    });
                }
            }

            const string categorySql = @"SELECT CategoryID, CategoryName, Description, IsActive FROM Category WHERE IsActive = 1 ORDER BY CategoryName";
            using (var command = new SqlCommand(categorySql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                    categories.Add(new Category { CategoryID = reader.GetInt32(0), CategoryName = reader.GetString(1), Description = reader.IsDBNull(2) ? null : reader.GetString(2), IsActive = reader.GetBoolean(3) });
            }
            ViewBag.Categories = categories;
            return View(services);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Service service, IFormFile? imageFile)
        {
            if (!ModelState.IsValid || string.IsNullOrWhiteSpace(service.ServiceName))
            {
                TempData["ErrorMessage"] = "Please check the service information.";
                return RedirectToAction(nameof(Index));
            }

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();
            if (!await IsActiveCategory(connection, service.CategoryID))
            {
                TempData["ErrorMessage"] = "Please select a valid active category.";
                return RedirectToAction(nameof(Index));
            }

            string? savedPath = null;
            try
            {
                savedPath = await SaveServiceImage(imageFile);
                const string sql = @"INSERT INTO Service (CategoryID, ServiceName, Description, Price, EstimatedDurationMinutes, IsActive, ImagePath)
                    VALUES (@CategoryID, @ServiceName, @Description, @Price, @EstimatedDurationMinutes, @IsActive, @ImagePath)";
                using var command = new SqlCommand(sql, connection);
                AddServiceParameters(command, service);
                command.Parameters.Add("@ImagePath", SqlDbType.NVarChar, 500).Value = (object?)savedPath ?? DBNull.Value;
                await command.ExecuteNonQueryAsync();
            }
            catch
            {
                DeleteLocalImage(savedPath);
                throw;
            }
            TempData["SuccessMessage"] = "Service added successfully!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id,
            [Bind("ServiceID,ServiceName,CategoryID,Description,Price,EstimatedDurationMinutes,IsActive")] Service service,
            IFormFile? imageFile)
        {
            if (id != service.ServiceID) return NotFound();
            if (!ModelState.IsValid || string.IsNullOrWhiteSpace(service.ServiceName))
            {
                TempData["ErrorMessage"] = "Please check the service information.";
                return RedirectToAction(nameof(Index));
            }

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();
            if (!await IsActiveCategory(connection, service.CategoryID))
            {
                TempData["ErrorMessage"] = "Please select a valid active category.";
                return RedirectToAction(nameof(Index));
            }

            string? oldPath;
            using (var getOld = new SqlCommand("SELECT ImagePath FROM Service WHERE ServiceID = @id", connection))
            {
                getOld.Parameters.Add("@id", SqlDbType.Int).Value = id;
                var value = await getOld.ExecuteScalarAsync();
                if (value == null) return NotFound();
                oldPath = value == DBNull.Value ? null : Convert.ToString(value);
            }

            string? newPath = null;
            try
            {
                newPath = await SaveServiceImage(imageFile);
                const string sql = @"UPDATE Service SET ServiceName=@ServiceName, CategoryID=@CategoryID, Description=@Description,
                    Price=@Price, EstimatedDurationMinutes=@EstimatedDurationMinutes, IsActive=@IsActive,
                    ImagePath=CASE WHEN @HasNewImage=1 THEN @ImagePath ELSE ImagePath END WHERE ServiceID=@ServiceID";
                using var command = new SqlCommand(sql, connection);
                AddServiceParameters(command, service);
                command.Parameters.Add("@ServiceID", SqlDbType.Int).Value = id;
                command.Parameters.Add("@HasNewImage", SqlDbType.Bit).Value = newPath != null;
                command.Parameters.Add("@ImagePath", SqlDbType.NVarChar, 500).Value = (object?)newPath ?? DBNull.Value;
                if (await command.ExecuteNonQueryAsync() == 0) { DeleteLocalImage(newPath); return NotFound(); }
            }
            catch
            {
                DeleteLocalImage(newPath);
                throw;
            }
            if (newPath != null) DeleteLocalImage(oldPath);
            TempData["SuccessMessage"] = "Service updated successfully!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();
            string? imagePath;
            using (var getImage = new SqlCommand("SELECT ImagePath FROM Service WHERE ServiceID=@id", connection))
            {
                getImage.Parameters.Add("@id", SqlDbType.Int).Value = id;
                var value = await getImage.ExecuteScalarAsync();
                if (value == null) return NotFound();
                imagePath = value == DBNull.Value ? null : Convert.ToString(value);
            }
            using (var command = new SqlCommand("DELETE FROM Service WHERE ServiceID=@ServiceID", connection))
            {
                command.Parameters.Add("@ServiceID", SqlDbType.Int).Value = id;
                if (await command.ExecuteNonQueryAsync() == 0) return NotFound();
            }
            DeleteLocalImage(imagePath);
            TempData["SuccessMessage"] = "Service deleted successfully!";
            return RedirectToAction(nameof(Index));
        }

        private static async Task<bool> IsActiveCategory(SqlConnection connection, int categoryId)
        {
            using var command = new SqlCommand("SELECT COUNT(1) FROM Category WHERE CategoryID=@CategoryID AND IsActive=1", connection);
            command.Parameters.Add("@CategoryID", SqlDbType.Int).Value = categoryId;
            return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
        }

        private async Task<string?> SaveServiceImage(IFormFile? file)
        {
            if (file == null || file.Length == 0) return null;
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            if (!allowed.Contains(extension)) throw new InvalidOperationException("Only JPG, JPEG, PNG, and WEBP images are allowed.");
            if (file.Length > 5 * 1024 * 1024) throw new InvalidOperationException("Image size must be 5 MB or less.");
            var folder = Path.Combine(_environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot"), "images", "services");
            Directory.CreateDirectory(folder);
            var fileName = $"service_{Guid.NewGuid():N}{extension}";
            await using var stream = new FileStream(Path.Combine(folder, fileName), FileMode.CreateNew);
            await file.CopyToAsync(stream);
            return "/images/services/" + fileName;
        }

        private void DeleteLocalImage(string? relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath) || !relativePath.StartsWith("/images/services/", StringComparison.OrdinalIgnoreCase)) return;
            var root = _environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
            var fullPath = Path.Combine(root, relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
        }

        private static void AddServiceParameters(SqlCommand command, Service service)
        {
            command.Parameters.Add("@CategoryID", SqlDbType.Int).Value = service.CategoryID;
            command.Parameters.Add("@ServiceName", SqlDbType.NVarChar, 150).Value = service.ServiceName;
            command.Parameters.Add("@Description", SqlDbType.NVarChar, 1000).Value = (object?)service.Description ?? DBNull.Value;
            var price = command.Parameters.Add("@Price", SqlDbType.Decimal); price.Precision = 10; price.Scale = 2; price.Value = service.Price;
            command.Parameters.Add("@EstimatedDurationMinutes", SqlDbType.Int).Value = (object?)service.EstimatedDurationMinutes ?? DBNull.Value;
            command.Parameters.Add("@IsActive", SqlDbType.Bit).Value = service.IsActive;
        }
    }
}
