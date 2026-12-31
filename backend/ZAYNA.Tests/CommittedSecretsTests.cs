using System.Text.Json;
using Xunit;

namespace ZAYNA.Tests
{
    /// <summary>Fails the build if a credential is put back into a committed settings file.</summary>
    public class CommittedSecretsTests
    {
        [Theory]
        [InlineData("appsettings.json")]
        [InlineData("appsettings.Production.json")]
        [InlineData("appsettings.Development.json")]
        public void Settings_files_contain_no_real_secrets(string file)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "ZAYNA.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);

            var json = File.ReadAllText(Path.Combine(dir!.FullName, "ZAYNA.API", file)).TrimStart('\uFEFF');
            using var doc = JsonDocument.Parse(json);
            Check(doc.RootElement, file);
        }

        private static void Check(JsonElement element, string path)
        {
            foreach (var property in element.EnumerateObject())
            {
                var name = $"{path}:{property.Name}";
                if (property.Value.ValueKind == JsonValueKind.Object) { Check(property.Value, name); continue; }
                if (property.Value.ValueKind != JsonValueKind.String) continue;
                if (property.Name is not ("SecretKey" or "Password" or "ApiKey" or "AuthToken" or "ClientSecret")) continue;

                var value = property.Value.GetString() ?? "";
                var harmless = value.Length == 0
                    || value.StartsWith("DEV-ONLY", StringComparison.Ordinal)   // refused outside Development
                    || value.Contains("your", StringComparison.OrdinalIgnoreCase);
                Assert.True(harmless, $"{name} looks like a real credential. Use an environment variable instead.");
            }
        }
    }
}
