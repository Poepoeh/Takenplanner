using Microsoft.AspNetCore.DataProtection;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using TakenPlanner.Core;
using TakenPlanner.Web;
using TaskStatus = TakenPlanner.Core.TaskStatus;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWindowsService(); // doet niets buiten een Windows-service

string dataFolder = builder.Configuration["TakenPlanner:DataFolder"] is { Length: > 0 } f
    ? f
    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "TakenPlanner");
TimeZoneInfo tz;
try { tz = TimeZoneInfo.FindSystemTimeZoneById(builder.Configuration["TakenPlanner:TimeZone"] ?? "Europe/Amsterdam"); }
catch { tz = TimeZoneInfo.Local; }

DataStore store;
try { store = new DataStore(dataFolder); }
catch (DataAccessException ex)
{
    Console.Error.WriteLine();
    Console.Error.WriteLine("TakenPlanner kan niet starten:");
    Console.Error.WriteLine(ex.Message);
    Environment.Exit(1);
    return;
}
builder.Services.AddSingleton(store);
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddScoped(sp => new TaskService(sp.GetRequiredService<DataStore>()));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear(); // achter een reverse proxy (Caddy/IIS/nginx) in Docker of op dezelfde server
    o.KnownProxies.Clear();
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "takenplanner";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromHours(12);
        o.SlidingExpiration = true;
        o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
    });
builder.Services.AddAuthorization();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataFolder, "keys"))); // sessies blijven geldig na herstart

var app = builder.Build();
app.UseForwardedHeaders();
// Wijzigen/verwijderen komt als POST met X-HTTP-Method-Override binnen: IIS (WebDAV), firewalls en
// proxy's blokkeren PUT/DELETE vaak, wat in de browser als "Failed to fetch" verschijnt.
app.UseHttpMethodOverride();
app.UseRouting();

// Beveiligingsheaders
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "no-referrer";
    h["Content-Security-Policy"] = "default-src 'self'; style-src 'self'; script-src 'self'; img-src 'self' data:; frame-ancestors 'none'";
    await next();
});

app.UseDefaultFiles();
// "no-cache": de browser controleert bij elk bezoek of er een nieuwere versie is (na een update direct actief).
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" });
app.UseAuthentication();

DateTime Today() => TimeZoneInfo.ConvertTime(DateTime.UtcNow, tz).Date;
DateTime Now() => TimeZoneInfo.ConvertTime(DateTime.UtcNow, tz);
static string Stamp(User u) => u.PasswordHash[^12..];

// Huidige gebruiker valideren: bestaat nog, actief, wachtwoord niet gewijzigd sinds aanmelden.
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true)
    {
        var svc = ctx.RequestServices.GetRequiredService<TaskService>();
        var id = Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier), out var g) ? g : Guid.Empty;
        var u = svc.Data.Users.FirstOrDefault(x => x.Id == id && x.Active);
        if (u == null || ctx.User.FindFirstValue("stamp") != Stamp(u))
        {
            await ctx.SignOutAsync();
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity());
        }
        else ctx.Items["user"] = u;
    }
    // CSRF-bescherming: wijzigende API-verzoeken moeten van onze eigen pagina komen.
    if (ctx.Request.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(ctx.Request.Method)
        && ctx.Request.Headers["X-TakenPlanner"] != "1")
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { error = "Ongeldig verzoek." });
        return;
    }
    // Eerst eigen wachtwoord kiezen
    if (ctx.Items["user"] is User { MustChangePassword: true } && ctx.Request.Path.StartsWithSegments("/api")
        && !ctx.Request.Path.StartsWithSegments("/api/me") && !ctx.Request.Path.StartsWithSegments("/api/password")
        && !ctx.Request.Path.StartsWithSegments("/api/logout"))
    {
        ctx.Response.StatusCode = 403;
        await ctx.Response.WriteAsJsonAsync(new { error = "Kies eerst een eigen wachtwoord." });
        return;
    }
    await next();
});
app.UseAuthorization();

// Foutafhandeling: validatiefouten uit de Core-laag als nette 400-melding
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (InvalidOperationException ex) when (!ctx.Response.HasStarted)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (DataAccessException ex) when (!ctx.Response.HasStarted)
    {
        app.Logger.LogError(ex, "Gegevensbestand niet toegankelijk");
        ctx.Response.StatusCode = 500;
        await ctx.Response.WriteAsJsonAsync(new { error = "De server kan de gegevens niet opslaan (geen schrijfrechten). Neem contact op met de beheerder." });
    }
});

