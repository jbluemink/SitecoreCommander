using System.Text.Json;
using System.Text.Json.Serialization;

// Models for the SitecoreAI Content Items API (v1).
// Reference: https://api-docs.sitecore.com/sai/content-items-api
// The OpenAPI schema names (server side "Datasource" naming) are mentioned per class.
namespace SitecoreCommander.ContentItems.Model
{
    #region Requests

    /// <summary>
    /// Request body for "Create a content item" (POST /api/v1/content-items). Schema: CreateDatasourceInput.
    /// The item ID cannot be chosen: the server always assigns it (verified 2026-11-29, an "id" property in the
    /// body is silently ignored). Use the Item Transfer API (.raif) or serialization when IDs must be preserved.
    /// </summary>
    public class CreateContentItemRequest
    {
        /// <summary>The content item name (required).</summary>
        public string Name { get; set; } = string.Empty;

        public string? DisplayName { get; set; }

        /// <summary>The ID of the parent content item (required). Braces are optional.</summary>
        public string ParentId { get; set; } = string.Empty;

        /// <summary>The content type (data template) ID (required). Braces are optional.</summary>
        public string TemplateId { get; set; } = string.Empty;

        public string? Language { get; set; }

        /// <summary>Field values. Each field ID must exist on the template. Null or empty creates the item without values.</summary>
        public List<ContentItemFieldValue>? Fields { get; set; }
    }

    /// <summary>
    /// Request body for "Update a content item" (PATCH). Only properties and fields present in the request are changed.
    /// Schema: UpdateDatasourceInput.
    /// </summary>
    public class UpdateContentItemRequest
    {
        /// <summary>When supplied and different from the current name, the item is renamed.</summary>
        public string? Name { get; set; }

        public string? DisplayName { get; set; }

        /// <summary>Null or empty leaves existing field values unchanged.</summary>
        public List<ContentItemFieldValue>? Fields { get; set; }
    }

    /// <summary>
    /// Request body for "Replace a content item" (PUT). Fields omitted from the request are CLEARED.
    /// Schema: ReplaceDatasourceInput.
    /// </summary>
    public class ReplaceContentItemRequest
    {
        public string Name { get; set; } = string.Empty;

        public string? DisplayName { get; set; }

        public List<ContentItemFieldValue> Fields { get; set; } = new();
    }

    /// <summary>
    /// A field value to write. Schema: UpdateFieldValue.
    /// The API resolves the field type from the content type; the expected value shape per field type is not
    /// documented. A plain string works as the natural choice for text fields; complex fields (image, link)
    /// probably expect an object (see the IFieldValue properties of <see cref="ContentItemFieldData"/>).
    /// </summary>
    public class ContentItemFieldValue
    {
        /// <summary>The field ID (not the field name).</summary>
        public string? Id { get; set; }

        /// <summary>The value: a string, an anonymous object, a JsonNode, ... Always written, also when null.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public object? Value { get; set; }

        public static ContentItemFieldValue Create(string fieldId, object? value) => new() { Id = fieldId, Value = value };
    }

    /// <summary>Request body for "Create a content item version". Schema: CreateContentItemVersionInput.</summary>
    public class CreateContentItemVersionRequest
    {
        public string Language { get; set; } = string.Empty;

        /// <summary>The version to copy values from. Omit to copy from the latest version.</summary>
        public int? BaseVersion { get; set; }

        public string? VersionName { get; set; }
    }

    /// <summary>One entry of the "List live content items" request body. Schema: LiveDatasourceRequest.</summary>
    public class LiveContentItemRequest
    {
        public string Id { get; set; } = string.Empty;

        public string Language { get; set; } = string.Empty;
    }

    /// <summary>Request body for "Translate a content item". Schema: BaseTranslationInput.</summary>
    public class TranslateContentItemRequest
    {
        public string SourceLanguage { get; set; } = string.Empty;

        public string TargetLanguage { get; set; } = string.Empty;

        public ContentItemTranslationStrategy TranslationStrategy { get; set; } = ContentItemTranslationStrategy.SkipIfTargetLanguageExists;
    }

    /// <summary>Schema: TranslationStrategy (sent as an integer).</summary>
    public enum ContentItemTranslationStrategy
    {
        /// <summary>0: skip when the target language version already exists.</summary>
        SkipIfTargetLanguageExists = 0,

        /// <summary>1: add a new version in the target language.</summary>
        AddNewVersion = 1,

        /// <summary>2: add a new version and reset the workflow.</summary>
        AddNewVersionAndResetWorkflow = 2
    }

    #endregion

    #region Responses

