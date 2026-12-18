using Org.BouncyCastle.Math.EC.Rfc8032;

namespace RngHelpdesk.Api.Discord;

public interface IDiscordSignatureVerifier
{
    /// <summary>True when <paramref name="signatureHex"/> signs timestamp + body with the application's public key.</summary>
    bool IsValid(string? signatureHex, string? timestamp, byte[] body);
}

public sealed class Ed25519DiscordSignatureVerifier(Microsoft.Extensions.Options.IOptions<DiscordOptions> options)
    : IDiscordSignatureVerifier
{
    public bool IsValid(string? signatureHex, string? timestamp, byte[] body)
    {
        if (string.IsNullOrEmpty(signatureHex) || string.IsNullOrEmpty(timestamp))
            return false;

        try
        {
            var signature = Convert.FromHexString(signatureHex);
            var publicKey = Convert.FromHexString(options.Value.PublicKey.Trim());

            if (signature.Length != Ed25519.SignatureSize || publicKey.Length != Ed25519.PublicKeySize)
                return false;

            var message = System.Text.Encoding.UTF8.GetBytes(timestamp).Concat(body).ToArray();
            return Ed25519.Verify(signature, 0, publicKey, 0, message, 0, message.Length);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
