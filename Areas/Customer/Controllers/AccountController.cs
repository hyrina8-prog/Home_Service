using HomeServiceBooking.Data;
using HomeServiceBooking.Models;
using HomeService.Frontend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Claims;
namespace HomeServiceBooking.Areas.Customer.Controllers;
[Area("Customer")]
public class AccountController(DbConnectionFactory factory) : Controller
{
 [HttpGet] public IActionResult Login()=>View(new LoginInput());
 [HttpPost, ValidateAntiForgeryToken] public async Task<IActionResult> Login(LoginInput input)
 {
  if(!ModelState.IsValid)return View(input);
  User? user=null;
  await using(var cn=factory.CreateConnection()) { await cn.OpenAsync(); using var cmd=new SqlCommand("SELECT UserID,FullName,Email,PasswordHash,Phone,Role,IsActive,CreatedAt FROM Users WHERE Email=@Email",cn); cmd.Parameters.Add("@Email",SqlDbType.NVarChar,255).Value=input.Email.Trim(); await using var r=await cmd.ExecuteReaderAsync(); if(await r.ReadAsync()) user=new User{UserID=r.GetInt32(0),FullName=r.GetString(1),Email=r.GetString(2),PasswordHash=r.GetString(3),Phone=r.IsDBNull(4)?null:r.GetString(4),Role=r.GetString(5),IsActive=r.GetBoolean(6),CreatedAt=r.GetDateTime(7)}; }
  if(user==null||!user.IsActive||new PasswordHasher<User>().VerifyHashedPassword(user,user.PasswordHash,input.Password)==PasswordVerificationResult.Failed){ModelState.AddModelError("","Invalid email or password.");return View(input);}
  var claims=new[]{new Claim(ClaimTypes.NameIdentifier,user.UserID.ToString()),new Claim(ClaimTypes.Name,user.FullName),new Claim(ClaimTypes.Email,user.Email),new Claim(ClaimTypes.Role,user.Role)};
  await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,new ClaimsPrincipal(new ClaimsIdentity(claims,CookieAuthenticationDefaults.AuthenticationScheme)),new AuthenticationProperties{IsPersistent=input.RememberMe});
  if(user.Role is "Admin" or "Manager") return user.Role=="Manager"?RedirectToAction("Index","Manager",new{area=""}):RedirectToAction("Index","Dashboard",new{area=""});
  return RedirectToAction("Index","Home",new{area="Customer"});
 }
 [HttpGet] public IActionResult Register()=>View(new RegisterInput());
 [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Register(RegisterInput input)
 {
  if(string.IsNullOrWhiteSpace(input.FirstName)||string.IsNullOrWhiteSpace(input.LastName)||string.IsNullOrWhiteSpace(input.Email)||string.IsNullOrWhiteSpace(input.Phone)||input.Password.Length<8||input.Password!=input.ConfirmPassword){ModelState.AddModelError("","Complete all fields. Password must be at least 8 characters and both passwords must match.");return View(input);}
  var fullName=(input.FirstName.Trim()+" "+input.LastName.Trim()).Trim(); var user=new User{FullName=fullName,Email=input.Email.Trim(),Phone=input.Phone.Trim(),Role="Customer",IsActive=true,CreatedAt=DateTime.Now}; user.PasswordHash=new PasswordHasher<User>().HashPassword(user,input.Password);
  await using var cn=factory.CreateConnection(); await cn.OpenAsync(); await using var tx=await cn.BeginTransactionAsync();
  try { using(var check=new SqlCommand("SELECT COUNT(1) FROM Users WHERE Email=@Email",cn,(SqlTransaction)tx)){check.Parameters.Add("@Email",SqlDbType.NVarChar,255).Value=user.Email;if(Convert.ToInt32(await check.ExecuteScalarAsync())>0){ModelState.AddModelError("","This email is already registered.");return View(input);}}
   using var cmd=new SqlCommand("INSERT INTO Users(FullName,Email,PasswordHash,Phone,Role,IsActive,CreatedAt) OUTPUT INSERTED.UserID VALUES(@Name,@Email,@Hash,@Phone,'Customer',1,@Created)",cn,(SqlTransaction)tx);
   cmd.Parameters.Add("@Name",SqlDbType.NVarChar,100).Value=user.FullName;cmd.Parameters.Add("@Email",SqlDbType.NVarChar,255).Value=user.Email;cmd.Parameters.Add("@Hash",SqlDbType.NVarChar,-1).Value=user.PasswordHash;cmd.Parameters.Add("@Phone",SqlDbType.NVarChar,20).Value=user.Phone;cmd.Parameters.Add("@Created",SqlDbType.DateTime2).Value=user.CreatedAt;
   int userId=Convert.ToInt32(await cmd.ExecuteScalarAsync()); using var customer=new SqlCommand("INSERT INTO Customer(UserID,Address) VALUES(@UserID,NULL)",cn,(SqlTransaction)tx);customer.Parameters.Add("@UserID",SqlDbType.Int).Value=userId;await customer.ExecuteNonQueryAsync();await tx.CommitAsync();
  }catch{await tx.RollbackAsync();throw;}
  TempData["Notice"]="Your account has been created. Please log in.";return RedirectToAction(nameof(Login));
 }
 [HttpPost,ValidateAntiForgeryToken] public async Task<IActionResult> Logout(){await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);return RedirectToAction(nameof(Login));}
 public IActionResult ForgotPassword()=>View(); public IActionResult ResetSent()=>View(); public IActionResult ResetPassword()=>View(); public IActionResult PasswordSuccess()=>View(); public IActionResult Verify()=>View();
}
