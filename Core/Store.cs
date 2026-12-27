using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Security.AccessControl;
using System.Security.Principal;
namespace Prism;

public sealed class Store : IDisposable
{
    public readonly string Root;
    readonly SqliteConnection db;
    static Store() => SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
    public Store(string path)
    {
        Root = path;
        var dir = Directory.CreateDirectory(path);
        var acl = new DirectorySecurity();
        acl.SetAccessRuleProtection(true, false);
        acl.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        dir.SetAccessControl(acl);
        db = new(new SqliteConnectionStringBuilder { DataSource = Path.Combine(path, "prefs.db"), Pooling = false }.ToString());
        db.Open();
        Run("PRAGMA secure_delete=ON; CREATE TABLE IF NOT EXISTS kv(k TEXT PRIMARY KEY,v BLOB); PRAGMA user_version=1;");
    }
    object? Run(string sql, string k = "", byte[]? val = null)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("$k", k);
        cmd.Parameters.AddWithValue("$v", val ?? []);
        return cmd.ExecuteScalar();
    }
    public void Save<T>(string k, T value) => Run("INSERT OR REPLACE INTO kv VALUES($k,$v)", k, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(value), null, DataProtectionScope.CurrentUser));
    public T Get<T>(string k, T fallback)
    {
        try
        {
            return Run("SELECT v FROM kv WHERE k=$k", k) is byte[] data ? JsonSerializer.Deserialize<T>(ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser)) ?? fallback : fallback;
        }
        catch (JsonException) { return fallback; }
    }
    public void Drop(string k) => Run("DELETE FROM kv WHERE k=$k", k);
    public void Dispose() => db.Dispose();
}
public record Credentials(int Id, string Hash, string Key);
public record Saved(string Value, string Digest, DateTime? Due = null);
public class Vault
{
    public List<Saved> Items { get; set; } = [];
    public bool Add(Saved item)
    {
        if (Items.Any(x => x.Digest == item.Digest && x.Due == item.Due))
            return false;
        Items.Insert(0, item);
        if (Items.Count > 100)
            Items.RemoveAt(100);
        return true;
    }
    public static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
}
