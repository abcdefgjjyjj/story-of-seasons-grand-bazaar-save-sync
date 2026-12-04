using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using MediaDevices;
using static GrandBazaarSync.Localization;

namespace GrandBazaarSync;

internal sealed record SwitchMtp(string DeviceId, string SaveStorage, string Category, string Game, string User) : ISaveEndpoint
{
    private string Folder => $@"\{SaveStorage}\{Category}\{Game}\{User}";
    public string Label => $"DBI / {Game} / {User}";

    private static MediaDevice Open(string? expectedId = null, bool writable = false)
    {
        var devices = MediaDeviceManager.Instance.GetDevices() ?? [];
        var matches = devices.Where(device => NintendoDevice(device.DeviceId) &&
            (expectedId == null || device.DeviceId.Equals(expectedId, StringComparison.OrdinalIgnoreCase))).ToList();
        if (matches.Count != 1)
            throw new IOException(T(matches.Count == 0 ? "SwitchNotFound" : "MultipleSwitches"));
        var device = matches[0];
        var access = writable ? MediaDeviceAccess.GenericRead | MediaDeviceAccess.GenericWrite : MediaDeviceAccess.GenericRead;
        try { device.Connect(access, MediaDeviceShare.Read | MediaDeviceShare.Write, enableCache: false); }
        catch { device.Dispose(); throw; }
        return device;
    }

    internal static bool NintendoDevice(string? identifier) => identifier?.Contains("vid_057e", StringComparison.OrdinalIgnoreCase) == true;

    private static bool IsSaves(string name) => Regex.IsMatch(name, @"^7\s*[:：]", RegexOptions.CultureInvariant)
        || name.Equals("Saves", StringComparison.OrdinalIgnoreCase) || name.Contains("存档") || name.Contains("存檔");

    private static string Normalize(string value) => string.Concat(value.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    private static bool IsGrandBazaar(string name)
    {
        string normalized = Normalize(name);
        return normalized is "storyofseasonsgrandbazaar" or "牧场物语来吧风之繁华集市" or "牧場物語來吧風之繁華市集"
            or "牧場物語lets風のグランドバザール" or "牧場物語風のグランドバザール";
    }

    internal static SwitchMtp[] Discover()
    {
        using var device = Open();
        var drive = device.GetDrives().SingleOrDefault(d => IsSaves(d.VolumeLabel ?? "") || IsSaves(Path.GetFileName(d.Name) ?? ""));
        if (drive?.RootDirectory == null) throw new IOException(T("SavesMissing"));

        var storage = drive.RootDirectory.Name;
        var results = new List<SwitchMtp>();
        foreach (var category in device.GetDirectories(drive.RootDirectory.FullName))
        foreach (var game in device.GetDirectories(category).Where(p => IsGrandBazaar(Path.GetFileName(p))))
        foreach (var profile in device.GetDirectories(game))
        {
            if (device.GetFiles(profile).Any(p => SaveNames.Canonical(Path.GetFileName(p), false) is { } name && name.StartsWith("Data", StringComparison.Ordinal)))
                results.Add(new SwitchMtp(device.DeviceId, storage, Path.GetFileName(category), Path.GetFileName(game), Path.GetFileName(profile)));
        }
        if (results.Count == 0) throw new IOException(T("GameSavesMissing"));
        return results.ToArray();
    }

    public Snapshot Read() => ReadFiles(null);

    private Snapshot ReadFiles(HashSet<string>? selected)
    {
        using var device = Open(DeviceId);
        var saves = new Dictionary<string, SaveFile>(StringComparer.Ordinal);
        foreach (var path in device.GetFiles(Folder))
        {
            string? name = SaveNames.Canonical(Path.GetFileName(path), false);
            if (name == null || (selected != null && !selected.Contains(name))) continue;
            ulong size = device.GetFileInfo(path).Length;
            if (size is <= 0 or > 32 * 1024 * 1024) throw new IOException(T("OddSwitchSize", name));
            using var bytes = new MemoryStream((int)size);
            device.DownloadFile(path, bytes);
            if ((ulong)bytes.Length != size) throw new IOException(T("UsbLengthMismatch", name));
            if (!saves.TryAdd(name, new SaveFile(bytes.ToArray()))) throw new IOException(T("DuplicateFile", name));
        }
        return new Snapshot(saves);
    }

    public void Write(Snapshot expected, Snapshot replacement, IReadOnlyList<string> names, string backupPath)
    {
        var selected = names.ToHashSet(StringComparer.Ordinal);
        var current = ReadFiles(selected);
        if (names.Any(name => !current.SameFile(expected, name))) throw new IOException(T("SwitchSaveChanged"));
        var additions = names.Where(name => !expected.Files.ContainsKey(name)).ToArray();
        var overwrites = names.Where(expected.Files.ContainsKey).ToArray();
        if (overwrites.Length > 0) ReplaceWithExplorer(replacement, overwrites, backupPath);
        if (additions.Length > 0)
        {
            using var device = Open(DeviceId, writable: true);
            foreach (var name in additions)
            {
                using var contents = new MemoryStream(replacement.Files[name].Bytes, writable: false);
                try { device.UploadFile(contents, $@"{Folder}\{name}"); }
                catch (Exception error)
                {
                    throw new IOException(T("DbiWriteError", name, error.HResult, error.Message), error);
                }
            }
        }
        var actual = ReadFiles(selected);
        var failed = names.Where(name => !actual.SameFile(replacement, name)).ToArray();
        if (failed.Length > 0) throw new IOException(T("SwitchVerifyFailed", string.Join(", ", failed)));
    }

    private void ReplaceWithExplorer(Snapshot replacement, string[] names, string backupPath)
    {
        var upload = Path.Combine(backupPath, "pending-switch-upload");
        new Snapshot(names.ToDictionary(name => name, name => replacement.Files[name])).Export(upload, false);
        SendWithExplorer(upload);
        var copied = ReadFiles(names.ToHashSet(StringComparer.Ordinal));
        if (names.Any(name => !copied.SameFile(replacement, name))) throw new IOException(T("ReplaceVerifyFailed"));
        foreach (var name in names) File.Delete(Path.Combine(upload, name));
        Directory.Delete(upload);
    }

    private void SendWithExplorer(string upload)
    {
        ExceptionDispatchInfo? error = null;
        var sta = new Thread(() =>
        {
            try
            {
                var type = Type.GetTypeFromProgID("Shell.Application") ?? throw new IOException(T("ExplorerUnavailable"));
                dynamic shell = Activator.CreateInstance(type)!;
                object? node = Children((object)shell.NameSpace(17)).SingleOrDefault(item =>
                    ((string)((dynamic)item).Path).Contains(DeviceId, StringComparison.OrdinalIgnoreCase));
                // The Shell path wraps the WPD identifier in a virtual namespace.
                if (node == null)
                    throw new IOException(T("ExplorerSwitchMissing"));
                dynamic folder = ((dynamic)node).GetFolder;
                foreach (string part in new[] { SaveStorage, Category, Game, User })
                {
                    var match = Children((object)folder).SingleOrDefault(item => ((string)((dynamic)item).Name).Equals(part, StringComparison.OrdinalIgnoreCase));
                    if (match == null) throw new IOException(T("ExplorerFolderMissing", part));
                    folder = ((dynamic)match).GetFolder;
                }
                ExplorerCopy.Copy(upload, (object)folder);
            }
            catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
        });
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        sta.Join();
        error?.Throw();
    }

    private static List<object> Children(object value)
    {
        dynamic folder = value;
        var result = new List<object>();
        foreach (object item in folder.Items()) result.Add(item);
        return result;
    }
}
