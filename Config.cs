
using System.Text.Json;

namespace SitecoreCommander
{
    public class Config
    {

        private static readonly Lazy<Dictionary<string, string>> AppSettings = new(LoadAppSettings);

        private static string GetSetting(string envKey, string appSettingsKey, string defaultValue = "")
        {
            // Priority: appsettings.local.json > default value
            if (AppSettings.Value.TryGetValue(appSettingsKey, out var appValue) && !string.IsNullOrWhiteSpace(appValue))
            {
                return appValue;
            }

            return defaultValue;
        }

        private static readonly List<string> _loadedSettingsFiles = new();

        /// <summary>Full paths of the appsettings files that were actually found and loaded (in load order).</summary>
        internal static IReadOnlyList<string> LoadedSettingsFiles
        {
            get
            {
                _ = AppSettings.Value;
                return _loadedSettingsFiles;
            }
        }

        private static Dictionary<string, string> LoadAppSettings()
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            var environmentName = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
            if (string.IsNullOrWhiteSpace(environmentName))
            {
                environmentName = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
            }

            var fileNames = new List<string> { "appsettings.Local.json" };
            if (!string.IsNullOrWhiteSpace(environmentName))
            {
                fileNames.Add($"appsettings.{environmentName}.json");
            }

            // Search in a priority list: CWD first, then AppContext.BaseDirectory, then walk up from there
            // This ensures settings are found both with 'dotnet run' (CWD=project root) and
            // when launching the .exe directly (CWD=bin/Debug/net8.0).
            var searchRoots = new List<string>();
            var cwd = Directory.GetCurrentDirectory();
            if (!string.IsNullOrWhiteSpace(cwd))
                searchRoots.Add(cwd);
            var baseDir = AppContext.BaseDirectory;
            if (!string.IsNullOrWhiteSpace(baseDir) && !searchRoots.Contains(baseDir, StringComparer.OrdinalIgnoreCase))
                searchRoots.Add(baseDir);
            // Walk up from baseDir to find the project/repo root (contains .csproj or .sln)
            var dir = new DirectoryInfo(baseDir);
            while (dir?.Parent != null)
            {
                dir = dir.Parent;
                if (dir.GetFiles("*.csproj").Length > 0 || dir.GetFiles("*.sln").Length > 0)
                {
                    if (!searchRoots.Contains(dir.FullName, StringComparer.OrdinalIgnoreCase))
                        searchRoots.Add(dir.FullName);
                    break;
                }
            }

            foreach (var fileName in fileNames)
            {
                string? fullPath = null;
                foreach (var root in searchRoots)
                {
                    var candidate = Path.Combine(root, fileName);
                    if (File.Exists(candidate))
                    {
                        fullPath = candidate;
                        break;
                    }
                }

                if (fullPath == null)
                {
                    continue;
                }

                using var stream = File.OpenRead(fullPath);
                using var document = JsonDocument.Parse(stream);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                _loadedSettingsFiles.Add(fullPath);
                AddJsonValues(document.RootElement, string.Empty, result);
            }

            return result;
        }

        private static void AddJsonValues(JsonElement element, string prefix, Dictionary<string, string> values)
        {
            foreach (var property in element.EnumerateObject())
            {
                var key = string.IsNullOrEmpty(prefix)
                    ? property.Name
                    : $"{prefix}:{property.Name}";

                if (property.Value.ValueKind == JsonValueKind.Object)
                {
                    AddJsonValues(property.Value, key, values);
                    continue;
                }

                if (property.Value.ValueKind == JsonValueKind.Array)
                {
                    continue;
                }

                values[key] = property.Value.ToString();
            }
        }

        /// <summary>
        /// Default location for <see cref="WritableUserJsonPath"/>: ".sitecore/user.json" relative to
        /// this application's own project/repo root (the folder containing its .csproj/.sln), so it
        /// never collides with an externally configured <see cref="XMCloudUserJsonPath"/>.
        /// </summary>
        private static string ResolveDefaultWritableUserJsonPath()
        {
            var baseDir = AppContext.BaseDirectory;
            var dir = new DirectoryInfo(baseDir);
            while (dir?.Parent != null)
            {
                dir = dir.Parent;
                if (dir.GetFiles("*.csproj").Length > 0 || dir.GetFiles("*.sln").Length > 0)
                {
                    return Path.Combine(dir.FullName, ".sitecore", "user.json");
                }
            }

            // No project/repo root found (e.g. a published, standalone build) - fall back to the app's own folder.
            return Path.Combine(baseDir, ".sitecore", "user.json");
        }

