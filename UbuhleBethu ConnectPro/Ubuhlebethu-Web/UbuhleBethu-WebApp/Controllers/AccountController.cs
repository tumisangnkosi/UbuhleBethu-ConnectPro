using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UbuhlebethuConnectPro.Core.Models.DTOs;
using UbuhlebethuConnectPro.WebApp.ApiClient;
using UbuhlebethuConnectPro.WebApp.Models;

namespace UbuhlebethuConnectPro.WebApp.Controllers
{
    public class AccountController : Controller
    {
        private readonly IConnectProApiClient _apiClient;

        public AccountController(IConnectProApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [HttpGet]
        public async Task<IActionResult> Login(string? returnUrl = null)
        {
            if (User?.Identity?.IsAuthenticated == true)
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                HttpContext.Session.Clear();
                return RedirectToAction(nameof(Login), new { returnUrl });
            }
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            UbuhlebethuConnectPro.WebApp.Models.DTOs.LoginViewModel model,
            string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var loginRequest = new LoginRequest { Username = model.Username, Password = model.Password };
                var apiLoginResult = await _apiClient.LoginAsync(loginRequest);

                if (apiLoginResult == null)
                {
                    ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                    return View(model);
                }

                // Store tokens in session
                HttpContext.Session.SetString("JwtToken", apiLoginResult.Token);
                HttpContext.Session.SetString("RefreshToken", apiLoginResult.RefreshToken);

                // Create identity and sign in
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.Name, apiLoginResult.UserName ?? model.Username),
                    new Claim("LastRoleCheck", DateTimeOffset.UtcNow.ToString("O"))
                };

                try
                {
                    var tokenHandler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
                    if (tokenHandler.CanReadToken(apiLoginResult.Token))
                    {
                        var jwt = tokenHandler.ReadJwtToken(apiLoginResult.Token);
                        var sub = jwt.Claims.FirstOrDefault(c => c.Type == System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub || c.Type == ClaimTypes.NameIdentifier)?.Value;
                        if (!string.IsNullOrEmpty(sub))
                        {
                            claims.Add(new Claim(ClaimTypes.NameIdentifier, sub));
                        }
                    }
                }
                catch { }

                if (apiLoginResult.RequiresPasswordReset)
                {
                    claims.Add(new Claim("RequiresPasswordReset", "true"));
                }

                if (apiLoginResult.Roles != null)
                {
                    foreach (var role in apiLoginResult.Roles)
                    {
                        claims.Add(new Claim(ClaimTypes.Role, role));
                    }
                }

                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = true
                };
                authProperties.StoreTokens(new[]
                {
                    new AuthenticationToken { Name = "jwt_token", Value = apiLoginResult.Token }
                });

                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity), authProperties);

                if (apiLoginResult.RequiresPasswordReset)
                {
                    return RedirectToAction("ChangePassword", "Account", new { returnUrl });
                }

                return RedirectAfterLogin(apiLoginResult.Roles, returnUrl);
            }
            catch (InvalidOperationException ex) when (ex.Message == "LockedOut")
            {
                ModelState.AddModelError(string.Empty, "Account has been blocked . Contact Admin/Support.");
                return View(model);
            }
            catch (Exception)
            {
                ModelState.AddModelError(string.Empty, "Invalid login attempt or unable to obtain API token.");
                return View(model);
            }
        }

        [HttpGet]
        public IActionResult ChangePassword(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(newPassword))
            {
                ModelState.AddModelError(string.Empty, "All fields are required.");
                return View();
            }

            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                {
                    var users = await _apiClient.GetUsersAsync(search: User.Identity?.Name);
                    userId = users?.FirstOrDefault(u => u.UserName == User.Identity?.Name)?.Id;
                }

                if (!string.IsNullOrEmpty(userId))
                {
                    await _apiClient.ChangePasswordAsync(userId, new UbuhlebethuConnectPro.WebApp.ApiClient.ChangePasswordRequest { CurrentPassword = currentPassword, NewPassword = newPassword });
                    TempData["Success"] = "Password changed successfully.";

                    // Re-issue cookie without the RequiresPasswordReset claim
                    var updatedClaims = User.Claims.Where(c => c.Type != "RequiresPasswordReset").ToList();
                    var newIdentity = new ClaimsIdentity(updatedClaims, CookieAuthenticationDefaults.AuthenticationScheme);
                    var newAuthProps = new AuthenticationProperties { IsPersistent = true };
                    var jwt = HttpContext.Session.GetString("JwtToken");
                    if (!string.IsNullOrEmpty(jwt))
                    {
                        newAuthProps.StoreTokens(new[] { new AuthenticationToken { Name = "jwt_token", Value = jwt } });
                    }
                    await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(newIdentity), newAuthProps);

                    var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
                    return RedirectAfterLogin(roles, returnUrl);
                }
                ModelState.AddModelError(string.Empty, "User account could not be found.");
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                try 
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(msg);
                    if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array)
                    {
                        var errors = new List<string>();
                        foreach (var el in doc.RootElement.EnumerateArray())
                        {
                            if (el.TryGetProperty("description", out var desc))
                            {
                                errors.Add(desc.GetString() ?? "");
                            }
                        }
                        if (errors.Any()) msg = string.Join(" ", errors);
                    }
                }
                catch { }
                ModelState.AddModelError(string.Empty, "Failed to change password: " + msg);
            }
            return View();
        }

        [HttpGet]
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();

            return RedirectToAction(nameof(Login), "Account");
        }

        [HttpGet]
        public IActionResult AccessDenied(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        private IActionResult RedirectAfterLogin(IEnumerable<string>? roles, string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            if (roles != null)
            {
                if (roles.Contains("Client"))
                {
                    return RedirectToAction("ClientPortal", "Dashboard");
                }

                if (roles.Contains("Office"))
                {
                    return RedirectToAction("Index", "Dashboard");
                }

                if (roles.Contains("Manager") || roles.Contains("Executive"))
                {
                    return RedirectToAction("Executive", "Dashboard");
                }

                if (roles.Contains("Admin"))
                {
                    return RedirectToAction("Index", "Admin");
                }
            }

            return RedirectToAction(nameof(Login), "Account");
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}

