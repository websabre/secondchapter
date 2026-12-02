using System.Text;
using SecondChapter.Infrastructure.Documents;

namespace SecondChapter.Infrastructure.Messaging;

public sealed class MessagesOptions
{
    public const string SectionName = "Messages";

    /// <summary>Base64 32-byte keys by id for chat bodies. Secret; separate from document keys.</summary>
    public Dictionary<string, string> Keys { get; set; } = [];

    public string CurrentKeyId { get; set; } = "m1";
}

/// <summary>Chat bodies are encrypted at rest (AES-256-GCM envelope, same format as documents, own keys).</summary>
public sealed class MessageCipher(DocumentCipher cipher)
{
    public byte[] Encrypt(string text) => cipher.Encrypt(Encoding.UTF8.GetBytes(text));

    public string Decrypt(byte[] blob) => Encoding.UTF8.GetString(cipher.Decrypt(blob));
}

public sealed class SupportOptions
{
    public const string SectionName = "Support";

    /// <summary>The stated response time shown to members.</summary>
    public int ResponseHours { get; set; } = 24;

    /// <summary>TODO(owner): the named owner unanswered tickets escalate to (a staff account id).</summary>
    public Guid? EscalationOwnerStaffId { get; set; }
}
