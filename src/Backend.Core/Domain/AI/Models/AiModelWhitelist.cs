/// <summary>
/// Whitelist of AI models that users can use.
/// TokenCostMultiplier determines how many memowikis tokens a model costs (e.g., 3 = 3x the base token rate).
/// </summary>
public class AiModelWhitelist : Entity
{
    public virtual string ModelId { get; set; } = string.Empty;
    public virtual string DisplayName { get; set; } = string.Empty;
    public virtual AiTextModelProvider Provider { get; set; }

    /// <summary>
    /// Multiplier for memowikis token cost. E.g., 1 = base rate, 3 = 3x base rate
    /// </summary>
    public virtual decimal TokenCostMultiplier { get; set; } = 1m;

    /// <summary>
    /// Dollar price per million input tokens (e.g., 3.00 = $3.00 per 1M tokens)
    /// </summary>
    public virtual decimal InputPricePerMillion { get; set; } = 0m;

    /// <summary>
    /// Dollar price per million output tokens (e.g., 15.00 = $15.00 per 1M tokens)
    /// </summary>
    public virtual decimal OutputPricePerMillion { get; set; } = 0m;

    public virtual bool IsEnabled { get; set; } = true;
}
