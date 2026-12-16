public class AiImageGenerationController(
    SessionUser _sessionUser,
    PermissionCheck _permissionCheck,
    AiPageImageGenerator _aiPageImageGenerator) : ApiBaseController
{
    public readonly record struct GenerateImageRequest(int PageId, string StylePreset);

    public readonly record struct GenerateImageResponse(bool Success, string? ErrorMessage);

    [AccessOnlyAsLoggedIn]
    [HttpPost]
    public async Task<GenerateImageResponse> Generate([FromBody] GenerateImageRequest request)
    {
        if (!_permissionCheck.CanEditPage(request.PageId))
        {
            return new GenerateImageResponse(false, "No permission to edit this page");
        }

        var result = await _aiPageImageGenerator.Generate(
            request.PageId,
            request.StylePreset,
            _sessionUser.UserId);

        return new GenerateImageResponse(result.Success, result.ErrorMessage);
    }
}
