public class DbSettings : DomainEntity
{
    public virtual int AppVersion { get; set; }
    public virtual string? ImagePromptModelId { get; set; }
}