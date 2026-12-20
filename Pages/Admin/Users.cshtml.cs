using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Admin;

/// <summary>Role-based access management: create staff, change roles, activate/deactivate, reset passwords.</summary>
public class UsersModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notify;
    public UsersModel(AppDbContext db, NotificationService notify) { _db = db; _notify = notify; }

    [BindProperty(SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(SupportsGet = true)] public UserRole? Role { get; set; }
    public List<User> Users { get; set; } = new();
    [BindProperty] public NewUserInput NewUser { get; set; } = new();

    public class NewUserInput
    {
        [Required, StringLength(100)] public string FullName { get; set; } = "";
        [Required, EmailAddress] public string Email { get; set; } = "";
        [Required, StringLength(20)] public string StaffNo { get; set; } = "";
        [Required] public string Department { get; set; } = "";
        public UserRole Role { get; set; } = UserRole.Staff;
    }

    public async Task OnGetAsync()
    {
        var q = _db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(Q)) q = q.Where(u => u.FullName.Contains(Q) || u.Email.Contains(Q) || (u.MatricOrStaffNo != null && u.MatricOrStaffNo.Contains(Q)));
        if (Role != null) q = q.Where(u => u.Role == Role);
        Users = await q.OrderBy(u => u.Role).ThenBy(u => u.FullName).ToListAsync();
    }

    public async Task<IActionResult> OnPostRoleAsync(int id, UserRole role)
    {
        if (id == User.GetUserId()) { TempData["Error"] = "You cannot change your own role."; return RedirectToPage(); }
        var u = await _db.Users.FindAsync(id);
        if (u == null) return NotFound();
        var old = u.Role;
        u.Role = role;
        await _db.SaveChangesAsync();
        await _notify.NotifyAsync(u, "Your account role changed", $"Your role was changed from {old} to {role}. Please log in again to apply it.");
        TempData["Success"] = $"{u.FullName} is now {role}.";
        return RedirectToPage(new { Q, Role });
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        if (id == User.GetUserId()) { TempData["Error"] = "You cannot deactivate yourself."; return RedirectToPage(); }
        var u = await _db.Users.FindAsync(id);
        if (u == null) return NotFound();
        u.IsActive = !u.IsActive;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{u.FullName} has been {(u.IsActive ? "activated" : "deactivated")}.";
        return RedirectToPage(new { Q, Role });
    }

    public async Task<IActionResult> OnPostResetPasswordAsync(int id)
    {
        var u = await _db.Users.FindAsync(id);
        if (u == null) return NotFound();
        var temp = "Temp@" + Random.Shared.Next(1000, 9999);
        u.PasswordHash = AuthHelper.HashPassword(u, temp);
        await _db.SaveChangesAsync();
        await _notify.NotifyAsync(u, "Your password was reset",
            $"An administrator reset your password. Temporary password: {temp}\nPlease log in and change it immediately.");
        TempData["Success"] = $"Password for {u.FullName} reset to {temp} (also sent to the user).";
        return RedirectToPage(new { Q, Role });
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Please fill in all fields for the new account."; return RedirectToPage(); }
        var email = NewUser.Email.Trim().ToLower();
        if (await _db.Users.AnyAsync(u => u.Email == email)) { TempData["Error"] = "That e-mail is already registered."; return RedirectToPage(); }

        var temp = "Welcome@" + Random.Shared.Next(1000, 9999);
        var user = new User { FullName = NewUser.FullName.Trim(), Email = email, MatricOrStaffNo = NewUser.StaffNo, Department = NewUser.Department, Role = NewUser.Role };
        user.PasswordHash = AuthHelper.HashPassword(user, temp);
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        await _notify.NotifyAsync(user, "Your Campus Events account",
            $"An account was created for you with the role {user.Role}.\nLogin: {email}\nTemporary password: {temp}\nPlease change it after logging in.");
        TempData["Success"] = $"Account created for {user.FullName}. Temporary password: {temp}";
        return RedirectToPage();
    }
}
