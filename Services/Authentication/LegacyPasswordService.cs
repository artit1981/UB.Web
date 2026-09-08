using System.Security.Cryptography;
using System.Text;

namespace UB.Web.Services.Authentication;

public sealed class LegacyPasswordService
{
    private const string Key = "&/?@*>:>";

    private const string IV = "@#&*$%+?";

    public bool VerifyPassword(
        string? encryptedPassword,
        string password)
    {
        if (string.IsNullOrEmpty(encryptedPassword))
        {
            return false;
        }

        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        try
        {
            var decryptedPassword =
                Decrypt(encryptedPassword);

            return string.Equals(
                decryptedPassword,
                password,
                StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    public string Decrypt(
        string encryptedText)
    {
        var keyBytes =
            Encoding.UTF8.GetBytes(
                Key[..8]);

        var encryptedBytes =
            Convert.FromBase64String(
                encryptedText);

        using var des = DES.Create();

        using var memoryStream =
            new MemoryStream();

        using var cryptoStream =
            new CryptoStream(
                memoryStream,
                des.CreateDecryptor(
                    keyBytes,
                    Encoding.UTF8.GetBytes(IV)),
                CryptoStreamMode.Write);

        cryptoStream.Write(
            encryptedBytes,
            0,
            encryptedBytes.Length);

        cryptoStream.FlushFinalBlock();

        return Encoding.UTF8.GetString(
            memoryStream.ToArray());
    }
}