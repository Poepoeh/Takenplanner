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

public class ServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "tp-test-" + Guid.NewGuid());
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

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
        var p = s.SaveProject(new Project { Name = "Kantoor" }, me.Id);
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
        var p = s.SaveProject(new Project { Name = "Kantoor" }, me.Id);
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
        var p = s.SaveProject(new Project { Name = "P" }, me.Id);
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
        var p = s.SaveProject(new Project { Name = "P" }, me.Id);
        var t = s.SaveTask(new TaskItem { ProjectId = p.Id, Title = "Eenmalig" }, me.Id);
        Assert.Null(s.CompleteTask(t.Id, me.Id, ""));
        Assert.True(s.Data.Tasks.Single().Closed);
        Assert.Throws<InvalidOperationException>(() => s.CompleteTask(t.Id, me.Id, ""));
    }

    [Fact]
    public void ConcurrentWriters_DoNotLoseUpdates()
    {
        new DataStore(_dir);
        Parallel.For(0, 20, i =>
        {
            var s = new TaskService(new DataStore(_dir));
            s.SaveProject(new Project { Name = "P" + i }, Guid.Empty);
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
        b.SaveProject(new Project { Name = "Van B" }, Guid.Empty);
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
