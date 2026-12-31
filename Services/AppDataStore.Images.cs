using System.Security.Cryptography;

namespace DndEncounters;

public sealed partial class AppDataStore
{
    public string ImageDirectory => Path.Combine(DataDirectory, "images");
    private readonly Dictionary<(string Folder, Guid Id), HashSet<string>> _missingImages = [];
    internal string[] MissingImages => _missingImages.Values.SelectMany(paths => paths).Distinct().ToArray();

    // В прежних карточках указан полный путь. Относительные пути всегда считаем
    // от папки открытой библиотеки, даже если приложение запущено из другой папки.
    public string ResolveImagePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            if (Path.IsPathFullyQualified(path)) return Path.GetFullPath(path);
            if (Path.IsPathRooted(path)) return "";
            var root = Path.GetFullPath(DataDirectory);
            var full = Path.GetFullPath(path.Replace('\\', '/'), root);
            var relative = Path.GetRelativePath(root, full);
            return relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || Path.IsPathRooted(relative) ? "" : full;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return "";
        }
    }

    private static bool IsImage(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp";

    public string ImportImage(string sourcePath)
    {
        var source = ResolveImagePath(sourcePath);
        if (!IsImage(source)) throw new NotSupportedException("Формат изображения не поддерживается.");
        using var input = File.OpenRead(source);
        // Одинаковые имена из разных папок не должны заменять портреты в старых боях.
        var hash = Convert.ToHexString(SHA256.HashData(input));
        var relative = $"images/{hash}/{Path.GetFileName(source)}";
        var target = ResolveImagePath(relative);
        if (File.Exists(target))
        {
            using var existing = File.OpenRead(target);
            if (Convert.ToHexString(SHA256.HashData(existing)) != hash)
                throw new IOException($"Повреждена копия изображения в библиотеке. {target}");
            return relative;
        }

        var directory = Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temporary = Path.Combine(directory.FullName, Path.GetRandomFileName());
        var output = File.Open(temporary, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (output)
            {
                input.Position = 0;
                input.CopyTo(output);
            }
            File.Move(temporary, target);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
        return relative;
    }

    private void PrepareImages(string folder, Guid id, object? item)
    {
        var missing = new HashSet<string>();
        var prepared = new Dictionary<string, string>();
        MapImages(item, Prepare);
        if (missing.Count == 0) _missingImages.Remove((folder, id));
        else _missingImages[(folder, id)] = missing;

        // Один портрет может встречаться у целой группы и в нескольких снимках боя.
        string Prepare(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || missing.Contains(path)) return path;
            if (prepared.TryGetValue(path, out var saved)) return saved;
            var source = ResolveImagePath(path);
            if (File.Exists(source) && IsImage(source))
            {
                try
                {
                    var relative = Path.GetRelativePath(DataDirectory, source).Replace('\\', '/');
                    saved = relative.StartsWith("images/", StringComparison.Ordinal) ? relative : ImportImage(source);
                    prepared[path] = saved;
                    return saved;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
                {
                    // Сбой копирования старого изображения не должен мешать сохранению боя.
                }
            }
            missing.Add(path);
            return path;
        }
    }

    private static void MapImages(object? item, Func<string, string> prepare)
    {
        switch (item)
        {
            case HomebrewItem gear:
                gear.ImagePath = prepare(gear.ImagePath);
                break;
            case Hero hero:
                hero.ImagePath = prepare(hero.ImagePath);
                break;
            case Monster monster:
                for (var i = 0; i < monster.ImagePaths.Count; i++)
                    monster.ImagePaths[i] = prepare(monster.ImagePaths[i]);
                break;
            case Encounter scene:
                foreach (var member in scene.Heroes.Concat(scene.Monsters))
                    MapImages(member, prepare);
                if (scene.Combat is { } combat)
                    foreach (var member in combat.Heroes.Concat(combat.Monsters))
                        MapImages(member, prepare);
                break;
            case EncounterMember member:
                member.ImagePath = prepare(member.ImagePath);
                MapImages(member.Snapshot?.Monster, prepare);
                MapImages(member.BattleHero, prepare);
                break;
        }
    }
}
