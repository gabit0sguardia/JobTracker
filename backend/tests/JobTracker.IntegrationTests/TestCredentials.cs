using System.Security.Cryptography;

namespace JobTracker.IntegrationTests;

// Ephemeral credentials shared by the test host and its clients for this process only.
internal static class TestCredentials
{
    internal static string Password { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) + "!aA1";
    internal static string SigningKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
}
