using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace ReAstralPartyMod.Loader;

[ModInitializer(nameof(Initialize))]
public static class Bootstrap
{
    private const string ModId = "ReAstralPartyMod";
    private const string DllName = "ReAstralPartyMod.dll";
    private const string PckName = "ReAstralPartyMod.pck";
    private const string VariantManifestName = "re-astral-party-variants.manifest";
    private const string MarkerName = "compat-target.txt";
    private static readonly List<Assembly> VariantAssemblies = [];
    private static readonly object AssembliesLock = new();

    public static void Initialize()
    {
        var root = Path.GetDirectoryName(typeof(Bootstrap).Assembly.Location);
        if (string.IsNullOrWhiteSpace(root))
        {
            Log.Error("[ReAstralPartyMod.Loader] Could not resolve mod directory.");
            return;
        }

        var hostLabel = ReadHostVersionLabel();
        var hostVersion = ParseVersion(hostLabel);
        var picked = PickVariant(root, hostVersion);
        if (picked is null)
        {
            Log.Error($"[ReAstralPartyMod.Loader] No valid DLL/PCK variant found (host={hostLabel ?? "unknown"}).");
            return;
        }

        Log.Info($"[ReAstralPartyMod.Loader] Host={hostLabel ?? "unknown"}; selected={picked.Target}; dll={picked.DllPath}; pck={picked.PckPath}; dll_sha256={picked.DllSha256}; pck_sha256={picked.PckSha256}");
        try
        {
            if (!ProjectSettings.LoadResourcePack(picked.PckPath))
            {
                Log.Error($"[ReAstralPartyMod.Loader] Godot rejected variant PCK: {picked.PckPath}");
                return;
            }

            // Match RitsuLib's loader: load the selected assembly into this loader's ALC.
            // The game loads the root loader through its component context, which already
            // owns the RitsuLib resolver and shared framework assemblies.
            var loadContext = AssemblyLoadContext.GetLoadContext(typeof(Bootstrap).Assembly)
                              ?? AssemblyLoadContext.Default;
            Log.Info(
                $"[ReAstralPartyMod.Loader] Loading selected assembly through ALC '{loadContext.Name ?? "<default>"}' " +
                $"(loader={typeof(Bootstrap).Assembly.FullName}).");
            var assembly = loadContext.LoadFromAssemblyPath(picked.DllPath);
            InstallTypeDiscoveryBridge();
            RegisterVariantAssembly(assembly);
            AssociateAssemblyWithMod(assembly);
            InvokeInitializer(assembly);
        }
        catch (Exception ex)
        {
            Log.Error($"[ReAstralPartyMod.Loader] Failed to load selected variant {picked.Target}: {ex}");
        }
    }

    internal static Type[] GetVariantModTypes()
    {
        Assembly[] assemblies;
        lock (AssembliesLock)
            assemblies = [.. VariantAssemblies];

        return [.. assemblies.SelectMany(GetLoadableTypes).Distinct()];
    }

    private static Variant? PickVariant(string root, Version? hostVersion)
    {
        var manifestPath = Path.Combine(root, VariantManifestName);
        if (!File.Exists(manifestPath))
        {
            Log.Error($"[ReAstralPartyMod.Loader] Missing variant manifest: {manifestPath}");
            return null;
        }

        try
        {
            var manifest = JsonSerializer.Deserialize<VariantManifest>(File.ReadAllText(manifestPath));
            var entries = manifest?.Variants;
            if (entries is not { Count: > 0 })
            {
                Log.Error($"[ReAstralPartyMod.Loader] Variant manifest contains no variants: {manifestPath}");
                return null;
            }

            var ordered = entries
                .Select(entry => (Entry: entry, Version: ParseVersion(entry.CompatTarget)))
                .OrderBy(pair => pair.Version)
                .ToArray();
            if (ordered.Any(pair => pair.Version is null) ||
                ordered.Select(pair => pair.Version).Distinct().Count() != ordered.Length)
            {
                Log.Error($"[ReAstralPartyMod.Loader] Variant manifest contains an invalid or duplicate target: {manifestPath}");
                return null;
            }

            var selected = hostVersion is null
                ? ordered[^1]
                : ordered.LastOrDefault(pair => pair.Version <= hostVersion);
            if (selected.Entry is null)
            {
                // 已知游戏版本低于包内最低目标时拒绝加载，避免把正式版接口用于旧版。
                Log.Error($"[ReAstralPartyMod.Loader] Game version {hostVersion} is below the minimum variant {ordered[0].Version}.");
                return null;
            }
            if (hostVersion is null)
                Log.Info("[ReAstralPartyMod.Loader] Game version unknown; selecting newest valid variant.");

            return ValidateVariant(root, selected.Entry);
        }
        catch (Exception ex)
        {
            Log.Error($"[ReAstralPartyMod.Loader] Failed to parse variant manifest {manifestPath}: {ex}");
            return null;
        }
    }

