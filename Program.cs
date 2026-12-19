
using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;
using System.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// Customer cart is stored per browser session; service prices and details
// are always loaded from SQL Server through ADO.NET.
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Register ADO.NET Database Connection
builder.Services.AddScoped<DbConnectionFactory>();

// Cookie Authentication
builder.Services.AddAuthentication(
    CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Customer/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });

var app = builder.Build();

// Test ADO.NET Connection and Seed Admin
using (var scope = app.Services.CreateScope())
{
    var factory = scope.ServiceProvider
        .GetRequiredService<DbConnectionFactory>();

    var configuration = scope.ServiceProvider
        .GetRequiredService<IConfiguration>();

    using var connection = factory.CreateConnection();
    connection.Open();

    Console.WriteLine("ADO.NET Database Connected Successfully!");

    string? adminPassword = configuration["AdminSeed:Password"];

    if (string.IsNullOrWhiteSpace(adminPassword) ||
        adminPassword == "YOUR_PASSWORD")
    {
        throw new InvalidOperationException(
            "Please configure a real Admin password.");
    }

    // Check whether Admin already exists
    const string checkSql =
        "SELECT COUNT(1) FROM Users WHERE Email = @Email";

    using var checkCommand = new SqlCommand(checkSql, connection);

    checkCommand.Parameters.Add(
        "@Email", SqlDbType.NVarChar, 256).Value =
        "admin123@gmail.com";

    int adminExists = (int)checkCommand.ExecuteScalar()!;

    if (adminExists == 0)
    {
        var admin = new User
        {
            FullName = "Admin",
            Email = "admin123@gmail.com",
            Phone = "0965575440",
            Role = "Admin",
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        var hasher = new PasswordHasher<User>();

        admin.PasswordHash = hasher.HashPassword(
            admin, adminPassword);

        const string insertSql = @"
            INSERT INTO Users
            (FullName, Email, Phone, Role, IsActive,
             CreatedAt, PasswordHash)
            VALUES
            (@FullName, @Email, @Phone, @Role, @IsActive,
             @CreatedAt, @PasswordHash)";

        using var insertCommand =
            new SqlCommand(insertSql, connection);

        insertCommand.Parameters.Add(
            "@FullName", SqlDbType.NVarChar, 256).Value =
            admin.FullName;

        insertCommand.Parameters.Add(
            "@Email", SqlDbType.NVarChar, 256).Value =
            admin.Email;

        insertCommand.Parameters.Add(
            "@Phone", SqlDbType.NVarChar, 50).Value =
            admin.Phone;

        insertCommand.Parameters.Add(
            "@Role", SqlDbType.NVarChar, 50).Value =
            admin.Role;

        insertCommand.Parameters.Add(
            "@IsActive", SqlDbType.Bit).Value =
            admin.IsActive;

        insertCommand.Parameters.Add(
            "@CreatedAt", SqlDbType.DateTime).Value =
            admin.CreatedAt;

        insertCommand.Parameters.Add(
            "@PasswordHash", SqlDbType.NVarChar, -1).Value =
            admin.PasswordHash;

        insertCommand.ExecuteNonQuery();

        Console.WriteLine("Admin account created successfully!");
    }
    else
    {
        Console.WriteLine("Admin account already exists.");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();

app.UseAuthentication();
app.UseAuthorization();


app.MapControllerRoute(
    name: "customer-home",
    pattern: "",
    defaults: new
    {
        area = "Customer",
        controller = "Home",
        action = "Index"
    });
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();
