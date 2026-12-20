using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Account;

public class RegisterModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notify;
    public RegisterModel(AppDbContext db, NotificationService notify) { _db = db; _notify = notify; }

    [BindProperty] public InputModel Input { get; set; } = new();

    public static readonly string[] Departments =
    {
        "Faculty of Computing", "Faculty of Engineering", "Faculty of Business", "Faculty of Design",
        "Faculty of Law", "Student Affairs Division", "Sports & Recreation Unit", "Library", "Other"
    };

    public class InputModel
    {
        [Required, StringLength(100), Display(Name = "Full name")]
        public string FullName { get; set; } = "";

        [Required, EmailAddress, StringLength(150)]
        public string Email { get; set; } = "";

        [Required, StringLength(20), Display(Name = "Matric / Student ID")]
        public string MatricNo { get; set; } = "";

        [Required] public string Department { get; set; } = "";

        [Phone, StringLength(20), Display(Name = "Contact number")]
        public string? ContactNumber { get; set; }

        [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 8)]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$",
            ErrorMessage = "Password needs at least one uppercase letter, one lowercase letter and one number.")]
        public string Password { get; set; } = "";

        [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "Passwords do not match."),
         Display(Name = "Confirm password")]
        public string ConfirmPassword { get; set; } = "";
    }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var email = Input.Email.Trim().ToLower();
        if (await _db.Users.AnyAsync(u => u.Email == email))
        {
            ModelState.AddModelError("Input.Email", "An account with this e-mail already exists.");
            return Page();
        }

        // New sign-ups are always Students. An Admin can promote a user to Staff/Admin.
        var user = new User
        {
            FullName = Input.FullName.Trim(), Email = email, MatricOrStaffNo = Input.MatricNo.Trim(),
            Department = Input.Department, ContactNumber = Input.ContactNumber, Role = UserRole.Student
        };
        user.PasswordHash = AuthHelper.HashPassword(user, Input.Password);
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        await _notify.NotifyAsync(user, "Welcome to Campus Events",
            "Your account has been created. You can now browse and register for campus events.");

        await AuthHelper.SignInAsync(HttpContext, user);
        HttpContext.Session.SetString(SessionKeys.LoginTime, DateTime.Now.ToString("o"));
        HttpContext.Session.SetString(SessionKeys.UserRole, user.Role.ToString());
        TempData["Success"] = "Account created successfully. Welcome!";
        return RedirectToPage("/Events/Index");
    }
}
