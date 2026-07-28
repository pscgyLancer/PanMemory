namespace PanMemory.Infrastructure.Services;

public class AiOptions
{
    public const string SectionName = "AI";

    public string BaseUrl { get; set; } = "https://api.openai.com/v1";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gpt-4o-mini";
    public int MaxTokens { get; set; } = 2000;
}
