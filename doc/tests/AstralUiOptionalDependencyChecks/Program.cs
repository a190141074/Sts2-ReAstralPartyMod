// 用途：对真实 AstralUI 核心产物执行无 RitsuLib 的隔离加载、类型枚举与纯本地取景检查。
// 边界：此检查不启动游戏，不把程序集检查视为准备房间或联机实机证据。
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: AstralUiOptionalDependencyChecks <AstralUI.dll> <matching game data directory> [additional dependency directories...] [--adapter <AstralUI.RitsuLib.dll>]");
    return 2;
}

var assemblyPath = Path.GetFullPath(args[0]);
const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
var checks = new List<string>();
var adapterArgument = Array.IndexOf(args, "--adapter");
var dependencyArguments = adapterArgument >= 0 ? args[1..adapterArgument] : args[1..];
var context = new WithoutRitsuContext(dependencyArguments.Prepend(Path.GetDirectoryName(assemblyPath)!).ToArray());
try
{
    var assembly = context.LoadFromAssemblyPath(assemblyPath);
    Require(!assembly.GetReferencedAssemblies().Any(IsRitsu), "Core has no static RitsuLib assembly reference");
    var types = assembly.GetTypes();
    Require(types.Length > 0, "Real core GetTypes succeeds without RitsuLib");

    foreach (var type in types)
    {
        Inspect(type.BaseType);
        foreach (var iface in type.GetInterfaces()) Inspect(iface);
        foreach (var field in type.GetFields(AllMembers)) Inspect(field.FieldType);
        foreach (var method in type.GetMethods(AllMembers))
        {
            Inspect(method.ReturnType);
            foreach (var parameter in method.GetParameters()) Inspect(parameter.ParameterType);
        }
        foreach (var constructor in type.GetConstructors(AllMembers))
            foreach (var parameter in constructor.GetParameters()) Inspect(parameter.ParameterType);
        foreach (var attribute in type.GetCustomAttributesData()) Inspect(attribute.AttributeType);
    }
    checks.Add("All core type signatures and attribute types resolve without RitsuLib");

    var main = assembly.GetType("AstralUI.MainFile", throwOnError: true)!;
    var init = main.GetMethod("Init", BindingFlags.Public | BindingFlags.Static)!;
    Require(init is not null && init.ReturnType == typeof(void) && init.GetParameters().Length == 0
        && init.GetMethodBody()?.GetILAsByteArray()?.Length > 0, "Real initializer exists with a loadable method body");
    Require(main.GetCustomAttributesData().Any(attribute => attribute.AttributeType.Name == "ModInitializerAttribute"),
        "Native game ModInitializer remains registered");
    var channel = assembly.GetType("AstralUI.AstralUICode.Online.ILobbyPortraitCropChannel", throwOnError: true)!;
    Require(channel.IsPublic && channel.IsInterface && typeof(IDisposable).IsAssignableFrom(channel),
        "Public optional channel contract is available to the separate adapter");

    var cropType = assembly.GetType("AstralUI.AstralUICode.Settings.LobbyPortraitCrop", throwOnError: true)!;
    var crop = Activator.CreateInstance(cropType, [-20, 20000, 100000])!;
    var normalized = cropType.GetMethod("Normalize", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(crop, null)!;
    Require(ReadInt("X") == 0 && ReadInt("Y") == 10000 && ReadInt("Zoom") == 30000,
        "Real local crop Normalize runs without RitsuLib");
    var bridge = assembly.GetType("AstralUI.Compat.OptionalPortraitCropChannel", throwOnError: true)!;
    var create = bridge.GetMethod("Create", BindingFlags.Static | BindingFlags.NonPublic)!;
    Require(create.Invoke(null, [null, new Action<byte[], ulong>((_, _) => { })]) is null,
        "Real optional channel returns local fallback when RitsuLib is absent");
    Require(!context.Assemblies.Any(item => item.GetName().Name == "AstralUI.RitsuLib"),
        "Missing optional library never loads the adapter");
    Require(context.RitsuAttempts.Count == 0, "Core never requested a RitsuLib assembly");
    Require(!context.Assemblies.Any(item => IsRitsu(item.GetName())), "Isolated context contains no RitsuLib assembly");
    string[]? adapterReferences = null;
    if (adapterArgument >= 0)
    {
        var adapterPath = Path.GetFullPath(args[adapterArgument + 1]);
        using var stream = File.OpenRead(adapterPath);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        Require(metadata.GetString(metadata.GetAssemblyDefinition().Name) == "AstralUI.RitsuLib",
            "Optional adapter is a distinct assembly");
        adapterReferences = metadata.AssemblyReferences.Select(handle =>
            metadata.GetString(metadata.GetAssemblyReference(handle).Name)).ToArray();
        Require(adapterReferences.Contains("AstralUI") && adapterReferences.Any(name => name.StartsWith("STS2-RitsuLib", StringComparison.Ordinal)),
            "Only the separate optional adapter carries RitsuLib references");
        Require(metadata.TypeDefinitions.Any(handle =>
            metadata.GetString(metadata.GetTypeDefinition(handle).Name) == "LobbyPortraitCropRitsuChannel"),
            "Optional adapter contains the real Sidecar channel");
    }
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        success = true, assemblyPath, sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assemblyPath))).ToLowerInvariant(),
        checks, types = types.Length, loadedAssemblies = context.Assemblies.Select(item => item.GetName().Name).Order().ToArray(),
        blockedRitsuRequests = context.RitsuAttempts, adapterReferences,
        scope = "Isolated managed assembly loading and local crop logic; no game or multiplayer runtime claim."
    }, new JsonSerializerOptions { WriteIndented = true }));
    return 0;

    int ReadInt(string property) => (int)cropType.GetProperty(property)!.GetValue(normalized)!;
    void Inspect(Type? type)
    {
        if (type is null) return;
        if (IsRitsu(type.Assembly.GetName())) throw new InvalidOperationException($"RitsuLib type leaked into core: {type}");
        if (type.HasElementType) Inspect(type.GetElementType());
        if (type.IsGenericType) foreach (var argument in type.GetGenericArguments()) Inspect(argument);
    }
    void Require(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        checks.Add(name);
    }
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception);
    if (exception is ReflectionTypeLoadException loadFailure)
        foreach (var loader in loadFailure.LoaderExceptions) Console.Error.WriteLine(loader);
    return 1;
}
finally { context.Unload(); }

static bool IsRitsu(AssemblyName name) => name.Name?.StartsWith("STS2-RitsuLib", StringComparison.OrdinalIgnoreCase) == true;

// 所有游戏依赖只从本次指定目录解析；拒绝向默认上下文回退解析任何 RitsuLib 模块。
sealed class WithoutRitsuContext(string[] directories) : AssemblyLoadContext(isCollectible: true)
{
    public List<string> RitsuAttempts { get; } = [];
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (assemblyName.Name?.StartsWith("STS2-RitsuLib", StringComparison.OrdinalIgnoreCase) == true)
        {
            RitsuAttempts.Add(assemblyName.FullName);
            throw new FileNotFoundException("RitsuLib is deliberately unavailable in this check.", assemblyName.FullName);
        }
        if (assemblyName.Name is null) return null;
        foreach (var directory in directories)
        {
            var candidate = Path.GetFullPath(Path.Combine(directory, assemblyName.Name + ".dll"));
            if (File.Exists(candidate)) return LoadFromAssemblyPath(candidate);
        }
        return null;
    }
}
