namespace ZAYNA.Infrastructure.WhatsApp;

/// <summary>Checks the server settings, so a half-configured feature says exactly what is wrong. Never echoes values.</summary>
public static class WhatsAppConfig
{
    private static readonly string[] MetaKeys = { "AppId", "AppSecret", "EmbeddedSignupConfigId", "VerifyToken", "TokenEncryptionKey" };

    /// <summary>Empty when WhatsApp is either fully configured or not configured at all.</summary>
    public static IReadOnlyList<string> Problems(IConfiguration config)
    {
        var problems = new List<string>();
        var set = MetaKeys.Where(k => !string.IsNullOrWhiteSpace(config[$"WhatsApp:{k}"])).ToList();
        var aiKey = !string.IsNullOrWhiteSpace(config["Ai:ApiKey"]);
        var aiModel = !string.IsNullOrWhiteSpace(config["Ai:Model"]);
        if (set.Count == 0 && !aiKey && !aiModel) return problems;

        problems.AddRange(MetaKeys.Except(set).Select(k => $"WhatsApp:{k} is missing."));
        if (set.Contains("TokenEncryptionKey"))
        {
            try { TokenCipher.ParseKey(config["WhatsApp:TokenEncryptionKey"]); }
            catch (InvalidOperationException e) { problems.Add(e.Message); }
        }
        if (!string.IsNullOrWhiteSpace(config["WhatsApp:PreviousTokenEncryptionKey"]))
        {
            try { TokenCipher.ParseKey(config["WhatsApp:PreviousTokenEncryptionKey"]); }
            catch (InvalidOperationException) { problems.Add("WhatsApp:PreviousTokenEncryptionKey is not a valid key."); }
        }
        if (!aiKey) problems.Add("Ai:ApiKey is missing.");
        if (!aiModel) problems.Add("Ai:Model is missing.");
        var provider = config["Ai:Provider"];
        if (!string.IsNullOrWhiteSpace(provider) && !provider.Equals("anthropic", StringComparison.OrdinalIgnoreCase)
            && !provider.Equals("openai", StringComparison.OrdinalIgnoreCase))
            problems.Add("Ai:Provider must be anthropic or openai.");
        return problems;
    }
}