static User Me(HttpContext ctx) => (User)ctx.Items["user"]!;
static MeDto MeDto(User u) => new(u.Id, u.UserName, u.DisplayName, u.IsAdmin, u.MustChangePassword);

async Task SignIn(HttpContext ctx, User u)
{
    var id = new ClaimsIdentity(new[]
    {
        new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()),
        new Claim(ClaimTypes.Name, u.DisplayName),
        new Claim("stamp", Stamp(u))
    }, CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(new ClaimsPrincipal(id), new AuthenticationProperties { IsPersistent = true });
}

var api = app.MapGroup("/api");

// ---------------- Aanmelden ----------------
api.MapPost("/login", async (LoginRequest req, HttpContext ctx, TaskService svc, LoginThrottle throttle) =>
{
    string ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "";
    if (throttle.LockedFor(req.UserName ?? "", ip) is TimeSpan wait)
        return Results.Json(new { error = $"Te veel mislukte pogingen. Probeer het over {Math.Ceiling(wait.TotalMinutes)} minuten opnieuw." }, statusCode: 429);
    var u = svc.Login(req.UserName ?? "", req.Password ?? "");
    if (u == null)
    {
        throttle.Fail(req.UserName ?? "", ip);
        await Task.Delay(400);
        return Results.Json(new { error = "Onjuiste inlognaam of wachtwoord." }, statusCode: 401);
    }
    throttle.Success(req.UserName!, ip);
    await SignIn(ctx, u);
    return Results.Ok(MeDto(u));
});

api.MapPost("/logout", async (HttpContext ctx) => { await ctx.SignOutAsync(); return Results.Ok(); });

api.MapGet("/me", (HttpContext ctx) => ctx.Items["user"] is User u ? Results.Ok(MeDto(u)) : Results.Unauthorized());

api.MapPost("/password", async (PasswordRequest req, HttpContext ctx, TaskService svc) =>
{
    var me = Me(ctx);
    if (!me.MustChangePassword && svc.Login(me.UserName, req.OldPassword ?? "") == null)
        return Results.BadRequest(new { error = "Het huidige wachtwoord is onjuist." });
    svc.ChangePassword(me.Id, req.NewPassword ?? "");
    var updated = svc.Data.Users.Single(x => x.Id == me.Id);
    await SignIn(ctx, updated); // nieuw cookie; andere sessies van deze gebruiker worden ongeldig
    return Results.Ok(MeDto(updated));
}).RequireAuthorization();

// ---------------- Gegevens ----------------
api.MapGet("/data", (HttpContext ctx, TaskService svc) =>
{
    var today = Today();
    var last = svc.Data.Completions.GroupBy(c => c.TaskId).ToDictionary(g => g.Key, g => g.MaxBy(c => c.CompletedAt)!);
    var worked = svc.Data.Completions.GroupBy(c => c.TaskId).ToDictionary(g => g.Key, g => g.Sum(c => c.WorkedMinutes ?? 0));
    return new DataDto(
        today,
        MeDto(Me(ctx)),
        svc.ActiveUsers.Select(u => new UserDto(u.Id, u.DisplayName)).ToList(),
        svc.Data.Customers.OrderBy(c => c.Name).Select(c => new CustomerDto(c.Id, c.Name, c.Description, c.Color, c.Archived)).ToList(),
        svc.Data.Projects.OrderBy(p => p.Name).Select(p => new ProjectDto(p.Id, p.CustomerId, p.Name, p.Description, p.Archived, p.CreatedAt, svc.UserName(p.CreatedBy))).ToList(),
        svc.Data.Tasks.OrderBy(t => t.Closed).ThenBy(t => t.DueDate).ThenBy(t => t.Title).Select(t => new TaskDto(
            t.Id, t.ProjectId, t.Title, t.Description, t.AssignedUserId, t.DueDate, t.Recurrence, t.Closed,
            TaskService.StatusOf(t, today).ToString(), t.Recurrence.Describe(),
            last.TryGetValue(t.Id, out var l) ? l.CompletedAt : null,
            l != null ? svc.UserName(l.CompletedBy) : null,
            t.EstimatedMinutes, worked.GetValueOrDefault(t.Id))).ToList());
}).RequireAuthorization();

api.MapGet("/tasks/{id:guid}/history", (Guid id, TaskService svc) =>
    svc.History(id).Select(c => new CompletionDto(c.Id, c.TaskId, c.DueDate, c.CompletedAt, svc.UserName(c.CompletedBy), c.Note,
        c.WorkedMinutes, c.EstimatedMinutes)))
    .RequireAuthorization();

