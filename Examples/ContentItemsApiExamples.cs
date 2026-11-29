using SitecoreCommander.ContentItems;
using SitecoreCommander.ContentItems.Model;
using System.Net;

namespace SitecoreCommander.Examples
{
    /// <summary>
    /// Examples for the SitecoreAI Content Items API (REST, v1).
    /// The read-only examples come first. The write examples ask for confirmation and only touch test items under
    /// /sitecore/content/SitecoreCommander. Nothing is published.
    /// See: README.md (Content Items API) and https://api-docs.sitecore.com/sai/content-items-api
    /// </summary>
    public class ContentItemsApiExamples : ExampleBase
    {
        // Well-known item ID of /sitecore/content.
        private const string ContentRootItemId = "0DE95AE4-41AB-4D01-9EB0-67441B7C2450";
        private const string TestFolderName = "SitecoreCommander";
        private const string Language = "en";

        private ContentItemsApiContext? _context;
        private string? _testFolderId;
        private readonly List<string> _createdItemIds = new();

        private ContentItemsApiContext Ctx => _context ?? throw new InvalidOperationException("Content Items API context is not initialized.");

        public override async Task RunAsync()
        {
            if (!EnsureEnvironmentExists())
                return;

            _context = ContentItemsApiContext.FromAccessToken(Environment!.AccessToken);

            VerificationHelper.PrintSectionHeader("SitecoreAI Content Items API Examples");
            if (!await EnsureEnvironmentScopedTokenAsync())
                return;

            await PrintTargetAsync();

            await RunExampleAsync(
                "Retrieve Content Item",
                "Read /sitecore/content with its fields (read-only).",
                RetrieveContentItemExample);

            await RunExampleAsync(
                "Hierarchy Children",
                "List the direct children of /sitecore/content (read-only).",
                HierarchyChildrenExample);

            await RunExampleAsync(
                "List Content Items",
                "List the items below /sitecore/content, first page (read-only).",
                ListContentItemsExample);

            await RunExampleAsync(
                "Create, Update And Validate A Content Item",
                "Create a test item, set its Title field, list its versions and run validation.",
                CreateUpdateAndValidateExample);

            await RunExampleAsync(
                "Cleanup",
                "Move the test items created in this run to the recycle bin.",
                CleanupExample);
        }

        /// <summary>
        /// The Content Items API takes the target environment from the token's tenant claim. An organization-level
        /// login (interactive / user.json without a selected environment) has no such claim and gets 401 on every
        /// call. In that case offer to switch to the JWT client credentials from appsettings, or stop.
        /// </summary>
        private async Task<bool> EnsureEnvironmentScopedTokenAsync()
        {
            if (Ctx.TenantName != null)
                return true;

            await VerificationHelper.LogAsync(
                "⚠️  The current token has no environment (tenant) claim (organization-level login). " +
                "The Content Items API rejects such tokens with 401.",
                ConsoleColor.Yellow);

            var hasJwtCredentials = !string.IsNullOrWhiteSpace(Config.JwtClientId) && !string.IsNullOrWhiteSpace(Config.JwtClientSecret);
            if (Token == null && hasJwtCredentials &&
                VerificationHelper.PromptConfirmation("Use the JWT client credentials (JwtClientId/JwtClientSecret) from appsettings for this module instead?"))
            {
                _context = await ContentItemsApiContext.CreateFromJwtConfigAsync();
                if (Ctx.TenantName != null)
                    return true;

                await VerificationHelper.LogAsync("The JWT token has no environment (tenant) claim either.", ConsoleColor.Red);
            }

            await VerificationHelper.LogAsync(
                "Skipping the Content Items API examples. Create environment automation credentials in SitecoreAI Deploy " +
                "(Credentials > Environment > Create credentials > Automation) for the target environment, put them in " +
                "JwtClientId/JwtClientSecret and choose auth mode 2 (JWT).",
                ConsoleColor.Yellow);
            return false;
        }

