using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Trillix.Application.Common;

/// <summary>Random secrets handed to one person (sessions, email links). Only the hash is ever stored.</summary>
public static class SecretToken
{
    public static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));   // safe inside a link

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
