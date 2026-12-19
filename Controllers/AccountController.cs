
using Microsoft.AspNetCore.Mvc;
using HomeServiceBooking.Models;
using HomeServiceBooking.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Claims;

namespace HomeServiceBooking.Controllers
{
    public class AccountController : Controller
    {
        private readonly DbConnectionFactory _factory;

        public AccountController(DbConnectionFactory factory)
        {
            _factory = factory;
        }

        // GET: Account/Login
        [HttpGet]
        public IActionResult Login()
        {
            return View(new LoginViewModel());
        }

        // POST: Account/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            User? user = null;

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                const string sql = @"
                    SELECT UserID, FullName, Email, PasswordHash,
                           Phone, Role, IsActive, CreatedAt
                    FROM Users
                    WHERE Email = @Email";

                using var command = new SqlCommand(sql, connection);

                command.Parameters.Add(
                    "@Email", SqlDbType.NVarChar, 256).Value = model.Email;

                using var reader = await command.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    user = new User
                    {
                        UserID = reader.GetInt32(reader.GetOrdinal("UserID")),
                        FullName = reader["FullName"].ToString() ?? "",
                        Email = reader["Email"].ToString() ?? "",
                        PasswordHash = reader["PasswordHash"].ToString() ?? "",
                        Phone = reader["Phone"] == DBNull.Value
                            ? null
                            : reader["Phone"].ToString(),
                        Role = reader["Role"].ToString() ?? "Customer",
                        IsActive = Convert.ToBoolean(reader["IsActive"]),
                        CreatedAt = Convert.ToDateTime(reader["CreatedAt"])
                    };
                }
            }

            if (user == null || !user.IsActive)
            {
                ModelState.AddModelError("", "Invalid email or password.");
                return View(model);
            }

            var hasher = new PasswordHasher<User>();

            var result = hasher.VerifyHashedPassword(
                user, user.PasswordHash, model.Password);

            if (result == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError("", "Invalid email or password.");
                return View(model);
            }

            if (user.Role != "Admin" &&
                user.Role != "Manager" &&
                user.Role != "Provider")
            {
                ModelState.AddModelError(
                    "", "You are not authorized to access this dashboard.");
                return View(model);
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.UserID.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role)
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = model.RememberMe
                });

            if (user.Role == "Admin")
            {
                return RedirectToAction("Index", "Dashboard");
            }
            else if (user.Role == "Manager")
            {
                return RedirectToAction("Index", "Manager");
            }
            else if (user.Role == "Provider")
            {
                return RedirectToAction("Index", "ProviderDashboard");
            }

            return RedirectToAction("Index", "Home");
        }

        // POST: Account/Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction("Login");
        }

        // GET: Account/Register
        [HttpGet]
        public IActionResult Register()
        {
            return View(new RegisterViewModel());
        }

        // POST: Account/Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = new User
            {
                FullName = $"{model.FirstName} {model.LastName}",
                Email = "",
                Phone = model.Phone,
                Role = "Customer",
                IsActive = true,
                CreatedAt = DateTime.Now
            };

            user.PasswordHash = new PasswordHasher<User>()
                .HashPassword(user, model.Password);

            using (var connection = _factory.CreateConnection())
            {
                await connection.OpenAsync();

                const string sql = @"
                    INSERT INTO Users
                    (FullName, Email, PasswordHash, Phone,
                     Role, IsActive, CreatedAt)
                    VALUES
                    (@FullName, @Email, @PasswordHash, @Phone,
                     @Role, @IsActive, @CreatedAt)";

                using var command = new SqlCommand(sql, connection);

                command.Parameters.Add(
                    "@FullName", SqlDbType.NVarChar, 256).Value = user.FullName;

                command.Parameters.Add(
                    "@Email", SqlDbType.NVarChar, 256).Value = user.Email;

                command.Parameters.Add(
                    "@PasswordHash", SqlDbType.NVarChar, -1).Value = user.PasswordHash;

                command.Parameters.Add(
                    "@Phone", SqlDbType.NVarChar, 50).Value =
                    (object?)user.Phone ?? DBNull.Value;

                command.Parameters.Add(
                    "@Role", SqlDbType.NVarChar, 50).Value = user.Role;

                command.Parameters.Add(
                    "@IsActive", SqlDbType.Bit).Value = user.IsActive;

                command.Parameters.Add(
                    "@CreatedAt", SqlDbType.DateTime).Value = user.CreatedAt;

                await command.ExecuteNonQueryAsync();
            }

            return RedirectToAction("Index", "Home");
        }
    }
}
