using System.Security.Cryptography;
using System.Text;

namespace UB.Web.Services.Authentication;

public sealed class LegacyPasswordService
{
    private const string Key = "&/?@*>:>";

    private static readonly byte[] IV =
    [
        0x12,
        0x34,
        0x56,
        0x78,
        0x90,
        0xAB,
        0xCD,
        0xEF
    ];

    public bool VerifyPassword(
        string? encryptedPassword,
        string password)
    {
        if (string.IsNullOrEmpty(encryptedPassword))
            return false;

        if (string.IsNullOrEmpty(password))
            return false;

        try
        {
            var decryptedPassword =
                Decrypt(encryptedPassword);

            return string.Equals(
                decryptedPassword.Trim(),
                password.Trim(),
                StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    public string Decrypt(string encryptedText)
    {
        var keyBytes =
            Encoding.UTF8.GetBytes(Key[..8]);

        var encryptedBytes =
            Convert.FromBase64String(encryptedText);

        using var des = DES.Create();

        using var memoryStream =
            new MemoryStream();

        using var cryptoStream =
            new CryptoStream(
                memoryStream,
                des.CreateDecryptor(
                    keyBytes,
                    IV),
                CryptoStreamMode.Write);

        cryptoStream.Write(
            encryptedBytes,
            0,
            encryptedBytes.Length);

        cryptoStream.FlushFinalBlock();

        return Encoding.UTF8.GetString(
            memoryStream.ToArray());
    }

    public string Encrypt(string plainText)
    {
        var keyBytes =
            Encoding.UTF8.GetBytes(Key[..8]);

        var plainBytes =
            Encoding.UTF8.GetBytes(plainText);

        using var des = DES.Create();

        using var memoryStream =
            new MemoryStream();

        using var cryptoStream =
            new CryptoStream(
                memoryStream,
                des.CreateEncryptor(
                    keyBytes,
                    IV),
                CryptoStreamMode.Write);

        cryptoStream.Write(
            plainBytes,
            0,
            plainBytes.Length);

        cryptoStream.FlushFinalBlock();

        return Convert.ToBase64String(
            memoryStream.ToArray());
    }
}