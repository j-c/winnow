using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Winnow.Web.Auth;

/// <summary>
/// A key ring with exactly one non-expiring key derived from the <c>DataProtection:Key</c> secret, so every instance that has
/// the secret can read each other's session cookies (FR-034a, research R10). Nothing is ever written.
/// </summary>
public sealed class SecretKeyXmlRepository : IXmlRepository
{
    private static readonly XNamespace Encryption = "http://schemas.asp.net/2015/03/dataProtection";
    private readonly XElement _key;

    public SecretKeyXmlRepository(byte[] secret)
    {
        var master = HKDF.DeriveKey(HashAlgorithmName.SHA512, secret, 64, info: "winnow data protection master key"u8.ToArray());
        var id = new Guid(SHA256.HashData(secret.AsSpan())[..16]);
        var created = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var deserializer = typeof(AuthenticatedEncryptorDescriptorDeserializer).AssemblyQualifiedName;
        _key = new XElement("key",
            new XAttribute("id", id),
            new XAttribute("version", 1),
            new XElement("creationDate", created),
            new XElement("activationDate", created),
            new XElement("expirationDate", new DateTimeOffset(2126, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            new XElement("descriptor",
                new XAttribute("deserializerType", deserializer!),
                new XElement("descriptor",
                    new XElement("encryption", new XAttribute("algorithm", "AES_256_CBC")),
                    new XElement("validation", new XAttribute("algorithm", "HMACSHA256")),
                    new XElement("masterKey",
                        new XAttribute(XNamespace.Xmlns + "p4", Encryption),
                        new XAttribute(Encryption + "requiresEncryption", "true"),
                        new XElement("value", Convert.ToBase64String(master))))));
    }

    public IReadOnlyCollection<XElement> GetAllElements() => [_key];

    public void StoreElement(XElement element, string friendlyName) =>
        throw new NotSupportedException("The key comes from the DataProtection:Key secret and is never written.");
}
