using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using static GrandBazaarSync.Localization;

namespace GrandBazaarSync;

internal static partial class SaveNames
{
    [GeneratedRegex(@"^(Data|SlotSystem)(0|[1-9][0-9]{0,2})$", RegexOptions.CultureInvariant)]
    private static partial Regex SlotPattern();

    internal static string? Canonical(string name, bool pc)
    {
        if (pc)
        {
            if (!name.StartsWith("Save", StringComparison.Ordinal) || !name.EndsWith(".sav", StringComparison.Ordinal)) return null;
            name = name[4..^4];
        }
        return name == "System" || SlotPattern().IsMatch(name) ? name : null;
    }

    internal static string Physical(string name, bool pc) => pc ? $"Save{name}.sav" : name;
}

internal sealed record SaveFile(byte[] Bytes)
{
    internal string Hash { get; } = Convert.ToHexString(SHA256.HashData(Bytes));
}

internal sealed class Snapshot(Dictionary<string, SaveFile> files)
{
    internal Dictionary<string, SaveFile> Files { get; } = files;

    internal IEnumerable<int> Slots => Files.Keys.Where(key => key != "System")
        .Select(key => int.Parse(key[(key.StartsWith("Data", StringComparison.Ordinal) ? 4 : 10)..]))
        .Distinct().Order();

    internal bool Complete(int slot) => Files.ContainsKey($"Data{slot}") && Files.ContainsKey($"SlotSystem{slot}");

    internal bool SameFile(Snapshot other, string name) => Files.GetValueOrDefault(name)?.Hash == other.Files.GetValueOrDefault(name)?.Hash;

    internal void Export(string path, bool pc)
    {
        Directory.CreateDirectory(path);
        foreach (var (name, save) in Files)
        {
            string file = Path.Combine(path, SaveNames.Physical(name, pc));
            File.WriteAllBytes(file, save.Bytes);
            using var stream = File.OpenRead(file);
            if (Convert.ToHexString(SHA256.HashData(stream)) != save.Hash) throw new IOException(T("BackupVerificationFailed", file));
        }
    }
}

internal interface ISaveEndpoint
{
    string Label { get; }
    Snapshot Read();
    void Write(Snapshot expected, Snapshot replacement, IReadOnlyList<string> names, string backupPath);
}

internal sealed class FolderEndpoint(string path, bool pc) : ISaveEndpoint
{
    public string Label => Path.GetFullPath(path);

    public Snapshot Read()
    {
        var files = new Dictionary<string, SaveFile>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Label))
        {
            var name = SaveNames.Canonical(Path.GetFileName(file), pc);
            if (name == null) continue;
            var info = new FileInfo(file);
            if (info.Length is 0 or > 32 * 1024 * 1024 || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException(T("InvalidLocalSave", info.Name));
            files.Add(name, new SaveFile(File.ReadAllBytes(file)));
        }
        return new Snapshot(files);
    }

    public void Write(Snapshot expected, Snapshot replacement, IReadOnlyList<string> names, string backupPath)
    {
        var changed = new List<string>();
        try
        {
            foreach (var name in names)
            {
                var target = Path.Combine(Label, SaveNames.Physical(name, pc));
                var before = expected.Files.GetValueOrDefault(name);
                if (CurrentHash(target) != before?.Hash) throw new IOException(T("DestinationChanged", name));
                Put(target, replacement.Files[name].Bytes, before != null);
                changed.Add(name);
                if (CurrentHash(target) != replacement.Files[name].Hash) throw new IOException(T("WriteVerificationFailed", name));
            }
        }
        catch (Exception failure)
        {
            var errors = new List<string>();
            foreach (var name in changed.AsEnumerable().Reverse())
            {
                try
                {
                    var target = Path.Combine(Label, SaveNames.Physical(name, pc));
                    if (CurrentHash(target) != replacement.Files[name].Hash) throw new IOException(T("ChangedByProcess"));
                    if (expected.Files.TryGetValue(name, out var original)) Put(target, original.Bytes, true);
                    else File.Delete(target);
                }
                catch (Exception error) { errors.Add($"{name}: {error.Message}"); }
            }
            var state = errors.Count == 0 ? T("RolledBack") : T("RollbackFailed", string.Join(", ", errors));
            throw new IOException(T("FailureWithBackup", failure.Message, state, backupPath), failure);
        }
    }

    private static string? CurrentHash(string target)
    {
        if (!File.Exists(target)) return null;
        using var stream = File.OpenRead(target);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static void Put(string target, byte[] contents, bool replace)
    {
        var temporary = target + $".{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(contents);
                stream.Flush(true);
            }
            if (replace) File.Replace(temporary, target, null);
            else File.Move(temporary, target);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}

internal sealed record ScanResult(ISaveEndpoint Pc, ISaveEndpoint Switch, Snapshot PcFiles, Snapshot SwitchFiles)
{
    internal IEnumerable<int> Slots => PcFiles.Slots.Union(SwitchFiles.Slots).Order();
    internal static string[] Pair(int number) => [$"Data{number}", $"SlotSystem{number}"];
    internal bool Same(int number) => Pair(number).All(name => PcFiles.SameFile(SwitchFiles, name));

    internal static ScanResult Scan(ISaveEndpoint pc, ISaveEndpoint console) => new(pc, console, pc.Read(), console.Read());

    internal string Apply(bool toPc, IReadOnlyList<int> slots, string backupRoot)
    {
        var before = toPc ? PcFiles : SwitchFiles;
        var incoming = toPc ? SwitchFiles : PcFiles;
        if (slots.Count == 0 || slots.Distinct().Count() != slots.Count || slots.Any(s => !incoming.Complete(s) || Same(s)))
            throw new InvalidOperationException(T("ChooseComplete"));

        var current = Scan(Pc, Switch);
        var names = slots.SelectMany(Pair).Where(name => !before.SameFile(incoming, name)).ToArray();
        var relevant = slots.SelectMany(Pair);
        if (relevant.Any(name => !PcFiles.SameFile(current.PcFiles, name) || !SwitchFiles.SameFile(current.SwitchFiles, name)))
            throw new InvalidOperationException(T("PreviewStale"));

        var backup = Path.Combine(backupRoot, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..8]);
        current.PcFiles.Export(Path.Combine(backup, "PC"), true);
        current.SwitchFiles.Export(Path.Combine(backup, "Switch"), false);
        var log = Path.Combine(backup, "sync.json");
        void Journal(string state, Exception? error = null) => File.WriteAllText(log, JsonSerializer.Serialize(new
        {
            status = state, source = toPc ? Switch.Label : Pc.Label, destination = toPc ? Pc.Label : Switch.Label,
            slots, files = names.Select(name => new { name, expectedSha256 = incoming.Files[name].Hash }),
            error = error?.Message, hresult = error?.InnerException?.HResult ?? error?.HResult,
        }, new JsonSerializerOptions { WriteIndented = true }));
        Journal("started");
        try
        {
            var target = toPc ? Pc : Switch;
            target.Write(before, incoming, names, backup);
            var after = target.Read();
            if (relevant.Any(name => !after.SameFile(incoming, name))) throw new IOException(T("TargetVerifyFailed"));
            Journal("verified");
            return backup;
        }
        catch (Exception error)
        {
            try { Journal("unverified", error); } catch (IOException) { }
            throw new IOException(T("SyncFailure", error.Message, backup), error);
        }
    }

    internal static bool PcGameRunning() => Process.GetProcessesByName("SOSGrandBazaar").Any();
}
