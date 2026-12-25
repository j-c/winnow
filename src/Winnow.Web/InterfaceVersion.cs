using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.FileProviders;

namespace Winnow.Web;

/// <summary>
/// Names the web interface that this copy serves: a checksum of its files. A page that has been open for days sees from it that there is
/// a newer one (spec 004, research R12).
/// </summary>
public sealed class InterfaceVersion(IWebHostEnvironment environment)
{
    private readonly Lazy<string> _value = new(() => Of(environment.WebRootFileProvider));

    public string Value => _value.Value;

    public static string Of(IFileProvider files)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Add(string.Empty);
        return Convert.ToHexStringLower(hash.GetHashAndReset())[..16];

        void Add(string folder)
        {
            foreach (var entry in files.GetDirectoryContents(folder).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                var path = $"{folder}/{entry.Name}";
                if (entry.IsDirectory)
                {
                    Add(path);
                    continue;
                }

                using var content = entry.CreateReadStream();
                using var bytes = new MemoryStream();
                content.CopyTo(bytes);
                hash.AppendData(Encoding.UTF8.GetBytes($"{path}\0{bytes.Length}\0"));
                hash.AppendData(bytes.GetBuffer().AsSpan(0, (int)bytes.Length));
            }
        }
    }
}
