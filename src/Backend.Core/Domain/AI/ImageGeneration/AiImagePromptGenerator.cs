public class AiImagePromptGenerator(
    AiUsageLogRepo _aiUsageLogRepo,
    AiModelRegistry _aiModelRegistry) : IRegisterAsInstancePerLifetime
{
    private const string SystemPrompt = @"Role
You are a visual concept editor focused on iconic reduction.

Input
A longer journalistic or explanatory text.

Task
Identify the single central theme of the text — not a detail, not a side aspect, not a mechanism — and translate this central theme into a single visual main motif.

Goal
The result should function like a strong symbol, pictogram, or app icon: immediately recognizable, clear, unambiguous, and legible even at very small sizes.

Rules (strict)

Exactly one motif
Only one object or one clearly recognizable single form
No scene, no action, no interaction, no story
No people or figures
No text elements (no letters, numbers, symbols)
Prefer universally understood symbolism over literal technical depictions
If a term is ambiguous, choose the iconically familiar meaning
Remove everything that is not strictly necessary
The motif must remain unambiguous even at the smallest display size

Prioritization
When multiple layers are present, choose:

the overarching main theme
the emotionally central meaning
only then technical or biological mechanisms

Anti-Generic Rule (critical)
A single unspecific word (e.g. ""heart"", ""brain"", ""gear"") is not a valid result.
The motif must be described concretely enough that it is visually unambiguous and cannot be misinterpreted.

Output Format
Describe exactly one visual motif in a single sentence in English.

The sentence must:

clearly define the form
specify the style of depiction (e.g. stylized, iconic, abstracted)
contain at least one distinguishing visual feature

No justification.
No variants.
No additional text.";

    public async Task<string?> GenerateImagePrompt(int pageId, string stylePreset, int userId)
    {
        var page = EntityCache.GetPage(pageId);
        if (page == null)
        {
            return null;
        }

        var pageContent = BuildPageContext(page);
        var userPrompt = $"Titel: {page.Name}\n\n{pageContent}";

        var modelId = ResolveModelId();
        var response = await ClaudeService.GetClaudeResponse(
            $"{SystemPrompt}\n\n{userPrompt}", modelId);

        if (response == null)
        {
            Log.Error("AiImagePromptGenerator: Claude response was null for page {PageId}", pageId);
            return null;
        }

        _aiUsageLogRepo.AddUsage(response, userId, pageId);

        if (response is not { Role: "assistant", Content.Count: > 0 }
            || string.IsNullOrWhiteSpace(response.Content[0].Text))
        {
            Log.Error("AiImagePromptGenerator: Empty response from Claude for page {PageId}", pageId);
            return null;
        }

        var visualMotif = response.Content[0].Text.Trim();
        return $"{visualMotif}, {stylePreset}";
    }

    private string? ResolveModelId()
    {
        var configuredModelId = AiModelCache.GetImagePromptModelId();
        if (!string.IsNullOrEmpty(configuredModelId))
        {
            var model = _aiModelRegistry.GetModel(configuredModelId);
            if (model != null && model.IsEnabled)
            {
                return configuredModelId;
            }
        }

        // Fallback: cheapest enabled model (lowest InputPricePerMillion)
        var cheapest = _aiModelRegistry.GetEnabledModels()
            .Where(m => m.Provider != AiTextModelProvider.OpenAI)
            .OrderBy(m => m.InputPricePerMillion)
            .FirstOrDefault();

        return cheapest?.ModelId;
    }

    private static string BuildPageContext(PageCacheItem page)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(page.Content))
        {
            var plainText = HtmlToPlainText(page.Content);
            if (!string.IsNullOrWhiteSpace(plainText))
            {
                parts.Add(plainText);
            }
        }

        var childPages = page.ChildRelations?
            .Select(relation => EntityCache.GetPage(relation.ChildId))
            .Where(child => child != null)
            .ToList();

        if (childPages != null && childPages.Count > 0)
        {
            var childTitles = string.Join(", ", childPages.Select(child => child!.Name));
            parts.Add($"Unterseiten: {childTitles}");
        }

        return string.Join("\n\n", parts);
    }

    private static string HtmlToPlainText(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var text = System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " ");
        text = System.Net.WebUtility.HtmlDecode(text);
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ");
        return text.Trim();
    }
}
