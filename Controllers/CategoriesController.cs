using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using Microsoft.Data.SqlClient;
using System.Data;
using System.IO;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin")]
    public class CategoriesController : Controller
    {
        private readonly IWebHostEnvironment _environment;
        private readonly DbConnectionFactory _factory;

        public CategoriesController(
            DbConnectionFactory factory,
            IWebHostEnvironment environment)
        {
            _factory = factory;
            _environment = environment;
        }

        // GET: Categories
        public async Task<IActionResult> Index()
        {
            var categories = new List<Category>();
            var serviceCounts = new Dictionary<int, int>();

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                const string categorySql = @"
                    SELECT CategoryID, CategoryName, Description, IsActive, ImagePath
                    FROM Category
                    ORDER BY CategoryID";

                using (var command = new SqlCommand(categorySql, connection))
                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        categories.Add(new Category
                        {
                            CategoryID = Convert.ToInt32(reader["CategoryID"]),
                            CategoryName = reader["CategoryName"]?.ToString() ?? "",
                            Description = reader["Description"] == DBNull.Value
                                ? null
                                : reader["Description"].ToString(),
                            IsActive = Convert.ToBoolean(reader["IsActive"]),
                            ImagePath = reader["ImagePath"] == DBNull.Value
                                ? null
                                : reader["ImagePath"].ToString()
                        });
                    }
                }

                const string countSql = @"
                    SELECT CategoryID, COUNT(*) AS TotalServices
                    FROM [Service]
                    GROUP BY CategoryID";

                using (var command = new SqlCommand(countSql, connection))
                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        int categoryId = Convert.ToInt32(reader["CategoryID"]);
                        int total = Convert.ToInt32(reader["TotalServices"]);
                        serviceCounts[categoryId] = total;
                    }
                }
            }

            ViewBag.ServiceCounts = serviceCounts;
            return View(categories);
        }

        // GET: Categories/Create
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // POST: Categories/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Category category, IFormFile? imageFile)
        {
            if (!ModelState.IsValid)
                return View(category);

            string? savedImagePath = null;

            try
            {
                savedImagePath = await SaveCategoryImageAsync(imageFile);

                using (var connection = _factory.CreateConnection())
                {
                    await connection.OpenAsync();

                    const string sql = @"
                        INSERT INTO Category
                            (CategoryName, Description, IsActive, ImagePath)
                        VALUES
                            (@CategoryName, @Description, @IsActive, @ImagePath)";

                    using var command = new SqlCommand(sql, connection);

                    command.Parameters.Add("@CategoryName", SqlDbType.NVarChar, 255)
                        .Value = category.CategoryName;

                    command.Parameters.Add("@Description", SqlDbType.NVarChar, -1)
                        .Value = (object?)category.Description ?? DBNull.Value;

                    command.Parameters.Add("@IsActive", SqlDbType.Bit)
                        .Value = category.IsActive;

                    command.Parameters.Add("@ImagePath", SqlDbType.NVarChar, 500)
                        .Value = (object?)savedImagePath ?? DBNull.Value;

                    await command.ExecuteNonQueryAsync();
                }

                TempData["SuccessMessage"] = "Category created successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                DeleteImageFile(savedImagePath);
                ModelState.AddModelError("imageFile", ex.Message);
                return View(category);
            }
            catch
            {
                DeleteImageFile(savedImagePath);
                throw;
            }
        }

        // GET: Categories/Edit
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            Category? category = null;

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                const string sql = @"
                    SELECT CategoryID, CategoryName, Description, IsActive, ImagePath
                    FROM Category
                    WHERE CategoryID = @CategoryID";

                using var command = new SqlCommand(sql, connection);
                command.Parameters.Add("@CategoryID", SqlDbType.Int).Value = id.Value;

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    category = new Category
                    {
                        CategoryID = Convert.ToInt32(reader["CategoryID"]),
                        CategoryName = reader["CategoryName"]?.ToString() ?? "",
                        Description = reader["Description"] == DBNull.Value
                            ? null
                            : reader["Description"].ToString(),
                        IsActive = Convert.ToBoolean(reader["IsActive"]),
                        ImagePath = reader["ImagePath"] == DBNull.Value
                            ? null
                            : reader["ImagePath"].ToString()
                    };
                }
            }

            if (category == null)
                return NotFound();

            return View(category);
        }

        // POST: Categories/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            [Bind("CategoryID,CategoryName,Description,IsActive")]
            Category category,
            IFormFile? imageFile)
        {
            // The Edit modal posts CategoryID as a hidden form field.
            // Use that value because the form action does not include an /{id} route segment.
            int id = category.CategoryID;

            if (id <= 0)
                return BadRequest("Category ID is missing.");

            if (!ModelState.IsValid)
                return View(category);

            string? oldImagePath = null;
            string? newImagePath = null;

            try
            {
                // Read the current image path so it can be kept when no new image is uploaded.
                using (var connection = _factory.CreateConnection())
                {
                    await connection.OpenAsync();

                    const string getImageSql = @"
                        SELECT ImagePath
                        FROM Category
                        WHERE CategoryID = @CategoryID";

                    using var getImageCommand = new SqlCommand(getImageSql, connection);
                    getImageCommand.Parameters.Add("@CategoryID", SqlDbType.Int).Value = id;

                    object? result = await getImageCommand.ExecuteScalarAsync();

                    if (result == null)
                        return NotFound();

                    oldImagePath = result == DBNull.Value ? null : result.ToString();

                    newImagePath = await SaveCategoryImageAsync(imageFile);
                    string? imagePathToSave = newImagePath ?? oldImagePath;

                    const string updateSql = @"
                        UPDATE Category
                        SET CategoryName = @CategoryName,
                            Description = @Description,
                            IsActive = @IsActive,
                            ImagePath = @ImagePath
                        WHERE CategoryID = @CategoryID";

                    using var updateCommand = new SqlCommand(updateSql, connection);

                    updateCommand.Parameters.Add("@CategoryID", SqlDbType.Int).Value = category.CategoryID;
                    updateCommand.Parameters.Add("@CategoryName", SqlDbType.NVarChar, 255)
                        .Value = category.CategoryName;
                    updateCommand.Parameters.Add("@Description", SqlDbType.NVarChar, -1)
                        .Value = (object?)category.Description ?? DBNull.Value;
                    updateCommand.Parameters.Add("@IsActive", SqlDbType.Bit)
                        .Value = category.IsActive;
                    updateCommand.Parameters.Add("@ImagePath", SqlDbType.NVarChar, 500)
                        .Value = (object?)imagePathToSave ?? DBNull.Value;

                    int rows = await updateCommand.ExecuteNonQueryAsync();

                    if (rows == 0)
                    {
                        DeleteImageFile(newImagePath);
                        return NotFound();
                    }
                }

                // Remove the previous uploaded image only after the database update succeeds.
                if (!string.IsNullOrWhiteSpace(newImagePath) &&
                    !string.Equals(oldImagePath, newImagePath, StringComparison.OrdinalIgnoreCase))
                {
                    DeleteImageFile(oldImagePath);
                }

                TempData["SuccessMessage"] = "Category updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                DeleteImageFile(newImagePath);
                category.ImagePath = oldImagePath;
                ModelState.AddModelError("imageFile", ex.Message);
                return View(category);
            }
            catch
            {
                DeleteImageFile(newImagePath);
                throw;
            }
        }

        // POST: Categories/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            string? imagePath = null;

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                const string getImageSql = @"
                    SELECT ImagePath
                    FROM Category
                    WHERE CategoryID = @CategoryID";

                using (var getImageCommand = new SqlCommand(getImageSql, connection))
                {
                    getImageCommand.Parameters.Add("@CategoryID", SqlDbType.Int).Value = id;
                    object? result = await getImageCommand.ExecuteScalarAsync();

                    if (result == null)
                        return NotFound();

                    imagePath = result == DBNull.Value ? null : result.ToString();
                }

                const string checkServicesSql = @"
                    SELECT COUNT(1)
                    FROM [Service]
                    WHERE CategoryID = @CategoryID";

                using (var checkCommand = new SqlCommand(checkServicesSql, connection))
                {
                    checkCommand.Parameters.Add("@CategoryID", SqlDbType.Int).Value = id;
                    int hasServices = Convert.ToInt32(await checkCommand.ExecuteScalarAsync());

                    if (hasServices > 0)
                    {
                        TempData["ErrorMessage"] =
                            "Cannot delete this category because it has services.";
                        return RedirectToAction(nameof(Index));
                    }
                }

                const string deleteSql = @"
                    DELETE FROM Category
                    WHERE CategoryID = @CategoryID";

                using (var deleteCommand = new SqlCommand(deleteSql, connection))
                {
                    deleteCommand.Parameters.Add("@CategoryID", SqlDbType.Int).Value = id;
                    await deleteCommand.ExecuteNonQueryAsync();
                }
            }

            DeleteImageFile(imagePath);

            TempData["SuccessMessage"] = "Category deleted successfully.";
            return RedirectToAction(nameof(Index));
        }

        private async Task<string?> SaveCategoryImageAsync(IFormFile? imageFile)
        {
            if (imageFile == null || imageFile.Length == 0)
                return null;

            string[] allowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
            string extension = Path.GetExtension(imageFile.FileName).ToLowerInvariant();

            if (!allowedExtensions.Contains(extension))
                throw new InvalidOperationException(
                    "Only JPG, JPEG, PNG and WEBP images are allowed.");

            if (imageFile.Length > 5 * 1024 * 1024)
                throw new InvalidOperationException(
                    "Image size must not exceed 5 MB.");

            if (string.IsNullOrWhiteSpace(_environment.WebRootPath))
                throw new InvalidOperationException("The web root folder is not configured.");

            string folder = Path.Combine(
                _environment.WebRootPath,
                "images",
                "categories");

            Directory.CreateDirectory(folder);

            string fileName = $"{Guid.NewGuid()}{extension}";
            string filePath = Path.Combine(folder, fileName);

            await using (var stream = new FileStream(filePath, FileMode.CreateNew))
            {
                await imageFile.CopyToAsync(stream);
            }

            return $"/images/categories/{fileName}";
        }

        private void DeleteImageFile(string? imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
                return;

            // Only delete files stored in this controller's categories upload folder.
            string normalizedPath = imagePath.Replace('/', Path.DirectorySeparatorChar)
                                              .TrimStart(Path.DirectorySeparatorChar);

            string expectedPrefix = Path.Combine("images", "categories")
                                        + Path.DirectorySeparatorChar;

            if (!normalizedPath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
                return;

            string fullPath = Path.GetFullPath(
                Path.Combine(_environment.WebRootPath, normalizedPath));

            string categoryFolder = Path.GetFullPath(
                Path.Combine(_environment.WebRootPath, "images", "categories"))
                + Path.DirectorySeparatorChar;

            if (fullPath.StartsWith(categoryFolder, StringComparison.OrdinalIgnoreCase) &&
                System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }
        }
    }
}
