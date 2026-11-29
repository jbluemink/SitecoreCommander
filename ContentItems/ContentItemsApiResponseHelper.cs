using SitecoreCommander.ContentItems.Model;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SitecoreCommander.ContentItems
{
    /// <summary>
    /// Thrown when the Content Items API returns an unsuccessful status code.
    /// <see cref="StatusCode"/> and <see cref="Problem"/> allow callers to react on specific failures (for example 400).
    /// </summary>
    internal sealed class ContentItemsApiException : InvalidOperationException
    {
        internal HttpStatusCode StatusCode { get; }

        internal ContentItemsProblemDetails? Problem { get; }

        internal ContentItemsApiException(string message, HttpStatusCode statusCode, ContentItemsProblemDetails? problem)
            : base(message)
        {
            StatusCode = statusCode;
            Problem = problem;
        }
    }

    internal static class ContentItemsApiResponseHelper
    {
        internal static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            // PATCH semantics: only properties present in the body are changed, so never send nulls.
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            Converters = { new LenientStringConverter() }
        };

        internal static T? DeserializeOrThrow<T>(
            HttpResponseMessage response,
            string? body,
            HttpMethod method,
            string endpoint,
            bool notFoundAsNull = true)
        {
            var responseBody = body ?? string.Empty;

            if (notFoundAsNull && response.StatusCode == HttpStatusCode.NotFound)
                return default;

            if (!response.IsSuccessStatusCode)
                throw CreateException(response, responseBody, method, endpoint);

            if (string.IsNullOrWhiteSpace(responseBody))
                return default;

            try
            {
                return JsonSerializer.Deserialize<T>(responseBody, JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException(
                    $"Content Items API response parsing failed for {method} '{endpoint}'. Response: {BuildSnippet(responseBody)}",
                    ex);
            }
        }

        /// <summary>
        /// For endpoints without a response body (204). Returns false on 404 (not found), true on success.
        /// </summary>
        internal static bool EnsureSuccess(HttpResponseMessage response, string? body, HttpMethod method, string endpoint)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
                return false;

            if (!response.IsSuccessStatusCode)
                throw CreateException(response, body ?? string.Empty, method, endpoint);

            return true;
        }

        internal static ContentItemsApiException CreateException(HttpResponseMessage response, string body, HttpMethod method, string endpoint)
        {
            var problem = TryParseProblem(body);
            var message = new StringBuilder()
                .Append($"Content Items API request failed: {(int)response.StatusCode} ({response.ReasonPhrase})\n")
                .Append($"Request: {method} {endpoint}\n");

            if (problem != null && (problem.Title != null || problem.Detail != null))
            {
                message.Append($"Problem: {problem.Title}");
                if (!string.IsNullOrWhiteSpace(problem.Detail))
                    message.Append($" - {problem.Detail}");
                message.Append('\n');

                var errors = FormatValidationErrors(problem);
                if (errors != null)
                    message.Append($"Errors: {errors}\n");

                if (problem.Extensions != null && problem.Extensions.TryGetValue("traceId", out var traceId))
                    message.Append($"TraceId: {traceId}\n");
            }
            else
            {
                message.Append($"Response: {BuildSnippet(body)}\n");
            }

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                message.Append(
                    "Hint: the Content Items API expects a JWT from an environment automation client " +
                    "(audience https://api.sitecorecloud.io). The target environment is taken from the token, " +
                    "so a token without an environment (tenant) claim, or an expired token, is rejected.");
            }

            return new ContentItemsApiException(message.ToString().TrimEnd(), response.StatusCode, problem);
        }

        private static ContentItemsProblemDetails? TryParseProblem(string body)
        {
            if (string.IsNullOrWhiteSpace(body) || !body.TrimStart().StartsWith('{'))
                return null;

            try
            {
                return JsonSerializer.Deserialize<ContentItemsProblemDetails>(body, JsonOptions);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string? FormatValidationErrors(ContentItemsProblemDetails problem)
        {
            if (problem.Extensions == null ||
                !problem.Extensions.TryGetValue("errors", out var errors) ||
                errors.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var parts = new List<string>();
            foreach (var property in errors.EnumerateObject())
            {
                var messages = property.Value.ValueKind == JsonValueKind.Array
                    ? string.Join(", ", property.Value.EnumerateArray().Select(m => m.ToString()))
                    : property.Value.ToString();
                parts.Add($"{property.Name}: {messages}");
            }

            return parts.Count == 0 ? null : string.Join("; ", parts);
        }

        private static string BuildSnippet(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return "<empty>";

            var oneLine = body.Replace("\r", " ").Replace("\n", " ").Trim();
            return oneLine.Length <= 300 ? oneLine : oneLine[..300] + "...";
        }

        /// <summary>
        /// Reads numbers, booleans and objects into string properties instead of failing the whole response
        /// when the live API deviates from the documented types (for example width/height as numbers).
        /// </summary>
        private sealed class LenientStringConverter : JsonConverter<string>
        {
            public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.String:
                        return reader.GetString();
                    case JsonTokenType.True:
                        return "true";
                    case JsonTokenType.False:
                        return "false";
                    case JsonTokenType.Null:
                        return null;
                    default:
                        using (var document = JsonDocument.ParseValue(ref reader))
                            return document.RootElement.GetRawText();
                }
            }

            public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
            {
                writer.WriteStringValue(value);
            }
        }
    }
}
