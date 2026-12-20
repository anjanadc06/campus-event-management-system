using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusEvents.Pages.Account;

public class ChangePasswordModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notify;
    public ChangePasswordModel(AppDbContext db, NotificationService notify) { _db = db; _notify = notify; }

    [BindProperty] public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required, DataType(DataType.Password), Display(Name = "Current password")]
        public string CurrentPassword { get; set; } = "";

        [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 8), Display(Name = "New password")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$",
            ErrorMessage = "Password needs at least one uppercase letter, one lowercase letter and one number.")]
        public string NewPassword { get; set; } = "";

        [Required, DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match."),
         Display(Name = "Confirm new password")]
        public string ConfirmPassword { get; set; } = "";
    }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = await _db.Users.FindAsync(User.GetUserId());
        if (user == null) return RedirectToPage("/Account/Login");

        if (!AuthHelper.VerifyPassword(user, Input.CurrentPassword))
        {
            ModelState.AddModelError("Input.CurrentPassword", "Current password is incorrect.");
            return Page();
        }
        if (Input.CurrentPassword == Input.NewPassword)
        {
            ModelState.AddModelError("Input.NewPassword", "New password must be different from the current password.");
            return Page();
        }

        user.PasswordHash = AuthHelper.HashPassword(user, Input.NewPassword);
        await _db.SaveChangesAsync();
        await _notify.NotifyAsync(user, "Your password was changed",
            $"The password for your Campus Events account was changed on {DateTime.Now:dd MMM yyyy h:mm tt}. " +
            "If this wasn't you, contact the administrator immediately.");

        TempData["Success"] = "Password changed successfully.";
        return RedirectToPage("/Account/Profile");
    }
}
