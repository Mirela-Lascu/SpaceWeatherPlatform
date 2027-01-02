namespace Assessment.Api.Security;

/// <summary>The secret for the admin endpoints. It comes from ADMIN_KEY in the .env file.</summary>
public sealed class AdminOptions
{
    public string Key { get; set; } = string.Empty;
}