    /// <summary>A content item with its fields. Schema: DatasourceItem.</summary>
    public class ContentItem
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? DisplayName { get; set; }

        public string? Language { get; set; }

        public int Version { get; set; }

        public string? TemplateId { get; set; }

        public string? Path { get; set; }

        /// <summary>Revision ID, changes whenever the item changes (optimistic concurrency guard).</summary>
        public string? Revision { get; set; }

        /// <summary>True when item-level language fallback was used for the response.</summary>
        public bool IsFallback { get; set; }

        public List<ContentItemField>? Fields { get; set; }

        public List<ContentTypeReference>? AllowedContentTypes { get; set; }

        public ContentItemPermissions? Permissions { get; set; }

        public ContentItemSystemInfo? System { get; set; }

        /// <summary>Finds a field by name or display name (case-insensitive).</summary>
        public ContentItemField? FindField(string nameOrDisplayName)
        {
            return Fields?.FirstOrDefault(f =>
                string.Equals(f.Name, nameOrDisplayName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f.DisplayName, nameOrDisplayName, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>A field of a content item. Schema: ComponentItemField.</summary>
    public class ContentItemField
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        /// <summary>The field type, for example "Single-Line Text".</summary>
        public string? Type { get; set; }

        public string? DisplayName { get; set; }

        public ContentItemFieldData? Value { get; set; }

        public ContentItemFieldAccess? Access { get; set; }

        public string? Label { get; set; }

        public bool ContainsStandardValue { get; set; }

        public bool ContainsFallbackValue { get; set; }
    }

    /// <summary>
    /// A field value as returned by the API. Which properties are filled depends on the field type
    /// (text fields use <see cref="Text"/>, images use src/alt/mediaId, links use href/title/type, ...).
    /// Schema: IFieldValue.
    /// </summary>
    public class ContentItemFieldData
    {
        public string? Text { get; set; }

        public string? DisplayName { get; set; }

        public string? Name { get; set; }

        public string? Extension { get; set; }

        public long? Size { get; set; }

        public string? Id { get; set; }

        public string? Src { get; set; }

        public string? Alt { get; set; }

        public string? Width { get; set; }

        public string? Height { get; set; }

        public string? MediaId { get; set; }

        public string? Href { get; set; }

        public string? Title { get; set; }

        public string? Type { get; set; }

        public Dictionary<string, string>? Attributes { get; set; }

        public List<ContentItemReference>? References { get; set; }
    }

    /// <summary>Schema: ItemFieldAccess.</summary>
    public class ContentItemFieldAccess
    {
        public bool CanRead { get; set; }

        public bool CanWrite { get; set; }
    }

    /// <summary>A referenced item in a multilist/treelist style field. Schema: ReferenceElement.</summary>
    public class ContentItemReference
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? DisplayName { get; set; }
    }

    /// <summary>Schema: Permissions.</summary>
    public class ContentItemPermissions
    {
        public bool CanAdmin { get; set; }

        public bool CanWrite { get; set; }

        public bool CanCreate { get; set; }

        public bool CanDelete { get; set; }

        public bool CanRename { get; set; }

        public bool CanRead { get; set; }

        public bool CanPublish { get; set; }

        public bool CanDuplicate { get; set; }

        public bool CanWriteLanguage { get; set; }
    }

    /// <summary>Created/updated audit information. Schema: System.</summary>
    public class ContentItemSystemInfo
    {
        public string? Created { get; set; }

        public string? CreatedBy { get; set; }

        public string? Updated { get; set; }

        public string? UpdatedBy { get; set; }
    }

    /// <summary>A content type (template) reference, for example an insert option. Schema: BaseContentModel.</summary>
    public class ContentTypeReference
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? Path { get; set; }

        public ContentItemSystemInfo? System { get; set; }
    }

    /// <summary>A page of "List content items" results. Schema: DatasourceList.</summary>
    public class ContentItemList
    {
        /// <summary>Total number of matching items.</summary>
        public int Count { get; set; }

        /// <summary>Continuation token for the next page (send back as x-sc-continuation header). Null when done.</summary>
        public string? Next { get; set; }

        public List<ContentItemSearchResult>? Results { get; set; }
    }

    /// <summary>Schema: DatasourceSearchItem.</summary>
    public class ContentItemSearchResult
    {
        public string? Name { get; set; }

        public string? DisplayName { get; set; }

        public string? ItemId { get; set; }

        public string? Path { get; set; }

        public int Version { get; set; }

        public string? Language { get; set; }

        public string? TemplateId { get; set; }

        public List<string>? BaseContentModels { get; set; }