    private static Variant? ValidateVariant(string root, VariantEntry entry)
    {
        if (!Version.TryParse(entry.CompatTarget?.Trim(), out var version) || version is null)
        {
            Log.Error($"[ReAstralPartyMod.Loader] Invalid compatTarget '{entry.CompatTarget}'.");
            return null;
        }

        var relative = string.IsNullOrWhiteSpace(entry.Directory) ? Path.Combine("lib", entry.CompatTarget!) : entry.Directory;
        var directory = Path.GetFullPath(Path.Combine(root, relative));
        var libRoot = Path.GetFullPath(Path.Combine(root, "lib")) + Path.DirectorySeparatorChar;
        if (!directory.StartsWith(libRoot, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(Path.GetFileName(directory), entry.CompatTarget, StringComparison.OrdinalIgnoreCase))
        {
            Log.Error($"[ReAstralPartyMod.Loader] Variant directory is outside lib or mismatched: {relative}");
            return null;
        }

        var marker = Path.Combine(directory, MarkerName);
        if (!File.Exists(marker) || !string.Equals(File.ReadAllText(marker).Trim(), entry.CompatTarget, StringComparison.Ordinal))
        {
            Log.Error($"[ReAstralPartyMod.Loader] Missing or mismatched variant marker: {marker}");
            return null;
        }

        var dllName = string.IsNullOrWhiteSpace(entry.Assembly) ? DllName : entry.Assembly.Trim();
        if (!string.Equals(dllName, DllName, StringComparison.OrdinalIgnoreCase))
        {
            Log.Error($"[ReAstralPartyMod.Loader] Unexpected assembly name: {dllName}");
            return null;
        }

        var dllPath = Path.Combine(directory, dllName);
        var pckPath = Path.Combine(directory, PckName);
        if (!MatchesHash(dllPath, entry.DllSha256) || !MatchesHash(pckPath, entry.PckSha256))
        {
            Log.Error($"[ReAstralPartyMod.Loader] Missing file or SHA-256 mismatch for variant {entry.CompatTarget}.");
            return null;
        }

        return new(entry.CompatTarget!, version, dllPath, pckPath, entry.DllSha256!, entry.PckSha256!);
    }

    private static bool MatchesHash(string path, string? expected)
    {
        if (!File.Exists(path) || string.IsNullOrWhiteSpace(expected))
            return false;

        using var stream = File.OpenRead(path);
        var actual = Convert.ToHexString(SHA256.HashData(stream));
        return string.Equals(actual, expected.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static string? ReadHostVersionLabel()
    {
        // RitsuLib's Sts2HostVersion first reads the game's initialized release
        // metadata. Keep that as the primary source; the file paths below are fallback.
        try
        {
            var version = ReleaseInfoManager.Instance.ReleaseInfo?.Version;
            if (!string.IsNullOrWhiteSpace(version))
                return version;
        }
        catch (Exception ex)
        {
            Log.Warn($"[ReAstralPartyMod.Loader] Could not read ReleaseInfoManager version: {ex.Message}");
        }

        var paths = new List<string>();
        try
        {
            var executable = OS.GetExecutablePath();
            var directory = Path.GetDirectoryName(executable);
            if (!string.IsNullOrWhiteSpace(directory))
                paths.Add(Path.Combine(directory, "release_info.json"));
        }
        catch
        {
            // Fall through to the executable base directory.
        }

        paths.Add(Path.Combine(AppContext.BaseDirectory, "release_info.json"));
        foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (!File.Exists(path))
                    continue;
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                if (document.RootElement.TryGetProperty("version", out var version))
                    return version.GetString();
            }
            catch (Exception ex)
            {
                Log.Warn($"[ReAstralPartyMod.Loader] Could not read host version from {path}: {ex.Message}");
            }
        }

        return null;
    }

    private static Version? ParseVersion(string? label)
    {
        if (string.IsNullOrWhiteSpace(label))
            return null;
        var core = label.Trim().TrimStart('v', 'V');
        var suffix = core.IndexOfAny(['-', '+']);
        if (suffix >= 0)
            core = core[..suffix];
        return Version.TryParse(core, out var version) ? version : null;
    }

    private static void InstallTypeDiscoveryBridge()
    {
        new Harmony("ReAstralPartyMod.Loader.ReflectionBridge").PatchAll(typeof(Bootstrap).Assembly);
    }

    private static void RegisterVariantAssembly(Assembly assembly)
    {
        lock (AssembliesLock)
        {
            if (VariantAssemblies.All(candidate => !string.Equals(candidate.Location, assembly.Location, StringComparison.OrdinalIgnoreCase)))
                VariantAssemblies.Add(assembly);
        }
    }

    private static void AssociateAssemblyWithMod(Assembly assembly)
    {
        var method = typeof(ModManager).GetMethod("AssociateAssemblyWithMod", BindingFlags.Public | BindingFlags.Static,
            null, [typeof(string), typeof(Assembly)], null);
        try
        {
            method?.Invoke(null, [ModId, assembly]);
            if (IsAssemblyAssociated(assembly))
                return;
        }
        catch (Exception ex)
        {
            Log.Warn($"[ReAstralPartyMod.Loader] AssociateAssemblyWithMod failed: {ex.Message}");
        }

        foreach (var mod in ModManager.Mods)
        {
            var manifest = typeof(Mod).GetField("manifest", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(mod);
            var id = manifest?.GetType().GetField("id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(manifest) as string;
            if (!string.Equals(id, ModId, StringComparison.Ordinal))
                continue;
            var assemblies = typeof(Mod).GetField("assemblies", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(mod);
            if (assemblies is IList list && !list.Cast<object?>().Any(item => ReferenceEquals(item, assembly)))
                list.Add(assembly);
            return;
        }

        Log.Warn("[ReAstralPartyMod.Loader] Could not associate variant assembly with the game Mod record; using type discovery bridge.");
    }

    private static bool IsAssemblyAssociated(Assembly assembly)
    {
        foreach (var mod in ModManager.Mods)
        {
            var assemblies = typeof(Mod).GetField("assemblies", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(mod);
            if (assemblies is IList list && list.Cast<object?>().Any(item => ReferenceEquals(item, assembly)))
                return true;
        }
        return false;
    }

    private static void InvokeInitializer(Assembly assembly)
    {
        foreach (var type in GetLoadableTypes(assembly))
        {
            var attribute = type.GetCustomAttribute<ModInitializerAttribute>();
            if (attribute is null)
                continue;
            var method = type.GetMethod(attribute.initializerMethod, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (method is null)
            {
                Log.Error($"[ReAstralPartyMod.Loader] Initializer method not found: {type.FullName}.{attribute.initializerMethod}");
                return;
            }
            method.Invoke(null, null);
            return;
        }

        Log.Error($"[ReAstralPartyMod.Loader] No ModInitializerAttribute found in {assembly.FullName}.");
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            var loaderExceptions = ex.LoaderExceptions.OfType<Exception>().ToArray();
            var details = string.Join(
                System.Environment.NewLine,
                loaderExceptions.Take(8).Select(exception => exception.ToString()));
            var omitted = loaderExceptions.Length > 8
                ? $"{System.Environment.NewLine}... {loaderExceptions.Length - 8} more loader exception(s) omitted."
                : string.Empty;
            Log.Warn(
                $"[ReAstralPartyMod.Loader] Partial type load for {assembly.FullName}: {ex.Message}" +
                (details.Length > 0 ? System.Environment.NewLine + details : string.Empty) + omitted);
            return ex.Types.OfType<Type>();
        }
    }

    private sealed record Variant(string Target, Version Version, string DllPath, string PckPath, string DllSha256, string PckSha256);

    private sealed class VariantManifest
    {
        [JsonPropertyName("variants")]
        public List<VariantEntry>? Variants { get; init; }
    }

    private sealed class VariantEntry
    {
        [JsonPropertyName("compatTarget")] public string? CompatTarget { get; init; }
        [JsonPropertyName("directory")] public string? Directory { get; init; }
        [JsonPropertyName("assembly")] public string? Assembly { get; init; }
        [JsonPropertyName("dllSha256")] public string? DllSha256 { get; init; }
        [JsonPropertyName("pckSha256")] public string? PckSha256 { get; init; }
    }
}

[HarmonyPatch(typeof(ReflectionHelper), nameof(ReflectionHelper.ModTypes), MethodType.Getter)]
internal static class ReflectionHelperModTypesPatch
{
    private static void Postfix(ref Type[] __result)
    {
        var variantTypes = Bootstrap.GetVariantModTypes();
        if (variantTypes.Length > 0)
            __result = [.. __result.Concat(variantTypes).Distinct()];
    }
}
