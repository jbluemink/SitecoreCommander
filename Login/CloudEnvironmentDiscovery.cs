using System.Net.Http.Headers;
using System.Text.Json;

namespace SitecoreCommander.Login
{
    /// <summary>
    /// A SitecoreAI / XM Cloud environment the logged-in user has access to, as returned by the
    /// XM Cloud Deploy API.
    /// </summary>
    public class CloudEnvironmentInfo
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public string Host { get; set; } = string.Empty;

        public override string ToString() =>
            string.IsNullOrWhiteSpace(ProjectName) ? $"{Name}  ({Host})" : $"{ProjectName} / {Name}  ({Host})";
    }

    /// <summary>
    /// Discovers the environments (and their CM host) available to an interactively logged-in user,
    /// the same way "dotnet sitecore cloud environment connect" and the Sitecore developer MCP server
    /// let you pick a target instance after a general organization login. The device-login token
    /// (audience https://api.sitecorecloud.io) is accepted by the Deploy API, so no extra login is needed.
    /// </summary>
    public static class CloudEnvironmentDiscovery
    {
        private static readonly HttpClient _httpClient = new HttpClient();

        public static async Task<List<CloudEnvironmentInfo>> ListEnvironmentsAsync(string accessToken, CancellationToken cancellationToken = default)
        {
            var baseUrl = Config.DeployApiBaseUrl.TrimEnd('/');
            var result = new List<CloudEnvironmentInfo>();

            using var projectsDoc = await GetJsonAsync($"{baseUrl}/api/projects/v1", accessToken, cancellationToken);
            foreach (var project in EnumerateItems(projectsDoc.RootElement))
            {
                var projectId = GetString(project, "id");
                var projectName = GetString(project, "name");
                if (string.IsNullOrWhiteSpace(projectId))
                {
                    continue;
                }

                using var envDoc = await GetJsonAsync($"{baseUrl}/api/projects/v1/{Uri.EscapeDataString(projectId)}/environments", accessToken, cancellationToken);
                foreach (var env in EnumerateItems(envDoc.RootElement))
                {
                    var host = GetString(env, "host");
                    if (string.IsNullOrWhiteSpace(host))
                    {
                        continue;
                    }

                    result.Add(new CloudEnvironmentInfo
                    {
                        Id = GetString(env, "id"),
                        Name = GetString(env, "name"),
                        ProjectName = projectName,
                        Host = host.Contains("://") ? host : $"https://{host}"
                    });
                }
            }

            return result
                .OrderBy(e => e.ProjectName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static async Task<JsonDocument> GetJsonAsync(string url, string accessToken, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Deploy API request '{url}' failed. HTTP {(int)response.StatusCode} ({response.ReasonPhrase}): {json}",
                    null,
                    response.StatusCode);
            }

            return JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "[]" : json);
        }

        /// <summary>Supports both a bare JSON array and a wrapped list ({"items": [...]}, {"data": [...]}).</summary>
        private static IEnumerable<JsonElement> EnumerateItems(JsonElement root)
        {
            if (root.ValueKind == JsonValueKind.Array)
            {
                return root.EnumerateArray().ToList();
            }

            if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (var name in new[] { "items", "data", "results", "value" })
                {
                    if (TryGetPropertyIgnoreCase(root, name, out var list) && list.ValueKind == JsonValueKind.Array)
                    {
                        return list.EnumerateArray().ToList();
                    }
                }
            }

            return Enumerable.Empty<JsonElement>();
        }

        private static string GetString(JsonElement element, string name) =>
            TryGetPropertyIgnoreCase(element, name, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? string.Empty
                : string.Empty;

        private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        value = property.Value;
                        return true;
                    }
                }
            }

            value = default;
            return false;
        }
    }
}
