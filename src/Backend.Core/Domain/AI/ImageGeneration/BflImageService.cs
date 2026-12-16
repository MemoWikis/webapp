using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public class BflImageService : IRegisterAsInstancePerLifetime
{
    private static readonly HttpClient httpClient = new()
    {
        BaseAddress = new Uri("https://api.bfl.ai"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    private const int ImageWidth = 1008;
    private const int ImageHeight = 1008;
    private const int MaxPollingAttempts = 30;
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(1);

    public async Task<BflGenerationResult> GenerateImageAsync(string prompt)
    {
        try
        {
            var submitResult = await SubmitGenerationRequest(prompt);
            if (submitResult == null || string.IsNullOrEmpty(submitResult.PollingUrl))
            {
                Log.Error("BflImageService: Failed to submit generation request");
                return BflGenerationResult.Failed("Failed to submit generation request");
            }

            var imageUrl = await PollForResult(submitResult.PollingUrl);
            if (string.IsNullOrEmpty(imageUrl))
            {
                return BflGenerationResult.Failed("Image generation timed out or failed");
            }

            var imageBytes = await DownloadImage(imageUrl);
            if (imageBytes == null || imageBytes.Length == 0)
            {
                return BflGenerationResult.Failed("Failed to download generated image");
            }

            return BflGenerationResult.Succeeded(imageBytes, Settings.BflModel);
        }
        catch (Exception exception)
        {
            Log.Error(exception, "BflImageService: Error generating image");
            return BflGenerationResult.Failed(exception.Message);
        }
    }

    private static async Task<BflSubmitResponse?> SubmitGenerationRequest(string prompt)
    {
        var requestBody = new
        {
            prompt,
            width = ImageWidth,
            height = ImageHeight
        };

        var json = JsonSerializer.Serialize(requestBody);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var request = new HttpRequestMessage(HttpMethod.Post, $"/v1/{Settings.BflModel}")
        {
            Content = content
        };
        request.Headers.Add("x-key", Settings.BflApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var response = await httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            Log.Error("BflImageService: Submit request failed with {StatusCode}: {Error}",
                response.StatusCode, errorBody);
            return null;
        }

        var responseBody = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<BflSubmitResponse>(responseBody);
    }

    private static async Task<string?> PollForResult(string pollingUrl)
    {
        for (var attempt = 0; attempt < MaxPollingAttempts; attempt++)
        {
            await Task.Delay(PollingInterval);

            var request = new HttpRequestMessage(HttpMethod.Get, pollingUrl);
            request.Headers.Add("x-key", Settings.BflApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await httpClient.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning("BflImageService: Poll request failed with {StatusCode}", response.StatusCode);
                continue;
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            var pollResult = JsonSerializer.Deserialize<BflPollResponse>(responseBody);

            if (pollResult == null)
            {
                continue;
            }

            switch (pollResult.Status)
            {
                case "Ready":
                    return pollResult.Result?.Sample;
                case "Error":
                case "Failed":
                    Log.Error("BflImageService: Generation failed: {Response}", responseBody);
                    return null;
            }
        }

        Log.Warning("BflImageService: Polling timed out after {Attempts} attempts", MaxPollingAttempts);
        return null;
    }

    private static async Task<byte[]?> DownloadImage(string imageUrl)
    {
        using var downloadClient = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        var response = await downloadClient.GetAsync(imageUrl);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync();
    }
}

public class BflGenerationResult
{
    public bool Success { get; init; }
    public byte[]? ImageBytes { get; init; }
    public string? ErrorMessage { get; init; }
    public string Model { get; init; } = string.Empty;

    public static BflGenerationResult Succeeded(byte[] imageBytes, string model) => new()
    {
        Success = true,
        ImageBytes = imageBytes,
        Model = model
    };

    public static BflGenerationResult Failed(string errorMessage) => new()
    {
        Success = false,
        ErrorMessage = errorMessage
    };
}

public class BflSubmitResponse
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("polling_url")]
    public string PollingUrl { get; set; } = string.Empty;
}

public class BflPollResponse
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("result")]
    public BflPollResult? Result { get; set; }
}

public class BflPollResult
{
    [JsonPropertyName("sample")]
    public string Sample { get; set; } = string.Empty;
}
