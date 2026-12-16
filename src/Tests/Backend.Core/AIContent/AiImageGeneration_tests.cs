class AiImageGeneration_tests : BaseTestHarness
{
    [Test]
    public void AiImageModelProvider_contains_BlackForestLabs()
    {
        Assert.That(Enum.IsDefined(typeof(AiImageModelProvider), AiImageModelProvider.BlackForestLabs));
        Assert.That((int)AiImageModelProvider.BlackForestLabs, Is.EqualTo(0));
    }

    [Test]
    public void AiTextModelProvider_does_not_contain_BlackForestLabs()
    {
        var names = Enum.GetNames(typeof(AiTextModelProvider));
        Assert.That(names, Does.Not.Contain("BlackForestLabs"));
    }

    [Test]
    public async Task GenerateImagePrompt_returns_null_for_nonexistent_page()
    {
        var promptGenerator = R<AiImagePromptGenerator>();

        var result = await promptGenerator.GenerateImagePrompt(999999, "test style preset", 1);

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task GenerateImagePrompt_returns_prompt_with_style_suffix()
    {
        var promptGenerator = R<AiImagePromptGenerator>();

        var pageContext = NewPageContext();
        pageContext.Add("Test Page for AI Image").Persist();
        var page = pageContext.All.Last();
        pageContext.AddToEntityCache(page);

        var stylePreset = "A soft, plush toy interpretation";
        var result = await promptGenerator.GenerateImagePrompt(page.Id, stylePreset, page.Creator.Id);

        Assert.That(result, Is.Not.Null);
        Assert.That(result, Does.EndWith($", {stylePreset}"));
    }

    [Test]
    public async Task GenerateImagePrompt_tracks_usage_for_user()
    {
        var aiUsageLogRepo = R<AiUsageLogRepo>();
        var promptGenerator = R<AiImagePromptGenerator>();

        var pageContext = NewPageContext();
        pageContext.Add("Usage Tracking Test Page").Persist();
        var page = pageContext.All.Last();
        pageContext.AddToEntityCache(page);

        var usageBefore = aiUsageLogRepo.GetCurrentWeekTokenUsage(page.Creator.Id);
        var requestCountBefore = usageBefore.RequestCount;

        await promptGenerator.GenerateImagePrompt(page.Id, "minimalist style", page.Creator.Id);

        var usageAfter = aiUsageLogRepo.GetCurrentWeekTokenUsage(page.Creator.Id);

        Assert.That(usageAfter.RequestCount, Is.GreaterThan(requestCountBefore),
            "Usage request count should increase after prompt generation");
    }

    [Test]
    public async Task GenerateImagePrompt_produces_english_output()
    {
        var promptGenerator = R<AiImagePromptGenerator>();

        var pageContext = NewPageContext();
        pageContext.Add("Photosynthese in Pflanzen").Persist();
        var page = pageContext.All.Last();
        pageContext.AddToEntityCache(page);

        var result = await promptGenerator.GenerateImagePrompt(page.Id, "minimalist style", page.Creator.Id);

        Assert.That(result, Is.Not.Null);

        var isEnglish = await AskClaude(
            $"Is the following text written in English? Text: {result}");
        Assert.That(isEnglish, Is.True, "Generated prompt should be in English");
    }

    [Test]
    public void Settings_BflModel_returns_configured_value()
    {
        var model = Settings.BflModel;
        Assert.That(model, Is.Not.Null.And.Not.Empty);
        Assert.That(model, Is.EqualTo("flux-2-klein-9b-preview"));
    }

    [Test]
    public async Task AiPageImageGenerator_returns_failure_for_nonexistent_page()
    {
        var generator = R<AiPageImageGenerator>();

        var result = await generator.Generate(999999, "test style preset", 1);

        Assert.That(result.Success, Is.False);
        Assert.That(result.ErrorMessage, Is.Not.Null);
    }

    private static async Task<bool> AskClaude(string question)
    {
        var response = await ClaudeService.GetClaudeResponse(
            question + "\nAnswer only with 'true' or 'false', no explanation.");
        return response?.Content[0].Text.Trim().ToLower() == "true";
    }
}
