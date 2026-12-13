using System.Security.Cryptography;
using Winnow.Core.Abstractions;

namespace Winnow.Core.Ids;

/// <summary>
/// ULIDs: 48 bits of millisecond time and 80 random bits in 26 Crockford base32 characters.
/// Monotonic: IDs generated in the same millisecond still sort in generation order.
/// </summary>
public sealed class UlidGenerator(TimeProvider clock) : IIdGenerator
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private static readonly UInt128 RandomMask = (UInt128.One << 80) - 1;

    private readonly object _gate = new();
    private long _lastMillis = -1;
    private UInt128 _lastRandom;

    public string NewId()
    {
        UInt128 value;
        lock (_gate)
        {
            var millis = clock.GetUtcNow().ToUnixTimeMilliseconds();
            if (millis > _lastMillis)
            {
                _lastMillis = millis;
                _lastRandom = NewRandom();
            }
            else
            {
                // Same (or earlier) millisecond: keep ordering by incrementing the random part.
                _lastRandom = (_lastRandom + 1) & RandomMask;
            }

            value = ((UInt128)(ulong)_lastMillis << 80) | _lastRandom;
        }

        return Encode(value);
    }

    private static UInt128 NewRandom()
    {
        Span<byte> bytes = stackalloc byte[10];
        RandomNumberGenerator.Fill(bytes);
        UInt128 result = 0;
        foreach (var b in bytes)
        {
            result = (result << 8) | b;
        }

        return result;
    }

    private static string Encode(UInt128 value)
    {
        Span<char> chars = stackalloc char[26];
        for (var i = 25; i >= 0; i--)
        {
            chars[i] = Alphabet[(int)(value & 31)];
            value >>= 5;
        }

        return new string(chars);
    }
}