        public ContentItemSystemInfo? System { get; set; }
    }

    /// <summary>A content item tree node (with children/ancestors). Schema: HierarchyItem.</summary>
    public class ContentItemHierarchy
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? DisplayName { get; set; }

        public string? Language { get; set; }

        public string? TemplateId { get; set; }

        public string? Path { get; set; }

        public int Version { get; set; }

        public bool HasChildren { get; set; }

        public bool HasPresentation { get; set; }

        public List<ContentItemHierarchy>? Children { get; set; }

        public List<ContentItemHierarchy>? Ancestors { get; set; }

        public List<ContentTypeReference>? InsertOptions { get; set; }

        public List<string>? BaseContentModels { get; set; }

        public List<ContentTypeReference>? AllowedContentTypes { get; set; }

        public ContentItemPermissions? Permissions { get; set; }

        public ContentItemSystemInfo? System { get; set; }
    }

    /// <summary>A page of direct children. Schema: HierarchyChildrenResult.</summary>
    public class ContentItemHierarchyChildren
    {
        public List<ContentItemHierarchyChild>? Items { get; set; }

        /// <summary>Token for the next page (send back as x-sc-continuation header). Null when done.</summary>
        public string? ContinuationToken { get; set; }
    }

    /// <summary>Schema: HierarchyChildItem.</summary>
    public class ContentItemHierarchyChild
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? DisplayName { get; set; }

        public string? Language { get; set; }

        public string? TemplateId { get; set; }

        public string? Path { get; set; }

        public int Version { get; set; }

        public bool HasChildren { get; set; }

        public bool HasPresentation { get; set; }

        public string? ContentModelName { get; set; }

        public List<ContentTypeReference>? AllowedContentTypes { get; set; }

        public ContentItemPermissions? Permissions { get; set; }

        public ContentItemSystemInfo? System { get; set; }
    }

    /// <summary>A version of a content item. Schema: ContentItemVersion.</summary>
    public class ContentItemVersion
    {
        /// <summary>The content item ID (the same for all versions).</summary>
        public string? Id { get; set; }

        public string? Language { get; set; }

        public int Version { get; set; }

        public string? VersionName { get; set; }

        public string? Revision { get; set; }

        public ContentItemSystemInfo? System { get; set; }

        public ContentItemPermissions? Permissions { get; set; }
    }

    /// <summary>Validation results grouped by validation mode. Schema: ContentValidationResult.</summary>
    public class ContentItemValidationResult
    {
        public string? Id { get; set; }

        /// <summary>Key = validation mode (for example "ValidatorBar"), value = results per field.</summary>
        public Dictionary<string, List<ContentItemFieldValidationResult>>? Groups { get; set; }
    }

    /// <summary>Schema: FieldValidationResult.</summary>
    public class ContentItemFieldValidationResult
    {
        public string? FieldId { get; set; }

        public string? FieldName { get; set; }

        public List<ContentItemValidationRuleResult>? Results { get; set; }
    }

    /// <summary>Schema: FieldValidationRuleResult.</summary>
    public class ContentItemValidationRuleResult
    {
        public string? RuleId { get; set; }

        public string? RuleName { get; set; }

        public string? Mode { get; set; }

        public bool Valid { get; set; }

        public string? Message { get; set; }

        /// <summary>Error, Warning or Suggestion.</summary>
        public string? Severity { get; set; }
    }

    /// <summary>A published item as known by Edge. Schema: LiveDatasource.</summary>
    public class LiveContentItem
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? DisplayName { get; set; }

        public string? Path { get; set; }

        public string? Language { get; set; }

        public int Version { get; set; }

        public ContentItemCdnInfo? Cdn { get; set; }
    }

    /// <summary>Schema: CDN.</summary>
    public class ContentItemCdnInfo
    {
        public DateTimeOffset? AvailabilityDate { get; set; }

        public DateTimeOffset? UnavailabilityDate { get; set; }

        public bool? OnDemandAvailability { get; set; }
    }

    /// <summary>Handle of a started (translation) job. Schema: JobResponse.</summary>
    public class ContentItemJobResponse
    {
        public string? Handle { get; set; }
    }

    /// <summary>RFC 7807 error body returned by the API. Schema: ProblemDetails.</summary>
    public class ContentItemsProblemDetails
    {
        public string? Type { get; set; }

        public string? Title { get; set; }

        public int? Status { get; set; }

        public string? Detail { get; set; }

        public string? Instance { get; set; }

        /// <summary>Extra members such as "traceId" and "errors".</summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extensions { get; set; }
    }

    #endregion
}
