# Campus Event Management System

A database-driven web application for running campus events: students browse and register for events,
organizers create and manage them, and administrators control users and see analytics. Built with
**ASP.NET Core 10 Razor Pages**, **C#** and **SQL Server** (Entity Framework Core).

Developed as a group coursework project at INTI International University (Web Application Development,
5 members, Aug to Dec 2026).

<!--
BEFORE PUBLISHING: add a "My contribution" section here listing the parts you built and can explain in
an interview. Only list what you can walk through line by line. Add a few screenshots from the running app
under a "Screenshots" heading (put the images in docs/screenshots/).
-->

## Screenshots

<p align="center">
  <img src="docs/screenshots/events.png" width="820" alt="Event search page with filters and event cards showing seats left and a full event with an open waitlist"><br>
  <em>Find events: filters, seats left, and a full event with its waitlist open</em>
</p>

<p align="center">
  <img src="docs/screenshots/event-details.png" width="820" alt="Event details page with live seat count, registration status and calendar buttons"><br>
  <em>Event details: live seat count, registration status, update or drop, Google Calendar and .ics</em>
</p>

<p align="center">
  <img src="docs/screenshots/my-registrations-waitlist.png" width="820" alt="My registrations page showing one registered event and one waitlisted event"><br>
  <em>My registrations: a confirmed registration and a waitlisted one, with add/drop history</em>
</p>

<p align="center">
  <img src="docs/screenshots/receipt.png" width="820" alt="Official receipt for a paid event registration with invoice reference and sandbox card payment"><br>
  <em>Official receipt for a paid event (sandbox payment)</em>
</p>

<p align="center">
  <img src="docs/screenshots/analytics.png" width="820" alt="Attendance and analytics dashboard with popular events bar chart and seats by category doughnut chart"><br>
  <em>Attendance and analytics dashboard (organizers and admins)</em>
</p>

<p align="center">
  <img src="docs/screenshots/calendar.png" width="820" alt="Monthly calendar view of events colour-coded by category, with a cancelled event struck through"><br>
  <em>Calendar view, colour-coded by category (cancelled events are struck through)</em>
</p>

## Features

**Students**
- Browse, search and filter events (by date, category, department) or use the calendar view
- Register online. The system checks seat limits, prerequisites, faculty eligibility and timetable clashes
- When an event is full, join an automatic **waitlist**; a freed seat is offered to the next person
- Update or drop a registration at any time before the event, with a full change history (audit log)
- Pay for paid events through a dummy payment gateway: invoice, receipt and credit note on refund
- Personal timetable and statement, event feedback, "Add to Google Calendar" button and `.ics` files

**Organizers (staff)**
- Create, edit and cancel events, upload resources, mark attendance, view attendee lists (CSV export)
- Attendance and popularity analytics (Chart.js) and a feedback evaluation report
- Enquiry inbox with replies

**Administrators**
- User and role management (Student, Staff, Admin), event categories, notification delivery log

**Platform**
- Cookie authentication with PBKDF2 password hashing (ASP.NET Core Identity hasher)
- Role-based authorization (folder-level policies) and a 20-minute idle session timeout
- Notifications in-app, by Gmail (MailKit) and by SMS (simulated)
- Seat-taking runs in a **serializable database transaction**, so two users cannot take the last seat at once

## Tech stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core 10 Razor Pages, C# |
| Database | SQL Server Express, Entity Framework Core 10 (12 tables, indexes, CHECK constraints) |
| Frontend | HTML, CSS, JavaScript, Bootstrap 5, Bootstrap Icons, Chart.js (all served locally) |
| Email | Gmail over SMTP using MailKit |

## Project structure

```
Program.cs                 start-up: database, login cookie, roles, session, services
appsettings.json           connection string and settings (no secrets)
Models/Entities.cs         the database tables as C# classes
Data/                      AppDbContext (relationships, constraints) and DbSeeder (demo data)
Services/                  business logic: registration, payments, notifications, e-mail, SMS, auth
Helpers/Helpers.cs         session keys, Google Calendar links, .ics files, CSV export
Pages/                     Razor Pages: Account, Events, Registrations, Payments, Statements,
                           Enquiries, Notifications, Reports, Admin, Shared layout
Database/                  SQL script of the schema (the app also creates the database itself)
wwwroot/                   CSS, JavaScript and libraries
```

## Run it locally

You need the **.NET 10 SDK** and **SQL Server Express** (default instance name `SQLEXPRESS`).

```bash
git clone https://github.com/anjanadc06/campus-event-management-system.git
cd campus-event-management-system
dotnet run
```

Open http://localhost:5001. On first run the app creates the `CampusEventsDB` database and fills it with
demo data. The default connection string uses Windows authentication; to use a different SQL Server,
override it without editing files:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your connection string>"
```

**No SQL Server Express?** LocalDB, which is installed with Visual Studio, works too. Check that it exists with
`sqllocaldb info` (it should list `MSSQLLocalDB`), then run:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=CampusEventsDB;Trusted_Connection=True;TrustServerCertificate=True"
dotnet run
```

### Demo accounts (created by the seeder, local demo only)

| Role | E-mail | Password |
|---|---|---|
| Admin | admin@campus.edu.my | Admin@123 |
| Staff / organizer | siti@campus.edu.my | Staff@123 |
| Staff / organizer | lim@campus.edu.my | Staff@123 |
| Student | ahmad@student.campus.edu.my | Student@123 |
| Student (meets the prerequisite for "Advanced Data Analytics") | priya@student.campus.edu.my | Student@123 |
| Student (Engineering, eligible for the Engineering bootcamp) | meiling@student.campus.edu.my | Student@123 |

These passwords are public. Change or remove the seeded accounts before using the app anywhere real.

**Dummy payment cards:** `4242 4242 4242 4242` is approved and `4000 0000 0000 0002` is declined.
Use any future expiry (for example `12/28`) and any CVV.

### Optional: real Gmail notifications

Gmail is **off by default**; the app still works and records each skipped e-mail in the notification log.
To turn it on, create a Google **App Password** for a Gmail account and store it as a user secret
(never in a file you commit):

```bash
dotnet user-secrets set "Gmail:Enabled" "true"
dotnet user-secrets set "Gmail:Address" "your.address@gmail.com"
dotnet user-secrets set "Gmail:AppPassword" "xxxx xxxx xxxx xxxx"
```

SMS is simulated: messages are written to the log and the Notifications table instead of being sent.

## Known limitations

- No automated tests yet. The registration rules and the seat-limit transaction are the best candidates.
- No account lockout or rate limiting on the login page.
- The database is created with `EnsureCreated`, so there are no migrations for schema changes.
- Defaults assume Windows and SQL Server Express; other setups need a connection string override.
- Payments and SMS are simulated, so no real gateway is integrated.