        private async Task PrintTargetAsync()
        {
            Console.WriteLine($"   Endpoint: {Ctx.BaseUrl} (environmentId={Ctx.EnvironmentId})");

            var tenant = Ctx.TenantName;
            if (tenant != null)
            {
                Console.WriteLine($"   Target environment (tenant claim in token): {tenant}");
            }
            else
            {
                await VerificationHelper.LogAsync(
                    "⚠️  The token has no environment (tenant) claim. The Content Items API takes the target environment " +
                    "from the token, so calls will probably fail. Use JWT mode with environment automation client credentials.",
                    ConsoleColor.Yellow);
            }

            if (Token == null && Ctx.AccessToken == Environment?.AccessToken)
            {
                await VerificationHelper.LogAsync(
                    "Using the access token of a user login (user.json / interactive). The documented auth for this API " +
                    "is a JWT from an environment automation client (auth mode 2).",
                    ConsoleColor.Yellow);
            }

            Console.WriteLine();
        }

        /// <summary>
        /// Example: GET /content-items/{id} - read an item with its fields.
        /// </summary>
        private async Task RetrieveContentItemExample()
        {
            var item = await ContentItemsClient.GetContentItemAsync(Ctx, ContentRootItemId, CancellationToken.None, Language);

            var verification = await VerificationHelper.VerifyResponseAsync(
                item,
                "Retrieve Content Item",
                r => !string.IsNullOrWhiteSpace(r.Id));

            if (!verification.Success)
            {
                VerificationHelper.PrintFailure("Retrieve Content Item", verification.ErrorDetails);
                return;
            }

            var data = verification.Data!;
            VerificationHelper.PrintSuccess("Retrieve Content Item", $"{data.Path} ({data.Id})");
            Console.WriteLine($"   Template: {data.TemplateId} | Language: {data.Language} | Version: {data.Version}");
            Console.WriteLine($"   Fields: {data.Fields?.Count ?? 0}");
            foreach (var field in data.Fields?.Take(5) ?? Enumerable.Empty<ContentItemField>())
            {
                Console.WriteLine($"   • {field.Name} ({field.Type}): {Shorten(field.Value?.Text)}");
            }
        }

        /// <summary>
        /// Example: GET /content-items/{id}/hierarchy/children - one page of direct children.
        /// </summary>
        private async Task HierarchyChildrenExample()
        {
            var children = await ContentItemsClient.GetHierarchyChildrenAsync(Ctx, ContentRootItemId, CancellationToken.None, Language, limit: 10);

            var verification = await VerificationHelper.VerifyResponseAsync(
                children,
                "Hierarchy Children",
                r => r.Items != null);

            if (!verification.Success)
            {
                VerificationHelper.PrintFailure("Hierarchy Children", verification.ErrorDetails);
                return;
            }

            var items = verification.Data!.Items!;
            VerificationHelper.PrintSuccess("Hierarchy Children", $"{items.Count} child item(s) on the first page");
            foreach (var child in items)
            {
                Console.WriteLine($"   • {child.Name} ({child.Id}) {(child.HasChildren ? "[has children]" : string.Empty)}");
            }

            if (!string.IsNullOrWhiteSpace(verification.Data.ContinuationToken))
                Console.WriteLine("   ... more pages available (use GetAllHierarchyChildrenAsync to read them all)");
        }

        /// <summary>
        /// Example: GET /content-items - list an item and the items below it (paged).
        /// </summary>
        private async Task ListContentItemsExample()
        {
            var list = await ContentItemsClient.ListContentItemsAsync(Ctx, ContentRootItemId, CancellationToken.None, language: Language, pageSize: 10);

            var verification = await VerificationHelper.VerifyResponseAsync(
                list,
                "List Content Items",
                r => r.Results != null);

            if (!verification.Success)
            {
                VerificationHelper.PrintFailure("List Content Items", verification.ErrorDetails);
                return;
            }

            var data = verification.Data!;
            VerificationHelper.PrintSuccess("List Content Items", $"{data.Count} matching item(s), showing {data.Results!.Count}");
            foreach (var result in data.Results)
            {
                Console.WriteLine($"   • {result.Path} ({result.ItemId})");
            }

            if (!string.IsNullOrWhiteSpace(data.Next))
                Console.WriteLine("   ... more pages available (use ListAllContentItemsAsync to read them all)");
        }

