using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using ZAYNA.Core.WhatsApp;

namespace ZAYNA.Infrastructure.WhatsApp;

public static class WhatsAppSetup
{
    public static IServiceCollection AddWhatsAppAssistant(this IServiceCollection services, IConfiguration config)
    {
        // Default HttpClient logging would write URLs that carry the app secret.
        services.Configure<HttpClientFactoryOptions>("whatsapp", o => o.ShouldRedactHeaderValue = _ => true);
        services.AddHttpClient("whatsapp", c => c.Timeout = TimeSpan.FromSeconds(20)).RemoveAllLoggers();
        services.AddHttpClient("whatsapp-ai", c => c.Timeout = TimeSpan.FromSeconds(60)).RemoveAllLoggers();
        services.AddScoped<IWhatsAppApi, CloudApi>();
        if (string.Equals(config["Ai:Provider"], "openai", StringComparison.OrdinalIgnoreCase))
            services.AddScoped<IAiChatClient, OpenAiCompatibleClient>();
        else
            services.AddScoped<IAiChatClient, AnthropicAiClient>();
        services.AddScoped<MessageSender>();
        services.AddScoped<WebhookIngest>();
        services.AddScoped<ConversationProcessor>();
        services.AddHostedService<WhatsAppWorker>();
        return services;
    }
}
