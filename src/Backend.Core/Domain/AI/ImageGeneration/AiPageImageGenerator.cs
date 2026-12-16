public class AiPageImageGenerator(
    AiImagePromptGenerator _aiImagePromptGenerator,
    BflImageService _bflImageService,
    ImageStore _imageStore,
    AiUsageLogRepo _aiUsageLogRepo) : IRegisterAsInstancePerLifetime
{
    public record struct GenerationResult(bool Success, string? ErrorMessage);

    public async Task<GenerationResult> Generate(int pageId, string stylePreset, int userId)
    {
        var prompt = await _aiImagePromptGenerator.GenerateImagePrompt(pageId, stylePreset, userId);

        if (string.IsNullOrEmpty(prompt))
        {
            return new GenerationResult(false, "Failed to generate image prompt");
        }

        var bflResult = await _bflImageService.GenerateImageAsync(prompt);

        if (!bflResult.Success || bflResult.ImageBytes == null)
        {
            return new GenerationResult(false, bflResult.ErrorMessage ?? "Image generation failed");
        }

        _imageStore.RunFromBytes<PageImageSettings>(
            bflResult.ImageBytes,
            pageId,
            userId,
            "AI-generated (Black Forest Labs FLUX)");

        _aiUsageLogRepo.AddUsage(
            userId,
            pageId,
            tokenIn: 0,
            tokenOut: 0,
            model: bflResult.Model);

        return new GenerationResult(true, null);
    }
}