        /// <summary>
        /// Example: POST (create), GET, PATCH (update a field), GET versions and GET validate.
        /// Field IDs are read from the created item instead of being hard-coded.
        /// </summary>
        private async Task CreateUpdateAndValidateExample()
        {
            if (!VerificationHelper.PromptConfirmation(
                    $"Create a test content item in environment '{Ctx.TenantName ?? "(unknown)"}' under {TestDataSetup.TestRootPath}? " +
                    "(the folder is created when missing)"))
            {
                await VerificationHelper.LogAsync("Skipped by user.", ConsoleColor.Gray);
                return;
            }

            var folderId = await EnsureTestFolderAsync();
            if (folderId == null)
            {
                VerificationHelper.PrintFailure("Create Content Item", "The test folder could not be found or created.");
                return;
            }

            var created = await ContentItemsClient.CreateContentItemAsync(
                Ctx,
                new CreateContentItemRequest
                {
                    Name = $"ContentItemsApiExample-{DateTime.UtcNow:yyyyMMdd-HHmmss}",
                    DisplayName = "Content Items API example",
                    ParentId = folderId,
                    TemplateId = TestDataSetup.SampleItemTemplateId,
                    Language = Language
                },
                CancellationToken.None);

            if (string.IsNullOrWhiteSpace(created?.Id))
            {
                VerificationHelper.PrintFailure("Create Content Item", "The API returned no item.");
                return;
            }

            _createdItemIds.Add(created.Id);
            VerificationHelper.PrintSuccess("Create Content Item", $"{created.Path} ({created.Id})");

            // Updates need field IDs: look them up on the item (by name) instead of hard-coding them.
            var item = await ContentItemsClient.GetContentItemAsync(Ctx, created.Id, CancellationToken.None, Language);
            var titleField = item?.FindField("Title");
            if (string.IsNullOrWhiteSpace(titleField?.Id))
            {
                await VerificationHelper.LogAsync("The template has no 'Title' field; skipping the update step.", ConsoleColor.Yellow);
            }
            else
            {
                var newTitle = $"Updated via Content Items API at {DateTime.Now:HH:mm:ss}";
                var (updated, valueShape) = await UpdateTextFieldAsync(created.Id, titleField.Id, newTitle);
                if (updated == null)
                {
                    VerificationHelper.PrintFailure("Update Content Item", "The item was not found.");
                }
                else
                {
                    var titleAfter = updated.FindField("Title")?.Value?.Text
                        ?? (await ContentItemsClient.GetContentItemAsync(Ctx, created.Id, CancellationToken.None, Language))?.FindField("Title")?.Value?.Text;
                    VerificationHelper.PrintSuccess("Update Content Item", $"Title = '{titleAfter}' (value sent as {valueShape})");
                }
            }

            var versions = await ContentItemsClient.ListVersionsAsync(Ctx, created.Id, CancellationToken.None);
            Console.WriteLine($"   Versions: {string.Join(", ", versions?.Select(v => $"{v.Language} #{v.Version}") ?? Enumerable.Empty<string>())}");

            var validation = await ContentItemsClient.ValidateContentItemAsync(Ctx, created.Id, CancellationToken.None);
            var ruleResults = validation?.Groups?.Values
                .SelectMany(fields => fields)
                .SelectMany(field => (field.Results ?? new List<ContentItemValidationRuleResult>()).Select(rule => (field, rule)))
                .ToList() ?? new List<(ContentItemFieldValidationResult, ContentItemValidationRuleResult)>();
            var failures = ruleResults.Where(r => !r.rule.Valid).ToList();
            Console.WriteLine($"   Validation: {ruleResults.Count} rule result(s), {failures.Count} not valid");
            foreach (var (field, rule) in failures.Take(5))
            {
                Console.WriteLine($"   • {field.FieldName}: {rule.RuleName} ({rule.Severity}) {rule.Message}");
            }
        }

        /// <summary>
        /// Example: DELETE /content-items/{id} - moves the test items of this run to the recycle bin (not permanent).
        /// </summary>
        private async Task CleanupExample()
        {
            if (_createdItemIds.Count == 0)
            {
                await VerificationHelper.LogAsync("No test items were created in this run; nothing to clean up.", ConsoleColor.Gray);
                return;
            }

            if (!VerificationHelper.PromptConfirmation(
                    $"Move the {_createdItemIds.Count} test item(s) created in this run to the recycle bin?"))
            {
                await VerificationHelper.LogAsync("Test items kept.", ConsoleColor.Gray);
                return;
            }

            foreach (var id in _createdItemIds.ToList())
            {
                var deleted = await ContentItemsClient.DeleteContentItemAsync(Ctx, id, CancellationToken.None, permanently: false);
                Console.WriteLine(deleted ? $"   • {id} moved to the recycle bin" : $"   • {id} not found");
                _createdItemIds.Remove(id);
            }

            VerificationHelper.PrintSuccess("Cleanup", "Done (the test folder itself is kept).");
        }

        /// <summary>
        /// Updates a text field. The expected value shape per field type is not documented: a plain string is tried
        /// first, and on a 400 the call is retried with an object { "text": ... } (the shape used in responses).
        /// </summary>
        private async Task<(ContentItem? Item, string ValueShape)> UpdateTextFieldAsync(string itemId, string fieldId, string value)
        {
            try
            {
                var item = await ContentItemsClient.UpdateContentItemAsync(
                    Ctx,
                    itemId,
                    new UpdateContentItemRequest { Fields = [ContentItemFieldValue.Create(fieldId, value)] },
                    CancellationToken.None,
                    Language);
                return (item, "plain string");
            }
            catch (ContentItemsApiException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
            {
                await VerificationHelper.LogAsync($"A plain string value was rejected (400), retrying with {{ \"text\": ... }}.\n{ex.Message}", ConsoleColor.Yellow);
                var item = await ContentItemsClient.UpdateContentItemAsync(
                    Ctx,
                    itemId,
                    new UpdateContentItemRequest { Fields = [ContentItemFieldValue.Create(fieldId, new { text = value })] },
                    CancellationToken.None,
                    Language);
                return (item, "{ \"text\": ... } object");
            }
        }

        /// <summary>
        /// Finds /sitecore/content/SitecoreCommander via the hierarchy API, or creates it with the Folder template.
        /// Callers must have asked for confirmation first.
        /// </summary>
        private async Task<string?> EnsureTestFolderAsync()
        {
            if (_testFolderId != null)
                return _testFolderId;

            var children = await ContentItemsClient.GetAllHierarchyChildrenAsync(Ctx, ContentRootItemId, CancellationToken.None, Language);
            var existing = children.FirstOrDefault(c => string.Equals(c.Name, TestFolderName, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(existing?.Id))
            {
                await VerificationHelper.LogAsync($"Test folder found: {TestDataSetup.TestRootPath} ({existing.Id})", ConsoleColor.Gray);
                return _testFolderId = existing.Id;
            }

            var folder = await ContentItemsClient.CreateContentItemAsync(
                Ctx,
                new CreateContentItemRequest
                {
                    Name = TestFolderName,
                    ParentId = ContentRootItemId,
                    TemplateId = TestDataSetup.FolderTemplateId,
                    Language = Language
                },
                CancellationToken.None);

            if (string.IsNullOrWhiteSpace(folder?.Id))
                return null;

            await VerificationHelper.LogAsync($"Test folder created: {folder.Path} ({folder.Id})", ConsoleColor.Green);
            return _testFolderId = folder.Id;
        }

        private static string Shorten(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return "(empty)";

            var oneLine = value.Replace("\r", " ").Replace("\n", " ");
            return oneLine.Length <= 60 ? oneLine : oneLine[..60] + "...";
        }
    }
}
