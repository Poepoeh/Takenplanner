using TakenPlanner.Core;
using Xunit;
using TaskStatus = TakenPlanner.Core.TaskStatus;

namespace TakenPlanner.Tests;

public class RecurrenceTests
{
    static DateTime D(int y, int m, int d) => new(y, m, d);

    [Fact] public void None_HasNoNext() => Assert.Null(new Recurrence().Next(D(2026, 1, 1)));

    [Fact] public void Daily_Interval3() =>
        Assert.Equal(D(2026, 1, 4), new Recurrence { Type = RecurrenceType.Daily, Interval = 3 }.Next(D(2026, 1, 1)));

    [Fact] public void Weekly_NoDays_SameWeekday() =>
        Assert.Equal(D(2026, 12, 15), new Recurrence { Type = RecurrenceType.Weekly, Interval = 2 }.Next(D(2026, 12, 1)));

    [Fact]
    public void Weekly_MonWedFri()
    {
        var r = new Recurrence { Type = RecurrenceType.Weekly, DaysOfWeek = { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday } };
        // 2026-11-30 is maandag
        Assert.Equal(new[] { D(2026, 11, 30), D(2026, 12, 2), D(2026, 12, 4), D(2026, 12, 7) }, r.Preview(D(2026, 11, 30), 4));
    }

    [Fact]
    public void Weekly_EveryTwoWeeks_TueThu()
    {
        var r = new Recurrence { Type = RecurrenceType.Weekly, Interval = 2, DaysOfWeek = { DayOfWeek.Tuesday, DayOfWeek.Thursday } };
        Assert.Equal(new[] { D(2026, 12, 1), D(2026, 12, 3), D(2026, 12, 15), D(2026, 12, 17) }, r.Preview(D(2026, 12, 1), 4));
    }

    [Fact]
    public void Monthly_KeepsAnchorDayAfterShortMonth()
    {
        var r = new Recurrence { Type = RecurrenceType.Monthly, AnchorDay = 31 };
        Assert.Equal(new[] { D(2027, 1, 31), D(2027, 2, 28), D(2027, 3, 31), D(2027, 4, 30) }, r.Preview(D(2027, 1, 31), 4));
    }

    [Fact]
    public void Yearly_LeapDay()
    {
        var r = new Recurrence { Type = RecurrenceType.Yearly, AnchorDay = 29 };
        Assert.Equal(D(2029, 2, 28), r.Next(D(2028, 2, 29)));
    }

    [Fact]
    public void EndDate_StopsSeries() =>
        Assert.Null(new Recurrence { Type = RecurrenceType.Daily, EndDate = D(2026, 1, 1) }.Next(D(2026, 1, 1)));

    [Fact]
    public void Describe_Dutch() =>
        Assert.Equal("Elke 2 weken op ma, vr", new Recurrence { Type = RecurrenceType.Weekly, Interval = 2, DaysOfWeek = { DayOfWeek.Friday, DayOfWeek.Monday } }.Describe());
}

public class TimeFormatTests
{
    [Theory]
    [InlineData("1:30", 90)]
    [InlineData("0:05", 5)]
    [InlineData("1,5", 90)]
    [InlineData("1.25", 75)]
    [InlineData("2", 120)]
    [InlineData("45m", 45)]
    [InlineData("1u30", 90)]
    [InlineData("1u 30m", 90)]
    [InlineData("3 uur", 180)]
    public void Parse(string input, int minutes) => Assert.Equal(minutes, TimeFormat.Parse(input));

    [Fact] public void Empty_IsNull() => Assert.Null(TimeFormat.Parse("  "));
    [Fact] public void Invalid_Throws() => Assert.Throws<InvalidOperationException>(() => TimeFormat.Parse("veel"));
    [Fact] public void Format() { Assert.Equal("1:05", TimeFormat.Format(65)); Assert.Equal("", TimeFormat.Format(null)); Assert.Equal("1,50", TimeFormat.Hours(90)); }
}