api.MapPost("/recurrence/preview", (PreviewRequest req) =>
{
    var r = req.Recurrence;
    if (r.Type is RecurrenceType.Monthly or RecurrenceType.Yearly && r.AnchorDay == 0) r.AnchorDay = req.Start.Day;
    var start = req.Start.Date;
    if (r.Type == RecurrenceType.Weekly && r.DaysOfWeek.Count > 0 && !r.DaysOfWeek.Contains(start.DayOfWeek))
        start = r.Next(start.AddDays(-1)) ?? start;
    return new { text = r.Describe(), dates = r.Preview(start, Math.Clamp(req.Count, 1, 20)).ToList() };
}).RequireAuthorization();

// ---------------- Klanten ----------------
api.MapPost("/customers", (CustomerRequest req, TaskService svc) =>
{
    var c = svc.SaveCustomer(new Customer { Name = req.Name ?? "", Description = req.Description?.Trim() ?? "", Color = req.Color ?? "" });
    return Results.Ok(new { c.Id });
}).RequireAuthorization();

api.MapPut("/customers/{id:guid}", (Guid id, CustomerRequest req, TaskService svc) =>
{
    if (!svc.Data.Customers.Any(c => c.Id == id)) return Results.NotFound(new { error = "Klant niet gevonden." });
    svc.SaveCustomer(new Customer { Id = id, Name = req.Name ?? "", Description = req.Description?.Trim() ?? "", Color = req.Color ?? "", Archived = req.Archived });
    return Results.Ok();
}).RequireAuthorization();

api.MapDelete("/customers/{id:guid}", (Guid id, TaskService svc) => { svc.DeleteCustomer(id); return Results.Ok(); }).RequireAuthorization();

api.MapGet("/customers/next-color", (TaskService svc) => new { color = svc.NextCustomerColor() }).RequireAuthorization();

// ---------------- Projecten ----------------
api.MapPost("/projects", (ProjectRequest req, HttpContext ctx, TaskService svc) =>
{
    var p = svc.SaveProject(new Project { CustomerId = req.CustomerId, Name = req.Name?.Trim() ?? "", Description = req.Description?.Trim() ?? "" }, Me(ctx).Id);
    return Results.Ok(new { p.Id });
}).RequireAuthorization();

api.MapPut("/projects/{id:guid}", (Guid id, ProjectRequest req, HttpContext ctx, TaskService svc) =>
{
    if (!svc.Data.Projects.Any(p => p.Id == id)) return Results.NotFound(new { error = "Project niet gevonden." });
    svc.SaveProject(new Project { Id = id, CustomerId = req.CustomerId, Name = req.Name?.Trim() ?? "", Description = req.Description?.Trim() ?? "", Archived = req.Archived }, Me(ctx).Id);
    return Results.Ok();
}).RequireAuthorization();

api.MapDelete("/projects/{id:guid}", (Guid id, TaskService svc) => { svc.DeleteProject(id); return Results.Ok(); }).RequireAuthorization();

// ---------------- Taken ----------------
TaskItem BuildTask(Guid id, TaskRequest req)
{
    var r = req.Recurrence ?? new Recurrence();
    var due = req.DueDate.Date;
    if (r.Type == RecurrenceType.Weekly && r.DaysOfWeek.Count == 0) r.DaysOfWeek.Add(due.DayOfWeek);
    if (r.Type == RecurrenceType.Weekly && !r.DaysOfWeek.Contains(due.DayOfWeek)) due = r.Next(due.AddDays(-1)) ?? due;
    if (r.Type != RecurrenceType.Weekly) r.DaysOfWeek.Clear();
    if (r.Type == RecurrenceType.None) r.EndDate = null;
    if (r.EndDate.HasValue && r.EndDate.Value.Date < due) throw new InvalidOperationException("De einddatum ligt vóór de eerste datum.");
    return new TaskItem
    {
        Id = id, ProjectId = req.ProjectId, Title = req.Title?.Trim() ?? "", Description = req.Description?.Trim() ?? "",
        AssignedUserId = req.AssignedUserId, DueDate = due, Recurrence = r,
        EstimatedMinutes = TimeFormat.Parse(req.Estimated)
    };
}

api.MapPost("/tasks", (TaskRequest req, HttpContext ctx, TaskService svc) =>
{
    var t = svc.SaveTask(BuildTask(Guid.NewGuid(), req), Me(ctx).Id);
    return Results.Ok(new { t.Id });
}).RequireAuthorization();

