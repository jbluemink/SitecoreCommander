using System.Text.Json;
using SitecoreCommander.Login;

namespace SitecoreCommander.Lib
{
    public class Login
    {
        private const int UserJsonReadRetryCount = 5;
        private const int UserJsonReadRetryDelayMs = 200;

        // Refresh the access token a bit before it actually expires, to avoid races with in-flight requests.
        private static readonly TimeSpan TokenExpiryBuffer = TimeSpan.FromSeconds(60);

        /// <summary>
        /// Reads the environment configuration from the Sitecore CLI's user.json (Config.XMCloudUserJsonPath).
        /// This file is owned and managed by the Sitecore CLI ("dotnet sitecore cloud login"); SitecoreCommander
        /// treats it strictly as READ-ONLY and never writes to it, including refreshed tokens.
        /// </summary>
        public static EnvironmentConfiguration GetSitecoreEnvironment()
        {
            return GetSitecoreEnvironment("");
        }
        public static EnvironmentConfiguration GetSitecoreEnvironment(string endpointName)
        {
            return ReadEnvironmentConfigurationWithRetry(Config.XMCloudUserJsonPath, endpointName, allowRefresh: false);
        }

        /// <summary>
        /// Reads the environment configuration from SitecoreCommander's own writable user.json
        /// (Config.WritableUserJsonPath), populated by the interactive SitecoreAI device code login
        /// (see <see cref="SitecoreCommander.Login.DeviceCodeLogin"/>). Unlike <see cref="GetSitecoreEnvironment()"/>,
        /// SitecoreCommander owns this file: it is created automatically if missing, and the access token
        /// is transparently refreshed and persisted when it is close to expiring.
        /// </summary>
        /// <param name="endpointName">Endpoint name to read (defaults to Config.DeviceLoginEndpointName).</param>
        public static EnvironmentConfiguration GetWritableSitecoreEnvironment(string? endpointName = null)
        {
            endpointName = string.IsNullOrWhiteSpace(endpointName) ? Config.DeviceLoginEndpointName : endpointName;
            return ReadEnvironmentConfigurationWithRetry(Config.WritableUserJsonPath, endpointName, allowRefresh: true);
        }

        private static EnvironmentConfiguration ReadEnvironmentConfigurationWithRetry(string path, string endpointName, bool allowRefresh)
        {
            Exception? lastException = null;

            for (var attempt = 1; attempt <= UserJsonReadRetryCount; attempt++)
            {
                try
                {
                    using var stream = new FileStream(
                        path,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    using var reader = new StreamReader(stream);
                    string json = reader.ReadToEnd();
                    var source = JsonSerializer.Deserialize<UserJson>(json);
                    return GetEnvironmentConfiguration(source ?? new UserJson(), endpointName, path, allowRefresh);
                }
                catch (IOException ex) when (attempt < UserJsonReadRetryCount)
                {
                    lastException = ex;
                    Console.WriteLine($"[Login] user.json locked, retry {attempt}/{UserJsonReadRetryCount} in {UserJsonReadRetryDelayMs}ms: {ex.Message}");
                    Thread.Sleep(UserJsonReadRetryDelayMs);
                }
                catch (UnauthorizedAccessException ex) when (attempt < UserJsonReadRetryCount)
                {
                    lastException = ex;
                    Console.WriteLine($"[Login] user.json access denied, retry {attempt}/{UserJsonReadRetryCount} in {UserJsonReadRetryDelayMs}ms: {ex.Message}");
                    Thread.Sleep(UserJsonReadRetryDelayMs);
                }
            }

            if (lastException != null)
            {
                throw new IOException($"Failed to read '{path}' after {UserJsonReadRetryCount} attempts.", lastException);
            }

            throw new IOException($"Failed to read '{path}'.");
        }

        internal static EnvironmentConfiguration GetEnvironmentConfiguration(UserJson userJson, string endpointName, string path, bool allowRefresh)
        {
            if (string.IsNullOrEmpty(endpointName))
            {
                endpointName = Config.EnvironmentName;
            }

            if (string.IsNullOrEmpty(endpointName))
            {
                endpointName = userJson.DefaultEndpoint;
            }

            if (userJson.Endpoints.TryGetValue(endpointName, out var endpointConfig) && endpointConfig != null)
            {
                Console.WriteLine($"Connection {endpointName} Ref: {endpointConfig.Ref} Host: {endpointConfig.Host}");
                if (!string.IsNullOrEmpty(endpointConfig.Ref) && string.IsNullOrEmpty(endpointConfig.AccessToken))
                {
                    return GetEnvironmentConfiguration(userJson, "xmCloud", path, allowRefresh);
                }
                return allowRefresh ? RefreshIfNeeded(endpointConfig, endpointName) : endpointConfig;
            }

            Console.WriteLine($"Endpoint '{endpointName}' not found.");
            throw new InvalidOperationException($"Endpoint '{endpointName}' could not be resolved from '{path}'.");
        }

        /// <summary>
        /// Transparently renews an access token obtained via the device code login flow
        /// (<see cref="SitecoreCommander.Login.DeviceCodeLogin"/>) when it is close to expiring
        /// and a refresh token is available. Endpoints without a refresh token (e.g. client
        /// credentials) are returned unchanged.
        /// </summary>
        private static EnvironmentConfiguration RefreshIfNeeded(EnvironmentConfiguration endpointConfig, string endpointName)
        {
            if (string.IsNullOrWhiteSpace(endpointConfig.RefreshToken) || string.IsNullOrWhiteSpace(endpointConfig.AccessToken))
            {
                return endpointConfig;
            }

            if (!endpointConfig.LastUpdated.HasValue || !endpointConfig.ExpiresIn.HasValue)
            {
                return endpointConfig;
            }

            var expiresAt = endpointConfig.LastUpdated.Value.AddSeconds(endpointConfig.ExpiresIn.Value);
            if (DateTime.UtcNow + TokenExpiryBuffer < expiresAt)
            {
                return endpointConfig;
            }

            try
            {
                Console.WriteLine($"Access token for '{endpointName}' is expired or about to expire; refreshing via SitecoreAI...");
                return DeviceCodeLogin.RefreshAsync(endpointConfig, endpointName).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Login] Failed to refresh token for '{endpointName}': {ex.Message}. Falling back to the stored (possibly expired) token.");
                return endpointConfig;
            }
        }
    }
}
