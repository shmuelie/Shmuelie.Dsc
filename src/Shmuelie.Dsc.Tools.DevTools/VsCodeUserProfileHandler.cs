using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class VsCodeUserProfileHandler
    : DscResourceHandlerBase<VsCodeUserProfileProperties>
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "VsCodeUserProfile",
          "type": "object",
          "additionalProperties": false,
          "required": ["name", "sourceDir"],
          "properties": {
            "name": {
              "type": "string",
              "minLength": 1,
              "description": "Display name of the VS Code user data profile."
            },
            "sourceDir": {
              "type": "string",
              "minLength": 1,
              "description": "Directory containing settings.json, keybindings.json, and extensions.json."
            },
            "userDataDir": {
              "type": "string",
              "description": "Optional override for the VS Code User data directory."
            },
            "location": {
              "type": "string",
              "description": "Optional profile folder name under <userDataDir>/profiles/."
            },
            "configured": {
              "type": "boolean",
              "readOnly": true,
              "description": "Indicates whether the profile entry, subdirectories, and symlinks are in sync."
            }
          }
        }
        """;

    private static readonly string[] ProfileFiles = ["settings.json", "keybindings.json", "extensions.json"];

    private static readonly JsonSerializerOptions IndentedRelaxedJson = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public VsCodeUserProfileHandler()
        : base(ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileProperties)
    {
    }

    public override string ResourceType => VsCodeUserProfileResource.ResourceType;

    public override string CommandName => "vscode-user-profile";

    public override string Description => "Manage a named Visual Studio Code user data profile and its config symlinks.";

    public override IReadOnlyList<string> Tags => ["DevTools", "VsCode", "Profile"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal static bool IsValidLocation(string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            return false;
        }

        if (location is "." or "..")
        {
            return false;
        }

        if (location.IndexOfAny(['\\', '/']) >= 0)
        {
            return false;
        }

        return location.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    internal static string GenerateLocation(string name, IEnumerable<string> existingLocations)
    {
        HashSet<string> existing = new(StringComparer.OrdinalIgnoreCase);
        foreach (string loc in existingLocations)
        {
            if (!string.IsNullOrWhiteSpace(loc))
            {
                existing.Add(loc);
            }
        }

        int attempt = 0;
        while (true)
        {
            string seed = attempt == 0 ? name : $"{name}#{attempt}";
            string hex = DscFileUtilities.ComputeSha256Hex(Encoding.UTF8.GetBytes(seed));
            string candidate = hex[..8];
            if (!existing.Contains(candidate))
            {
                return candidate;
            }

            attempt++;
        }
    }

    internal static string ResolveUserDataDir(string? userDataDir)
    {
        if (!string.IsNullOrWhiteSpace(userDataDir))
        {
            return Path.GetFullPath(userDataDir);
        }

        if (OperatingSystem.IsWindows())
        {
            string appData = Environment.GetEnvironmentVariable("APPDATA")
                ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "Code", "User");
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(home, "Library", "Application Support", "Code", "User");
        }

        string? xdgConfig = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        string configRoot = !string.IsNullOrWhiteSpace(xdgConfig) ? xdgConfig : Path.Combine(home, ".config");
        return Path.Combine(configRoot, "Code", "User");
    }

    protected override Task<VsCodeUserProfileProperties> GetCoreAsync(
        VsCodeUserProfileProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string resolvedUserData = ResolveUserDataDir(desired.UserDataDir);
        string storagePath = Path.Combine(resolvedUserData, "globalStorage", "storage.json");
        string? entryLocation = FindProfileLocation(storagePath, desired.Name);
        bool configured = EvaluateConfigured(desired, resolvedUserData, storagePath);

        return Task.FromResult(new VsCodeUserProfileProperties
        {
            Name = desired.Name,
            SourceDir = desired.SourceDir,
            UserDataDir = desired.UserDataDir,
            Location = entryLocation ?? desired.Location,
            Configured = configured,
        });
    }

    protected override async Task<DscResourceTestResult<VsCodeUserProfileProperties>> TestCoreAsync(
        VsCodeUserProfileProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        VsCodeUserProfileProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.Configured == true;
        return new DscResourceTestResult<VsCodeUserProfileProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["configured"]);
    }

    protected override async Task<DscResourceSetResult<VsCodeUserProfileProperties>> SetCoreAsync(
        VsCodeUserProfileProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string resolvedSource = Path.GetFullPath(desired.SourceDir);
        if (!Directory.Exists(resolvedSource))
        {
            throw new DirectoryNotFoundException($"VS Code profile source directory '{desired.SourceDir}' does not exist.");
        }

        foreach (string fileName in ProfileFiles)
        {
            string sourceFile = Path.Combine(resolvedSource, fileName);
            if (!File.Exists(sourceFile))
            {
                throw new FileNotFoundException($"Required VS Code profile source file '{sourceFile}' does not exist.", sourceFile);
            }
        }

        VsCodeUserProfileProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (before.Configured == true)
        {
            return new DscResourceSetResult<VsCodeUserProfileProperties>(before, before, []);
        }

        string resolvedUserData = ResolveUserDataDir(desired.UserDataDir);
        string storagePath = Path.Combine(resolvedUserData, "globalStorage", "storage.json");
        bool storageExists = File.Exists(storagePath);
        JsonObject doc = storageExists ? LoadStorageDocument(storagePath) : new JsonObject();

        bool storageChanged = !storageExists;
        JsonArray profilesNode;
        if (doc["userDataProfiles"] is null)
        {
            profilesNode = new JsonArray();
            doc["userDataProfiles"] = profilesNode;
            storageChanged = true;
        }
        else if (doc["userDataProfiles"] is JsonArray existingArray)
        {
            profilesNode = existingArray;
        }
        else
        {
            throw new FormatException($"Property 'userDataProfiles' in '{storagePath}' must be a JSON array.");
        }

        JsonObject? matchedEntry = null;
        List<string> usedLocations = [];
        foreach (JsonNode? item in profilesNode)
        {
            if (item is not JsonObject obj)
            {
                continue;
            }

            string? itemName = TryGetString(obj["name"]);
            string? itemLoc = TryGetString(obj["location"]);
            if (string.Equals(itemName, desired.Name, StringComparison.Ordinal))
            {
                matchedEntry = obj;
            }
            else if (!string.IsNullOrWhiteSpace(itemLoc))
            {
                usedLocations.Add(itemLoc);
            }
        }

        string resolvedLocation;
        if (matchedEntry is not null)
        {
            string? existingLoc = TryGetString(matchedEntry["location"]);
            if (!string.IsNullOrWhiteSpace(desired.Location))
            {
                if (usedLocations.Contains(desired.Location, StringComparer.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"VS Code profile location '{desired.Location}' is already used by another profile.");
                }

                resolvedLocation = desired.Location;
                if (!string.Equals(existingLoc, resolvedLocation, StringComparison.Ordinal))
                {
                    matchedEntry["location"] = resolvedLocation;
                    storageChanged = true;
                }
            }
            else if (IsValidLocation(existingLoc))
            {
                resolvedLocation = existingLoc!;
            }
            else
            {
                resolvedLocation = GenerateLocation(desired.Name, usedLocations);
                matchedEntry["location"] = resolvedLocation;
                storageChanged = true;
            }
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(desired.Location))
            {
                if (usedLocations.Contains(desired.Location, StringComparer.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"VS Code profile location '{desired.Location}' is already used by another profile.");
                }

                resolvedLocation = desired.Location;
            }
            else
            {
                resolvedLocation = GenerateLocation(desired.Name, usedLocations);
            }

            JsonObject newEntry = new()
            {
                ["location"] = resolvedLocation,
                ["name"] = desired.Name,
            };
            profilesNode.Add((JsonNode)newEntry);
            storageChanged = true;
        }

        VsCodeUserProfileProperties after = new()
        {
            Name = desired.Name,
            SourceDir = desired.SourceDir,
            UserDataDir = desired.UserDataDir,
            Location = resolvedLocation,
            Configured = true,
        };

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<VsCodeUserProfileProperties>(before, after, ["configured"]);
        }

        if (storageChanged)
        {
            DscFileUtilities.WriteAllTextUtf8NoBomAtomic(storagePath, doc.ToJsonString(IndentedRelaxedJson) + "\n");
        }

        string profileDir = Path.Combine(resolvedUserData, "profiles", resolvedLocation);
        Directory.CreateDirectory(profileDir);
        Directory.CreateDirectory(Path.Combine(profileDir, "globalStorage"));
        Directory.CreateDirectory(Path.Combine(profileDir, "snippets"));

        foreach (string fileName in ProfileFiles)
        {
            string linkPath = Path.Combine(profileDir, fileName);
            string targetPath = Path.Combine(resolvedSource, fileName);
            if (!IsSymlinkInSync(linkPath, targetPath))
            {
                CreateOrReplaceFileSymlink(linkPath, targetPath);
            }
        }

        return new DscResourceSetResult<VsCodeUserProfileProperties>(before, after, ["configured"]);
    }

    private static bool EvaluateConfigured(VsCodeUserProfileProperties desired, string resolvedUserData, string storagePath)
    {
        string resolvedSource = Path.GetFullPath(desired.SourceDir);
        if (!Directory.Exists(resolvedSource))
        {
            return false;
        }

        foreach (string fileName in ProfileFiles)
        {
            if (!File.Exists(Path.Combine(resolvedSource, fileName)))
            {
                return false;
            }
        }

        string? entryLocation = FindProfileLocation(storagePath, desired.Name);
        if (!IsValidLocation(entryLocation))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(desired.Location)
            && !string.Equals(entryLocation, desired.Location, StringComparison.Ordinal))
        {
            return false;
        }

        string profileDir = Path.Combine(resolvedUserData, "profiles", entryLocation!);
        if (!Directory.Exists(profileDir)
            || !Directory.Exists(Path.Combine(profileDir, "globalStorage"))
            || !Directory.Exists(Path.Combine(profileDir, "snippets")))
        {
            return false;
        }

        foreach (string fileName in ProfileFiles)
        {
            string linkPath = Path.Combine(profileDir, fileName);
            string targetPath = Path.Combine(resolvedSource, fileName);
            if (!IsSymlinkInSync(linkPath, targetPath))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSymlinkInSync(string linkPath, string desiredTargetPath)
    {
        FileInfo info = new(linkPath);
        string? rawTarget = info.LinkTarget;
        if (string.IsNullOrEmpty(rawTarget))
        {
            return false;
        }

        string linkParent = Path.GetDirectoryName(Path.GetFullPath(linkPath)) ?? ".";
        string actualFull = Path.IsPathRooted(rawTarget)
            ? Path.GetFullPath(StripExtendedPrefix(rawTarget))
            : Path.GetFullPath(Path.Combine(linkParent, rawTarget));
        string desiredFull = Path.GetFullPath(StripExtendedPrefix(desiredTargetPath));

        StringComparison comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        return string.Equals(actualFull, desiredFull, comparison);
    }

    private static void CreateOrReplaceFileSymlink(string linkPath, string targetPath)
    {
        FileSystemInfo? existing = File.Exists(linkPath) || new FileInfo(linkPath).LinkTarget is not null
            ? new FileInfo(linkPath)
            : Directory.Exists(linkPath)
                ? new DirectoryInfo(linkPath)
                : null;

        if (existing is DirectoryInfo dir)
        {
            dir.Delete(recursive: false);
        }
        else if (existing is FileInfo file)
        {
            file.Delete();
        }

        File.CreateSymbolicLink(linkPath, targetPath);
    }

    private static string StripExtendedPrefix(string path)
    {
        if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            return @"\\" + path[@"\\?\UNC\".Length..];
        }

        return path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path[4..] : path;
    }

    private static JsonObject LoadStorageDocument(string storagePath)
    {
        string raw = File.ReadAllText(storagePath);
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new FormatException($"VS Code storage file '{storagePath}' is empty.");
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(raw);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"VS Code storage file '{storagePath}' contains invalid JSON: {ex.Message}", ex);
        }

        if (parsed is not JsonObject obj)
        {
            throw new FormatException($"VS Code storage file '{storagePath}' must contain a JSON object.");
        }

        return obj;
    }

    private static string? FindProfileLocation(string storagePath, string name)
    {
        if (!File.Exists(storagePath))
        {
            return null;
        }

        JsonObject doc = LoadStorageDocument(storagePath);
        JsonNode? profilesNode = doc["userDataProfiles"];
        if (profilesNode is null)
        {
            return null;
        }

        if (profilesNode is not JsonArray profilesArray)
        {
            throw new FormatException($"Property 'userDataProfiles' in '{storagePath}' must be a JSON array.");
        }

        foreach (JsonNode? entry in profilesArray)
        {
            if (entry is not JsonObject obj)
            {
                continue;
            }

            string? entryName = TryGetString(obj["name"]);
            string? entryLocation = TryGetString(obj["location"]);
            if (string.Equals(entryName, name, StringComparison.Ordinal) && entryLocation is not null)
            {
                return entryLocation;
            }
        }

        return null;
    }

    private static string? TryGetString(JsonNode? node)
    {
        return node is JsonValue val && val.TryGetValue(out string? s) ? s : null;
    }

    private static void ValidateInput(VsCodeUserProfileProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.Name))
        {
            throw new DscResourceInputException("Property 'name' is required and cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(desired.SourceDir))
        {
            throw new DscResourceInputException("Property 'sourceDir' is required and cannot be empty.");
        }

        if (!string.IsNullOrWhiteSpace(desired.Location) && !IsValidLocation(desired.Location))
        {
            throw new DscResourceInputException($"Property 'location' ('{desired.Location}') must be a valid single directory name.");
        }
    }
}