        // Use Sitecore CLI login for Authoring API access (path to .sitecore/user.json).
        // Treated as READ-ONLY: this file is owned by the Sitecore CLI, SitecoreCommander never writes to it.
        public static string XMCloudUserJsonPath = GetSetting("SITECOMMANDER_XMCLOUD_USER_JSON_PATH", "SitecoreCommander:XMCloudUserJsonPath", string.Empty);
        // SitecoreCommander's OWN user.json, independent from XMCloudUserJsonPath. Created automatically
        // (if missing) by the interactive SitecoreAI device code login; SitecoreCommander owns this file
        // and freely reads/writes/refreshes it. Defaults to ".sitecore/user.json" relative to this
        // application's own project/repo root (not the CLI's file, which may live elsewhere).
        public static string WritableUserJsonPath = GetSetting("SITECOMMANDER_WRITABLE_USER_JSON_PATH", "SitecoreCommander:WritableUserJsonPath", ResolveDefaultWritableUserJsonPath());
        // Leave empty to use the default endpoint, or set a specific --environment-name value.
        public static string EnvironmentName = GetSetting("SITECOMMANDER_ENVIRONMENT_NAME", "SitecoreCommander:EnvironmentName", @"default");


        // Sitecore API key for Edge/Preview/local CM usage.
        // See /sitecore/system/Settings/Services/API Keys.
        internal static string apikey = GetSetting("SITECOMMANDER_API_KEY", "SitecoreCommander:ApiKey");

        // See https://deploy.sitecorecloud.io/credentials/environment for JWT client credentials.

        internal static string JwtClientId = GetSetting("SITECOMMANDER_JWT_CLIENT_ID", "SitecoreCommander:JwtClientId");
        internal static string JwtClientSecret = GetSetting("SITECOMMANDER_JWT_CLIENT_SECRET", "SitecoreCommander:JwtClientSecret");

        // Interactive user login (OAuth2 Device Authorization Grant), mirroring "dotnet sitecore cloud login".
        // A browser window opens where the user authenticates (and picks their tenant/organization);
        // the predefined client ID below is Sitecore's public SitecoreAI CLI/device client, used for
        // interactive logins only (no client secret is involved, same as the Sitecore CLI).
        internal static string CloudAuthority = GetSetting("SITECOMMANDER_CLOUD_AUTHORITY", "SitecoreCommander:CloudAuthority", "https://auth.sitecorecloud.io");
        internal static string CloudAudience = GetSetting("SITECOMMANDER_CLOUD_AUDIENCE", "SitecoreCommander:CloudAudience", "https://api.sitecorecloud.io");
        internal static string DeviceClientId = GetSetting("SITECOMMANDER_DEVICE_CLIENT_ID", "SitecoreCommander:DeviceClientId", "Chi8EwfFnEejksk3Sed9hlalGiM9B2v7");
        internal static string DeviceScope = GetSetting("SITECOMMANDER_DEVICE_SCOPE", "SitecoreCommander:DeviceScope", "openid profile email offline_access");
        // Endpoint name used when persisting the device-login result into user.json.
        internal static string DeviceLoginEndpointName = GetSetting("SITECOMMANDER_DEVICE_LOGIN_ENDPOINT_NAME", "SitecoreCommander:DeviceLoginEndpointName", "xmCloud");
        // Optional target Sitecore/XM Cloud instance URL, equivalent to the Sitecore CLI's "--cm" parameter
        // (e.g. https://xmc-yourorg-yourenv-prod1234.sitecorecloud.io). A general organization-level login
        // (picking only the org, not a specific environment) does not produce a tenant claim in the token,
        // so the host cannot be derived automatically; set this to skip the interactive prompt.
        internal static string DeviceLoginHost = GetSetting("SITECOMMANDER_DEVICE_LOGIN_HOST", "SitecoreCommander:DeviceLoginHost", string.Empty);
        // XM Cloud Deploy API, used after an organization-level device login to list the environments
        // (and their CM host) the user can pick from, like "dotnet sitecore cloud environment connect".
        internal static string DeployApiBaseUrl = GetSetting("SITECOMMANDER_DEPLOY_API_BASE_URL", "SitecoreCommander:DeployApiBaseUrl", "https://xmclouddeploy-api.sitecorecloud.io");

        internal static string DefaultLanguage = GetSetting("SITECOMMANDER_DEFAULT_LANGUAGE", "SitecoreCommander:DefaultLanguage", "en");