api.MapPut("/tasks/{id:guid}", (Guid id, TaskRequest req, HttpContext ctx, TaskService svc) =>
{
    var existing = svc.Data.Tasks.FirstOrDefault(t => t.Id == id);
    if (existing == null) return Results.NotFound(new { error = "Taak niet gevonden." });
    var t = BuildTask(id, req);
    // Oorspronkelijke dag van de maand bewaren als de datum niet veranderd is (bv. 31e na februari)
    if (t.Recurrence.Type == existing.Recurrence.Type && t.DueDate == existing.DueDate && existing.Recurrence.AnchorDay > 0)
        t.Recurrence.AnchorDay = existing.Recurrence.AnchorDay;
    else t.Recurrence.AnchorDay = 0;
    svc.SaveTask(t, Me(ctx).Id);
    return Results.Ok();
}).RequireAuthorization();

api.MapDelete("/tasks/{id:guid}", (Guid id, TaskService svc) => { svc.DeleteTask(id); return Results.Ok(); }).RequireAuthorization();

api.MapPost("/tasks/{id:guid}/complete", (Guid id, CompleteRequest req, HttpContext ctx, TaskService svc) =>
{
    var when = req.CompletedAt ?? Now();
    if (when > Now().AddMinutes(5)) throw new InvalidOperationException("De datum van gereedmelding ligt in de toekomst.");
    var next = svc.CompleteTask(id, Me(ctx).Id, req.Note ?? "", when, TimeFormat.Parse(req.Worked));
    return Results.Ok(new { next });
}).RequireAuthorization();

api.MapPut("/completions/{id:guid}/worked", (Guid id, WorkedRequest req, TaskService svc) =>
{
    svc.SetWorkedTime(id, TimeFormat.Parse(req.Worked));
    return Results.Ok();
}).RequireAuthorization();

// ---------------- Urenoverzicht ----------------
static (int Year, int Month) ParseMonth(string? month)
{
    if (month is { Length: 7 } && int.TryParse(month[..4], out int y) && int.TryParse(month[5..], out int m) && m is >= 1 and <= 12 && y is > 2000 and < 3000)
        return (y, m);
    throw new InvalidOperationException("Ongeldige maand.");
}

api.MapGet("/report", (string month, Guid? customer, TaskService svc) =>
{
    var (y, m) = ParseMonth(month);
    var rows = svc.CompletionsInMonth(y, m, customer).Select(c => new ReportRowDto(
        c.Id, c.CompletedAt, c.DueDate, c.CustomerId, svc.CustomerNameOf(c), svc.CustomerColorOf(c),
        c.ProjectId, svc.ProjectNameOf(c), svc.TaskTitleOf(c), svc.UserName(c.CompletedBy),
        c.EstimatedMinutes, c.WorkedMinutes, c.Note)).ToList();
    return new { year = y, month = m, rows, months = svc.YearTotals(y, customer) };
}).RequireAuthorization();

api.MapGet("/report.csv", (string month, Guid? customer, TaskService svc) =>
{
    var (y, m) = ParseMonth(month);
    var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(svc.MonthCsv(y, m, customer))).ToArray();
    return Results.File(bytes, "text/csv; charset=utf-8", $"uren-{y}-{m:00}.csv");
}).RequireAuthorization();

api.MapPost("/tasks/{id:guid}/undo", (Guid id, TaskService svc) => { svc.UndoLastCompletion(id); return Results.Ok(); }).RequireAuthorization();

// ---------------- Beheer ----------------
var admin = api.MapGroup("/admin").RequireAuthorization().AddEndpointFilter(async (ctx, next) =>
    Me(ctx.HttpContext).IsAdmin ? await next(ctx) : Results.Json(new { error = "Alleen voor beheerders." }, statusCode: 403));

admin.MapGet("/users", (TaskService svc) =>
    svc.Data.Users.Select(u => new AdminUserDto(u.Id, u.UserName, u.DisplayName, u.IsAdmin, u.MustChangePassword)));

admin.MapPut("/users/{id:guid}", (Guid id, UserRequest req, TaskService svc) =>
{
    svc.SaveUser(id, req.UserName ?? "", req.DisplayName ?? "", req.IsAdmin);
    return Results.Ok();
});

admin.MapPost("/users/{id:guid}/reset", (Guid id, TaskService svc) => { svc.ResetPassword(id); return Results.Ok(); });

app.MapFallbackToFile("index.html");
app.Run();

public partial class Program { }
