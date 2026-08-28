using EasyDictate.Core;
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EasyDictate.App;

public static class EnrollmentClient
{
    private const string Protocol = "ReallyCool.Setup.v1";
    private static readonly Uri Endpoint = new("https://reallycool.lol/api/setup");

    public static async Task<ProviderCredentials> RedeemAsync(string setupCode, CancellationToken cancellationToken = default)
    {
        var normalizedCode = new string(setupCode.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        if (normalizedCode.Length < 12)
        {
            throw new InvalidDataException("Check the setup code and try again.");
        }

        using var deviceKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        var request = new SetupRequest(normalizedCode, Convert.ToBase64String(deviceKey.ExportSubjectPublicKeyInfo()));
        HttpResponseMessage? response = null;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                response = await httpClient.PostAsJsonAsync(Endpoint, request, cancellationToken);
                if ((int)response.StatusCode < 500 || attempt == 3)
                {
                    break;
                }
                response.Dispose();
                response = null;
            }
            catch (HttpRequestException) when (attempt < 3)
            {
            }
            await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt), cancellationToken);
        }
        using var receivedResponse = response ?? throw new HttpRequestException("The setup service could not be reached.");
        if (!receivedResponse.IsSuccessStatusCode)
        {
            throw new InvalidDataException(receivedResponse.StatusCode == System.Net.HttpStatusCode.TooManyRequests
                ? "Too many attempts were made. Wait five minutes and try again."
                : "That setup code could not be used. Ask for a new code and try again.");
        }

        var envelope = await receivedResponse.Content.ReadFromJsonAsync<SetupEnvelope>(cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("The setup service returned an invalid response.");
        if (envelope.Protocol != Protocol)
        {
            throw new InvalidDataException("The setup service uses an unsupported version.");
        }

        var serverPublicBytes = Decode(envelope.ServerPublicKey, null);
        var salt = Decode(envelope.Salt, 16);
        var nonce = Decode(envelope.Nonce, 12);
        var tag = Decode(envelope.Tag, 16);
        var ciphertext = Decode(envelope.Ciphertext, null);
        using var serverKey = ECDiffieHellman.Create();
        serverKey.ImportSubjectPublicKeyInfo(serverPublicBytes, out var bytesRead);
        if (bytesRead != serverPublicBytes.Length || serverKey.KeySize != 256)
        {
            throw new InvalidDataException("The setup service returned an invalid security key.");
        }

        var sharedSecret = deviceKey.DeriveKeyMaterial(serverKey.PublicKey);
        var encryptionKey = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            sharedSecret,
            32,
            salt,
            Encoding.UTF8.GetBytes(Protocol));
        var plaintext = new byte[ciphertext.Length];
        try
        {
            using var aes = new AesGcm(encryptionKey, tag.Length);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, Encoding.UTF8.GetBytes(Protocol));
            var secrets = JsonSerializer.Deserialize<ProviderCredentials>(plaintext)
                ?? throw new InvalidDataException("The setup information is incomplete.");
            if (string.IsNullOrWhiteSpace(secrets.GroqApiKey) || string.IsNullOrWhiteSpace(secrets.OpenRouterApiKey))
            {
                throw new InvalidDataException("The setup information is incomplete.");
            }
            return secrets;
        }
        catch (CryptographicException exception)
        {
            throw new InvalidDataException("The setup response could not be verified.", exception);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(sharedSecret);
            CryptographicOperations.ZeroMemory(encryptionKey);
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(ciphertext);
        }
    }

    private static byte[] Decode(string value, int? expectedLength)
    {
        try
        {
            var bytes = Convert.FromBase64String(value);
            if (bytes.Length == 0 || expectedLength is not null && bytes.Length != expectedLength)
            {
                throw new InvalidDataException("The setup service returned invalid data.");
            }
            return bytes;
        }
        catch (FormatException exception)
        {
            throw new InvalidDataException("The setup service returned invalid data.", exception);
        }
    }

    private sealed record SetupRequest(string Code, string DevicePublicKey);
    private sealed record SetupEnvelope(string Protocol, string ServerPublicKey, string Salt, string Nonce, string Tag, string Ciphertext);
}
