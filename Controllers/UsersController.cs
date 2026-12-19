
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using HomeServiceBooking.ViewModels;
using System.Data;
using System.Security.Claims;

namespace HomeServiceBooking.Controllers
{
    [Authorize(Roles = "Admin")]
    public class UsersController : Controller
    {
        private readonly DbConnectionFactory _connectionFactory;

        public UsersController(DbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        // GET: Users
        public async Task<IActionResult> Index()
        {
            var users = new List<User>();

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string sql = @"
                SELECT UserID, FullName, Email, PasswordHash,
                       Phone, Role, IsActive, CreatedAt
                FROM [Users]
                ORDER BY CreatedAt DESC";

            using var command = new SqlCommand(sql, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                users.Add(MapUser(reader));
            }

            return View(users);
        }

        // GET: Users/Create
        public IActionResult Create()
        {
            return View(new CreateUserViewModel());
        }

        // POST: Users/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateUserViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Only allow Admin and Manager roles
            if (model.Role != "Admin" && model.Role != "Manager")
            {
                ModelState.AddModelError("Role", "Invalid user role.");
                return View(model);
            }

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            // Check duplicate email
            const string checkSql = @"
                SELECT COUNT(1)
                FROM [Users]
                WHERE Email = @Email";

            using (var checkCommand = new SqlCommand(checkSql, connection))
            {
                checkCommand.Parameters.Add("@Email", SqlDbType.NVarChar, 255)
                    .Value = model.Email;

                int emailExists = Convert.ToInt32(
                    await checkCommand.ExecuteScalarAsync());

                if (emailExists > 0)
                {
                    ModelState.AddModelError(
                        "Email",
                        "This email is already registered.");

                    return View(model);
                }
            }

            var user = new User
            {
                FullName = model.FullName,
                Email = model.Email,
                Phone = model.Phone,
                Role = model.Role,
                IsActive = model.IsActive,
                CreatedAt = DateTime.Now
            };

            // Hash password
            var passwordHasher = new PasswordHasher<User>();
            user.PasswordHash = passwordHasher.HashPassword(
                user,
                model.Password);

            const string insertSql = @"
                INSERT INTO [Users]
                (
                    FullName,
                    Email,
                    PasswordHash,
                    Phone,
                    Role,
                    IsActive,
                    CreatedAt
                )
                VALUES
                (
                    @FullName,
                    @Email,
                    @PasswordHash,
                    @Phone,
                    @Role,
                    @IsActive,
                    @CreatedAt
                )";

            using (var command = new SqlCommand(insertSql, connection))
            {
                AddUserParameters(command, user, includePassword: true);

                await command.ExecuteNonQueryAsync();
            }

            TempData["Success"] = "User created successfully!";

            return RedirectToAction(nameof(Index));
        }

        // GET: Users/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var user = await GetUserByIdAsync(id.Value);

            if (user == null)
            {
                return NotFound();
            }

            return View(user);
        }

        // GET: Users/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var user = await GetUserByIdAsync(id.Value);

            if (user == null)
            {
                return NotFound();
            }

            var viewModel = new EditUserViewModel
            {
                UserID = user.UserID,
                FullName = user.FullName,
                Email = user.Email,
                Phone = user.Phone
            };

