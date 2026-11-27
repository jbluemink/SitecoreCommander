using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;

namespace SitecoreCommander.Login
{
    /// <summary>
    /// Interactive user login for SitecoreAI using the OAuth2 Device Authorization Grant (RFC 8628),
    /// the same flow used by "dotnet sitecore cloud login" and by the Sitecore CLI documented at
    /// https://doc.sitecore.com/sai/.../log-in-to-an-instance-with-the-sitecore-cli.html.
    ///
    /// Flow:
    /// 1. Request a device code from the authorization server.
    /// 2. Open a browser so the user can authenticate (enter username/password, pick tenant/environment)
    ///    and confirm the on-screen code matches the one shown by this application.
    /// 3. Poll the token endpoint until the user completes the login, then persist the resulting
    ///    tokens into .sitecore/user.json so the rest of SitecoreCommander (Login.cs, AuthoringApiContext, ...)
    ///    can keep using it unchanged.
    /// </summary>
    public static class DeviceCodeLogin
    {
        private static readonly HttpClient _httpClient = new HttpClient();

        /// <summary>
        /// Runs the full interactive device code login flow and persists the result into user.json.
        /// </summary>
        /// <param name="host">
        /// Target Sitecore/XM Cloud instance URL, equivalent to the Sitecore CLI's "--cm" parameter
        /// (e.g. https://xmc-yourorg-yourenv-prod1234.sitecorecloud.io). A general organization-level
        /// login does not target a specific environment, so its token has no usable tenant claim;
        /// pass this explicitly (or configure Config.DeviceLoginHost) whenever you need to call the
        /// Authoring/GraphQL API. When omitted, the caller is prompted interactively, and falling back
        /// to an empty prompt attempts to derive the host from the token's tenant claim.
        /// </param>
        /// <param name="endpointName">Endpoint name to write in user.json (defaults to Config.DeviceLoginEndpointName).</param>
        /// <param name="clientId">OAuth client ID (defaults to Sitecore's public device client ID).</param>
        /// <param name="authority">Authorization server base URL (defaults to Config.CloudAuthority).</param>
        /// <param name="audience">API audience (defaults to Config.CloudAudience).</param>
        /// <param name="scope">Requested scopes (defaults to Config.DeviceScope; include "offline_access" for refresh tokens).</param>
        public static async Task<EnvironmentConfiguration> LoginAsync(
            string? endpointName = null,
            string? clientId = null,
            string? authority = null,
            string? audience = null,
            string? scope = null,
            string? host = null,
            CancellationToken cancellationToken = default)
        {
            endpointName = string.IsNullOrWhiteSpace(endpointName) ? Config.DeviceLoginEndpointName : endpointName;
            clientId = string.IsNullOrWhiteSpace(clientId) ? Config.DeviceClientId : clientId;
            authority = (string.IsNullOrWhiteSpace(authority) ? Config.CloudAuthority : authority).TrimEnd('/');
            audience = string.IsNullOrWhiteSpace(audience) ? Config.CloudAudience : audience;
            scope = string.IsNullOrWhiteSpace(scope) ? Config.DeviceScope : scope;
            host = string.IsNullOrWhiteSpace(host) ? Config.DeviceLoginHost : host;

            var deviceAuth = await RequestDeviceCodeAsync(authority, clientId, audience, scope, cancellationToken);

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("Open this URL in your browser to sign in (or confirm the code below):");
            Console.ResetColor();
            Console.WriteLine($"  {deviceAuth.VerificationUri}");
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"  Verificatiecode: {deviceAuth.UserCode}");
            Console.ResetColor();
            Console.WriteLine("In the browser, pick your organization/environment and confirm the code matches this application.");
            Console.WriteLine();

            TryOpenBrowser(deviceAuth.VerificationUriComplete);

            var token = await PollForTokenAsync(authority, clientId, deviceAuth, cancellationToken);

            var resolvedHost = await ResolveHostAsync(host, token.AccessToken, cancellationToken);
            var config = new EnvironmentConfiguration
            {
                Host = resolvedHost,
                Authority = authority,
                Audience = audience,
                ClientId = clientId,
                AccessToken = token.AccessToken,
                RefreshToken = token.RefreshToken ?? string.Empty,
                ExpiresIn = token.ExpiresIn,
                LastUpdated = DateTime.UtcNow,
                AllowWrite = true
            };

            SaveToUserJson(endpointName, config);

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"✅ Signed in to SitecoreAI. Token saved to '{endpointName}' ({Config.WritableUserJsonPath}). Host: {resolvedHost}");
            Console.ResetColor();