        // SitecoreAI Content Transfer / Item Transfer API settings.
        internal static string TransferSourceHost = GetSetting("SITECOMMANDER_TRANSFER_SOURCE_HOST", "SitecoreCommander:TransferSourceHost");
        internal static string TransferSourceAuthMode = GetSetting("SITECOMMANDER_TRANSFER_SOURCE_AUTH_MODE", "SitecoreCommander:TransferSourceAuthMode", "Auto");
        internal static string TransferSourceJwtClientId = GetSetting("SITECOMMANDER_TRANSFER_SOURCE_JWT_CLIENT_ID", "SitecoreCommander:TransferSourceJwtClientId", JwtClientId);
        internal static string TransferSourceJwtClientSecret = GetSetting("SITECOMMANDER_TRANSFER_SOURCE_JWT_CLIENT_SECRET", "SitecoreCommander:TransferSourceJwtClientSecret", JwtClientSecret);
        internal static string TransferSourceUserJsonEnvironmentName = GetSetting("SITECOMMANDER_TRANSFER_SOURCE_USER_JSON_ENVIRONMENT_NAME", "SitecoreCommander:TransferSourceUserJsonEnvironmentName", EnvironmentName);
        internal static string TransferSourceApiKey = GetSetting("SITECOMMANDER_TRANSFER_SOURCE_API_KEY", "SitecoreCommander:TransferSourceApiKey", apikey);
        internal static string TransferDestinationHost = GetSetting("SITECOMMANDER_TRANSFER_DESTINATION_HOST", "SitecoreCommander:TransferDestinationHost");
        internal static string TransferDestinationAuthMode = GetSetting("SITECOMMANDER_TRANSFER_DESTINATION_AUTH_MODE", "SitecoreCommander:TransferDestinationAuthMode", "Auto");
        internal static string TransferDestinationJwtClientId = GetSetting("SITECOMMANDER_TRANSFER_DESTINATION_JWT_CLIENT_ID", "SitecoreCommander:TransferDestinationJwtClientId", JwtClientId);
        internal static string TransferDestinationJwtClientSecret = GetSetting("SITECOMMANDER_TRANSFER_DESTINATION_JWT_CLIENT_SECRET", "SitecoreCommander:TransferDestinationJwtClientSecret", JwtClientSecret);
        internal static string TransferDestinationUserJsonEnvironmentName = GetSetting("SITECOMMANDER_TRANSFER_DESTINATION_USER_JSON_ENVIRONMENT_NAME", "SitecoreCommander:TransferDestinationUserJsonEnvironmentName", EnvironmentName);
        internal static string TransferDestinationApiKey = GetSetting("SITECOMMANDER_TRANSFER_DESTINATION_API_KEY", "SitecoreCommander:TransferDestinationApiKey", apikey);
        internal static string TransferDatabase = GetSetting("SITECOMMANDER_TRANSFER_DATABASE", "SitecoreCommander:TransferDatabase", "master");
        internal static string TransferItemPath = GetSetting("SITECOMMANDER_TRANSFER_ITEM_PATH", "SitecoreCommander:TransferItemPath");
        internal static string TransferScope = GetSetting("SITECOMMANDER_TRANSFER_SCOPE", "SitecoreCommander:TransferScope", "SingleItem");
        internal static string TransferMergeStrategy = GetSetting("SITECOMMANDER_TRANSFER_MERGE_STRATEGY", "SitecoreCommander:TransferMergeStrategy", "KeepExistingItem");

        // SitecoreAI Content Items API (REST, v1). Shared cloud host; the target environment comes from the
        // bearer token (environment automation client JWT), not from this URL.
        internal static string ContentItemsApiBaseUrl = GetSetting("SITECOMMANDER_CONTENT_ITEMS_API_BASE_URL", "SitecoreCommander:ContentItemsApiBaseUrl", "https://edge-platform.sitecorecloud.io/authoring/api/v1");

        // Values for the legacy Sitecore.Services.Client ItemService.
        // Useful for migration scenarios and older Sitecore XP versions.
        internal static string RestFullApiHostname = GetSetting("SITECOMMANDER_RESTFULL_API_HOSTNAME", "SitecoreCommander:RestFullApiHostname", "https://xmcloudcm.localhost");
        internal static string RestFullSitecoreUser = GetSetting("SITECOMMANDER_RESTFULL_SITECORE_USER", "SitecoreCommander:RestFullSitecoreUser", "admin");
        internal static string RestFullSitecorePassword = GetSetting("SITECOMMANDER_RESTFULL_SITECORE_PASSWORD", "SitecoreCommander:RestFullSitecorePassword");

        // Get any setting from appsettings by key (e.g., "ContentHub:Endpoint")
        public static string? GetAppSetting(string key)
        {
            return AppSettings.Value.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
        }

    }
}
