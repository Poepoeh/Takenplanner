using System.Collections.Concurrent;

namespace TakenPlanner.Web;

/// <summary>Blokkeert een inlognaam/IP-combinatie na te veel mislukte pogingen (bescherming tegen raden).</summary>
public class LoginThrottle
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan LockTime = TimeSpan.FromMinutes(5);
    private readonly ConcurrentDictionary<string, (int Count, DateTime Until)> _failures = new();

    private static string Key(string user, string ip) => user.Trim().ToLowerInvariant() + "|" + ip;

    public TimeSpan? LockedFor(string user, string ip)
    {
        if (_failures.TryGetValue(Key(user, ip), out var f) && f.Count >= MaxFailures && f.Until > DateTime.UtcNow)
            return f.Until - DateTime.UtcNow;
        return null;
    }

    public void Fail(string user, string ip) =>
        _failures.AddOrUpdate(Key(user, ip), _ => (1, DateTime.UtcNow.Add(LockTime)),
            (_, f) => (f.Until < DateTime.UtcNow ? 1 : f.Count + 1, DateTime.UtcNow.Add(LockTime)));

    public void Success(string user, string ip) => _failures.TryRemove(Key(user, ip), out _);
}
