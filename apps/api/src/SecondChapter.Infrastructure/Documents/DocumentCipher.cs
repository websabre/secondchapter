using System.Security.Cryptography;
using System.Text;

namespace SecondChapter.Infrastructure.Documents;

/// <summary>
/// Envelope encryption for verification documents (AES-256-GCM). Each document gets a fresh data key; the
/// data key is wrapped with the master key named by KeyId. Object storage only ever sees ciphertext.
/// Layout: "SCD1" | keyIdLen(1) | keyId | wrapNonce(12) | wrappedKey(32) | wrapTag(16) | nonce(12) | tag(16) | ciphertext.
/// TODO(M8): move master keys to a KMS or Vault (open question); keys here come from environment secrets.
/// </summary>
public sealed class DocumentCipher
{
    private static readonly byte[] Magic = "SCD1"u8.ToArray();
    private readonly IReadOnlyDictionary<string, byte[]> _keys;
    private readonly string _currentKeyId;

    /// <param name="keys">Key id → 32-byte master key. Old keys stay here so older documents can be read.</param>
    public DocumentCipher(IReadOnlyDictionary<string, byte[]> keys, string currentKeyId)
    {
        if (!keys.TryGetValue(currentKeyId, out var current) || current.Length != 32)
        {
            throw new ArgumentException("The current document master key must be 32 bytes.", nameof(keys));
        }

        _keys = keys;
        _currentKeyId = currentKeyId;
    }

    public byte[] Encrypt(byte[] plaintext)
    {
        var keyId = Encoding.ASCII.GetBytes(_currentKeyId);
        var dataKey = RandomNumberGenerator.GetBytes(32);
        try
        {
            var wrapNonce = RandomNumberGenerator.GetBytes(12);
            var wrapped = new byte[32];
            var wrapTag = new byte[16];
            using (var kek = new AesGcm(_keys[_currentKeyId], 16))
            {
                kek.Encrypt(wrapNonce, dataKey, wrapped, wrapTag, keyId);
            }

            var nonce = RandomNumberGenerator.GetBytes(12);
            var ciphertext = new byte[plaintext.Length];
            var tag = new byte[16];
            using (var dek = new AesGcm(dataKey, 16))
            {
                dek.Encrypt(nonce, plaintext, ciphertext, tag, wrapped);
            }

            using var output = new MemoryStream(4 + 1 + keyId.Length + 12 + 32 + 16 + 12 + 16 + ciphertext.Length);
            output.Write(Magic);
            output.WriteByte((byte)keyId.Length);
            output.Write(keyId);
            output.Write(wrapNonce);
            output.Write(wrapped);
            output.Write(wrapTag);
            output.Write(nonce);
            output.Write(tag);
            output.Write(ciphertext);
            return output.ToArray();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(dataKey);
        }
    }

    public byte[] Decrypt(byte[] blob)
    {
        var span = blob.AsSpan();
        if (span.Length < 4 + 1 || !span[..4].SequenceEqual(Magic))
        {
            throw new CryptographicException("Not an encrypted document.");
        }

        var keyIdLength = span[4];
        var pos = 5;
        var keyIdBytes = span.Slice(pos, keyIdLength).ToArray();
        pos += keyIdLength;
        var keyId = Encoding.ASCII.GetString(keyIdBytes);
        if (!_keys.TryGetValue(keyId, out var kekBytes))
        {
            throw new CryptographicException($"Unknown document key '{keyId}'.");
        }

        var wrapNonce = span.Slice(pos, 12); pos += 12;
        var wrapped = span.Slice(pos, 32); pos += 32;
        var wrapTag = span.Slice(pos, 16); pos += 16;
        var nonce = span.Slice(pos, 12); pos += 12;
        var tag = span.Slice(pos, 16); pos += 16;
        var ciphertext = span[pos..];

        var dataKey = new byte[32];
        try
        {
            using (var kek = new AesGcm(kekBytes, 16))
            {
                kek.Decrypt(wrapNonce, wrapped, wrapTag, dataKey, keyIdBytes);
            }

            var plaintext = new byte[ciphertext.Length];
            using var dek = new AesGcm(dataKey, 16);
            dek.Decrypt(nonce, ciphertext, tag, plaintext, wrapped);
            return plaintext;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(dataKey);
        }
    }

    /// <summary>Checks the first bytes match the declared type (JPEG, PNG or PDF). Rejects anything else.</summary>
    public static bool LooksLike(ReadOnlySpan<byte> data, string contentType) => contentType switch
    {
        "image/jpeg" => data.Length > 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF,
        "image/png" => data.Length > 8 && data[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
        "application/pdf" => data.Length > 5 && data[..5].SequenceEqual("%PDF-"u8),
        _ => false,
    };
}
