using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AirPlayWin.FileShare;

/// <summary>
/// Long-lived access tokens for paired iPhones/iPads (file sharing web app).
/// Only SHA-256 hashes are stored on disk (%APPDATA%\AirPlayWin\file-devices.json).
/// </summary>
public sealed class DeviceTokens
{
    public sealed class Entry
    {
        public string Id { get; set; } = "";
        public string Hash { get; set; } = "";
        public string Name { get; set; } = "";
        public DateTime Created { get; set; }
        public DateTime LastSeen { get; set; }
    }

    private readonly string _path;
    private readonly object _gate = new();
    private List<Entry> _entries = [];
    private DateTime _lastSave;

    public DeviceTokens(string path)
    {
        _path = path;
        try
        {
            if (File.Exists(path))
                _entries = JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path)) ?? [];
        }
        catch (Exception ex)
        {
            AppLog.Write("device tokens: could not read store: " + ex.Message);
        }
    }

    public int Count { get { lock (_gate) return _entries.Count; } }

    public IReadOnlyList<Entry> Devices { get { lock (_gate) return _entries.ToList(); } }

    /// <summary>Creates a token for a newly paired device and returns it (shown to the device once).</summary>
    public string Issue(string deviceName)
    {
        string token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                              .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        lock (_gate)
        {
            _entries.Add(new Entry
            {
                Id = Guid.NewGuid().ToString("N")[..12],
                Hash = Hash(token),
                Name = string.IsNullOrWhiteSpace(deviceName) ? "Dispositivo" : deviceName.Trim()[..Math.Min(40, deviceName.Trim().Length)],
                Created = DateTime.UtcNow,
                LastSeen = DateTime.UtcNow,
            });
            Save(force: true);
        }
        return token;
    }

    public bool Validate(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 100) return false;
        byte[] probe = Encoding.ASCII.GetBytes(Hash(token));
        lock (_gate)
        {
            foreach (var e in _entries)
            {
                if (CryptographicOperations.FixedTimeEquals(probe, Encoding.ASCII.GetBytes(e.Hash)))
                {
                    e.LastSeen = DateTime.UtcNow;
                    Save(force: false);
                    return true;
                }
            }
        }
        return false;
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            Save(force: true);
        }
    }

    private void Save(bool force)
    {
        if (!force && DateTime.UtcNow - _lastSave < TimeSpan.FromMinutes(5)) return;   // LastSeen is not critical
        _lastSave = DateTime.UtcNow;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(_entries, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            AppLog.Write("device tokens: could not save store: " + ex.Message);
        }
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
