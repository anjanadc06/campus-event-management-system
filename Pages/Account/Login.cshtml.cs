using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Account;

public class LoginModel : PageModel
{
    private readonly AppDbContext _db;
    public LoginModel(AppDbContext db) => _db = db;

    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required, EmailAddress] public string Email { get; set; } = "";
        [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    }

    [BindProperty(SupportsGet = true)] public bool Expired { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var email = Input.Email.Trim().ToLower();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user == null || !AuthHelper.VerifyPassword(user, Input.Password))
        {
            ModelState.AddModelError("", "Invalid e-mail or password.");
            return Page();
        }
        if (!user.IsActive)
        {
            ModelState.AddModelError("", "Your account has been deactivated. Please contact the administrator.");
            return Page();
        }

        user.LastLoginAt = DateTime.Now;
        await _db.SaveChangesAsync();
        await AuthHelper.SignInAsync(HttpContext, user);

        // Start the server-side session
        HttpContext.Session.Clear();
        HttpContext.Session.SetString(SessionKeys.LoginTime, DateTime.Now.ToString("o"));
        HttpContext.Session.SetString(SessionKeys.UserRole, user.Role.ToString());

        TempData["Success"] = $"Welcome back, {user.FullName}!";
        return Url.IsLocalUrl(ReturnUrl) ? LocalRedirect(ReturnUrl!) : RedirectToPage("/Index");
    }
}
