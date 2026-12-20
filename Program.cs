using Microsoft.AspNetCore.Authentication;
using CampusEvents.Data;
using CampusEvents.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

// Use Malaysian English formats (dates, RM amounts with a "." decimal point)
var culture = new System.Globalization.CultureInfo("en-MY");
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = culture;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = culture;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------
// 1. DATABASE  - Microsoft SQL Server via Entity Framework Core
//    Connection string is in appsettings.json -> "DefaultConnection"
// ---------------------------------------------------------------
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ---------------------------------------------------------------
// 2. AUTHENTICATION (login cookie) + ROLE-BASED AUTHORIZATION
// ---------------------------------------------------------------
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(60);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("OrganizerOnly", p => p.RequireRole("Staff", "Admin"));
    options.AddPolicy("AdminOnly", p => p.RequireRole("Admin"));
});

builder.Services.AddRazorPages(options =>
{
    // Whole folders protected by role
    options.Conventions.AuthorizeFolder("/Admin", "AdminOnly");
    options.Conventions.AuthorizeFolder("/Reports", "OrganizerOnly");
    options.Conventions.AuthorizeFolder("/Registrations");
    options.Conventions.AuthorizePage("/Registrations/Logs", "OrganizerOnly");
    options.Conventions.AuthorizeFolder("/Notifications");
    options.Conventions.AuthorizeFolder("/Enquiries");
    options.Conventions.AuthorizeFolder("/Payments");
    options.Conventions.AuthorizeFolder("/Statements");
    options.Conventions.AuthorizePage("/Events/Edit", "OrganizerOnly");
    options.Conventions.AuthorizePage("/Events/Cancel", "OrganizerOnly");
    options.Conventions.AuthorizePage("/Events/Manage", "OrganizerOnly");
    options.Conventions.AuthorizePage("/Events/Attendees", "OrganizerOnly");
    options.Conventions.AuthorizePage("/Events/Feedback");
    options.Conventions.AuthorizePage("/Account/Profile");
    options.Conventions.AuthorizePage("/Account/ChangePassword");
});

// ---------------------------------------------------------------
// 3. APPLICATION SERVICES (Gmail, SMS, notifications, payments, registration)
// ---------------------------------------------------------------
builder.Services.Configure<GmailSettings>(builder.Configuration.GetSection("Gmail"));
builder.Services.Configure<SmsSettings>(builder.Configuration.GetSection("Sms"));
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<SmsService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<RegistrationService>();

// ---------------------------------------------------------------
// 4. SESSION CONTROL - server-side session (20 min idle timeout)
//    Used for: recently viewed events, payment checkout state,
//    login time / session expiry shown to the user.
// ---------------------------------------------------------------
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = ".CampusEvents.Session";
});

var app = builder.Build();

// ---------------------------------------------------------------
// 5. CREATE THE DATABASE + DEMO DATA ON FIRST RUN
// ---------------------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // "dotnet run -- --sql-script" prints the full CREATE TABLE script (for the report) and exits
    if (args.Contains("--sql-script"))
    {
        Console.WriteLine(db.Database.GenerateCreateScript());
        return;
    }

    db.Database.EnsureCreated();   // creates CampusEventsDB and all tables if they don't exist
    DbSeeder.Seed(db);             // inserts demo users/events only when the database is empty
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
// Session control: if the server session has expired (20 min idle) while the
// login cookie is still present, sign the user out and ask them to log in again.
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true &&
        string.IsNullOrEmpty(ctx.Session.GetString(CampusEvents.Helpers.SessionKeys.LoginTime)))
    {
        await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var back = Uri.EscapeDataString(ctx.Request.Path + ctx.Request.QueryString);
        ctx.Response.Redirect($"/Account/Login?expired=true&ReturnUrl={back}");
        return;
    }
    await next();
});
app.UseAuthorization();
app.MapRazorPages();

app.Run();