            return config;
        }

        /// <summary>
        /// Resolves the (mandatory) Host to persist, in this order:
        /// 1. an explicitly provided/configured instance URL (like the CLI's "--cm");
        /// 2. the token's tenant claim, when the browser login was scoped to a specific environment;
        /// 3. an interactive pick from the environments returned by the XM Cloud Deploy API for this
        ///    login (like "dotnet sitecore cloud environment connect" / the developer MCP server);
        /// 4. a manually entered URL when discovery returns nothing or fails.
        /// An empty or broken host ("https://xmc-.sitecorecloud.io") is never stored.
        /// </summary>
        private static async Task<string> ResolveHostAsync(string? host, string accessToken, CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(host))
            {
                return NormalizeHost(host);
            }

            if (!string.IsNullOrWhiteSpace(JwtTokenHelper.GetTenantNameFromJwt(accessToken)))
            {
                return JwtTokenHelper.GetInstanceUrlFromJwt(accessToken);
            }

            List<CloudEnvironmentInfo> environments = new();
            try
            {
                Console.WriteLine("Retrieving available SitecoreAI environments...");
                environments = await CloudEnvironmentDiscovery.ListEnvironmentsAsync(accessToken, cancellationToken);
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"⚠️  Could not retrieve environments from the Deploy API: {ex.Message}");
                Console.ResetColor();
            }

            if (environments.Count == 1)
            {
                Console.WriteLine($"One environment found, using: {environments[0]}");
                return environments[0].Host;
            }

            if (environments.Count > 1)
            {
                return PickEnvironment(environments);
            }

            return PromptForManualHost();
        }

        private static string PickEnvironment(List<CloudEnvironmentInfo> environments)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("Choose the Sitecore environment to work with:");
            Console.ResetColor();
            for (var i = 0; i < environments.Count; i++)
            {
                Console.WriteLine($"  {i + 1}. {environments[i]}");
            }
            Console.WriteLine("  0. Enter an instance URL manually");

            while (true)
            {
                Console.Write($"Choice (1-{environments.Count}, 0): ");
                var input = ReadRequiredLine();
                if (int.TryParse(input, out var choice))
                {
                    if (choice == 0)
                    {
                        return PromptForManualHost();
                    }
                    if (choice >= 1 && choice <= environments.Count)
                    {
                        return environments[choice - 1].Host;
                    }
                }
                Console.WriteLine("Invalid choice, please try again.");
            }
        }

        private static string PromptForManualHost()
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("Sitecore/XM Cloud instance URL (like the Sitecore CLI's --cm parameter),");
            Console.WriteLine("e.g. https://xmc-yourorg-yourenv-prod1234.sitecorecloud.io");
            Console.ResetColor();

            while (true)
            {
                Console.Write("Instance URL (required): ");
                var input = ReadRequiredLine();
                if (!string.IsNullOrWhiteSpace(input))
                {
                    return NormalizeHost(input);
                }
                Console.WriteLine("An instance URL is required.");
            }
        }

        private static string ReadRequiredLine()
        {
            var line = Console.ReadLine();
            if (line == null)
            {
                throw new InvalidOperationException(
                    "No Sitecore instance URL is available and it cannot be requested interactively. " +
                    "Configure SitecoreCommander:DeviceLoginHost (or SITECOMMANDER_DEVICE_LOGIN_HOST).");
            }
            return line.Trim();
        }

        private static string NormalizeHost(string host)
        {
            host = host.Trim();
            return host.Contains("://") ? host : $"https://{host}";
        }

        /// <summary>
        /// Exchanges a stored refresh token for a new access token, and persists the refreshed
        /// tokens back into user.json under the same endpoint name.
        /// </summary>
        public static async Task<EnvironmentConfiguration> RefreshAsync(
            EnvironmentConfiguration config,
            string endpointName,
            CancellationToken cancellationToken = default)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (string.IsNullOrWhiteSpace(config.RefreshToken))
                throw new InvalidOperationException("No refresh token available to renew the SitecoreAI login.");

            var authority = string.IsNullOrWhiteSpace(config.Authority) ? Config.CloudAuthority : config.Authority;
            var clientId = string.IsNullOrWhiteSpace(config.ClientId) ? Config.DeviceClientId : config.ClientId;

            var request = new HttpRequestMessage(HttpMethod.Post, $"{authority.TrimEnd('/')}/oauth/token")
            {
                Content = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("grant_type", "refresh_token"),
                    new KeyValuePair<string, string>("client_id", clientId),
                    new KeyValuePair<string, string>("refresh_token", config.RefreshToken)
                })
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await _httpClient.SendAsync(request, cancellationToken);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Failed to refresh SitecoreAI access token. HTTP {(int)response.StatusCode} ({response.ReasonPhrase}): {json}",
                    null,
                    response.StatusCode);
            }

            var token = JsonSerializer.Deserialize<DeviceTokenResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidOperationException("Empty response while refreshing the SitecoreAI access token.");

            config.AccessToken = token.AccessToken;
            // Not every refresh response rotates the refresh token; keep the previous one if absent.
            if (!string.IsNullOrWhiteSpace(token.RefreshToken))
            {
                config.RefreshToken = token.RefreshToken;
            }
            config.ExpiresIn = token.ExpiresIn;
            config.LastUpdated = DateTime.UtcNow;
            // Host refers to the target Sitecore instance, independent from the OAuth refresh itself;
            // keep whatever was explicitly configured/derived at login time instead of recomputing it
            // from the (possibly tenant-less) refreshed token.

            SaveToUserJson(endpointName, config);

            return config;
        }

        private static async Task<DeviceAuthorizationResponse> RequestDeviceCodeAsync(
            string authority,
            string clientId,
            string audience,
            string scope,
            CancellationToken cancellationToken)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"{authority}/oauth/device/code")
            {
                Content = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("client_id", clientId),
                    new KeyValuePair<string, string>("scope", scope),
                    new KeyValuePair<string, string>("audience", audience)
                })
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await _httpClient.SendAsync(request, cancellationToken);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Failed to start the SitecoreAI device code login. HTTP {(int)response.StatusCode} ({response.ReasonPhrase}): {json}",
                    null,
                    response.StatusCode);
            }

            return JsonSerializer.Deserialize<DeviceAuthorizationResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidOperationException("Empty response while requesting a device code.");
        }

        private static async Task<DeviceTokenResponse> PollForTokenAsync(
            string authority,
            string clientId,
            DeviceAuthorizationResponse deviceAuth,
            CancellationToken cancellationToken)
        {
            var interval = Math.Max(deviceAuth.Interval, 1);
            var deadline = DateTime.UtcNow.AddSeconds(deviceAuth.ExpiresIn);

            while (DateTime.UtcNow < deadline)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Delay(TimeSpan.FromSeconds(interval), cancellationToken);

                var request = new HttpRequestMessage(HttpMethod.Post, $"{authority}/oauth/token")
                {
                    Content = new FormUrlEncodedContent(new[]
                    {
                        new KeyValuePair<string, string>("grant_type", "urn:ietf:params:oauth:grant-type:device_code"),
                        new KeyValuePair<string, string>("device_code", deviceAuth.DeviceCode),
                        new KeyValuePair<string, string>("client_id", clientId)
                    })
                };
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                var response = await _httpClient.SendAsync(request, cancellationToken);
                var json = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    return JsonSerializer.Deserialize<DeviceTokenResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                        ?? throw new InvalidOperationException("Empty response while polling for the SitecoreAI access token.");
                }

                var error = JsonSerializer.Deserialize<DeviceTokenErrorResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                switch (error?.Error)
                {
                    case "authorization_pending":
                        // User hasn't completed the browser login yet; keep polling.
                        continue;
                    case "slow_down":
                        interval += 5;
                        continue;
                    case "access_denied":
                        throw new UnauthorizedAccessException("SitecoreAI login was denied or cancelled by the user.");
                    case "expired_token":
                        throw new TimeoutException("The SitecoreAI device code expired before login was completed.");
                    default:
                        throw new HttpRequestException(
                            $"SitecoreAI device code login failed: {error?.Error ?? "unknown_error"} - {error?.ErrorDescription ?? json}",
                            null,
                            response.StatusCode);
                }
            }

            throw new TimeoutException("The SitecoreAI device code expired before login was completed.");
        }

        private static void TryOpenBrowser(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"Could not open the browser automatically ({ex.Message}). Open the URL above manually.");
                Console.ResetColor();
            }
        }

        /// <summary>
        /// Reads (or creates) SitecoreCommander's own writable user.json (Config.WritableUserJsonPath)
        /// and writes/updates the given endpoint entry. This file is owned by SitecoreCommander, unlike
        /// Config.XMCloudUserJsonPath which is owned by the Sitecore CLI and treated as read-only.
        /// </summary>
        private static void SaveToUserJson(string endpointName, EnvironmentConfiguration config)
        {
            var path = Config.WritableUserJsonPath;
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new InvalidOperationException(
                    "SitecoreCommander:WritableUserJsonPath is not configured; cannot persist the SitecoreAI login.");
            }

            UserJson userJson;
            if (File.Exists(path))
            {
                var existingJson = File.ReadAllText(path);
                userJson = string.IsNullOrWhiteSpace(existingJson)
                    ? new UserJson()
                    : JsonSerializer.Deserialize<UserJson>(existingJson) ?? new UserJson();
            }
            else
            {
                userJson = new UserJson();
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }
            }

            userJson.Endpoints[endpointName] = config;
            if (string.IsNullOrWhiteSpace(userJson.DefaultEndpoint))
            {
                userJson.DefaultEndpoint = endpointName;
            }

            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(path, JsonSerializer.Serialize(userJson, options));
        }
    }
}
