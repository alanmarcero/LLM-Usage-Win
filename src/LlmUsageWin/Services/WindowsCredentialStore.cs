using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Data.Sqlite;

namespace LlmUsageWin.Services;

/// <summary>
/// Safe read-only helpers for Windows Credential Manager (advapi32 CredReadW) and
/// Cursor's local SQLite state database.
/// </summary>
public static class WindowsCredentialStore
{
    private const uint CredTypeGeneric = 1;
    private const string KeyringBase64Prefix = "go-keyring-base64:";
    private const string KeyringHexPrefix = "go-keyring-encoded:";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeCredential
    {
        public uint Flags;
        public uint Type;
        public IntPtr TargetName;
        public IntPtr Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credentialPtr);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern void CredFree(IntPtr buffer);

    /// <summary>
    /// Reads raw bytes from a Windows Credential Manager generic credential, or null if absent.
    /// </summary>
    public static byte[]? ReadGenericCredentialBytes(string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName)) return null;
        if (!CredRead(targetName, CredTypeGeneric, 0, out var credPtr) || credPtr == IntPtr.Zero)
            return null;

        try
        {
            var cred = Marshal.PtrToStructure<NativeCredential>(credPtr);
            if (cred.CredentialBlobSize == 0 || cred.CredentialBlob == IntPtr.Zero)
                return null;

            var bytes = new byte[cred.CredentialBlobSize];
            Marshal.Copy(cred.CredentialBlob, bytes, 0, (int)cred.CredentialBlobSize);
            return bytes;
        }
        finally
        {
            CredFree(credPtr);
        }
    }

    /// <summary>
    /// Decodes a Windows Credential Manager or go-keyring payload (UTF-8, UTF-16LE,
    /// go-keyring-base64:, or go-keyring-encoded: hex) into UTF-8 bytes.
    /// </summary>
    public static byte[]? DecodeKeyringPayload(byte[]? rawBytes)
    {
        if (rawBytes is null || rawBytes.Length == 0) return null;

        // Detect UTF-16LE (common for native Windows CredWriteW callers): even byte length
        // where high bytes of ASCII characters are 0x00.
        string text;
        if (LooksLikeUtf16Le(rawBytes))
            text = Encoding.Unicode.GetString(rawBytes);
        else
            text = Encoding.UTF8.GetString(rawBytes);

        return DecodeKeyringPayload(text);
    }

    public static byte[]? DecodeKeyringPayload(string? rawText)
    {
        if (string.IsNullOrEmpty(rawText)) return null;
        var trimmed = rawText.Trim('\0', ' ', '\t', '\r', '\n');
        if (trimmed.Length == 0) return null;

        if (trimmed.StartsWith(KeyringBase64Prefix, StringComparison.Ordinal))
        {
            var b64 = trimmed[KeyringBase64Prefix.Length..];
            try { return Convert.FromBase64String(b64); }
            catch { return null; }
        }

        if (trimmed.StartsWith(KeyringHexPrefix, StringComparison.Ordinal))
        {
            var hex = trimmed[KeyringHexPrefix.Length..];
            try { return Convert.FromHexString(hex); }
            catch { return null; }
        }

        return Encoding.UTF8.GetBytes(trimmed);
    }

    private static bool LooksLikeUtf16Le(byte[] bytes)
    {
        if (bytes.Length < 4 || bytes.Length % 2 != 0) return false;
        int pairsToCheck = Math.Min(bytes.Length / 2, 16);
        int asciiPairs = 0;
        for (int i = 0; i < pairsToCheck; i++)
        {
            if (bytes[i * 2] >= 0x20 && bytes[i * 2] < 0x7F && bytes[i * 2 + 1] == 0x00)
                asciiPairs++;
        }
        return asciiPairs >= Math.Max(2, pairsToCheck / 2);
    }

    /// <summary>
    /// Reads a key from Cursor's SQLite globalStorage state.vscdb without locking the file.
    /// </summary>
    public static string? ReadCursorStateDbValue(string dbPath, string key)
    {
        if (!File.Exists(dbPath)) return null;
        try
        {
            var csb = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            };
            using var conn = new SqliteConnection(csb.ToString());
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT value FROM ItemTable WHERE key = $key LIMIT 1";
            cmd.Parameters.AddWithValue("$key", key);
            var scalar = cmd.ExecuteScalar();
            return scalar as string;
        }
        catch
        {
            return null;
        }
    }
}
