using System.Text.Json.Serialization;

namespace SitecoreCommander.Login
{
    /// <summary>
    /// Response from the OAuth2 "device authorization" endpoint (RFC 8628),
    /// e.g. POST https://auth.sitecorecloud.io/oauth/device/code.
    /// </summary>
    public class DeviceAuthorizationResponse
    {
        [JsonPropertyName("device_code")]
        public string DeviceCode { get; set; } = string.Empty;

        [JsonPropertyName("user_code")]
        public string UserCode { get; set; } = string.Empty;

        [JsonPropertyName("verification_uri")]
        public string VerificationUri { get; set; } = string.Empty;

        [JsonPropertyName("verification_uri_complete")]
        public string VerificationUriComplete { get; set; } = string.Empty;

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; set; }

        [JsonPropertyName("interval")]
        public int Interval { get; set; } = 5;
    }

    /// <summary>
    /// Successful response from the OAuth2 token endpoint, including the refresh token
    /// issued when requesting the "offline_access" scope.
    /// </summary>
    public class DeviceTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; } = string.Empty;

        [JsonPropertyName("refresh_token")]
        public string? RefreshToken { get; set; }

        [JsonPropertyName("scope")]
        public string Scope { get; set; } = string.Empty;

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; set; }

        [JsonPropertyName("token_type")]
        public string TokenType { get; set; } = string.Empty;
    }

    /// <summary>
    /// Error response from the OAuth2 token endpoint while polling for a device code,
    /// e.g. {"error":"authorization_pending"}.
    /// </summary>
    public class DeviceTokenErrorResponse
    {
        [JsonPropertyName("error")]
        public string Error { get; set; } = string.Empty;

        [JsonPropertyName("error_description")]
        public string? ErrorDescription { get; set; }
    }
}