public class ServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "tp-test-" + Guid.NewGuid());
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private static Project NewProject(TaskService s, string name, Guid user, string customer = "Klant A")
    {
        var k = s.Data.Customers.FirstOrDefault(c => c.Name == customer)
                ?? s.SaveCustomer(new Customer { Name = customer, Color = s.NextCustomerColor() });
        return s.SaveProject(new Project { Name = name, CustomerId = k.Id }, user);
    }

    [Fact]
    public void ProjectWithoutCustomer_IsRejected()
    {
        var s = new TaskService(new DataStore(_dir));
        Assert.Throws<InvalidOperationException>(() => s.SaveProject(new Project { Name = "Los" }, Guid.Empty));
    }

    [Fact]
    public void CustomersGetDifferentColors_AndCannotDeleteWithProjects()
    {
        var s = new TaskService(new DataStore(_dir));
        var a = s.SaveCustomer(new Customer { Name = "Bakkerij", Color = s.NextCustomerColor() });
        var b = s.SaveCustomer(new Customer { Name = "Garage", Color = s.NextCustomerColor() });
        Assert.NotEqual(a.Color, b.Color);
        Assert.Throws<InvalidOperationException>(() => s.SaveCustomer(new Customer { Name = "bakkerij", Color = "#112233" }));
        Assert.Throws<InvalidOperationException>(() => s.SaveCustomer(new Customer { Name = "X", Color = "rood" }));
        s.SaveProject(new Project { Name = "Winkel", CustomerId = a.Id }, Guid.Empty);
        s.SaveProject(new Project { Name = "Magazijn", CustomerId = a.Id }, Guid.Empty);
        Assert.Equal(2, s.Data.Projects.Count(p => p.CustomerId == a.Id));
        Assert.Throws<InvalidOperationException>(() => s.DeleteCustomer(a.Id));
        s.DeleteCustomer(b.Id);
        Assert.DoesNotContain(s.Data.Customers, c => c.Id == b.Id);
    }

    [Fact]
    public void Version1Data_IsMigratedToDefaultCustomer()
    {
        Directory.CreateDirectory(_dir);
        var pid = Guid.NewGuid(); var tid = Guid.NewGuid();
        File.WriteAllText(Path.Combine(_dir, "takenplanner-data.json"), $$"""
        { "Version": 1,
          "Users": [ { "UserName": "gebruiker1", "DisplayName": "Beheerder", "PasswordHash": "x", "IsAdmin": true } ],
          "Projects": [ { "Id": "{{pid}}", "Name": "Oud project" } ],
          "Tasks": [ { "Id": "{{tid}}", "ProjectId": "{{pid}}", "Title": "Oude taak", "DueDate": "2026-12-01T00:00:00" } ],
          "Completions": [ { "TaskId": "{{tid}}", "DueDate": "2026-11-24T00:00:00", "CompletedAt": "2026-11-24T10:00:00" } ] }
        """);
        var s = new TaskService(new DataStore(_dir));
        var k = Assert.Single(s.Data.Customers);
        Assert.Equal(Customer.DefaultName, k.Name);
        Assert.Equal(k.Id, s.Data.Projects.Single().CustomerId);
        var c = s.Data.Completions.Single();
        Assert.Equal("Oude taak", c.TaskTitle);
        Assert.Equal("Algemeen", c.CustomerName);
        // Wordt bij de volgende wijziging blijvend opgeslagen
        s.SaveCustomer(new Customer { Name = "Nieuw", Color = "#123456" });
        Assert.Contains("\"Version\": 2", File.ReadAllText(Path.Combine(_dir, "takenplanner-data.json")));
    }

    [Fact]
    public void WorkedTime_IsRecordedOnCompletionDay_AndKeptAfterDelete()
    {
        var s = new TaskService(new DataStore(_dir));
        var me = s.ActiveUsers[0];
        var p = NewProject(s, "Kantoor", me.Id, "Bakkerij");
        var t = s.SaveTask(new TaskItem
        {
            ProjectId = p.Id, Title = "Ramen", DueDate = new DateTime(2026, 11, 28), EstimatedMinutes = 90,
            Recurrence = new Recurrence { Type = RecurrenceType.Weekly }
        }, me.Id);
        s.CompleteTask(t.Id, me.Id, "", new DateTime(2026, 11, 30, 9, 0, 0), 105); // gepland in nov, gedaan 30 nov
        s.CompleteTask(t.Id, me.Id, "", new DateTime(2026, 12, 2, 9, 0, 0), 60);   // gedaan in december
        Assert.Equal(165, s.TotalWorked(t.Id));

        var nov = s.CompletionsInMonth(2026, 11);
        Assert.Equal(105, Assert.Single(nov).WorkedMinutes);
        Assert.Equal(90, nov[0].EstimatedMinutes);
        Assert.Equal("Bakkerij", nov[0].CustomerName);
        var year = s.YearTotals(2026);
        Assert.Equal(105, year[10].WorkedMinutes);
        Assert.Equal(60, year[11].WorkedMinutes);
        Assert.Equal(90, year[11].EstimatedMinutes);

        s.SetWorkedTime(nov[0].Id, 120);
        Assert.Equal(120, s.CompletionsInMonth(2026, 11).Single().WorkedMinutes);

        // Project verwijderen: de uren blijven in het overzicht, met de oude namen
        s.DeleteProject(p.Id);
        var dec = s.CompletionsInMonth(2026, 12).Single();
        Assert.Equal("Ramen", s.TaskTitleOf(dec));
        Assert.Equal("Kantoor", s.ProjectNameOf(dec));
        string csv = s.MonthCsv(2026, 12);
        Assert.Contains("\"Bakkerij\";\"Kantoor\";\"Ramen\"", csv);
        Assert.Contains(";1,50;1,00;", csv);
    }

    [Fact]
    public void MonthReport_CanFilterByCustomer()
    {
        var s = new TaskService(new DataStore(_dir));
        var me = s.ActiveUsers[0];
        var pa = NewProject(s, "A1", me.Id, "Klant A");
        var pb = NewProject(s, "B1", me.Id, "Klant B");
        var ta = s.SaveTask(new TaskItem { ProjectId = pa.Id, Title = "a" }, me.Id);
        var tb = s.SaveTask(new TaskItem { ProjectId = pb.Id, Title = "b" }, me.Id);
        s.CompleteTask(ta.Id, me.Id, "", new DateTime(2026, 12, 1), 30);
        s.CompleteTask(tb.Id, me.Id, "", new DateTime(2026, 12, 1), 45);
        Assert.Equal(75, s.YearTotals(2026)[11].WorkedMinutes);
        Assert.Equal(45, s.YearTotals(2026, pb.CustomerId)[11].WorkedMinutes);
        Assert.Equal("b", s.CompletionsInMonth(2026, 12, pb.CustomerId).Single().TaskTitle);
    }

    [Fact]
    public void SeedsFiveUsers_AndLoginWorks()
    {
        var s = new TaskService(new DataStore(_dir));
        Assert.Equal(5, s.ActiveUsers.Count);
        Assert.Single(s.ActiveUsers, u => u.IsAdmin);
        var u = s.Login("Gebruiker3", DataStore.DefaultPassword);
        Assert.NotNull(u);
        Assert.True(u!.MustChangePassword);
        Assert.Null(s.Login("gebruiker3", "fout"));
        s.ChangePassword(u.Id, "geheim123");
        Assert.NotNull(s.Login("gebruiker3", "geheim123"));
        Assert.False(new TaskService(new DataStore(_dir)).Login("gebruiker3", "geheim123")!.MustChangePassword);
    }

    [Fact]
    public void CompleteRecurringTask_AdvancesAndLogs()
    {
        var s = new TaskService(new DataStore(_dir));
        var me = s.ActiveUsers[1];
        var p = NewProject(s, "Kantoor", me.Id);
        var t = s.SaveTask(new TaskItem
        {
            ProjectId = p.Id, Title = "Afval buiten zetten", DueDate = new DateTime(2026, 12, 1),
            Recurrence = new Recurrence { Type = RecurrenceType.Weekly }
        }, me.Id);

        var next = s.CompleteTask(t.Id, me.Id, "gedaan", new DateTime(2026, 12, 3, 10, 0, 0));
        Assert.Equal(new DateTime(2026, 12, 8), next);

        // Tweede instantie (bv. andere pc) ziet dezelfde stand
        var other = new TaskService(new DataStore(_dir));
        var t2 = other.Data.Tasks.Single();
        Assert.Equal(new DateTime(2026, 12, 8), t2.DueDate);
        Assert.False(t2.Closed);
        var c = Assert.Single(other.History(t.Id));
        Assert.Equal(me.Id, c.CompletedBy);
        Assert.Equal(new DateTime(2026, 12, 1), c.DueDate);

        other.UndoLastCompletion(t.Id);
        Assert.Equal(new DateTime(2026, 12, 1), other.Data.Tasks.Single().DueDate);
    }

    [Fact]
    public void AfterCompletingRecurringTask_NextAndNewTasksAreOpen()
    {
        var s = new TaskService(new DataStore(_dir));
        var me = s.ActiveUsers[0];
        var p = NewProject(s, "Kantoor", me.Id);
        var today = new DateTime(2026, 12, 2);
        var rec = s.SaveTask(new TaskItem
        {
            ProjectId = p.Id, Title = "Wekelijks", DueDate = today,
            Recurrence = new Recurrence { Type = RecurrenceType.Weekly }
        }, me.Id);
        s.CompleteTask(rec.Id, me.Id, "klaar", today.AddHours(10));
        var fresh = s.SaveTask(new TaskItem { ProjectId = p.Id, Title = "Nieuw", DueDate = today.AddDays(1) }, me.Id);

        var reloaded = new TaskService(new DataStore(_dir));
        foreach (var t in reloaded.Data.Tasks)
        {
            Assert.False(t.Closed, t.Title);
            Assert.NotEqual(TaskStatus.Closed, TaskService.StatusOf(t, today));
        }
        Assert.Equal(today.AddDays(7), reloaded.Data.Tasks.Single(t => t.Id == rec.Id).DueDate);
        Assert.Empty(reloaded.History(fresh.Id));
    }

    [Fact]
    public void AfterCompletionMode_UsesCompletionDate()
    {
        var s = new TaskService(new DataStore(_dir));
        var me = s.ActiveUsers[0];
        var p = NewProject(s, "P", me.Id);
        var t = s.SaveTask(new TaskItem
        {
            ProjectId = p.Id, Title = "Filter vervangen", DueDate = new DateTime(2026, 1, 1),
            Recurrence = new Recurrence { Type = RecurrenceType.Daily, Interval = 10, Mode = RecurrenceMode.AfterCompletion }
        }, me.Id);
        Assert.Equal(new DateTime(2026, 1, 15), s.CompleteTask(t.Id, me.Id, "", new DateTime(2026, 1, 5)));
    }

    [Fact]
    public void OneOffTask_ClosesAndCannotCompleteTwice()
    {
        var s = new TaskService(new DataStore(_dir));
        var me = s.ActiveUsers[0];
        var p = NewProject(s, "P", me.Id);
        var t = s.SaveTask(new TaskItem { ProjectId = p.Id, Title = "Eenmalig" }, me.Id);
        Assert.Null(s.CompleteTask(t.Id, me.Id, ""));
        Assert.True(s.Data.Tasks.Single().Closed);
        Assert.Throws<InvalidOperationException>(() => s.CompleteTask(t.Id, me.Id, ""));
    }

    [Fact]
    public void ConcurrentWriters_DoNotLoseUpdates()
    {
        var k = new TaskService(new DataStore(_dir)).SaveCustomer(new Customer { Name = "Klant", Color = "#123456" });
        Parallel.For(0, 20, i =>
        {
            var s = new TaskService(new DataStore(_dir));
            s.SaveProject(new Project { Name = "P" + i, CustomerId = k.Id }, Guid.Empty);
        });
        Assert.Equal(20, new DataStore(_dir).Load().Projects.Count);
    }

    [Fact]
    public void SeesChangesFromOtherUser()
    {
        var a = new TaskService(new DataStore(_dir));
        var b = new TaskService(new DataStore(_dir));
        Assert.False(a.RefreshIfChanged());
        Thread.Sleep(20);
        NewProject(b, "Van B", Guid.Empty);
        Assert.True(a.RefreshIfChanged());
        Assert.Contains(a.Data.Projects, p => p.Name == "Van B");
    }

    [Fact]
    public void CannotRemoveLastAdmin()
    {
        var s = new TaskService(new DataStore(_dir));
        var admin = s.ActiveUsers.Single(u => u.IsAdmin);
        Assert.Throws<InvalidOperationException>(() => s.SaveUser(admin.Id, admin.UserName, admin.DisplayName, false));
    }
}
