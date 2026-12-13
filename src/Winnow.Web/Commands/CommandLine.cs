using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;

namespace Winnow.Web.Commands;

/// <summary>
/// The two helper commands a deployer runs before the app is configured: <c>hash-password</c> and <c>generate-key</c>.
/// Dispatched from <c>Program</c> before the host is built, so they need no configuration.
/// </summary>
public static class CommandLine
{
    public const string HashPassword = "hash-password";
    public const string GenerateKey = "generate-key";

    public static bool IsCommand(string[] args) => args.Length > 0 && args[0] is HashPassword or GenerateKey;

    /// <param name="readPassword">Reads a password without echoing it; null at end of input.</param>
    public static int Run(string[] args, TextWriter output, TextWriter error, Func<string, string?> readPassword)
    {
        switch (args[0])
        {
            case GenerateKey:
                output.WriteLine(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
                return 0;
            case HashPassword:
                var password = readPassword("Password: ");
                if (string.IsNullOrEmpty(password))
                {
                    error.WriteLine("No password given.");
                    return 1;
                }

                if (readPassword("Repeat password: ") != password)
                {
                    error.WriteLine("The passwords do not match.");
                    return 1;
                }

                output.WriteLine(new PasswordHasher<string>().HashPassword("winnow", password));
                return 0;
            default:
                error.WriteLine($"Unknown command '{args[0]}'.");
                return 2;
        }
    }

    /// <summary>The console reader: no echo on a terminal, a plain line when input is piped.</summary>
    [ExcludeFromCodeCoverage(Justification = "Reads the real terminal (no-echo key loop); the command logic is tested through an injected reader. See plan.md Complexity Tracking.")]
    public static string? ReadPasswordFromConsole(string prompt)
    {
        if (Console.IsInputRedirected)
        {
            return Console.In.ReadLine();
        }

        Console.Error.Write(prompt);
        var password = new StringBuilder();
        while (Console.ReadKey(intercept: true) is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                if (password.Length > 0)
                {
                    password.Length--;
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }

        Console.Error.WriteLine();
        return password.ToString();
    }
}
