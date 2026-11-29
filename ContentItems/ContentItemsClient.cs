using SitecoreCommander.ContentItems.Model;
using SitecoreCommander.Utils;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SitecoreCommander.ContentItems
{
    /// <summary>
    /// Client for the SitecoreAI Content Items API (REST, v1): create, read, update, replace and delete content
    /// items, versions, validation, translation, hierarchy and live (published) lookups.
    /// Reference: https://api-docs.sitecore.com/sai/content-items-api/content-items
    ///
    /// Conventions:
    /// - Item IDs in the URL are normalized to the "D" format (no braces). Body IDs are sent as given.
    /// - Read/update calls return null when the item does not exist (404); delete calls return false.
    /// - Other failures throw <see cref="ContentItemsApiException"/> with the status code and problem details.
    /// - Nothing is published automatically; publishing is an explicit, separate step.
    /// </summary>
    internal static class ContentItemsClient
    {
        private const string ContinuationHeader = "x-sc-continuation";

        private static readonly HttpClient Http = new();

        #region Content items

        /// <summary>
        /// GET /content-items - lists <paramref name="contentItemId"/> and the items below it (one page).
        /// <paramref name="search"/> and <paramref name="ids"/> are mutually exclusive; at most 50 IDs are used.
        /// Pass <see cref="ContentItemList.Next"/> as <paramref name="continuationToken"/> to get the next page.
        /// </summary>
        internal static Task<ContentItemList?> ListContentItemsAsync(
            ContentItemsApiContext context,
            string contentItemId,
            CancellationToken cancellationToken,
            string? search = null,
            string? language = null,
            int? pageSize = null,
            IEnumerable<string>? ids = null,
            string? continuationToken = null)
        {
            if (string.IsNullOrWhiteSpace(contentItemId))
                throw new ArgumentException("contentItemId is required.", nameof(contentItemId));

            var idList = ids?.Where(id => !string.IsNullOrWhiteSpace(id)).Select(NormalizeId).ToList();
            if (!string.IsNullOrWhiteSpace(search) && idList is { Count: > 0 })
                throw new ArgumentException("search and ids cannot be combined (the API returns 400).");

            var query = new QueryBuilder()
                .Add("environmentId", context.EnvironmentId)
                .Add("contentItemId", NormalizeId(contentItemId))
                .Add("search", search)
                .Add("language", language)
                .Add("pageSize", pageSize?.ToString());
            foreach (var id in idList ?? new List<string>())
                query.Add("id", id);

            var endpoint = $"{context.BaseUrl}/content-items{query}";
            return SendAsync<ContentItemList>(context, HttpMethod.Get, endpoint, null, cancellationToken, continuationToken, notFoundAsNull: false);
        }

        /// <summary>
        /// Follows the continuation tokens of <see cref="ListContentItemsAsync"/> until all results (or
        /// <paramref name="maxItems"/>) are collected.
        /// </summary>
        internal static async Task<List<ContentItemSearchResult>> ListAllContentItemsAsync(
            ContentItemsApiContext context,
            string contentItemId,
            CancellationToken cancellationToken,
            string? search = null,
            string? language = null,
            int pageSize = 100,
            int maxItems = int.MaxValue)
        {
            var all = new List<ContentItemSearchResult>();
            string? token = null;

            do
            {
                var page = await ListContentItemsAsync(context, contentItemId, cancellationToken, search, language, pageSize, ids: null, continuationToken: token);
                if (page?.Results == null || page.Results.Count == 0)
                    break;

                all.AddRange(page.Results);
                if (all.Count >= maxItems)
                    return all.Take(maxItems).ToList();

                if (page.Next == token)
                    break; // defensive: never loop on the same token

                token = page.Next;
            }
            while (!string.IsNullOrWhiteSpace(token));

            return all;
        }

        /// <summary>
        /// POST /content-items - creates a content item under <see cref="CreateContentItemRequest.ParentId"/>.
        /// Returns the created item (status 201). The item ID is always assigned by the server; it cannot be chosen.
        /// </summary>
        internal static async Task<ContentItem?> CreateContentItemAsync(
            ContentItemsApiContext context,
            CreateContentItemRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.ParentId) || string.IsNullOrWhiteSpace(request.TemplateId))
                throw new ArgumentException("Name, ParentId and TemplateId are required.", nameof(request));

            var endpoint = $"{context.BaseUrl}/content-items{new QueryBuilder().Add("environmentId", context.EnvironmentId)}";
            await SimpleLogger.LogAsync($"[ContentItemsApi] create '{request.Name}' under {request.ParentId} (template {request.TemplateId})");

            var created = await SendAsync<ContentItem>(context, HttpMethod.Post, endpoint, request, cancellationToken, notFoundAsNull: false);
            await SimpleLogger.LogAsync($"[ContentItemsApi] created '{created?.Name}' id={created?.Id} path={created?.Path}");
            return created;
        }

        /// <summary>
        /// GET /content-items/{id} - the item with its fields. Language defaults to "en", version to the latest.
        /// Returns null when the item does not exist.
        /// </summary>
        internal static Task<ContentItem?> GetContentItemAsync(
            ContentItemsApiContext context,
            string id,
            CancellationToken cancellationToken,
            string? language = null,
            int? version = null)
        {
            var endpoint = ItemEndpoint(context, id, language, version);
            return SendAsync<ContentItem>(context, HttpMethod.Get, endpoint, null, cancellationToken);
        }

        /// <summary>
        /// PATCH /content-items/{id} - partial update: only the name/display name/fields present in the request
        /// are changed. Returns the updated item, or null when the item does not exist.
        /// </summary>
        internal static async Task<ContentItem?> UpdateContentItemAsync(
            ContentItemsApiContext context,
            string id,
            UpdateContentItemRequest request,
            CancellationToken cancellationToken,
            string? language = null,
            int? version = null)
        {
            ArgumentNullException.ThrowIfNull(request);

            var endpoint = ItemEndpoint(context, id, language, version);
            await SimpleLogger.LogAsync($"[ContentItemsApi] update {id} ({request.Fields?.Count ?? 0} field(s), language {language ?? "en"})");
            return await SendAsync<ContentItem>(context, HttpMethod.Patch, endpoint, request, cancellationToken);
        }

        /// <summary>
        /// PUT /content-items/{id} - full replace: fields that are not in the request are CLEARED.
        /// Returns the replaced item, or null when the item does not exist.
        /// </summary>
        internal static async Task<ContentItem?> ReplaceContentItemAsync(
            ContentItemsApiContext context,
            string id,
            ReplaceContentItemRequest request,
            CancellationToken cancellationToken,
            string? language = null,
            int? version = null)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (string.IsNullOrWhiteSpace(request.Name))
                throw new ArgumentException("Name is required for a replace.", nameof(request));

            var endpoint = ItemEndpoint(context, id, language, version);
            await SimpleLogger.LogAsync($"[ContentItemsApi] replace {id} ({request.Fields.Count} field(s), language {language ?? "en"})");
            return await SendAsync<ContentItem>(context, HttpMethod.Put, endpoint, request, cancellationToken);
        }

        /// <summary>
        /// DELETE /content-items/{id} - moves the item to the recycle bin, or removes it for good when
        /// <paramref name="permanently"/> is true. Returns false when the item does not exist.
        /// Ask the user for confirmation before calling this.
        /// </summary>
        internal static async Task<bool> DeleteContentItemAsync(
            ContentItemsApiContext context,
            string id,
            CancellationToken cancellationToken,
            bool permanently = false)
        {
            var query = new QueryBuilder()
                .Add("environmentId", context.EnvironmentId)
                .Add("permanently", permanently ? "true" : null);
            var endpoint = $"{context.BaseUrl}/content-items/{Escape(NormalizeId(id))}{query}";

            await SimpleLogger.LogAsync($"[ContentItemsApi] delete {id} (permanently={permanently})");
            return await SendNoContentAsync(context, HttpMethod.Delete, endpoint, null, cancellationToken);
        }

        /// <summary>GET /content-items/{id}/validate - runs the field validators against the stored values.</summary>
        internal static Task<ContentItemValidationResult?> ValidateContentItemAsync(
            ContentItemsApiContext context,
            string id,
            CancellationToken cancellationToken)
        {
            var endpoint = $"{context.BaseUrl}/content-items/{Escape(NormalizeId(id))}/validate{new QueryBuilder().Add("environmentId", context.EnvironmentId)}";
            return SendAsync<ContentItemValidationResult>(context, HttpMethod.Get, endpoint, null, cancellationToken);
        }

        /// <summary>
        /// POST /content-items/{id}/translate - starts a translation job and returns its handle.
        /// </summary>
        internal static async Task<ContentItemJobResponse?> TranslateContentItemAsync(
            ContentItemsApiContext context,
            string id,
            TranslateContentItemRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            var endpoint = $"{context.BaseUrl}/content-items/{Escape(NormalizeId(id))}/translate";
            await SimpleLogger.LogAsync($"[ContentItemsApi] translate {id} {request.SourceLanguage} -> {request.TargetLanguage} ({request.TranslationStrategy})");
            return await SendAsync<ContentItemJobResponse>(context, HttpMethod.Post, endpoint, request, cancellationToken, notFoundAsNull: false);
        }

        /// <summary>
        /// POST /content-items/live - reads the published state of items from the Edge Delivery API.
        /// </summary>
        internal static Task<List<LiveContentItem>?> ListLiveContentItemsAsync(
            ContentItemsApiContext context,
            IEnumerable<LiveContentItemRequest> items,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(items);

            var endpoint = $"{context.BaseUrl}/content-items/live{new QueryBuilder().Add("environmentId", context.EnvironmentId)}";
            return SendAsync<List<LiveContentItem>>(context, HttpMethod.Post, endpoint, items.ToList(), cancellationToken, notFoundAsNull: false);
        }

        #endregion

        #region Versions

        /// <summary>GET /content-items/{id}/versions - all versions, optionally filtered by language.</summary>
        internal static Task<List<ContentItemVersion>?> ListVersionsAsync(
            ContentItemsApiContext context,
            string id,
            CancellationToken cancellationToken,
            string? language = null)
        {
            var query = new QueryBuilder()
                .Add("environmentId", context.EnvironmentId)
                .Add("language", language);
            var endpoint = $"{context.BaseUrl}/content-items/{Escape(NormalizeId(id))}/versions{query}";
            return SendAsync<List<ContentItemVersion>>(context, HttpMethod.Get, endpoint, null, cancellationToken);
        }

        /// <summary>
        /// POST /content-items/{id}/versions - adds a version in <see cref="CreateContentItemVersionRequest.Language"/>,
        /// copying the values of the base version (latest when omitted). Returns null when the item does not exist.
        /// </summary>
        internal static async Task<ContentItemVersion?> CreateVersionAsync(
            ContentItemsApiContext context,
            string id,
            CreateContentItemVersionRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (string.IsNullOrWhiteSpace(request.Language))
                throw new ArgumentException("Language is required.", nameof(request));

            var endpoint = $"{context.BaseUrl}/content-items/{Escape(NormalizeId(id))}/versions{new QueryBuilder().Add("environmentId", context.EnvironmentId)}";
            await SimpleLogger.LogAsync($"[ContentItemsApi] add version {id} language {request.Language} (base {request.BaseVersion?.ToString() ?? "latest"})");
            return await SendAsync<ContentItemVersion>(context, HttpMethod.Post, endpoint, request, cancellationToken);
        }

        /// <summary>
        /// DELETE /content-items/{id}/versions/{versionNumber}/{language}. Returns false when the version does not exist.
        /// Ask the user for confirmation before calling this.
        /// </summary>
        internal static async Task<bool> DeleteVersionAsync(
            ContentItemsApiContext context,
            string id,
            int versionNumber,
            string language,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(language))
                throw new ArgumentException("Language is required.", nameof(language));

            var endpoint = $"{context.BaseUrl}/content-items/{Escape(NormalizeId(id))}/versions/{versionNumber}/{Escape(language)}" +
                           new QueryBuilder().Add("environmentId", context.EnvironmentId);
            await SimpleLogger.LogAsync($"[ContentItemsApi] delete version {id} {language} #{versionNumber}");
            return await SendNoContentAsync(context, HttpMethod.Delete, endpoint, null, cancellationToken);
        }

        #endregion

        #region Hierarchy

        /// <summary>
        /// GET /content-items/{contentItemId}/hierarchy - the item with its ancestors and children.
        /// <paramref name="childrenModelIds"/> limits the children to these (base) template IDs.
        /// </summary>
        internal static Task<ContentItemHierarchy?> GetHierarchyAsync(
            ContentItemsApiContext context,
            string contentItemId,
            CancellationToken cancellationToken,
            string? language = null,
            IEnumerable<string>? childrenModelIds = null)
        {
            // Note: the API documents these query parameter names with a capital letter.
            var query = new QueryBuilder()
                .Add("environmentId", context.EnvironmentId)
                .Add("Language", language);
            foreach (var modelId in childrenModelIds ?? Enumerable.Empty<string>())
                query.Add("ChildrenModelIds", modelId);

            var endpoint = $"{context.BaseUrl}/content-items/{Escape(NormalizeId(contentItemId))}/hierarchy{query}";
            return SendAsync<ContentItemHierarchy>(context, HttpMethod.Get, endpoint, null, cancellationToken);
        }

        /// <summary>
        /// GET /content-items/{id}/hierarchy/children - one page of direct children (default limit 50).
        /// Pass <see cref="ContentItemHierarchyChildren.ContinuationToken"/> to get the next page.
        /// </summary>
        internal static Task<ContentItemHierarchyChildren?> GetHierarchyChildrenAsync(
            ContentItemsApiContext context,
            string id,
            CancellationToken cancellationToken,
            string? language = null,
            int? limit = null,
            string? continuationToken = null)
        {
            var query = new QueryBuilder()
                .Add("environmentId", context.EnvironmentId)
                .Add("language", language)
                .Add("limit", limit?.ToString());
            var endpoint = $"{context.BaseUrl}/content-items/{Escape(NormalizeId(id))}/hierarchy/children{query}";
            return SendAsync<ContentItemHierarchyChildren>(context, HttpMethod.Get, endpoint, null, cancellationToken, continuationToken);
        }

        /// <summary>Follows the continuation tokens of <see cref="GetHierarchyChildrenAsync"/> and returns all direct children.</summary>
        internal static async Task<List<ContentItemHierarchyChild>> GetAllHierarchyChildrenAsync(
            ContentItemsApiContext context,
            string id,
            CancellationToken cancellationToken,
            string? language = null,
            int limit = 50)
        {
            var all = new List<ContentItemHierarchyChild>();
            string? token = null;

            do
            {
                var page = await GetHierarchyChildrenAsync(context, id, cancellationToken, language, limit, token);
                if (page?.Items == null || page.Items.Count == 0)
                    break;

                all.AddRange(page.Items);
                if (page.ContinuationToken == token)
                    break; // defensive: never loop on the same token

                token = page.ContinuationToken;
            }
            while (!string.IsNullOrWhiteSpace(token));

            return all;
        }

        #endregion

        #region Helpers

        private static string ItemEndpoint(ContentItemsApiContext context, string id, string? language, int? version)
        {
            var query = new QueryBuilder()
                .Add("environmentId", context.EnvironmentId)
                .Add("language", language)
                .Add("version", version?.ToString());
            return $"{context.BaseUrl}/content-items/{Escape(NormalizeId(id))}{query}";
        }

        private static async Task<T?> SendAsync<T>(
            ContentItemsApiContext context,
            HttpMethod method,
            string endpoint,
            object? payload,
            CancellationToken cancellationToken,
            string? continuationToken = null,
            bool notFoundAsNull = true)
        {
            ArgumentNullException.ThrowIfNull(context);

            using var request = CreateRequest(context, method, endpoint, payload, continuationToken);
            using var response = await Http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return ContentItemsApiResponseHelper.DeserializeOrThrow<T>(response, body, method, endpoint, notFoundAsNull);
        }

        private static async Task<bool> SendNoContentAsync(
            ContentItemsApiContext context,
            HttpMethod method,
            string endpoint,
            object? payload,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);

            using var request = CreateRequest(context, method, endpoint, payload, continuationToken: null);
            using var response = await Http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return ContentItemsApiResponseHelper.EnsureSuccess(response, body, method, endpoint);
        }

        private static HttpRequestMessage CreateRequest(
            ContentItemsApiContext context,
            HttpMethod method,
            string endpoint,
            object? payload,
            string? continuationToken)
        {
            var request = new HttpRequestMessage(method, endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            if (!string.IsNullOrWhiteSpace(continuationToken))
                request.Headers.TryAddWithoutValidation(ContinuationHeader, continuationToken);

            if (payload != null)
            {
                var json = JsonSerializer.Serialize(payload, payload.GetType(), ContentItemsApiResponseHelper.JsonOptions);
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }

            return request;
        }

        /// <summary>GUIDs are sent in the "D" format (no braces) in URLs; other values are passed unchanged.</summary>
        internal static string NormalizeId(string id)
        {
            var trimmed = (id ?? string.Empty).Trim();
            return Guid.TryParse(trimmed, out var guid) ? guid.ToString("D") : trimmed;
        }

        private static string Escape(string value) => Uri.EscapeDataString(value);

        private sealed class QueryBuilder
        {
            private readonly List<string> _parts = new();

            internal QueryBuilder Add(string name, string? value)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    _parts.Add($"{Uri.EscapeDataString(name)}={Uri.EscapeDataString(value)}");
                return this;
            }

            public override string ToString() => _parts.Count == 0 ? string.Empty : "?" + string.Join("&", _parts);
        }

        #endregion
    }
}
