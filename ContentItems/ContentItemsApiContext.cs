using SitecoreCommander.Login;

namespace SitecoreCommander.ContentItems
{
    /// <summary>
    /// Connection settings for the SitecoreAI Content Items API (REST, v1).
    /// The API lives on a shared cloud host (https://edge-platform.sitecorecloud.io/authoring/api/v1); the target
    /// environment is NOT part of the URL but is taken from the bearer token. Use a JWT from an environment
    /// automation client (audience https://api.sitecorecloud.io), see https://api-docs.sitecore.com/sai/content-items-api.
    /// </summary>
    internal sealed class ContentItemsApiContext
    {
        internal const string DefaultBaseUrl = "https://edge-platform.sitecorecloud.io/authoring/api/v1";

        /// <summary>The only environmentId value the API currently supports.</summary>
        internal const string DefaultEnvironmentId = "main";

        internal string AccessToken { get; }

        /// <summary>Base URL including the version path, without trailing slash.</summary>
        internal string BaseUrl { get; }

        internal string EnvironmentId { get; }

        /// <summary>
        /// Tenant (environment) name from the token claim "https://auth.sitecorecloud.io/claims/tenant_name",
        /// or null when the token is not scoped to an environment (for example an organization-level login).
        /// </summary>
        internal string? TenantName => JwtTokenHelper.GetTenantNameFromJwt(AccessToken);

        private ContentItemsApiContext(string accessToken, string? baseUrl, string? environmentId)
        {
            if (string.IsNullOrWhiteSpace(accessToken))
                throw new ArgumentException("Access token is required.", nameof(accessToken));

            AccessToken = accessToken;
            BaseUrl = (string.IsNullOrWhiteSpace(baseUrl) ? Config.ContentItemsApiBaseUrl : baseUrl).Trim().TrimEnd('/');
            EnvironmentId = string.IsNullOrWhiteSpace(environmentId) ? DefaultEnvironmentId : environmentId.Trim();
        }

        internal static ContentItemsApiContext FromAccessToken(string accessToken, string? baseUrl = null, string? environmentId = null)
        {
            return new ContentItemsApiContext(accessToken, baseUrl, environmentId);
        }

        internal static ContentItemsApiContext FromJwt(JwtTokenResponse token, string? baseUrl = null, string? environmentId = null)
        {
            ArgumentNullException.ThrowIfNull(token);
            return new ContentItemsApiContext(token.access_token, baseUrl, environmentId);
        }

        /// <summary>
        /// Uses the access token of a user.json / interactive login. Only works when that token is scoped to an
        /// environment (check <see cref="TenantName"/>); the documented auth for this API is an automation client JWT.
        /// </summary>
        internal static ContentItemsApiContext FromEnvironment(EnvironmentConfiguration environment, string? baseUrl = null, string? environmentId = null)
        {
            ArgumentNullException.ThrowIfNull(environment);
            return new ContentItemsApiContext(environment.AccessToken, baseUrl, environmentId);
        }

        /// <summary>
        /// Requests a JWT with the automation client credentials from appsettings (JwtClientId / JwtClientSecret).
        /// </summary>
        internal static async Task<ContentItemsApiContext> CreateFromJwtConfigAsync(string? baseUrl = null, string? environmentId = null)
        {
            var token = await SitecoreJwtClient.GetJwtAsync();
            return FromJwt(token, baseUrl, environmentId);
        }
    }
}
