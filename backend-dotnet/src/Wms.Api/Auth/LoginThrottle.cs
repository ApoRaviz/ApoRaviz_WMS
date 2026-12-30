using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Wms.Api.Auth;

// Shared by requests in one API instance, as in the NestJS login flow.
internal sealed class LoginThrottle(TimeProvider clock)
{
    private const int AttemptLimit = 5;
    private const int MaxKeys = 10_000;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private readonly Lock _gate = new();
    private readonly Dictionary<Key, LinkedListNode<Attempt>> _attempts = [];
    private readonly LinkedList<Attempt> _byAge = new();

    public bool TryReserve(string ip, string username)
    {
        var key = GetKey(ip, username);
        lock (_gate)
        {
            var now = clock.GetTimestamp();
            while (_byAge.First is { } oldest && clock.GetElapsedTime(oldest.Value.ReservedAt, now) >= Window)
                Remove(oldest);

            var count = 0;
            if (_attempts.TryGetValue(key, out var previous))
            {
                count = previous.Value.Count;
                if (count >= AttemptLimit) return false;
                _byAge.Remove(previous);
            }
            else if (_attempts.Count >= MaxKeys)
            {
                Remove(_byAge.First!);
            }

            // Only accepted attempts restart the 15-minute window.
            _attempts[key] = _byAge.AddLast(new Attempt(key, count + 1, now));
            return true;
        }
    }

    public void Clear(string ip, string username)
    {
        var key = GetKey(ip, username);
        lock (_gate)
        {
            if (_attempts.TryGetValue(key, out var attempt)) Remove(attempt);
        }
    }

    private void Remove(LinkedListNode<Attempt> attempt)
    {
        _attempts.Remove(attempt.Value.Key);
        _byAge.Remove(attempt);
    }

    // Keep the key size bounded even for oversized names submitted to login.
    private static Key GetKey(string ip, string username) =>
        new(ip, Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(username.AsSpan()))));

    private readonly record struct Key(string Ip, string UsernameDigest);
    private readonly record struct Attempt(Key Key, int Count, long ReservedAt);
}
