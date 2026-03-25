# 📅 Event & Appointment Management System (EAMS)

> A production-ready REST API built with **ASP.NET Core 8**, **Clean Architecture**, and **Domain-Driven Design** principles.

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core-8.0-blue)](https://docs.microsoft.com/aspnet/core)
[![EF Core](https://img.shields.io/badge/EF_Core-8.0-green)](https://docs.microsoft.com/ef/core)
[![xUnit](https://img.shields.io/badge/Tests-xUnit-orange)](https://xunit.net/)

---

## 🚀 Features

| Feature | Details |
|---|---|
| 🔐 **Authentication** | JWT Access Tokens (15 min) + Refresh Token Rotation (7 days) |
| 👥 **Authorization** | Role-Based Access Control — Admin, User, Guest |
| 📆 **Event Management** | Create, Update, Cancel events with full CRUD |
| 🔁 **Recurring Events** | Daily / Weekly / Monthly recurrence via Hangfire background jobs |
| ⚡ **Conflict Detection** | Prevents double-booking for users and locations |
| 📧 **Notifications** | Email reminders (24h & 1h before events), cancellation alerts |
| 📊 **Reports** | Admin attendance reports & popular events analytics |
| 🏗️ **Clean Architecture** | Domain / Application / Infrastructure / API layers |
| 🧪 **Testing** | xUnit + Moq unit tests, integration test project |
| 📝 **API Docs** | Full Swagger / OpenAPI 3.0 documentation with JWT support |
| 📋 **Logging** | Structured logging via Serilog (console + rolling file) |

---

## 🏛️ Architecture

```
EventManagement/
├── src/
│   ├── EventManagement.Domain/          # Entities, Enums, Exceptions, Interfaces
│   ├── EventManagement.Application/     # Use Cases (MediatR), DTOs, Validators
│   ├── EventManagement.Infrastructure/  # EF Core, Repos, Email, Hangfire, JWT
│   └── EventManagement.API/             # Controllers, Middleware, Program.cs
├── tests/
│   ├── EventManagement.UnitTests/       # xUnit + Moq (Application layer)
│   └── EventManagement.IntegrationTests/
└── docker-compose.yml
```

The project follows **Clean Architecture** — the Domain layer has zero external dependencies. All dependencies point inward.

---

## 🗄️ Database Schema

```
Users           → Id, Name, Email, PasswordHash, Role, RefreshToken
Events          → Id, Title, StartTime, EndTime, Location, MaxAttendees, Status, IsRecurring
RecurrenceRules → EventId, Frequency, Interval, EndDate
Appointments    → Id, EventId, UserId, Status (Pending→Confirmed→Completed|Cancelled)
Notifications   → Id, UserId, Message, SentAt, Type
AuditLogs       → EntityName, Action, PerformedBy, Timestamp
```

---

## 🔗 API Endpoints

### Auth
```
POST   /api/auth/register          Register new user
POST   /api/auth/login             Login → JWT + Refresh Token
POST   /api/auth/refresh-token     Rotate refresh token
```

### Events
```
GET    /api/events                 List events (public, filterable)
GET    /api/events/{id}            Get event by ID
POST   /api/events                 Create event           [User+]
PUT    /api/events/{id}            Update event           [Owner/Admin]
DELETE /api/events/{id}            Cancel event           [Owner/Admin]
```

### Appointments
```
POST   /api/appointments/book      Book a slot            [User+]
GET    /api/appointments/my        My appointments        [User+]
PUT    /api/appointments/{id}/status  Update status       [User+]
DELETE /api/appointments/{id}      Cancel appointment     [User+]
```

### Reports (Admin only)
```
GET    /api/reports/attendance     Attendance stats       [Admin]
GET    /api/reports/popular-events Top events by bookings [Admin]
```

---

## ⚙️ Getting Started

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [SQL Server](https://www.microsoft.com/sql-server) or LocalDB

### 1. Clone
```bash
git clone https://github.com/Osama-mater/event-appointment-management.git
cd event-appointment-management
```

### 2. Configure
Edit `src/EventManagement.API/appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=EventManagementDb;Trusted_Connection=true"
  },
  "Jwt": {
    "Secret": "your-secret-key-minimum-32-chars",
    "Issuer": "EventManagement.API",
    "Audience": "EventManagement.Client"
  }
}
```

### 3. Run Migrations & Start
```bash
cd src/EventManagement.API
dotnet ef database update
dotnet run
```

### 4. Explore API
Open [https://localhost:5001/swagger](https://localhost:5001/swagger)

---

## 🧪 Running Tests

```bash
dotnet test
```

Unit tests cover:
- ✅ Happy path booking
- ✅ Cancelled event booking attempt
- ✅ Event full (max attendees reached)
- ✅ Scheduling conflict detection
- ✅ Not found scenarios

---

## 🛠️ Tech Stack

| Layer | Technology |
|---|---|
| Framework | ASP.NET Core 8 Web API |
| ORM | Entity Framework Core 8 + SQL Server |
| CQRS | MediatR 12 |
| Validation | FluentValidation 11 |
| Auth | JWT Bearer + BCrypt |
| Background Jobs | Hangfire |
| Email | MailKit / SMTP |
| Logging | Serilog |
| API Docs | Swagger / Swashbuckle |
| Testing | xUnit + Moq + FluentAssertions |

---

## 📌 Roadmap

- [ ] SignalR real-time event updates (EAMS-014)
- [ ] Google Calendar OAuth integration
- [ ] SMS reminders via Twilio (EAMS-015)
- [ ] Docker + docker-compose setup
- [ ] CI/CD with GitHub Actions
- [ ] Frontend (React or Angular)

---

## 📄 Documentation

- [SRS Document](./docs/EAMS_SRS.docx) — Full Software Requirements Specification
- [Project Tickets](./docs/EAMS_Tickets.docx) — Backlog with 21 tickets across 6 epics

---

## 👤 Author

**Osama-mater**
- GitHub: [@Osama-mater](https://github.com/Osama-mater)

---

*Built as a portfolio project to demonstrate Clean Architecture, REST API design, and production-ready .NET development.*
