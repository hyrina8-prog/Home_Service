
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using System.Data;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin")]
    public class ProvidersController : Controller
    {
        private readonly DbConnectionFactory _connectionFactory;

        public ProvidersController(DbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        // GET: Providers
        public async Task<IActionResult> Index()
        {
            var providers = new List<Provider>();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            // Get providers and user information
            const string providerSql = @"
                SELECT
                    p.ProviderID,
                    p.UserID,
                    p.Description,
                    p.Status,
                    u.FullName,
                    u.Email,
                    u.Phone,
                    u.Role,
                    u.IsActive,
                    u.CreatedAt,
                    u.PasswordHash
                FROM Provider p
                INNER JOIN [Users] u ON p.UserID = u.UserID
                ORDER BY p.ProviderID DESC";

            using (var command = new SqlCommand(providerSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var user = new User
                    {
                        UserID = reader.GetInt32(reader.GetOrdinal("UserID")),
                        FullName = reader.GetString(reader.GetOrdinal("FullName")),
                        Email = reader.GetString(reader.GetOrdinal("Email")),
                        Phone = reader.IsDBNull(reader.GetOrdinal("Phone"))
                            ? null
                            : reader.GetString(reader.GetOrdinal("Phone")),
                        Role = reader.GetString(reader.GetOrdinal("Role")),
                        IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                        CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
                        PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash"))
                    };

                    providers.Add(new Provider
                    {
                        ProviderID = reader.GetInt32(reader.GetOrdinal("ProviderID")),
                        UserID = reader.GetInt32(reader.GetOrdinal("UserID")),
                        Description = reader.IsDBNull(reader.GetOrdinal("Description"))
                            ? null
                            : reader.GetString(reader.GetOrdinal("Description")),
                        Status = reader.GetString(reader.GetOrdinal("Status")),
                        User = user
                    });
                }
            }

            // Get provider skills and category names
            var skillsSql = @"
                SELECT
                    ps.ProviderID,
                    c.CategoryName
                FROM ProviderSkills ps
                INNER JOIN Category c ON ps.CategoryID = c.CategoryID
                ORDER BY c.CategoryName";

            var categoryDictionary = new Dictionary<int, List<string>>();

            using (var command = new SqlCommand(skillsSql, connection))
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    int providerId = reader.GetInt32(0);
                    string categoryName = reader.GetString(1);

                    if (!categoryDictionary.ContainsKey(providerId))
                    {
                        categoryDictionary[providerId] = new List<string>();
                    }

                    categoryDictionary[providerId].Add(categoryName);
                }
            }

            var result = providers.Select(provider =>
                new ProviderListViewModel
                {
                    Provider = provider,
                    CategoryNames = categoryDictionary.ContainsKey(provider.ProviderID)
                        ? string.Join(", ", categoryDictionary[provider.ProviderID].Distinct())
                        : string.Empty
                }).ToList();

            return View(result);
        }

        // GET: Providers/Create
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new AddProviderViewModel();

            await LoadCategoriesAsync(model);

            return View(model);
        }

        // POST: Providers/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AddProviderViewModel model)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            // Check duplicate email
            const string emailSql = @"
                SELECT COUNT(1)
                FROM [Users]
                WHERE Email = @Email";

            using (var command = new SqlCommand(emailSql, connection))
            {
                command.Parameters.Add("@Email", SqlDbType.NVarChar, 255)
                    .Value = model.Email;

                int emailExists = Convert.ToInt32(
                    await command.ExecuteScalarAsync());

                if (emailExists > 0)
                {
                    ModelState.AddModelError("Email", "Email already exists.");
                }
            }

            var selectedIds = model.SelectedCategoryIds?
                .Distinct()
                .ToList() ?? new List<int>();

            if (!selectedIds.Any())
            {
                ModelState.AddModelError(
                    "SelectedCategoryIds",
                    "Please select at least one category.");
            }

            // Check selected categories
            var validCategoryIds = await GetValidCategoryIdsAsync(
                connection, null, selectedIds);

            if (validCategoryIds.Count != selectedIds.Count)
            {
                ModelState.AddModelError(
                    "SelectedCategoryIds",
                    "One or more selected categories are invalid.");
            }

            if (!ModelState.IsValid)
            {
                await LoadCategoriesAsync(model);
                return View(model);
            }

            using var transaction = (SqlTransaction)
                await connection.BeginTransactionAsync();

            try
            {
                // Create User
                var user = new User
                {
                    FullName = model.FullName,
                    Email = model.Email,
                    Phone = model.Phone,
                    Role = "Provider",
                    IsActive = true,
                    CreatedAt = DateTime.Now
                };

                user.PasswordHash = new PasswordHasher<User>()
                    .HashPassword(user, model.Password);

                const string insertUserSql = @"
                    INSERT INTO [Users]
                    (FullName, Email, PasswordHash, Phone, Role, IsActive, CreatedAt)
                    VALUES
                    (@FullName, @Email, @PasswordHash, @Phone, @Role, @IsActive, @CreatedAt);

                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int userId;

                using (var command = new SqlCommand(
                    insertUserSql, connection, transaction))
                {
                    command.Parameters.Add("@FullName", SqlDbType.NVarChar, 255)
                        .Value = user.FullName;

                    command.Parameters.Add("@Email", SqlDbType.NVarChar, 255)
                        .Value = user.Email;

                    command.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, -1)
                        .Value = user.PasswordHash;

                    command.Parameters.Add("@Phone", SqlDbType.NVarChar, 30)
                        .Value = (object?)user.Phone ?? DBNull.Value;

                    command.Parameters.Add("@Role", SqlDbType.NVarChar, 50)
                        .Value = user.Role;

                    command.Parameters.Add("@IsActive", SqlDbType.Bit)
                        .Value = user.IsActive;

                    command.Parameters.Add("@CreatedAt", SqlDbType.DateTime)
                        .Value = user.CreatedAt;

                    userId = Convert.ToInt32(
                        await command.ExecuteScalarAsync());
                }

                // Create Provider
                const string insertProviderSql = @"
                    INSERT INTO Provider
                    (UserID, Description, Status)
                    VALUES
                    (@UserID, @Description, @Status);

                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int providerId;

                using (var command = new SqlCommand(
                    insertProviderSql, connection, transaction))
                {
                    command.Parameters.Add("@UserID", SqlDbType.Int)
                        .Value = userId;

                    command.Parameters.Add("@Description", SqlDbType.NVarChar, 500)
                        .Value = (object?)model.Description ?? DBNull.Value;

                    command.Parameters.Add("@Status", SqlDbType.NVarChar, 50)
                        .Value = "Available";

                    providerId = Convert.ToInt32(
                        await command.ExecuteScalarAsync());
                }

                // Save ProviderSkills
                foreach (int categoryId in selectedIds)
                {
                    const string skillSql = @"
                        INSERT INTO ProviderSkills (ProviderID, CategoryID)
                        VALUES (@ProviderID, @CategoryID)";

                    using var command = new SqlCommand(
                        skillSql, connection, transaction);

                    command.Parameters.Add("@ProviderID", SqlDbType.Int)
                        .Value = providerId;

                    command.Parameters.Add("@CategoryID", SqlDbType.Int)
                        .Value = categoryId;

                    await command.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();

                TempData["Success"] = "Provider added successfully!";

                return RedirectToAction(nameof(Index));
            }
            catch
            {
                await transaction.RollbackAsync();

                ModelState.AddModelError(
                    string.Empty,
                    "Unable to add provider. Please try again.");

                await LoadCategoriesAsync(model);

                return View(model);
            }
        }

        // Load active categories for Create
        private async Task LoadCategoriesAsync(AddProviderViewModel model)
        {
            var categories = await GetActiveCategoriesAsync();

            var selectedIds = model.SelectedCategoryIds ?? new List<int>();

            model.CategoryOptions = categories.Select(c =>
                new SelectListItem
                {
                    Value = c.CategoryID.ToString(),
                    Text = c.CategoryName,
                    Selected = selectedIds.Contains(c.CategoryID)
                }).ToList();
        }

        // Load active categories for Edit
        private async Task LoadEditCategoriesAsync(EditProviderViewModel model)
        {
            var categories = await GetActiveCategoriesAsync();

            var selectedIds = model.SelectedCategoryIds ?? new List<int>();

            model.CategoryOptions = categories.Select(c =>
                new SelectListItem
                {
                    Value = c.CategoryID.ToString(),
                    Text = c.CategoryName,
                    Selected = selectedIds.Contains(c.CategoryID)
                }).ToList();
        }

        // Get active categories
        private async Task<List<Category>> GetActiveCategoriesAsync()
        {
            var categories = new List<Category>();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string sql = @"
                SELECT CategoryID, CategoryName, Description, IsActive
                FROM Category
                WHERE IsActive = 1
                ORDER BY CategoryName";

            using var command = new SqlCommand(sql, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                categories.Add(new Category
                {
                    CategoryID = reader.GetInt32(0),
                    CategoryName = reader.GetString(1),
                    Description = reader.IsDBNull(2) ? null : reader.GetString(2),
                    IsActive = reader.GetBoolean(3)
                });
            }

            return categories;
        }

        // Check valid active category IDs
        private async Task<List<int>> GetValidCategoryIdsAsync(
            SqlConnection connection,
            SqlTransaction? transaction,
            List<int> selectedIds)
        {
            var validIds = new List<int>();

            if (!selectedIds.Any())
                return validIds;

            var parameters = selectedIds.Select((id, index) =>
                $"@Category{index}").ToList();

            string sql = $@"
                SELECT CategoryID
                FROM Category
                WHERE IsActive = 1
                AND CategoryID IN ({string.Join(", ", parameters)})";

            using var command = new SqlCommand(sql, connection, transaction);

            for (int i = 0; i < selectedIds.Count; i++)
            {
                command.Parameters.Add(parameters[i], SqlDbType.Int)
                    .Value = selectedIds[i];
            }

            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                validIds.Add(reader.GetInt32(0));
            }

            return validIds;
        }

        // GET: Providers/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string sql = @"
                SELECT
                    p.ProviderID,
                    p.UserID,
                    p.Description,
                    p.Status,
                    u.FullName,
                    u.Email,
                    u.Phone
                FROM Provider p
                INNER JOIN [Users] u ON p.UserID = u.UserID
                WHERE p.ProviderID = @ProviderID";

            EditProviderViewModel? model = null;

            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@ProviderID", SqlDbType.Int)
                    .Value = id.Value;

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    model = new EditProviderViewModel
                    {
                        ProviderID = reader.GetInt32(0),
                        UserID = reader.GetInt32(1),
                        Description = reader.IsDBNull(2) ? null : reader.GetString(2),
                        Status = reader.GetString(3),
                        FullName = reader.GetString(4),
                        Email = reader.GetString(5),
                        Phone = reader.IsDBNull(6) ? null : reader.GetString(6)
                    };
                }
            }

            if (model == null)
                return NotFound();

            // Get selected categories
            const string skillsSql = @"
                SELECT CategoryID
                FROM ProviderSkills
                WHERE ProviderID = @ProviderID";

            using (var command = new SqlCommand(skillsSql, connection))
            {
                command.Parameters.Add("@ProviderID", SqlDbType.Int)
                    .Value = id.Value;

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    model.SelectedCategoryIds.Add(reader.GetInt32(0));
                }
            }

            await LoadEditCategoriesAsync(model);

            return PartialView("_EditProviderModal", model);
        }

        // POST: Providers/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            EditProviderViewModel model)
        {
            if (id != model.ProviderID)
                return NotFound();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            // Check provider and user
            const string providerSql = @"
                SELECT COUNT(1)
                FROM Provider p
                INNER JOIN [Users] u ON p.UserID = u.UserID
                WHERE p.ProviderID = @ProviderID
                AND p.UserID = @UserID";

            using (var command = new SqlCommand(providerSql, connection))
            {
                command.Parameters.Add("@ProviderID", SqlDbType.Int).Value = id;
                command.Parameters.Add("@UserID", SqlDbType.Int).Value = model.UserID;

                if (Convert.ToInt32(await command.ExecuteScalarAsync()) == 0)
                    return NotFound();
            }

            // Check duplicate email
            const string emailSql = @"
                SELECT COUNT(1)
                FROM [Users]
                WHERE Email = @Email
                AND UserID <> @UserID";

            using (var command = new SqlCommand(emailSql, connection))
            {
                command.Parameters.Add("@Email", SqlDbType.NVarChar, 255)
                    .Value = model.Email;

                command.Parameters.Add("@UserID", SqlDbType.Int)
                    .Value = model.UserID;

                if (Convert.ToInt32(await command.ExecuteScalarAsync()) > 0)
                {
                    ModelState.AddModelError("Email", "Email already exists.");
                }
            }

            var selectedIds = model.SelectedCategoryIds?
                .Distinct()
                .ToList() ?? new List<int>();

            if (!selectedIds.Any())
            {
                ModelState.AddModelError(
                    "SelectedCategoryIds",
                    "Please select at least one category.");
            }

            var validCategoryIds = await GetValidCategoryIdsAsync(
                connection, null, selectedIds);

            if (validCategoryIds.Count != selectedIds.Count)
            {
                ModelState.AddModelError(
                    "SelectedCategoryIds",
                    "One or more selected categories are invalid.");
            }

            if (!ModelState.IsValid)
            {
                await LoadEditCategoriesAsync(model);
                return PartialView("_EditProviderModal", model);
            }

            using var transaction = (SqlTransaction)
                await connection.BeginTransactionAsync();

            try
            {
                // Update User
                const string updateUserSql = @"
                    UPDATE [Users]
                    SET FullName = @FullName,
                        Email = @Email,
                        Phone = @Phone
                    WHERE UserID = @UserID";

                using (var command = new SqlCommand(
                    updateUserSql, connection, transaction))
                {
                    command.Parameters.Add("@FullName", SqlDbType.NVarChar, 255)
                        .Value = model.FullName;

                    command.Parameters.Add("@Email", SqlDbType.NVarChar, 255)
                        .Value = model.Email;

                    command.Parameters.Add("@Phone", SqlDbType.NVarChar, 30)
                        .Value = (object?)model.Phone ?? DBNull.Value;

                    command.Parameters.Add("@UserID", SqlDbType.Int)
                        .Value = model.UserID;

                    await command.ExecuteNonQueryAsync();
                }

                // Update Provider
                const string updateProviderSql = @"
                    UPDATE Provider
                    SET Description = @Description,
                        Status = @Status
                    WHERE ProviderID = @ProviderID";

                using (var command = new SqlCommand(
                    updateProviderSql, connection, transaction))
                {
                    command.Parameters.Add("@Description", SqlDbType.NVarChar, 500)
                        .Value = (object?)model.Description ?? DBNull.Value;

                    command.Parameters.Add("@Status", SqlDbType.NVarChar, 50)
                        .Value = model.Status;

                    command.Parameters.Add("@ProviderID", SqlDbType.Int)
                        .Value = id;

                    await command.ExecuteNonQueryAsync();
                }

                // Remove old skills
                const string deleteSkillsSql = @"
                    DELETE FROM ProviderSkills
                    WHERE ProviderID = @ProviderID";

                using (var command = new SqlCommand(
                    deleteSkillsSql, connection, transaction))
                {
                    command.Parameters.Add("@ProviderID", SqlDbType.Int)
                        .Value = id;

                    await command.ExecuteNonQueryAsync();
                }

                // Insert selected skills
                foreach (int categoryId in selectedIds)
                {
                    const string insertSkillSql = @"
                        INSERT INTO ProviderSkills (ProviderID, CategoryID)
                        VALUES (@ProviderID, @CategoryID)";

                    using var command = new SqlCommand(
                        insertSkillSql, connection, transaction);

                    command.Parameters.Add("@ProviderID", SqlDbType.Int)
                        .Value = id;

                    command.Parameters.Add("@CategoryID", SqlDbType.Int)
                        .Value = categoryId;

                    await command.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();

                TempData["Success"] = "Provider updated successfully!";

                return Json(new
                {
                    success = true,
                    message = "Provider updated successfully!"
                });
            }
            catch
            {
                await transaction.RollbackAsync();

                ModelState.AddModelError(
                    string.Empty,
                    "Unable to update provider. Please try again.");

                await LoadEditCategoriesAsync(model);

                return PartialView("_EditProviderModal", model);
            }
        }

        // GET: Providers/Delete/5
        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string sql = @"
                SELECT
                    p.ProviderID,
                    p.UserID,
                    p.Description,
                    p.Status,
                    u.FullName,
                    u.Email,
                    u.Phone,
                    u.Role,
                    u.IsActive,
                    u.CreatedAt,
                    u.PasswordHash
                FROM Provider p
                INNER JOIN [Users] u ON p.UserID = u.UserID
                WHERE p.ProviderID = @ProviderID";

            Provider? provider = null;

            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@ProviderID", SqlDbType.Int)
                    .Value = id.Value;

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    var user = new User
                    {
                        UserID = reader.GetInt32(1),
                        FullName = reader.GetString(4),
                        Email = reader.GetString(5),
                        Phone = reader.IsDBNull(6) ? null : reader.GetString(6),
                        Role = reader.GetString(7),
                        IsActive = reader.GetBoolean(8),
                        CreatedAt = reader.GetDateTime(9),
                        PasswordHash = reader.GetString(10)
                    };

                    provider = new Provider
                    {
                        ProviderID = reader.GetInt32(0),
                        UserID = reader.GetInt32(1),
                        Description = reader.IsDBNull(2) ? null : reader.GetString(2),
                        Status = reader.GetString(3),
                        User = user
                    };
                }
            }

            if (provider == null)
                return NotFound();

            return View(provider);
        }

        // POST: Providers/Delete/5
        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            // Do not delete provider with booking history
            const string assignmentSql = @"
                SELECT COUNT(1)
                FROM BookingAssignment
                WHERE ProviderID = @ProviderID";

            using (var command = new SqlCommand(assignmentSql, connection))
            {
                command.Parameters.Add("@ProviderID", SqlDbType.Int).Value = id;

                if (Convert.ToInt32(await command.ExecuteScalarAsync()) > 0)
                {
                    TempData["Error"] =
                        "Cannot delete this provider because they have booking assignments.";

                    return RedirectToAction(nameof(Index));
                }
            }

            using var transaction = (SqlTransaction)
                await connection.BeginTransactionAsync();

            try
            {
                // Get UserID
                const string getUserSql = @"
                    SELECT UserID
                    FROM Provider
                    WHERE ProviderID = @ProviderID";

                int? userId = null;

                using (var command = new SqlCommand(
                    getUserSql, connection, transaction))
                {
                    command.Parameters.Add("@ProviderID", SqlDbType.Int)
                        .Value = id;

                    var result = await command.ExecuteScalarAsync();

                    if (result == null || result == DBNull.Value)
                    {
                        await transaction.RollbackAsync();
                        return NotFound();
                    }

                    userId = Convert.ToInt32(result);
                }

                // Remove ProviderSkills
                const string deleteSkillsSql = @"
                    DELETE FROM ProviderSkills
                    WHERE ProviderID = @ProviderID";

                using (var command = new SqlCommand(
                    deleteSkillsSql, connection, transaction))
                {
                    command.Parameters.Add("@ProviderID", SqlDbType.Int)
                        .Value = id;

                    await command.ExecuteNonQueryAsync();
                }

                // Remove ProviderAvailability
                const string deleteAvailabilitySql = @"
                    DELETE FROM ProviderAvailability
                    WHERE ProviderID = @ProviderID";

                using (var command = new SqlCommand(
                    deleteAvailabilitySql, connection, transaction))
                {
                    command.Parameters.Add("@ProviderID", SqlDbType.Int)
                        .Value = id;

                    await command.ExecuteNonQueryAsync();
                }

                // Deactivate User account
                const string deactivateSql = @"
                    UPDATE [Users]
                    SET IsActive = 0
                    WHERE UserID = @UserID";

                using (var command = new SqlCommand(
                    deactivateSql, connection, transaction))
                {
                    command.Parameters.Add("@UserID", SqlDbType.Int)
                        .Value = userId.Value;

                    await command.ExecuteNonQueryAsync();
                }

                // Remove Provider profile
                const string deleteProviderSql = @"
                    DELETE FROM Provider
                    WHERE ProviderID = @ProviderID";

                using (var command = new SqlCommand(
                    deleteProviderSql, connection, transaction))
                {
                    command.Parameters.Add("@ProviderID", SqlDbType.Int)
                        .Value = id;

                    await command.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();

                TempData["Success"] = "Provider deleted successfully!";

                return RedirectToAction(nameof(Index));
            }
            catch
            {
                await transaction.RollbackAsync();

                TempData["Error"] =
                    "Unable to delete provider. Please check related records.";

                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Providers/ToggleStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string sql = @"
                UPDATE Provider
                SET Status =
                    CASE
                        WHEN Status = 'Available' THEN 'Unavailable'
                        ELSE 'Available'
                    END
                OUTPUT INSERTED.Status
                WHERE ProviderID = @ProviderID";

            string? newStatus;

            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@ProviderID", SqlDbType.Int)
                    .Value = id;

                var result = await command.ExecuteScalarAsync();

                newStatus = result?.ToString();
            }

            if (newStatus == null)
                return NotFound();

            TempData["Success"] = newStatus == "Available"
                ? "Provider is now Available!"
                : "Provider is now Unavailable!";

            return RedirectToAction(nameof(Index));
        }
    }
}