            return View(viewModel);
        }

        // POST: Users/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            EditUserViewModel model)
        {
            if (id != model.UserID)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string updateSql = @"
                UPDATE [Users]
                SET
                    FullName = @FullName,
                    Email = @Email,
                    Phone = @Phone
                WHERE UserID = @UserID";

            using var command = new SqlCommand(updateSql, connection);

            command.Parameters.Add("@FullName", SqlDbType.NVarChar, 255)
                .Value = model.FullName;

            command.Parameters.Add("@Email", SqlDbType.NVarChar, 255)
                .Value = model.Email;

            command.Parameters.Add("@Phone", SqlDbType.NVarChar, 50)
                .Value = (object?)model.Phone ?? DBNull.Value;

            command.Parameters.Add("@UserID", SqlDbType.Int)
                .Value = id;

            int rowsAffected = await command.ExecuteNonQueryAsync();

            if (rowsAffected == 0)
            {
                return NotFound();
            }

            TempData["Success"] =
                "User information updated successfully!";

            return RedirectToAction(nameof(Index));
        }

        // POST: Users/ToggleStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            // Prevent Admin from deactivating their own account
            var currentUserId = User.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            if (currentUserId == id.ToString())
            {
                TempData["Error"] =
                    "You cannot deactivate your own account.";

                return RedirectToAction(nameof(Index));
            }

            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            // Get current account status
            const string selectSql = @"
                SELECT IsActive
                FROM [Users]
                WHERE UserID = @UserID";

            bool currentStatus;

            using (var command = new SqlCommand(selectSql, connection))
            {
                command.Parameters.Add("@UserID", SqlDbType.Int)
                    .Value = id;

                var result = await command.ExecuteScalarAsync();

                if (result == null || result == DBNull.Value)
                {
                    return NotFound();
                }

                currentStatus = Convert.ToBoolean(result);
            }

            // Change account status
            bool newStatus = !currentStatus;

            const string updateSql = @"
                UPDATE [Users]
                SET IsActive = @IsActive
                WHERE UserID = @UserID";

            using (var command = new SqlCommand(updateSql, connection))
            {
                command.Parameters.Add("@IsActive", SqlDbType.Bit)
                    .Value = newStatus;

                command.Parameters.Add("@UserID", SqlDbType.Int)
                    .Value = id;

                await command.ExecuteNonQueryAsync();
            }

            TempData["Success"] = newStatus
                ? "User account activated successfully!"
                : "User account deactivated successfully!";

            return RedirectToAction(nameof(Index));
        }

        // Get User by ID
        private async Task<User?> GetUserByIdAsync(int id)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync();

            const string sql = @"
                SELECT UserID, FullName, Email, PasswordHash,
                       Phone, Role, IsActive, CreatedAt
                FROM [Users]
                WHERE UserID = @UserID";

            using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@UserID", SqlDbType.Int)
                .Value = id;

            using var reader = await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return MapUser(reader);
            }

            return null;
        }

        // Map SQL Data to User Model
        private static User MapUser(SqlDataReader reader)
        {
            return new User
            {
                UserID = reader.GetInt32(
                    reader.GetOrdinal("UserID")),

                FullName = reader.GetString(
                    reader.GetOrdinal("FullName")),

                Email = reader.GetString(
                    reader.GetOrdinal("Email")),

                PasswordHash = reader.GetString(
                    reader.GetOrdinal("PasswordHash")),

                Phone = reader.IsDBNull(
                    reader.GetOrdinal("Phone"))
                        ? null
                        : reader.GetString(
                            reader.GetOrdinal("Phone")),

                Role = reader.GetString(
                    reader.GetOrdinal("Role")),

                IsActive = reader.GetBoolean(
                    reader.GetOrdinal("IsActive")),

                CreatedAt = reader.GetDateTime(
                    reader.GetOrdinal("CreatedAt"))
            };
        }

        // Reusable SQL Parameters
        private static void AddUserParameters(
            SqlCommand command,
            User user,
            bool includePassword)
        {
            command.Parameters.Add("@FullName", SqlDbType.NVarChar, 255)
                .Value = user.FullName;

            command.Parameters.Add("@Email", SqlDbType.NVarChar, 255)
                .Value = user.Email;

            if (includePassword)
            {
                command.Parameters.Add(
                    "@PasswordHash", SqlDbType.NVarChar, 500)
                    .Value = user.PasswordHash;
            }

            command.Parameters.Add("@Phone", SqlDbType.NVarChar, 50)
                .Value = (object?)user.Phone ?? DBNull.Value;

            command.Parameters.Add("@Role", SqlDbType.NVarChar, 50)
                .Value = user.Role;

            command.Parameters.Add("@IsActive", SqlDbType.Bit)
                .Value = user.IsActive;

            command.Parameters.Add("@CreatedAt", SqlDbType.DateTime)
                .Value = user.CreatedAt;
        }
    }
}
